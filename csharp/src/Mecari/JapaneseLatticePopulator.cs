// Copyright 2026 Google LLC.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

// C# port of mecari/japanese_lattice_populator.h/.cc.
//
// The C++ class template `JapaneseLatticePopulator<LatticeT>` is the generic
// class `JapaneseLatticePopulator<TNode, TSubNode>` working on any
// `BaseJapaneseLattice<TNode, TSubNode>` (JapaneseLatticeMecari,
// JapaneseLatticeMecariPronOnly, JapaneseLatticePopulatorOnly,
// MecabMozc.JapaneseLatticeMecab, ...); `JapaneseLatticePopulator.Create`
// infers the type arguments from a concrete lattice. The C++ free functions
// (`IsJapaneseLseqCandidate`, `FindOovSpan`, ...) are static members of the
// non-generic `JapaneseLatticePopulator` class;
// `japanese_lattice_populator_internal` is `JapaneseLatticePopulator.Internal`.
// `absl::Status` returns become `void` methods throwing `StatusException`.

using Mecari.CharCategory;
using Mecari.CounterSuffix;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Mecari.Lexicon;
using Mecari.MecabMozc;
using Mecari.Semiotic;
using Subako.Nlp.TextMatchers;
using Subako.Nlp.Unicode;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari;

