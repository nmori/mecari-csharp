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

// C# port of mecari/japanese_feature_extractor.h.
//
// This is the hottest path of inference: feature keys (UTF-8 bytes), their
// order and their float values must match C++ exactly, because the released
// models' weights are indexed by the hashed keys.
//
// C++ templates over `LatticeT` become generic methods over
// `BaseJapaneseLatticeMecari<TNode, TSubNode>` (TSubNode is a struct, so the
// JIT specializes them). Per-node work is allocation-free (except in debug
// mode): keys and the temporary strings C++ builds with `absl::StrCat` are
// written into reusable buffers of a per-thread `TransientBuffer`, and the
// final feature vector is allocated from the lattice allocator
// (`MutableAllocator().New<IndexedFloatFeature>(n)`), as in C++.

using Mecari.Deps.Abseil;
using Mecari.Deps.Marisa;
using Mecari.Semiotic;
using Subako.Nlp.StructuredPerceptron;
using Mecari.CharCategory;
using static Mecari.CharCategory.CharCategories;
using Fbs = global::mecari;

namespace Mecari;

/// <summary>Global sentence/lattice analysis.</summary>
public sealed class JapaneseFeatureExtractorGlobalAnalysis
{
    public required SubstringDistances SalientDashTokens { get; init; }

    // Distances to the nearest letters (Unicode `L*` categories) for each code
    // point.
    public required CodePointDistances NearestLetters { get; init; }
}

public class JapaneseFeatureExtractor : IJapaneseNodeFeatureExtractor
{
    public const int NumInlineFeatures = 150;

    /// <summary>
    /// Per-call scratch state (C++ <c>TransientBuffer</c>). Not thread-safe; one
    /// per thread. <c>PopulateFeatureVector</c> uses a cached per-thread
    /// instance.
    /// </summary>
    public sealed class TransientBuffer
    {
        public readonly SparseIndexedFloatFeatureVector Fvec = new(NumInlineFeatures);
        public readonly FeatureKeyBuffer Key = new(128);
        public List<DebugFeature>? Dfvec;
        public bool CollectOnly;

        // Scratch buffers for strings C++ builds with absl::StrCat.
        internal readonly FeatureKeyBuffer PronConcat = new(64);
        internal readonly FeatureKeyBuffer Identity = new(64);
        internal readonly FeatureKeyBuffer Pron = new(64);

        internal void Reset(bool collectOnly)
        {
            Fvec.Clear();
            Key.Clear();
            Dfvec = null;
            CollectOnly = collectOnly;
        }
    }

    [ThreadStatic]
    private static TransientBuffer? t_buffer;

    private FeatureIndexer? _ownedFeatureIndexer;
    private BaseFeatureIndexer? _featureIndexer;
    private readonly Fbs.JapaneseFeatureExtractorConfig _config;
    private readonly uint _version;
    private readonly uint _leftContextWidth;
    private bool _collectOnly;

    // optional
    private Trie? _salientDashTokens;

    public JapaneseFeatureExtractor(Fbs.JapaneseFeatureExtractorData data)
    {
        _ownedFeatureIndexer = FeatureIndexer.New(data.Indexer);
        _featureIndexer = _ownedFeatureIndexer;
        _config = data.Config!.Value;
        _version = _config.Version;
        _leftContextWidth = _config.LeftContextWidth;
        Init();
    }

    public JapaneseFeatureExtractor(BaseFeatureIndexer featureIndexer, Fbs.JapaneseFeatureExtractorConfig config)
    {
        _featureIndexer = featureIndexer;
        _config = config;
        _version = config.Version;
        _leftContextWidth = config.LeftContextWidth;
        Init();
    }

    /// <summary>C++ <c>status()</c>: the feature indexer's error, or null.</summary>
    public virtual StatusException? Error => _featureIndexer!.StatusError;

    public void CheckStatus()
    {
        if (Error is { } e) throw new StatusException(e.Code, e.Message, e);
    }

    public uint Version => _version;

    public BaseFeatureIndexer Indexer => _featureIndexer!;

    public bool CollectOnly
    {
        get => _collectOnly;
        set => _collectOnly = value;
    }

    public void SetFeatureIndexer(BaseFeatureIndexer indexer)
    {
        _featureIndexer = indexer;
        _ownedFeatureIndexer = null;
    }

