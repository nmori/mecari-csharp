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

// C# port of mecari/semiotic/japanese_populate_base_prefixed_digits.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.TextMatchers;
using static Mecari.Semiotic.JapaneseBasePrefixedDigitsVerbalization;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public static class JapanesePopulateBasePrefixedDigits
{
    public static void PopulateBasePrefixedDigits(IReadOnlyList<NumericSpan> numericSpans,
                                                  SemioticPopulator semioticPopulator) =>
        new BasePrefixedDigitsPopulator(semioticPopulator).Populate(numericSpans);

    private static readonly ITextMatcher BinaryDigits = Seq(Eq('b'), Plus(AnyOf(Eq('0'), Eq('1'))));

    private static readonly ITextMatcher OctalDigits =
        Seq(Eq('o'), Plus(CodePointIs((int c) => c >= '0' && c < '8')));

    private static readonly ITextMatcher HexadeciamlDigits =
        Seq(Eq('x'), Plus(CodePointIs((int c) => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') ||
                                                 (c >= 'A' && c <= 'F'))));

    private delegate List<PronAndLexAccent> VerbalizeFn(ReadOnlySpan<byte> digits, PronType pronType);

    private static bool IsArabicZero(NumericSpan span) =>
        span.Digits.Count == 1 && span.Digits[0] == 0 && !span.HasKanjiDigit && !span.IsDecimalPart;

    // C++ `absl::ascii_isalnum`.
    private static bool IsAsciiAlnum(byte c) =>
        c is >= (byte)'0' and <= (byte)'9' or >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z';

    private sealed class BasePrefixedDigitsPopulator : BasePopulator
    {
        public BasePrefixedDigitsPopulator(SemioticPopulator populator)
            : base(populator)
        {
        }

        public void Populate(IReadOnlyList<NumericSpan> numericSpans)
        {
            if (numericSpans.Count == 0) return;
            for (int i = 0; i < numericSpans.Count - 1; ++i)
            {
                NumericSpan span = numericSpans[i];
                if (!IsValidBegin(span)) continue;
                PopulateBaseBelow10Match(BinaryDigits, VerbalizeBasePrefixedBinaryDigits, span, numericSpans[i + 1]);
                PopulateBaseBelow10Match(OctalDigits, VerbalizeBasePrefixedOctalDigits, span, numericSpans[i + 1]);
                PopulateBase16Match(span);
            }
            if (IsValidBegin(numericSpans[^1]))
                PopulateBase16Match(numericSpans[^1]);
        }

        private void PopulateBaseBelow10Match(ITextMatcher matcher, VerbalizeFn verbalizeFn, NumericSpan span,
                                              NumericSpan nextSpan)
        {
            if (nextSpan.Span.Begin != span.Span.End + 1) return;
            MatchResult match = FindMatchFrom((int)span.Span.End, matcher);
            if (!IsValidMatch(match) || nextSpan.Span.End != match.Pos) return;

            List<PronAndLexAccent> verbalized;
            try
            {
                verbalized = verbalizeFn(nextSpan.Digits.AsDigitsSpan(), PronType);
            }
            catch (StatusException e)
            {
                LogWarning($"Base-prefixed digits verbalization failed with {e} for " +
                           Encoding.UTF8.GetString(_text.Utf8Slice((int)span.Span.Begin, match.Pos).Span));
                return;
            }
            AddOrUpdate(JapaneseSemioticType.BASE_PREFIXED_DIGITS, Span.Merge(span.Span, nextSpan.Span), verbalized);
        }

        private void PopulateBase16Match(NumericSpan span)
        {
            MatchResult match = FindMatchFrom((int)span.Span.End, HexadeciamlDigits);
            if (!IsValidMatch(match)) return;
            ReadOnlyMemory<byte> digits = _text.Utf8Slice((int)span.Span.End + 1, match.Pos);
            List<PronAndLexAccent> verbalized;
            try
            {
                verbalized = VerbalizeBasePrefixedHexadecimalDigits(digits.Span, PronType);
            }
            catch (StatusException e)
            {
                LogWarning($"Base-prefixed digits verbalization failed with {e} for " +
                           Encoding.UTF8.GetString(_text.Utf8Slice((int)span.Span.Begin, match.Pos).Span));
                return;
            }
            AddOrUpdate(JapaneseSemioticType.BASE_PREFIXED_DIGITS,
                        new Span { BeginWs = span.Span.BeginWs, Begin = span.Span.Begin, End = (uint)match.Pos },
                        verbalized);
        }

        private bool IsValidBegin(NumericSpan span)
        {
            if (!IsArabicZero(span)) return false;
            if (span.Span.BeginWs == 0 || span.Span.BeginWs != span.Span.Begin)
                return true;
            int c = _text.CodePoint((int)span.Span.Begin - 1);
            return c > 0xFF || !IsAsciiAlnum((byte)c);
        }

        private bool IsValidMatch(MatchResult match)
        {
            if (!match.Ok) return false;
            if (match.Pos == _text.Size) return true;
            int c = _text.CodePoint(match.Pos);
            return c > 0xFF || !IsAsciiAlnum((byte)c);
        }
    }
}