public static class JapaneseLatticePopulator
{
    /// <summary>Creates a populator for <paramref name="lattice"/> (infers the node types).</summary>
    public static JapaneseLatticePopulator<TNode, TSubNode> Create<TNode, TSubNode>(
        JapaneseLatticePopulatorResources resources, BaseJapaneseLattice<TNode, TSubNode> lattice,
        AnalyzerDiagnostics? diagnostics = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode => new(resources, lattice, diagnostics);

    // Whether the given surface is considered for populating an LSEQ node.
    public static bool IsJapaneseLseqCandidate(ReadOnlySpan<byte> surface)
    {
        foreach (byte c in surface)
        {
            if (!IsAsciiAlpha(c)) return false;
        }

        // Allow short words regardless of case, e.g. "abc".
        const int kMaxAnyCaseLseqLength = 4;
        if (surface.Length <= kMaxAnyCaseLseqLength) return true;

        // Allow words that have only vowels or only consonants regardless of case,
        // e.g. "html".
        bool hasVowel = false, hasConsonant = false;
        foreach (byte c in surface)
        {
            if (Util.IsAsciiVowel(c))
            {
                hasVowel = true;
            }
            else
            {
                hasConsonant = true;
            }
            if (hasVowel && hasConsonant) break;
        }
        if (!hasVowel || !hasConsonant) return true;

        int upperCount = 0;
        foreach (byte c in surface)
        {
            if (c is >= (byte)'A' and <= (byte)'Z') ++upperCount;
        }

        // Allow all-uppercase words, e.g. "EMNLP".
        // At most 1 lowercase letter is allowed, e.g. "RBCi".
        return surface.Length - upperCount <= 1;
    }

    /// <inheritdoc cref="IsJapaneseLseqCandidate(ReadOnlySpan{byte})"/>
    public static bool IsJapaneseLseqCandidate(string surface) =>
        IsJapaneseLseqCandidate(System.Text.Encoding.UTF8.GetBytes(surface));

    // Prohibits splits that result in a word starting with "ーゃゅょ" etc.
    public static bool IsJapaneseKanaBoundaryAllowed(int cp1, int cp2)
    {
        // 'ん' and 'ン' can be pronounced independently.
        // e.g. 'なる*ん*だ' (なるのだ),  'ンジャメナ'

        // ぁぃぅぇぉゃゅょゎー
        static bool IsInvalidKanaChar(int w) =>
            w == 'ぁ' || w == 'ぃ' || w == 'ぅ' || w == 'ぇ' || w == 'ぉ' ||
            w == 'ゃ' || w == 'ゅ' || w == 'ょ' || w == 'ゎ' || w == 'ー';

        // ァィゥェォャュョヮー
        static bool IsInvalidKataChar(int w) =>
            w == 'ァ' || w == 'ィ' || w == 'ゥ' || w == 'ェ' || w == 'ォ' ||
            w == 'ャ' || w == 'ュ' || w == 'ョ' || w == 'ヮ' || w == 'ー';

        static bool IsKana(int w) => (w >= 'ぁ' && w <= 'ゖ') || w == 'ー';

        static bool IsKata(int w) => (w >= 'ァ' && w <= 'ヺ') || w == 'ー';

        return !((IsKana(cp1) && IsInvalidKanaChar(cp2)) ||
                 (IsKata(cp1) && IsInvalidKataChar(cp2)));
    }

    // Whether a node can be split between the given code points.
    public static bool IsJapaneseLatticeBoundaryAllowed(int cp1, int cp2)
    {
        UErrorCode err = UErrorCode.ZeroError;
        return Internal.IsLatticeBoundaryAllowed(
                   cp1, cp2, UScript.GetScript(cp1, ref err), UScript.GetScript(cp2, ref err),
                   (sbyte)UChar.CharType(cp1), (sbyte)UChar.CharType(cp2)) &&
               IsJapaneseKanaBoundaryAllowed(cp1, cp2);
    }

    public static bool ShouldAttemptTransliteration(JapaneseCharacterCategories categories, int begin, int end)
    {
        for (int i = begin; i < end; ++i)
        {
            if (CharCategories.CharCategoryIsLetter(categories[i])) return true;
        }
        return false;
    }

    // Returns the unknown (OOVs) surface starting from `from`.
    // Returns empty string if no unknown word candidates exist from `from`.
    public static ReadOnlyMemory<byte> FindOovSpan(Text text, int from = 0)
    {
        MatchResult match = Internal.MatchUnknown(text, from);
        return match.Ok ? text.Utf8Slice(from, match.Pos) : ReadOnlyMemory<byte>.Empty;
    }

    // Returns the end position of unknown node.
    // Returns -1 if no token needs to be inserted.
    public static Span FindUnknownNode<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, int beginPos)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = default(Span);
        int size = lattice.Text.Size;
        for (int i = beginPos; i < size; ++i)
        {
            MatchResult match = Internal.MatchUnknown(lattice.Text, i);
            if (match.Ok)
            {
                result.Begin = (uint)i;
                result.End = (uint)match.Pos;
                result.BeginWs = (uint)lattice.FindLastPrecedingSpace((int)result.Begin);
                return result;
            }
        }
        return result;
    }

    private static bool IsAsciiAlpha(byte c) => (uint)((c | 0x20) - 'a') <= 'z' - 'a';

    internal static bool AllAsciiAlpha(ReadOnlySpan<byte> s)
    {
        foreach (byte c in s)
        {
            if (!IsAsciiAlpha(c)) return false;
        }
        return true;
    }

    // C++ `japanese_lattice_populator_internal`.
    public static class Internal
    {
        // Shared mutable state of the matchers of one `MatchUnknown` call (C++
        // captured pointers to locals).
        private sealed class MatchState
        {
            public sbyte Category;
            public UScriptCode SeqScript;
        }

        private readonly struct CaptureCategory(MatchState state) : ICodePointPredicate
        {
            public bool Test(int c)
            {
                state.Category = (sbyte)UChar.CharType(c);
                return true;
            }
        }

        private readonly struct NotUpperPrecededByLower(MatchState state) : ICodePointPredicate
        {
            public bool Test(int c)
            {
                var category = (sbyte)UChar.CharType(c);
                if (Util.IsLowerThenUpper(state.Category, category)) return false;
                state.Category = category;
                return true;
            }
        }

        private readonly struct NotInvalidKatakanaStarter : ICodePointPredicate
        {
            public bool Test(int c) =>
                !(c == 'ァ' || c == 'ィ' || c == 'ゥ' || c == 'ェ' || c == 'ォ' ||
                  c == 'ャ' || c == 'ュ' || c == 'ョ' || c == 'ゎ' || c == 'ー');
        }

        private readonly struct IsKatakanaLetter : ICodePointPredicate
        {
            public bool Test(int c) => UChar.GetBlockCode(c) == UBlockCode.Katakana && c != '・';
        }

        private readonly struct ForeignScriptStart(MatchState state) : ICodePointPredicate
        {
            public bool Test(int c)
            {
                UErrorCode err = UErrorCode.ZeroError;
                state.SeqScript = UScript.GetScript(c, ref err);
                return state.SeqScript != UScriptCode.Common &&
                       state.SeqScript != UScriptCode.Inherited &&
                       !IsNativeScript(state.SeqScript);
            }
        }

        private readonly struct SameScriptOrInherited(MatchState state) : ICodePointPredicate
        {
            public bool Test(int c)
            {
                UErrorCode err = UErrorCode.ZeroError;
                UScriptCode script = UScript.GetScript(c, ref err);
                return script == UScriptCode.Inherited || script == state.SeqScript;
            }
        }

        private static bool IsNativeScript(UScriptCode script) =>
            script == UScriptCode.Han ||
            script == UScriptCode.Hiragana ||
            script == UScriptCode.Japanese ||
            script == UScriptCode.Katakana ||
            script == UScriptCode.KatakanaOrHiragana;

        // Matches unknown (OOV) nodes.
        public static MatchResult MatchUnknown(Text text, int from)
        {
            var state = new MatchState();
            var unknownMatcher = AnyOf(
                // Numbers:
                //
                // Most numbers are handled via semiotics, so we don't need to match
                // any punctuation here.
                Plus(HasGeneralCategoryMask(UGcMask.N)),

                // Katakana
                Seq(AllOf(CodePointIs(new IsKatakanaLetter()), CodePointIs(new NotInvalidKatakanaStarter())),
                    Star(CodePointIs(new IsKatakanaLetter()))),

                // Latin script words with internal apostrophes.
                //
                // We don't care about trailing apostrophe (e.g. James'), as it doesn't
                // affect pronunciation.
                Seq(AllOf(HasScript(UScriptCode.Latin), CodePointIs(new CaptureCategory(state))),
                    Star(Seq(Opt(Eq('\'')),
                             AllOf(HasScript(UScriptCode.Latin),
                                   CodePointIs(new NotUpperPrecededByLower(state)))))),

                // Emoji:
                MultiCodePointEmoji);

            // Match a sequence of codepoints of the same script (or USCRIPT_INHERITED).
            // NOTE: Only works for forward matching (not `MatchBefore`).
            var foreignScriptSequenceForward = Seq(
                AllOf(CodePointIs(new ForeignScriptStart(state)), CodePointIs(new CaptureCategory(state))),
                Plus(AllOf(CodePointIs(new SameScriptOrInherited(state)),
                           CodePointIs(new NotUpperPrecededByLower(state)))));

            return MatchFrom(text, from, AnyOf(unknownMatcher, foreignScriptSequenceForward));
        }

        public static bool IsLatticeBoundaryAllowed(int cp1, int cp2, UScriptCode script1, UScriptCode script2,
                                                    sbyte cat1, sbyte cat2)
        {
            // If both have the same general category or both are letters,
            // we may not want to allow a boundary here.
            if (cat1 == cat2 || (((UMask(cat1) & UGcMask.L) != 0) && ((UMask(cat2) & UGcMask.L) != 0)))
            {
                if (script1 == script2 &&
                    (cat1 == (sbyte)UCharCategory.DecimalDigitNumber ||
                     (script1 != UScriptCode.InvalidCode &&
                      script1 != UScriptCode.Common &&
                      script1 != UScriptCode.Inherited &&
                      !Util.IsNonSpaceSegmentedScript(script1) &&
                      !Util.IsLowerThenUpper(cat1, cat2))))
                {
                    return false;
                }
            }

            // Don't split zero-width joined text (often used in Emoji, e.g.
            // 👱🏻‍♀️):
            const int kZeroWidthJoiner = 0x200D;
            if (cp1 == kZeroWidthJoiner || cp2 == kZeroWidthJoiner) return false;

            // Avoid splitting various combined emoji. Spec:
            // http://www.unicode.org/reports/tr51/tr51-10.html
            if (Util.IsCombiningMark(cp2) ||
                Util.IsVariationSelector(cp2) ||
                Util.IsEmojiModifier(cp2) || Util.IsEmojiTag(cp2))
            {
                return false;
            }

            return true;
        }

        // C++ U_MASK on an int8 category (sign-extended like C++).
        private static uint UMask(sbyte cat) => 1u << cat;
    }
}