    // Global sentence/lattice analysis, used by `PopulateFeatureVector`.
    public JapaneseFeatureExtractorGlobalAnalysis AnalyzeLattice<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, AnalyzerDiagnostics? diagnostics = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        return new JapaneseFeatureExtractorGlobalAnalysis
        {
            SalientDashTokens = SubstringDistances.Find(_salientDashTokens, lattice.Text),
            NearestLetters = FindNearestLetters(lattice.Text, lattice.TextAnalysis.CharCategories),
        };
    }

    private static CodePointDistances FindNearestLetters(Text text, JapaneseCharacterCategories charCategories) =>
        CodePointDistances.Find(text, i => CharCategoryIsLetter(charCategories[i]));

    private void Init()
    {
        ArraySegment<byte>? trie = _config.GetSalientDashTokensTrieBytes();
        if (trie.HasValue && trie.Value.Count != 0)
        {
            _salientDashTokens = new Trie();
            _salientDashTokens.Map(trie.Value);
        }
    }

    private FeatureAdder CreateFeatureAdder(TransientBuffer buf, List<DebugFeature>? dfvec = null) =>
        new(_featureIndexer!, buf.CollectOnly ? null : buf.Fvec, dfvec ?? buf.Dfvec, buf.Key);

    // UTF-8 semiotic type / URL span type names (static, allocation-free).
    private static readonly byte[][] SemioticTypeStrings = BuildNames(
        256, i => JapaneseSemioticTypes.JapaneseSemioticTypeString((JapaneseSemioticType)i));

    private static readonly byte[][] UrlSpanTypeStrings = BuildNames(
        256, i => UrlMatcher.UrlSpanTypeString((UrlSpan.Type)i));

    private static byte[][] BuildNames(int n, Func<int, string> name)
    {
        var result = new byte[n][];
        for (int i = 0; i < n; ++i) result[i] = System.Text.Encoding.UTF8.GetBytes(name(i));
        return result;
    }

    private static readonly byte[] IntegerOrDigit = "INTEGER_OR_DIGIT"u8.ToArray();
    private static readonly byte[] DigitsS = "DIGITS_S"u8.ToArray();
    private static readonly byte[] Digits = "DIGITS"u8.ToArray();
    private static readonly byte[] DigitsZeroMaruS = "DIGITS_ZERO_MARU_S"u8.ToArray();
    private static readonly byte[] DigitsZeroMaru = "DIGITS_ZERO_MARU"u8.ToArray();
    private static readonly byte[] DigitsZeroReiS = "DIGITS_ZERO_REI_S"u8.ToArray();
    private static readonly byte[] DigitsZeroRei = "DIGITS_ZERO_REI"u8.ToArray();
    private static readonly byte[] DecimalS = "DECIMAL_S"u8.ToArray();
    private static readonly byte[] Decimal = "DECIMAL"u8.ToArray();
    private static readonly byte[] Aswd = "ASWD"u8.ToArray();
    private static readonly byte[] Lseq = "LSEQ"u8.ToArray();

    private static TNode? LongestPrevIntegerNode<TNode, TSubNode>(
        BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode rnode)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        TNode? result = null;
        foreach (TNode lnode in lattice.PrevNodes(rnode))
        {
            if (lnode.SemioticType == JapaneseSemioticType.INTEGER &&
                (result == null || result.Begin > lnode.Begin))
            {
                result = lnode;
            }
        }
        return result;
    }

    private static (TNode? Shortest, TNode? Longest) LeftSemioticNodeMinMaxLength<TNode, TSubNode>(
        BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode rnode)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        TNode? shortest = null, longest = null;
        foreach (TNode lnode in lattice.PrevNodes(rnode))
        {
            if (lnode.SemioticType != JapaneseSemioticType.NONE)
            {
                if (shortest == null)
                {
                    shortest = lnode;
                    longest = lnode;
                }
                else if (shortest.Begin < lnode.Begin)
                {
                    shortest = lnode;
                }
                else if (longest!.Begin > lnode.Begin)
                {
                    longest = lnode;
                }
            }
        }
        return (shortest, longest);
    }

    private static (TNode? Shortest, TNode? Longest) RightSemioticNodeMinMaxLength<TNode, TSubNode>(
        BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode lnode)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        TNode? shortest = null, longest = null;
        foreach (TNode rnode in lattice.BeginNodes(lnode.End))
        {
            if (lattice.HasEdge(lnode, rnode) && rnode.SemioticType != JapaneseSemioticType.NONE)
            {
                if (shortest == null)
                {
                    shortest = rnode;
                    longest = rnode;
                }
                else if (shortest.End > rnode.End)
                {
                    shortest = rnode;
                }
                else if (longest!.End < rnode.End)
                {
                    longest = rnode;
                }
            }
        }
        return (shortest, longest);
    }

    private static ReadOnlySpan<byte> CodePointsBefore<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, int begin, int count)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        lattice.Slice(Math.Max(begin - count, 0), begin).Span;

    private static ReadOnlySpan<byte> CodePointsBefore<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node, int count)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        CodePointsBefore(lattice, node.Begin, count);

    private static ReadOnlySpan<byte> CodePointsFrom<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, int from, int count)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        lattice.Slice(from, Math.Min(from + count, lattice.Size)).Span;

    private static ReadOnlySpan<byte> CodePointsAfter<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node, int count)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        CodePointsFrom(lattice, node.End, count);

    // Appends the concatenation of the node's prons (C++ `concat_pron()`).
    private static FeatureKeyBuffer AppendConcatPron<TSubNode>(FeatureKeyBuffer out_, BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        foreach (ref TSubNode s in node.SubNodes) out_.Append(s.Pron.Span);
        return out_;
    }

    // C++ `SemioticTypeOrSurfaceWithPron`: written into `out_` (cleared).
    private ReadOnlySpan<byte> SemioticTypeOrSurfaceWithPron<TSubNode>(
        Text text, BaseJapaneseNode<TSubNode> node, FeatureKeyBuffer out_)
        where TSubNode : struct, IJapaneseSubNode
    {
        out_.Clear();
        if (node.HasSemioticType) return out_.Append(GetSemioticTypeString(text, node)).Span;
        out_.Append(node.Surface.Span).AppendChar((byte)'/');
        return AppendConcatPron(out_, node).Span;
    }

    private byte[] GetSemioticTypeString<TSubNode>(Text text, BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        // A single digit INTEGER is pronounced the same as a DIGIT so
        // we return a separate semiotic type identifier for it.
        if (_version >= 1)
        {
            int begin = text.Utf8ToCodePointIndex(node.SurfaceUtf8Offset);
            if (node.SemioticType == JapaneseSemioticType.INTEGER &&
                node.End - begin == 1 &&
                JapaneseNumberFactorization.IsDigitArabicOrKanji(text.CodePoint(begin)))
            {
                return IntegerOrDigit;
            }
        }
        return node.SemioticType switch
        {
            JapaneseSemioticType.DIGITS_S => _version >= 2 ? DigitsS : Digits,
            JapaneseSemioticType.DIGITS_ZERO_MARU_S => _version >= 2 ? DigitsZeroMaruS : DigitsZeroMaru,
            JapaneseSemioticType.DIGITS_ZERO_REI_S => _version >= 2 ? DigitsZeroReiS : DigitsZeroRei,
            JapaneseSemioticType.DECIMAL_S => _version >= 2 ? DecimalS : Decimal,
            _ => SemioticTypeStrings[(byte)node.SemioticType],
        };
    }

    private static TNode? GetLongestNextNode<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        TNode? result = lattice.LongestBeginNode(node.End);
        if (result == lattice.EosNode) return null;
        return result;
    }

    private static TNode? GetLongestPrevNode<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        TNode? result = lattice.LongestEndNode(node.Begin);
        if (result == lattice.BosNode) return null;
        return result;
    }

    // Letter categories of the first letters to the left/right (skips non-letters).
    // For semiotic nodes, punctuation, and symbols, or when the letters are not
    // adjacent, also adds the letters themselves.
    //
    // Visible for testing.
    public void PopulateContextLetterFeatures<TNode, TSubNode>(
        CodePointDistances nearestLetters, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode node,
        TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        const uint ContextWindow = 20;

        // Distance from the first code point to the closest preceding letter.
        uint? precedingDistance = null;
        if (node.Begin > 0)
        {
            precedingDistance = nearestLetters.PrecedingDistance(node.Begin - 1);
            if (precedingDistance.HasValue)
            {
                precedingDistance = precedingDistance.Value + 1;
                if (precedingDistance.Value > ContextWindow) precedingDistance = null;
            }
        }

        // Distance from the first code point to the closest following letter.
        uint? followingDistance = nearestLetters.FollowingDistance(node.End);
        if (followingDistance.HasValue)
        {
            followingDistance = followingDistance.Value + 1;
            if (followingDistance.Value > ContextWindow) followingDistance = null;
        }

        if (!precedingDistance.HasValue && !followingDistance.HasValue) return;

        FeatureAdder fa = CreateFeatureAdder(buf);
        Text text = lattice.Text;
        JapaneseCharacterCategories charCategories = lattice.TextAnalysis.CharCategories;
        ReadOnlySpan<byte> identity = SemioticTypeOrSurfaceWithPron(lattice.Text, node, buf.Identity);

        // We only populate the letter feature if the focus node starts with
        // punctuation or a symbol, or if the letter is not an immediate neighbour.
        byte firstCategory = charCategories[lattice.NodeSurfaceBegin(node)];
        bool populateLetter = node.HasSemioticType ||
                              CharCategoryIsPunct(firstCategory) ||
                              CharCategoryIsSymbol(firstCategory);

        if (precedingDistance.HasValue)
        {
            int i = node.Begin - (int)precedingDistance.Value;
            if (populateLetter || precedingDistance.Value != 1)
                fa.Add(1.0f, "LEFT_LETTER"u8, text.Utf8CodePoint(i).Span, identity);
            byte category = charCategories[i];
            fa.Add(1.0f, "LEFT_LETTER_CATEGORY"u8, new ReadOnlySpan<byte>(in category), identity);
        }
        if (followingDistance.HasValue)
        {
            int i = node.End + (int)followingDistance.Value - 1;
            if (populateLetter || followingDistance.Value != 1)
                fa.Add(1.0f, "RIGHT_LETTER"u8, text.Utf8CodePoint(i).Span, identity);
            byte category = charCategories[i];
            fa.Add(1.0f, "RIGHT_LETTER_CATEGORY"u8, new ReadOnlySpan<byte>(in category), identity);
        }
    }

    private static bool IsAsciiVowel(byte ch)
    {
        byte c = ch is >= (byte)'a' and <= (byte)'z' ? (byte)(ch - ('a' - 'A')) : ch;
        return c == 'A' || c == 'E' || c == 'I' || c == 'O' || c == 'U' || c == 'Y';
    }

    private void PopulateLseqAswdFeatures<TNode, TSubNode>(
        BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode node, TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        if (!(node.HasAttribute(JapaneseNodeAttribute.Aswd) || node.HasAttribute(JapaneseNodeAttribute.Lseq)))
            return;
        FeatureAdder fa = CreateFeatureAdder(buf);

        byte[] type = node.HasAttribute(JapaneseNodeAttribute.Aswd) ? Aswd : Lseq;
        fa.Add(1.0f, type);

        PopulateElectronicFeatures(type, lattice, node, buf);

        // Maximum numbers of consecutive vowels and consonants.
        int numVowels = 0, numConsonants = 0;
        int maxConsConsonants = 0;
        int maxConsVowels = 0;
        {
            int consConsonants = 0;
            int consVowels = 0;
            foreach (byte c in node.Surface.Span)
            {
                if (c >= 0x80)
                {
                    maxConsConsonants = Math.Max(consConsonants, maxConsConsonants);
                    consConsonants = 0;
                    maxConsVowels = Math.Max(consVowels, maxConsVowels);
                    consVowels = 0;
                }
                else if (IsAsciiVowel(c))
                {
                    ++numVowels;
                    ++consVowels;
                    maxConsConsonants = Math.Max(consConsonants, maxConsConsonants);
                    consConsonants = 0;
                }
                else
                {
                    ++numConsonants;
                    ++consConsonants;
                    maxConsVowels = Math.Max(consVowels, maxConsVowels);
                    consVowels = 0;
                }
            }
            maxConsConsonants = Math.Max(consConsonants, maxConsConsonants);
            maxConsVowels = Math.Max(consVowels, maxConsVowels);
        }
        if (maxConsConsonants > 0)
        {
            FeatureKeyBuffer k = fa.StartKey().Append(type).Append(":MAX_CONSECUTIVE_CONSONANTS:"u8);
            if (maxConsConsonants >= 4) k.Append(">=4"u8);
            else k.AppendDecimal(maxConsConsonants);
            fa.AddKey(1.0f);
        }
        if (maxConsVowels > 0)
        {
            FeatureKeyBuffer k = fa.StartKey().Append(type).Append(":MAX_CONSECUTIVE_VOWELS:"u8);
            if (maxConsVowels >= 3) k.Append(">=3"u8);
            else k.AppendDecimal(maxConsVowels);
            fa.AddKey(1.0f);
        }

        // Vowel-to-consonant ratio (bucketed).
        if (numVowels != 0 || numConsonants != 0)
        {
            FeatureKeyBuffer k = fa.StartKey().Append(type).Append(":VOWEL_TO_CONSONANT_RATIO:"u8);
            if (numVowels == 0)
            {
                k.Append("0"u8);
            }
            else if (numConsonants == 0)
            {
                k.Append("inf"u8);
            }
            else if (numConsonants == numVowels)
            {
                k.Append("1"u8);
            }
            else
            {
                long num = numVowels;
                long denom = numConsonants;
                if (num > denom)
                {
                    (num, denom) = (denom, num);
                    k.Append("1 + "u8);
                }
                if (num * 6 <= denom) k.Append("(0, 1/6]"u8);
                else if (num * 5 <= denom) k.Append("(1/6, 1/5]"u8);
                else if (num * 4 <= denom) k.Append("(1/5, 1/4]"u8);
                else if (num * 3 <= denom) k.Append("(1/4, 1/3]"u8);
                else if (num * 2 <= denom) k.Append("(1/3, 1/2]"u8);
                else if (num * 3 <= 2 * denom) k.Append("(1/2, 2/3]"u8);
                else if (num * 4 <= 3 * denom) k.Append("(2/3, 3/4]"u8);
                else if (num * 5 <= 4 * denom) k.Append("(3/4, 4/5]"u8);
                else if (num * 6 <= 5 * denom) k.Append("(4/5, 5/6]"u8);
                else k.Append("(5/6, 1]"u8);
            }
            fa.AddKey(1.0f);
        }
        {
            FeatureKeyBuffer k = fa.StartKey().Append(type).Append(":LEN"u8);
            if (node.SurfaceSize >= 6) k.Append("6+"u8);
            else k.AppendDecimal(node.SurfaceSize);
            fa.AddKey(1.0f);
        }
    }

    // Shortest and longest surrounding semiotic node types, and codepoints next
    // to them.
    private void PopulateContextSemioticFeatures<TNode, TSubNode>(
        BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode node, TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        FeatureAdder fa = CreateFeatureAdder(buf);

        (TNode? leftShortest, TNode? leftLongest) = LeftSemioticNodeMinMaxLength(lattice, node);
        (TNode? rightShortest, TNode? rightLongest) = RightSemioticNodeMinMaxLength(lattice, node);
        if (leftShortest == null && rightShortest == null) return;

        Text text = lattice.Text;
        ReadOnlySpan<byte> identity = SemioticTypeOrSurfaceWithPron(text, node, buf.Identity);
        if (leftShortest != null)
        {
            fa.AddRaw(1.0f, identity, ":LS_MIN:"u8, GetSemioticTypeString(text, leftShortest));
            fa.AddRaw(0.5f, identity, ":LS_MAX:"u8, GetSemioticTypeString(text, leftLongest!));
            fa.AddRaw(1.0f, identity, ":LS_MIN-1:"u8, CodePointsBefore(lattice, leftShortest, 1));
            fa.AddRaw(0.5f, identity, ":LS_MAX-1:"u8, CodePointsBefore(lattice, leftLongest!, 1));
        }
        if (rightShortest != null)
        {
            fa.AddRaw(1.0f, identity, ":RS_MIN:"u8, GetSemioticTypeString(text, rightShortest));
            fa.AddRaw(0.5f, identity, ":RS_MAX:"u8, GetSemioticTypeString(text, rightLongest!));
            fa.AddRaw(1.0f, identity, ":RS_MIN+1:"u8, CodePointsAfter(lattice, rightShortest, 1));
            fa.AddRaw(0.5f, identity, ":RS_MAX+1:"u8, CodePointsAfter(lattice, rightLongest!, 1));
        }
    }

    // Features for nodes modified by counter-suffix sandhi.
    private void PopulateCounterSandhiFeatures<TNode, TSubNode>(
        BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode node, TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        FeatureAdder fa = CreateFeatureAdder(buf);

        if (node.HasAttribute(JapaneseNodeAttribute.CounterSandhiNum))
        {
            ReadOnlySpan<byte> surface = node.Surface.Span;
            ReadOnlySpan<byte> lastPron = node.SubNodes.Last.Pron.Span;
            fa.Add(1.0f, "CNT_S_NUM"u8);
            fa.Add(1.0f, "CNT_S_NUM_S"u8, surface);
            fa.Add(1.0f, "CNT_S_NUM_PN"u8, lastPron);
            fa.StartKey().Append("CNT_S_NUM_L1+PN:"u8).Append(CodePointsBefore(lattice, node, 1)).Append("+"u8)
                .Append(lastPron);
            fa.AddKey(1.0f);
            fa.StartKey().Append("CNT_S_NUM_PN+R1:"u8).Append(lastPron).Append("+"u8)
                .Append(CodePointsAfter(lattice, node, 1));
            fa.AddKey(1.0f);
            fa.StartKey().Append("CNT_S_NUM_L1+SPN+R1:"u8).Append(CodePointsBefore(lattice, node, 1))
                .Append("+"u8).Append(surface).Append("/"u8).Append(lastPron).Append("+"u8)
                .Append(CodePointsAfter(lattice, node, 1));
            fa.AddKey(1.0f);
        }
        else if (node.HasAttribute(JapaneseNodeAttribute.CounterSandhiSuf))
        {
            fa.Add(1.0f, "CNT_S_SUF"u8);
            ReadOnlySpan<byte> surface = node.Surface.Span;
            ReadOnlySpan<byte> pron = AppendConcatPron(buf.Pron.Clear(), node).Span;
            fa.Add(1.0f, "CNT_S_SUF_SP"u8, surface, pron);
            ReadOnlySpan<byte> cpAfterSuf = CodePointsAfter(lattice, node, 1);
            if (!cpAfterSuf.IsEmpty)
            {
                fa.StartKey().Append("CNT_S_SUF_SP+R1:"u8).Append(surface).Append("/"u8).Append(pron)
                    .Append("+"u8).Append(cpAfterSuf);
                fa.AddKey(1.0f);
            }
            TNode? numNode = LongestPrevIntegerNode(lattice, node);
            if (numNode == null) return;
            fa.StartKey().Append("CNT_S_SUF_L1+SP:"u8).Append(numNode.Surface.Span).Append("+"u8)
                .Append(surface).Append("/"u8).Append(pron);
            fa.AddKey(1.0f);
            ReadOnlySpan<byte> cpBeforeNum = CodePointsBefore(lattice, numNode, 1);
            if (!cpBeforeNum.IsEmpty)
            {
                fa.StartKey().Append("CNT_S_SUF_L2+SP:"u8).Append(cpBeforeNum).Append("+"u8).Append(surface)
                    .Append("/"u8).Append(pron);
                fa.AddKey(1.0f);
                if (!cpAfterSuf.IsEmpty)
                {
                    fa.StartKey().Append("CNT_S_SUF_L2+SP+R1:"u8).Append(cpBeforeNum).Append("+"u8)
                        .Append(surface).Append("/"u8).Append(pron).Append("+"u8).Append(cpAfterSuf);
                    fa.AddKey(1.0f);
                }
            }
        }
    }

    private void PopulateSalientContextFeatures<TNode, TSubNode>(
        JapaneseFeatureExtractorGlobalAnalysis analysis, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
        TNode node, ReadOnlySpan<byte> identity, TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        FeatureAdder fa = CreateFeatureAdder(buf);
        JapaneseCharacterCategories charCategories = lattice.TextAnalysis.CharCategories;

        const int LeftContext = 32;
        const int RightContext = 16;
        int index = charCategories.SkipWhitespaces(node.Begin);
        foreach (SubstringDistances.Substring indicator in analysis.SalientDashTokens.Substrings)
        {
            int? d = indicator.PrecedingDistance((uint)index);
            if (d.HasValue && d.Value <= LeftContext)
            {
                fa.StartKey().Append("SALIENT:>=-"u8).AppendDecimal(LeftContext).Append(":"u8)
                    .Append(indicator.Str).Append(":"u8).Append(identity);
                fa.AddKey(1.0f);
            }
            d = indicator.FollowingDistance((uint)index);
            if (d.HasValue && d.Value <= RightContext)
            {
                fa.StartKey().Append("SALIENT:<="u8).AppendDecimal(RightContext).Append(":"u8)
                    .Append(indicator.Str).Append(":"u8).Append(identity);
                fa.AddKey(1.0f);
            }
        }
    }

    // Special features for dashes and the middle dot (・).
    // Checks for locality and phone indicators around the dash, e.g. 〒, 丁目.
    //
    // Visible for testing.
    public void PopulateDashFeatures<TNode, TSubNode>(
        JapaneseFeatureExtractorGlobalAnalysis analysis, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
        TNode node, TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        ReadOnlySpan<byte> surface = node.Surface.Span;
        if ((!surface.SequenceEqual("-"u8) && !surface.SequenceEqual("・"u8)) ||
            node.Begin == 0 || node.End == lattice.Size)
            return;
        JapaneseCharacterCategories charCategories = lattice.TextAnalysis.CharCategories;

        // For dashes surrounded by numbers, add wider context salient features.
        byte nd = CharacterCategoryAsChar(CharacterCategory.U_General_Nd);
        if (charCategories[node.Begin - 1] == nd &&
            charCategories[charCategories.SkipWhitespaces(node.End)] == nd)
        {
            if (_version >= 1)
            {
                FeatureKeyBuffer identity = buf.Identity.Clear().Append(surface).Append("/"u8);
                AppendConcatPron(identity, node);
                PopulateSalientContextFeatures(analysis, lattice, node, identity.Span, buf);
            }
            else
            {
                FeatureAdder fa = CreateFeatureAdder(buf);
                const int LeftContext = 32;
                const int RightContext = 16;
                int index = charCategories.SkipWhitespaces(node.Begin);
                ReadOnlySpan<byte> pron = AppendConcatPron(buf.Pron.Clear(), node).Span;
                foreach (SubstringDistances.Substring indicator in analysis.SalientDashTokens.Substrings)
                {
                    int? d = indicator.PrecedingDistance((uint)index);
                    if (d.HasValue && d.Value <= LeftContext)
                    {
                        // fa.Add(1.0, indicator.str, kLeftContext, "#", surface, "#/", pron)
                        fa.StartKey().Append(indicator.Str).Append(":"u8).AppendDecimal(LeftContext)
                            .Append("/#/"u8).Append(surface).Append("/#//"u8).Append(pron);
                        fa.AddKey(1.0f);
                    }
                    d = indicator.FollowingDistance((uint)index);
                    if (d.HasValue && d.Value <= RightContext)
                    {
                        // fa.Add(1.0, "#", surface, "#", kRightContext, indicator.str, "/", pron)
                        fa.StartKey().Append("#:"u8).Append(surface).Append("/#/"u8).AppendDecimal(RightContext)
                            .Append("/"u8).Append(indicator.Str).Append("///"u8).Append(pron);
                        fa.AddKey(1.0f);
                    }
                }
            }
        }
    }

    private void PopulateElectronicFeatures<TNode, TSubNode>(
        ReadOnlySpan<byte> identity, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode node,
        TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        List<UrlSpan.Type> codepointUrlType = lattice.TextAnalysis.CodepointUrlType;
        if (codepointUrlType.Count == 0) return;

        FeatureAdder fa = CreateFeatureAdder(buf);

        UrlSpan.Type type = codepointUrlType[lattice.SkipWhitespaces(node.Begin)];
        if (type != UrlSpan.Type.NONE) fa.Add(0.5f, identity, UrlSpanTypeStrings[(byte)type]);
    }

    // C++ `add_context_node_features` lambda (version >= 3).
    private static void AddContextNodeFeatures(
        in FeatureAdder fa, ReadOnlySpan<byte> identity,
        ReadOnlySpan<byte> ngramL2, ReadOnlySpan<byte> ngramL1, ReadOnlySpan<byte> cgramL1,
        ReadOnlySpan<byte> ngramR1, ReadOnlySpan<byte> cgramR1, ReadOnlySpan<byte> ngramR2,
        ReadOnlySpan<byte> ngramR3)
    {
        if (!ngramL1.IsEmpty)
        {
            fa.Add(0.5f, "W-1"u8, identity, ngramL1);
            fa.Add(0.5f, "C-1"u8, identity, cgramL1);
        }
        if (!ngramR1.IsEmpty)
        {
            fa.Add(0.5f, "W+1"u8, identity, ngramR1);
            fa.Add(0.5f, "C+1"u8, identity, cgramR1);
        }
        if (!ngramL2.IsEmpty)
            fa.Add(0.5f, "W2-1"u8, identity, ngramL2, ngramL1);
        if (!ngramR2.IsEmpty)
            fa.Add(0.5f, "W2+1"u8, identity, ngramR1, ngramR2);
        if (!ngramR3.IsEmpty)
            fa.Add(0.5f, "W3+1"u8, identity, ngramR1, ngramR2, ngramR3);
        if (!ngramL1.IsEmpty && !ngramR1.IsEmpty)
            fa.Add(0.5f, "W2+0"u8, identity, ngramL1, ngramR1);
    }

    private ReadOnlySpan<byte> GetNodeIdentity<TSubNode>(Text text, BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        if (_version >= 3 && node.HasSemioticType && node.SubNodes.Count != 1)
            return GetSemioticTypeString(text, node);
        return node.Surface.Span;
    }

    /// <summary>
    /// Populates node.FeatureVector (and the lattice's debug feature vector of
    /// the node in debug mode). Throws a StatusException on allocation failure.
    /// </summary>
    public void PopulateFeatureVector<TNode, TSubNode>(
        JapaneseFeatureExtractorGlobalAnalysis analysis, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
        TNode node)
        where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
        where TSubNode : struct, IJapaneseSubNode
    {
        TransientBuffer buf = t_buffer ?? new TransientBuffer();
        t_buffer = null;  // Not shared with a reentrant call.
        try
        {
            PopulateFeatureVector(analysis, lattice, node, buf);
        }
        finally
        {
            buf.Dfvec = null;
            t_buffer = buf;
        }
    }

    private void PopulateFeatureVector<TNode, TSubNode>(
        JapaneseFeatureExtractorGlobalAnalysis analysis, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
        TNode node, TransientBuffer buf)
        where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
        where TSubNode : struct, IJapaneseSubNode
    {
        buf.Reset(_collectOnly);
        if (!_collectOnly && lattice.IsDebug)
        {
            buf.Dfvec = lattice.MutableDebugFeatureVector(node);
            buf.Dfvec.Clear();
        }

        FeatureAdder fa = CreateFeatureAdder(buf);
        JapaneseCharacterCategories charCategories = lattice.TextAnalysis.CharCategories;
        Text text = lattice.Text;
        ReadOnlySpan<byte> surface = node.Surface.Span;

        {
            // Basic features w/o context.
            fa.Add(1.0f, "W"u8, surface);  // surface
            if (_version < 3)
            {
                fa.AddRaw(1.0f, "C"u8, charCategories.Slice(node.Begin, node.End));
            }
            else
            {
                fa.Add(1.0f, "C"u8, charCategories.Slice(node.Begin, node.End));
            }

            // Length features.
            int numCodePoints = node.End - node.Begin;
            fa.Add(1.0f, "WL"u8, numCodePoints);
            fa.Add((float)Math.Sqrt(numCodePoints), "SQL"u8);
            fa.Add((float)(0.5 * numCodePoints), "LL"u8);

            // Pron / accent features
            //
            // We populate pron features only if the node has a single subnode, or it
            // does not have a semiotic type.
            ReadOnlySpan<byte> pronConcat;
            int numSubNodes = node.SubNodes.Count;
            if (numSubNodes == 1)
            {
                pronConcat = node.SubNodes[0].Pron.Span;
            }
            else
            {
                FeatureKeyBuffer pc = buf.PronConcat.Clear();
                for (int i = 0; i < numSubNodes; ++i)
                {
                    if (i != 0) pc.AppendChar((byte)' ');
                    pc.Append(node.SubNodes[i].Pron.Span);
                }
                pronConcat = pc.Span;
            }

            if (numSubNodes == 1 || !node.HasSemioticType)
            {
                fa.Add(1.0f, "R"u8, pronConcat);  // reading
                fa.Add(1.0f, "WR"u8, surface, pronConcat);  // pair
                fa.Add((float)Math.Sqrt(pronConcat.Length / 3.0), "SQRL"u8);
                fa.Add((float)(0.5 * pronConcat.Length / 3.0), "LRL"u8);

                if (_version < 3 && numSubNodes == 1 &&
                    !node.SubNodes[0].LexAccentType.IsEmpty &&
                    !node.HasAttribute(JapaneseNodeAttribute.UnkNode))
                {
                    LexicalAccentTypes.Enumerator it = node.SubNodes[0].LexAccentType.GetEnumerator();
                    it.MoveNext();
                    byte singleAccent = it.Current;
                    fa.StartKey().Append("WA:"u8).Append(surface).Append("/"u8).AppendDecimal(singleAccent);
                    fa.AddKey(1.0f);
                    fa.StartKey().Append("WRA:"u8).Append(surface).Append("/"u8).Append(pronConcat).Append("/"u8)
                        .AppendDecimal(singleAccent);
                    fa.AddKey(1.0f);
                    fa.StartKey().Append("RA:"u8).Append(pronConcat).Append("/"u8).AppendDecimal(singleAccent);
                    fa.AddKey(1.0f);
                    fa.Add(1.0f, "A"u8, singleAccent);
                }
            }

            // Character N-gram
            //
            // NB: C++ `node->begin()`/`end()` are uint32_t, so `begin <= node->begin()`
            // compares unsigned: when the initial `begin` is negative, the loop
            // does not run at all (no BSS/BCS features for nodes beginning before
            // `left_context_width`, no ESS/ECS features for nodes ending at 1).
            // The unsigned comparisons below reproduce this.
            int size = lattice.Size;
            uint nodeBegin = (uint)node.Begin;
            uint nodeEnd = (uint)node.End;
            for (int begin = unchecked((int)(nodeBegin - _leftContextWidth)); unchecked((uint)begin) <= nodeBegin;
                 ++begin)
            {
                for (int end = begin + 1; end <= begin + 3; ++end)
                {
                    if (begin < 0 || end >= size) continue;
                    ReadOnlySpan<byte> sSlice = lattice.Slice(begin, end).Span;
                    ReadOnlySpan<byte> cSlice = charCategories.Slice(begin, end);
                    fa.StartKey().Append("BSS"u8).AppendDecimal(begin - node.Begin).Append("_"u8)
                        .AppendDecimal(end - begin).Append(":"u8).Append(sSlice);
                    fa.AddKey(0.1f);
                    fa.StartKey().Append("BCS"u8).AppendDecimal(begin - node.Begin).Append("_"u8)
                        .AppendDecimal(end - begin).Append(":"u8).Append(cSlice);
                    fa.AddKey(0.1f);
                }
            }

            for (int begin = unchecked((int)(nodeEnd - 2u)); unchecked((uint)begin) <= nodeEnd; ++begin)
            {
                for (int end = begin + 1; end <= begin + 3; ++end)
                {
                    if (begin < 0 || end >= size) continue;
                    ReadOnlySpan<byte> sSlice = lattice.Slice(begin, end).Span;
                    ReadOnlySpan<byte> cSlice = charCategories.Slice(begin, end);
                    fa.StartKey().Append("ESS"u8).AppendDecimal(begin - node.End).Append("_"u8)
                        .AppendDecimal(end - begin).Append(":"u8).Append(sSlice);
                    fa.AddKey(0.1f);
                    fa.StartKey().Append("ECS"u8).AppendDecimal(begin - node.End).Append("_"u8)
                        .AppendDecimal(end - begin).Append(":"u8).Append(cSlice);
                    fa.AddKey(0.1f);
                }
            }

            // kLeftWidth = 2: index 0 = L2, index 1 = L1.
            ReadOnlySpan<byte> ngramL2 = default, ngramL1 = default, cgramL1 = default;
            {
                TNode? prev = node;
                for (int i = 2; i-- > 0;)
                {
                    prev = GetLongestPrevNode(lattice, prev);
                    if (prev == null) break;
                    if (i == 1)
                    {
                        ngramL1 = GetNodeIdentity(text, prev);
                        cgramL1 = charCategories.Slice(prev.Begin, prev.End);
                    }
                    else
                    {
                        ngramL2 = GetNodeIdentity(text, prev);
                    }
                }
            }
            // kRightWidth = 3.
            ReadOnlySpan<byte> ngramR1 = default, cgramR1 = default, ngramR2 = default, ngramR3 = default;
            {
                TNode? next = node;
                for (int i = 0; i < 3; ++i)
                {
                    next = GetLongestNextNode(lattice, next);
                    if (next == null) break;
                    switch (i)
                    {
                        case 0:
                            ngramR1 = GetNodeIdentity(text, next);
                            cgramR1 = charCategories.Slice(next.Begin, next.End);
                            break;
                        case 1:
                            ngramR2 = GetNodeIdentity(text, next);
                            break;
                        default:
                            ngramR3 = GetNodeIdentity(text, next);
                            break;
                    }
                }
            }

            if (_version >= 3)
            {
                if (node.HasSemioticType)
                {
                    byte[] semioticType = GetSemioticTypeString(text, node);
                    AddContextNodeFeatures(fa, semioticType, ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2,
                                           ngramR3);
                    AddContextNodeFeatures(
                        fa, buf.Identity.Clear().Append(surface).Append("+"u8).Append(semioticType).Span,
                        ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2, ngramR3);

                    // Counter sandhi:
                    if (node.HasAttribute(JapaneseNodeAttribute.CounterSandhiNum))
                    {
                        AddContextNodeFeatures(
                            fa, buf.Identity.Clear().Append(semioticType).Append("+S"u8).Span,
                            ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2, ngramR3);
                        AddContextNodeFeatures(
                            fa, buf.Identity.Clear().Append(surface).Append("+"u8).Append(semioticType)
                                .Append("+S"u8).Span,
                            ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2, ngramR3);
                    }

                    // URLs:
                    List<UrlSpan.Type> codepointUrlType = lattice.TextAnalysis.CodepointUrlType;
                    if (codepointUrlType.Count != 0)
                    {
                        UrlSpan.Type type = codepointUrlType[lattice.SkipWhitespaces(node.Begin)];
                        if (type != UrlSpan.Type.NONE)
                        {
                            byte[] typeStr = UrlSpanTypeStrings[(byte)type];
                            AddContextNodeFeatures(
                                fa, buf.Identity.Clear().Append(semioticType).Append("+"u8).Append(typeStr).Span,
                                ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2, ngramR3);
                            AddContextNodeFeatures(
                                fa, buf.Identity.Clear().Append(surface).Append("+"u8).Append(semioticType)
                                    .Append("+"u8).Append(typeStr).Span,
                                ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2, ngramR3);
                        }
                    }
                }
                else if (!pronConcat.IsEmpty)
                {
                    AddContextNodeFeatures(
                        fa, buf.Identity.Clear().Append(surface).Append("+"u8).Append(pronConcat).Span,
                        ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2, ngramR3);
                }
                else
                {
                    AddContextNodeFeatures(fa, surface, ngramL2, ngramL1, cgramL1, ngramR1, cgramR1, ngramR2,
                                           ngramR3);
                }
            }
            else
            {
                if (!ngramL1.IsEmpty)
                {
                    fa.Add(0.5f, "W-1"u8, ngramL1, surface);
                    fa.Add(0.5f, "C-1"u8, cgramL1, surface);
                }
                if (!ngramR1.IsEmpty)
                {
                    fa.Add(0.5f, "W+1"u8, ngramR1, surface);
                    fa.Add(0.5f, "C+1"u8, cgramR1, surface);
                }
                if (!ngramL2.IsEmpty)
                    fa.Add(0.5f, "W2-1"u8, ngramL2, ngramL1, surface);
                if (!ngramR2.IsEmpty)
                    fa.Add(0.5f, "W2+1"u8, ngramR1, ngramR2, surface);
                if (!ngramL1.IsEmpty && !ngramR1.IsEmpty)
                    fa.Add(0.5f, "W2+0"u8, ngramL1, ngramR1, surface);
                if (!pronConcat.IsEmpty)
                {
                    if (!ngramL1.IsEmpty)
                    {
                        fa.Add(0.5f, "R-1"u8, ngramL1, pronConcat);
                        fa.Add(0.5f, "CR-1"u8, cgramL1, pronConcat);
                    }
                    if (!ngramR1.IsEmpty)
                    {
                        fa.Add(0.5f, "R+1"u8, ngramR1, pronConcat);
                        fa.Add(0.5f, "CR+1"u8, cgramR1, pronConcat);
                    }
                    if (!ngramL2.IsEmpty)
                        fa.Add(0.5f, "R2-1"u8, ngramL2, ngramL1, pronConcat);
                    if (!ngramR2.IsEmpty)
                        fa.Add(0.5f, "R2+1"u8, ngramR1, ngramR2, pronConcat);
                    if (!ngramL1.IsEmpty && !ngramR1.IsEmpty)
                        fa.Add(0.5f, "R2+0"u8, ngramL1, ngramR1, pronConcat);
                }
            }

            if (!pronConcat.IsEmpty)
            {
                PopulateElectronicFeatures(
                    buf.Identity.Clear().Append(surface).Append("/"u8).Append(pronConcat).Span, lattice, node, buf);
            }

            if (node.HasSemioticType)
            {
                byte[] semioticType = GetSemioticTypeString(text, node);
                fa.Add(1.0f, "S"u8, semioticType);
                PopulateElectronicFeatures(semioticType, lattice, node, buf);
                if (_version >= 1)
                {
                    PopulateSalientContextFeatures(analysis, lattice, node, semioticType, buf);
                }
            }

            PopulateCounterSandhiFeatures(lattice, node, buf);
            PopulateContextSemioticFeatures(lattice, node, buf);
            PopulateLseqAswdFeatures(lattice, node, buf);
            PopulateContextLetterFeatures(analysis.NearestLetters, lattice, node, buf);
            PopulateDashFeatures(analysis, lattice, node, buf);
        }
        if (buf.CollectOnly) return;
        int n = buf.Fvec.Count;
        if (n == 0)
        {
            node.FeatureVector = default;
            return;
        }
        ArraySegment<IndexedFloatFeature> features = lattice.MutableAllocator().New<IndexedFloatFeature>(n);
        buf.Fvec.AsSpan().CopyTo(features);
        node.FeatureVector = features;
    }
}