// Populate a Japanese lattice. Thread-compatible.
public sealed class JapaneseLatticePopulator<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    private static readonly byte[] UnkPron = "*"u8.ToArray();
    private static readonly byte[] IterationMark = "々"u8.ToArray();

    private readonly JapaneseLatticePopulatorResources _resources;
    private readonly BaseJapaneseLattice<TNode, TSubNode> _lattice;
    private readonly AnalyzerDiagnostics? _diagnostics;
    private bool[] _validBoundaries = [];
    private readonly SemioticLatticePopulator<TNode, TSubNode> _semioticPopulator;
    private readonly HamlexJapaneseLexicon.Agent _agent = new();

    // `lattice` must not be null.
    // If any of the other resources are null, only `IsValidNode` can be called.
    public JapaneseLatticePopulator(JapaneseLatticePopulatorResources resources,
                                    BaseJapaneseLattice<TNode, TSubNode> lattice,
                                    AnalyzerDiagnostics? diagnostics = null)
    {
        _resources = resources;
        _lattice = lattice;
        _diagnostics = diagnostics;
        _semioticPopulator = new SemioticLatticePopulator<TNode, TSubNode>(lattice, resources.PronType);
    }

    // Populates nodes. lattice.SetText() must be called in advance.
    public void PopulateNodes()
    {
        PopulateValidBoundaries();
        PopulateDictionaryMatches();
        PopulateAfterDictionary();
        PopulateUnknownNodes();
        PopulateFallback();
        PopulateFinal();
    }

    // Call this method to apply final constraints once all the nodes have been
    // populated, including nodes populated outside this class.
    //
    // This method removes invalid geminate edges from the lattice,
    // e.g. ..っ -> あ...
    public void PostProcess() => RemoveInvalidGeminateEdges();

    // For Kana surfaces, derives the pron for Kana.
    public void PopulateOovPron(TNode node)
    {
        if (JapaneseUtil.IsKana(node.Surface.Span))
        {
            ReadOnlyMemory<byte> pron = _lattice.MutableAllocator().AllocateString(
                JapaneseUtil.KanaToHiraganaReading(node.Surface.Span));
            node.SetPron(pron);
            return;
        }

        if (!JapaneseLatticePopulator.ShouldAttemptTransliteration(_lattice.TextAnalysis.CharCategories,
                                                                    node.Begin, node.End))
        {
            node.SetPron(UnkPron);
            return;
        }

        bool transliterated = _resources.JapaneseTransliterator != null &&
                              _resources.JapaneseTransliterator.TryTransliterate(_lattice, node, _diagnostics);
        bool lseqPopulated = PopulateLseq(node);
        if (!transliterated && !lseqPopulated) node.SetPron(UnkPron);
    }

    // Return true when the substring at `span` can be added to
    // the lattice. E.g. we want to suppress the ASCII token "his" in "this".
    public bool IsValidNode(Span span) => _validBoundaries[span.BeginWs] && _validBoundaries[span.End];

    // Returns the end position of unknown node.
    // Returns -1 if no token needs to be inserted.
    public static Span FindUnknownNode(BaseJapaneseLattice<TNode, TSubNode> lattice, int beginPos) =>
        JapaneseLatticePopulator.FindUnknownNode(lattice, beginPos);

    // Visible for testing.
    public void PopulateValidBoundaries()
    {
        Text text = _lattice.Text;
        if (text.Size == 0) return;
        _validBoundaries = new bool[text.Size + 1];
        _validBoundaries[0] = true;
        UErrorCode err = UErrorCode.ZeroError;
        int prevCp = text.CodePoint(0);
        UScriptCode prevScript = UScript.GetScript(prevCp, ref err);
        var prevCat = (byte)UChar.CharType(prevCp);
        for (int i = 1, n = text.Size; i < n; ++i)
        {
            int cp = text.CodePoint(i);
            UScriptCode script = UScript.GetScript(cp, ref err);
            var cat = (byte)UChar.CharType(cp);

            // We intentionally do not constrain on BOUNDARY_JOIN.
            //
            // During training, BOUNDARY_JOIN-violating nodes must be populated
            // so that the model learns not to pick them at inference time.
            //
            // At inference time, these nodes must be populated as they may affect
            // feature generation, e.g. the "longest preceding node surface" feature.
            _validBoundaries[i] =
                _lattice.GetBoundaryConstraint(i) == BoundaryConstraintType.BoundarySplit ||
                IsValidBoundary(prevCp, cp, prevScript, script, (sbyte)prevCat, (sbyte)cat);
            prevCp = cp;
            prevScript = script;
            prevCat = cat;
        }
        _validBoundaries[text.Size] = true;
    }

    // Visible for testing.
    // Attempt to make the lattice traversable via PopulateUnknown.
    // Inserts single character and * nodes.
    public void PopulateFallback()
    {
        while (true)
        {
            // We try to insert UNKs until finding all nodes are connected to
            // neighbors.
            bool inserted = false;

            for (int pos = 0; pos < _lattice.Size;)
            {
                bool hasRightNode = !_lattice.BeginNodes(pos).IsEmpty;
                bool hasLeftNode = !_lattice.EndNodes(pos).IsEmpty;
                int begin = _lattice.SkipWhitespaces(pos);
                if (!hasLeftNode && hasRightNode)
                {
                    Span span = Span.Build(pos, pos, pos);
                    // IsValidNode true if span.Begin == 0, so this while loop must
                    // finish.
                    while (span.BeginWs > 0)
                    {
                        span.BeginWs = (uint)_lattice.FindLastPrecedingSpace((int)span.BeginWs - 1);
                        span.Begin = (uint)_lattice.SkipWhitespaces((int)span.BeginWs);
                        if (SizeIsPositive(span) && IsValidNode(span))
                        {
                            PopulateUnknown(span);
                            inserted = true;
                            break;
                        }
                        if (span.BeginWs == pos) break;
                    }
                }
                else if (hasLeftNode && !hasRightNode)
                {
                    Span span = Span.Build(pos, begin, begin + 1);
                    // IsValidNode true if span.End == lattice.Size, so this while
                    // loop must finish.
                    while (span.End <= _lattice.Size)
                    {
                        if (SizeIsPositive(span) && IsValidNode(span))
                        {
                            PopulateUnknown(span);
                            inserted = true;
                            break;
                        }
                        ++span.End;
                    }
                }
                pos = begin + 1;
            }

            if (!inserted) break;
        }
    }

    // Last-resort attempt to make the lattice traversable.
    //
    // Traverses the lattice from left-to-right and gradually inserts
    // nodes in allowed positions.
    // Worst case: Inserts a single UNK node covering the entire input.
    //
    // This method is not called by any other methods in this class.
    // If you want to ensure the lattice is traversable, call it last (after
    // `PostProcess()`).
    public void MakeTraversable()
    {
        // Whether the index is reachable in the left-to-right traversal.
        var reachableEnd = new bool[_lattice.Size + 1];
        reachableEnd[0] = true;
        int prevMaxReachableEnd = 0;
        int maxReachableEnd = 0;
        while (true)
        {
            // Find furthest reachable node to the right.
            foreach (TNode node in _lattice.EachBeginNodeIn(maxReachableEnd, _lattice.Size))
            {
                if (node.Begin > maxReachableEnd) break;
                if (reachableEnd[node.Begin])
                {
                    reachableEnd[node.End] = true;
                    maxReachableEnd = Math.Max(maxReachableEnd, node.End);
                }
            }
            if (maxReachableEnd == _lattice.Size) break;
            Span span = Span.Build(maxReachableEnd, maxReachableEnd, maxReachableEnd + 1);

            // Expand the span to all the following whitespace;
            span.Begin = (uint)_lattice.SkipWhitespaces((int)span.BeginWs);
            span.End = Math.Max(span.End, span.Begin + 1);

            // Expand the span to the nearest valid and connected left boundary:
            while (!(_validBoundaries[span.BeginWs] && reachableEnd[span.BeginWs]) && span.BeginWs > 0)
            {
                --span.BeginWs;
            }

            // Include leading whitespace:
            span.Begin = (uint)_lattice.SkipWhitespaces((int)span.BeginWs);
            if (span.BeginWs != 0)
            {
                span.BeginWs = (uint)_lattice.FindLastPrecedingSpace((int)span.BeginWs);
            }
            span.End = Math.Max(span.End, span.Begin + 1);

            // Expand the span to the nearest valid right boundary:
            while (!_validBoundaries[span.End] && span.End < _lattice.Size)
            {
                ++span.End;
            }
            // Expand beyond trailing whitespace:
            if (span.End != _lattice.Size)
            {
                span.End = (uint)_lattice.SkipWhitespaces((int)span.End);
            }

            if (!IsValidNode(span))
            {
                throw Status.InvalidArgument(
                    $"Failed to make the lattice traversable (expanded span is invalid: {span})");
            }

            TNode inserted = _lattice.Insert(span);
            PopulateOovPron(inserted);
            inserted.AddAttribute(JapaneseNodeAttribute.UnkNode);
            maxReachableEnd = (int)span.End;
            reachableEnd[maxReachableEnd] = true;
            if (maxReachableEnd == _lattice.Size) break;
            if (prevMaxReachableEnd == maxReachableEnd)
            {
                throw Status.Internal("Failed to make the lattice traversable");
            }
            prevMaxReachableEnd = maxReachableEnd;
        }
    }

    // C++ `span.size() > 0` on the unsigned size.
    private static bool SizeIsPositive(Span span) => span.End != span.Begin;

    // Whether a node can be inserted starting at `cp2`.
    private static bool IsValidBoundary(int cp1, int cp2, UScriptCode script1, UScriptCode script2, sbyte cat1,
                                        sbyte cat2) =>
        JapaneseLatticePopulator.Internal.IsLatticeBoundaryAllowed(cp1, cp2, script1, script2, cat1, cat2) &&
        JapaneseLatticePopulator.IsJapaneseKanaBoundaryAllowed(cp1, cp2);

    // Populates Japanese semiotic classes.
    private void PopulateAfterDictionary()
    {
        List<NumericSpan> numericSpans = JapaneseNumericSpans.FindNumericSpans(
            _lattice.Text, _lattice.TextAnalysis.CharCategories,
            allowKanjiNumbers: _resources.PronType != PronType.Tenji);
        JapanesePopulateNumbers.PopulateNumbers(numericSpans, _semioticPopulator);
        if (_resources.PronType != PronType.Tenji)
        {
            JapanesePopulateFractions.PopulateFractions(numericSpans, _semioticPopulator);
            JapanesePopulateRatios.PopulateRatios(numericSpans, _semioticPopulator);
            JapanesePopulateBasePrefixedDigits.PopulateBasePrefixedDigits(numericSpans, _semioticPopulator);
            JapanesePopulateTimes.PopulateTimes(_resources.TimeZoneData, numericSpans, _semioticPopulator);
            JapanesePopulateDates.PopulateDates(numericSpans, _semioticPopulator);
            if (_resources.MonetaryData != null)
            {
                JapanesePopulateMoney.PopulateMoney(_resources.MonetaryData, numericSpans, _semioticPopulator);
            }
        }
        PopulateIterationMark();
    }

    // 1. Cleans up nodes marked for deletion by the semiotic populators.
    // 2. Populates number counter suffix sandhi nodes.
    private void PopulateFinal()
    {
        _semioticPopulator.Finish();

        if (_resources.SuffixWordVerbalizer != null)
        {
            var suffixWordDiagnostics = new List<string>();
            JapaneseApplyNumberSuffix.ApplyNumberSuffix(
                _resources.SuffixWordVerbalizer, _resources.PronType, _lattice,
                _diagnostics != null ? suffixWordDiagnostics : null);
            if (suffixWordDiagnostics.Count != 0)
            {
                var section = new AnalyzerDiagnostics.Section { Title = "Number Counter Suffixes" };
                _diagnostics!.Sections.Add(section);
                foreach (string message in suffixWordDiagnostics) section.AddMessage(message);
            }
        }
    }

    // Populates all dictionary matches satisfying `IsValidNode`.
    private void PopulateDictionaryMatches()
    {
        HamlexJapaneseLexicon? dictionary = _resources.Dictionary;
        if (dictionary == null) return;
        for (var span = default(Span); span.Begin < _lattice.Size; ++span.Begin)
        {
            if (SkipPrecedingSpaces(ref span)) break;
            ReadOnlyMemory<byte> prefix = _lattice.Slice((int)span.Begin, _lattice.Size);
            foreach (HamlexJapaneseLexicon.SpellingEntries match in dictionary.PrefixSearch(prefix, _agent))
            {
                PopulateDictionaryPrefixMatches(match.Entries, span, match.Spelling.Length);
            }
        }
    }

    // Populates OOV nodes (as matched by `FindUnknownNode`).
    private void PopulateUnknownNodes()
    {
        for (Span cur = default; (cur = FindUnknownNode(_lattice, (int)cur.End)).Found;)
        {
            TNode? longestBeginNode = _lattice.LongestBeginNode((int)cur.BeginWs);
            if (longestBeginNode != null)
            {
                if (longestBeginNode.End >= cur.End)
                {
                    cur.End = (uint)longestBeginNode.End;
                    continue;
                }
                // If there is a possessive "'s", do not insert an OOV.
                if (longestBeginNode.End + 2 == cur.End)
                {
                    TNode? longestNextNode = _lattice.LongestBeginNode(longestBeginNode.End);
                    if (longestNextNode != null && longestNextNode.Surface.Span.SequenceEqual("'s"u8))
                    {
                        cur.End = (uint)longestNextNode.End;
                        continue;
                    }
                }
            }

            // Do not insert unknown words for semiotic tokens.
            TNode? semioticNode = _lattice.FindLongestSemioticNodeBeginAt((int)cur.BeginWs);
            if (semioticNode != null)
            {
                if (cur.End < semioticNode.End) cur.End = (uint)semioticNode.End;
                continue;
            }
            if (_lattice.HasSemioticNodeEndAt((int)cur.End)) continue;

            // If there is a known word at the span begin, do not insert OOV.
            bool allowOov = _lattice.BeginNodes((int)cur.BeginWs).IsEmpty;

            // Allow transliteration if this looks like a foreign word with a "'"
            // character.
            if (!allowOov && UChar.HasBinaryProperty(_lattice.CodePoint((int)cur.Begin), UProperty.CaseSensitive))
            {
                ReadOnlySpan<byte> surface = _lattice.Slice((int)cur.Begin, (int)cur.End).Span;
                int quotePos = surface.IndexOf((byte)'\'');
                allowOov = quotePos != -1 && quotePos != surface.Length - 1;
            }

            if (IsValidNode(cur)) PopulateUnknown(cur, allowOov);
        }
    }

    // Populates nodes for an out-of-vocabulary surface in the given span.
    private void PopulateUnknown(Span span, bool allowOov = true)
    {
        bool FindAndInsertTransformed(Span cur, ReadOnlySpan<byte> original, ReadOnlySpan<byte> transformed)
        {
            if (original.SequenceEqual(transformed)) return false;
            return IsValidNode(cur) && _resources.Dictionary != null &&
                   PopulateDictionaryExactMatches(_resources.Dictionary.Lookup(transformed, _agent), cur);
        }

        // Try to look up case-folded word from dictionary.
        ReadOnlySpan<byte> prefix = _lattice.Slice((int)span.Begin, (int)span.End).Span;
        byte[] transformedBuf = Utf8CaseFolding.Utf8FoldCase(prefix);
        bool hasTransformed = FindAndInsertTransformed(span, prefix, transformedBuf);

        // Try to look up NFKC-normalized word from dictionary.
        if (!hasTransformed)
        {
            transformedBuf = Utf8Normalize.Utf8NormalizeToNFKC(prefix);
            hasTransformed = FindAndInsertTransformed(span, prefix, transformedBuf);
        }

        if (!hasTransformed && allowOov)
        {
            TNode node = _lattice.Insert(span);
            PopulateOovPron(node);
            node.AddAttribute(JapaneseNodeAttribute.UnkNode);
        }
    }

    private bool PopulateDictionaryValue(in HamlexJapaneseLexicon.Entry entry, Span span)
    {
        TNode node = _lattice.Insert(span);
        var allocator = _lattice.MutableAllocator();
        Span<byte> accents = stackalloc byte[32];
        foreach (JapanesePronunciationListData.PronunciationPart part in entry.Pronunciation)
        {
            ref TSubNode subnode = ref node.SubNodes.Add();
            ReadOnlyMemory<byte> pron;
            try
            {
                pron = AllocatePron(allocator, part);
            }
            catch (StatusException)
            {
                return false;
            }
            subnode.Pron = pron;
            int numAccents = part.AccentCount;
            Span<byte> partAccents = numAccents <= accents.Length ? accents[..numAccents] : new byte[numAccents];
            for (int i = 0; i < numAccents; ++i) partAccents[i] = part.GetAccent(i);
            subnode.LexAccentType = new LexicalAccentTypes(partAccents);
            ReadOnlyMemory<byte> partSpelling = part.Spelling;
            if (!partSpelling.IsEmpty)
            {
                ReadOnlyMemory<byte> spelling;
                try
                {
                    spelling = allocator.AllocateString(partSpelling.Span);
                }
                catch (StatusException)
                {
                    return false;
                }
                subnode.Spelling = spelling;
            }
        }
        if (entry.Pronunciation.IsEmpty) node.AddPron(UnkPron);

        node.SetTags(entry.Tags);

        if (node is JapaneseNodeMecab mecabNode && entry.MecabContextInfo is { } info)
        {
            mecabNode.Score = unchecked((short)-info.Cost);
            mecabNode.Lid = unchecked((ushort)info.Lid);
            mecabNode.Rid = unchecked((ushort)info.Rid);
        }

        return true;
    }

    private static ReadOnlyMemory<byte> AllocatePron(Subako.Nlp.Mallocator.MAllocator allocator,
                                                     JapanesePronunciationListData.PronunciationPart part)
    {
        int length = part.PronLength;
        Span<byte> buffer = length <= 256 ? stackalloc byte[256] : new byte[length];
        int written = part.CopyPronTo(buffer);
        return allocator.AllocateString(buffer[..written]);
    }

    // Inserts nodes corresponding to prefix matches of dictionary entries.
    // `surfaceLength` is the UTF-8 length of the matched prefix of the text
    // starting at `span.Begin`.
    private bool PopulateDictionaryPrefixMatches(HamlexJapaneseLexicon.EntriesRange entries, Span span,
                                                 int surfaceLength)
    {
        int GetEndPos(int beginPos, int endUtf8)
        {
            int pos = beginPos + 1;
            while (_lattice.Text.CodePointToUtf8Index(pos) < endUtf8) ++pos;
            return pos;
        }

        int endUtf8 = _lattice.Text.CodePointToUtf8Index((int)span.Begin) + surfaceLength;
        bool inserted = false;
        foreach (HamlexJapaneseLexicon.Entry entry in entries)
        {
            span.End = (uint)GetEndPos((int)span.Begin, endUtf8);
            if (!IsValidNode(span)) continue;
            inserted = PopulateDictionaryValue(entry, span) || inserted;
        }
        return inserted;
    }

    // Inserts nodes corresponding to exact surface matches of dictionary entries.
    private bool PopulateDictionaryExactMatches(HamlexJapaneseLexicon.EntriesRange entries, Span span)
    {
        bool inserted = false;
        foreach (HamlexJapaneseLexicon.Entry entry in entries)
        {
            inserted = PopulateDictionaryValue(entry, span) || inserted;
        }
        return inserted;
    }

    // Skip preceding white spaces.
    // Returns true if the result is EOS.
    private bool SkipPrecedingSpaces(ref Span span)
    {
        span.BeginWs = span.Begin;
        span.Begin = (uint)_lattice.SkipWhitespaces((int)span.Begin);
        return span.Begin == _lattice.Size;
    }

    // Populates nodes for 々, which repeats the previous character.
    private void PopulateIterationMark()
    {
        Text text = _lattice.Text;
        int len = text.Size;
        for (int i = 1; i < len; ++i)
        {
            if (text.CodePoint(i) != '々') continue;
            foreach (TNode node in _lattice.EndNodes(i))
            {
                if (node.Begin != i - 1 || node.SubNodes.Count != 1) continue;
                ref TSubNode subnode = ref node.SubNodes[0];
                if (SpecialProns.IsSpecialPron(subnode.Pron.Span)) continue;
                TNode inserted = _lattice.Insert(i, i + 1);

                // TODO: Apply rendaku and gemination.
                inserted.SetPron(subnode.Pron);
                inserted.SubNodes[0].Spelling = IterationMark;
                inserted.SubNodes[0].LexAccentType = subnode.LexAccentType;
                _lattice.AddConstraint(node, inserted);
            }
        }
    }

    private static bool IsGeminate(int cp) => cp == 'っ' || cp == 'ッ';

    private static bool PronEndsWithGeminate(TNode node) =>
        node.SubNodes.Count != 0 && node.SubNodes[node.SubNodes.Count - 1].Pron.Span.EndsWith("っ"u8);

    private static bool IsRemovableGeminate(TNode node) =>
        PronEndsWithGeminate(node) &&
        !node.HasAttribute(JapaneseNodeAttribute.AnnotationInserted) &&
        !node.HasAttribute(JapaneseNodeAttribute.AnnotationMatch) &&
        !node.HasAttribute(JapaneseNodeAttribute.PassthroughNode);

    private void RemoveInvalidGeminateEdges()
    {
        int len = _lattice.Size;
        if (len == 0) return;
        Text text = _lattice.Text;
        for (int i = 1; i < len; ++i)
        {
            // If the surface is explicitly geminated, do nothing.
            if (IsGeminate(text.CodePoint(i - 1))) continue;
            RemoveInvalidGeminateEdgesAt(i);
        }

        // Remove sentence-final geminates:
        if (!IsGeminate(text.CodePoint(len - 1)))
        {
            ReadOnlySpan<TNode> endNodes = _lattice.EndNodes(len);
            var geminateNodes = new List<TNode>();
            int validEndNodes = 0;
            int validGeminateNodes = 0;
            foreach (TNode node in endNodes)
            {
                bool isValid = !node.HasAttribute(JapaneseNodeAttribute.InvalidNode);
                if (isValid) ++validEndNodes;
                if (IsRemovableGeminate(node))
                {
                    geminateNodes.Add(node);
                    if (isValid) ++validGeminateNodes;
                }
            }
            if (geminateNodes.Count != 0 &&
                geminateNodes.Count != endNodes.Length &&
                (validEndNodes == 0 || validGeminateNodes < validEndNodes))
            {
                _lattice.DeleteNodes(geminateNodes);
            }
        }
    }

    // Removes edges between っ nodes and non-consonants if there are other
    // possible connections at the boundary.
    // Required: 0 < pos < len.
    private void RemoveInvalidGeminateEdgesAt(int pos)
    {
        // Find nodes that end with っ.
        ReadOnlySpan<TNode> lnodes = _lattice.EndNodes(pos);
        HashSet<TNode>? geminateLnodes = null;
        int validLnodes = 0;
        int validGeminateLnodes = 0;
        foreach (TNode node in lnodes)
        {
            bool isValid = !node.HasAttribute(JapaneseNodeAttribute.InvalidNode);
            if (isValid) ++validLnodes;
            if (IsRemovableGeminate(node))
            {
                geminateLnodes ??= new HashSet<TNode>(ReferenceEqualityComparer.Instance);
                geminateLnodes.Add(node);
                if (isValid) ++validGeminateLnodes;
            }
        }
        if (geminateLnodes == null) return;

        // Only remove these edges if there are other valid edges possible.
        if (geminateLnodes.Count == lnodes.Length) return;
        if (validLnodes > 0 && validGeminateLnodes == validLnodes) return;

        // Find nodes that cannot be preceded by a っ.
        var invalidRnodes = new List<TNode>();
        foreach (TNode node in _lattice.BeginNodes(pos))
        {
            // C++ `subnodes.front()` (UB when empty): an empty pron here.
            ReadOnlySpan<byte> pron = node.SubNodes.Count != 0 ? node.SubNodes[0].Pron.Span : default;
            if (!pron.SequenceEqual(SpecialProns.EmptyPronUtf8) && !JapaneseUtil.StartsWithGeminatableHiragana(pron))
            {
                invalidRnodes.Add(node);
            }
        }
        if (invalidRnodes.Count == 0) return;

        _lattice.RemoveEdges(geminateLnodes, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(invalidRnodes));
    }

    private bool PopulateLseq(TNode node)
    {
        ReadOnlyMemory<byte> surface = node.Surface;
        if (!JapaneseLatticePopulator.AllAsciiAlpha(surface.Span)) return false;

        int surfaceBegin = node.End - surface.Length;

        if (!JapaneseLatticePopulator.IsJapaneseLseqCandidate(surface.Span))
        {
            // Always populate OOV LSEQ in URLs.
            JapaneseTextAnalysis textAnalysis = _lattice.TextAnalysis;
            if (textAnalysis.CodepointUrlType.Count == 0 ||
                textAnalysis.CodepointUrlType[surfaceBegin] == UrlSpan.Type.NONE)
            {
                return false;
            }
        }

        TNode lseqNode;
        if (node.SubNodes.Count == 0 || node.PronsEq(UnkPron))
        {
            lseqNode = node;
            lseqNode.SubNodes.Clear();
        }
        else
        {
            lseqNode = _lattice.Insert(node.Begin, surfaceBegin, node.End);
            lseqNode.AddAttribute(JapaneseNodeAttribute.UnkNode);
        }
        lseqNode.SubNodes.Reserve(surface.Length);
        for (int i = 0; i < surface.Length; ++i)
        {
            PronAndLexAccent pronAndAccent = JapaneseAsciiVerbalization.VerbalizeAsciiLetter(surface.Span[i])!.Value;
            lseqNode.AddPron(pronAndAccent.Pron, surface.Slice(i, 1), pronAndAccent.Accent);
        }
        lseqNode.AddAttribute(JapaneseNodeAttribute.Lseq);
        return true;
    }
}
