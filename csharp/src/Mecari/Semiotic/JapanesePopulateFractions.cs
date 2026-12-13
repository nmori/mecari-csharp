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

// C# port of mecari/semiotic/japanese_populate_fractions.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.TextMatchers;
using static Mecari.Semiotic.JapaneseFractionVerbalization;
using static Mecari.Semiotic.VulgarFractionData;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public static class JapanesePopulateFractions
{
    public static void PopulateFractions(IReadOnlyList<NumericSpan> numericSpans,
                                         SemioticPopulator semioticPopulator) =>
        new FractionPopulator(semioticPopulator).Populate(numericSpans);

    private static readonly ITextMatcher FractionSeparator = AnyOf(Eq('/'), Eq('⁄' /* FRACTION SLASH */));

    private struct VulgarFractionSpan
    {
        public VulgarFractionValue VulgarValue;
        public int VulgarIndex;
        public NumericSpan? IntPart;
    }

    private sealed class FractionPopulator : BasePopulator
    {
        public FractionPopulator(SemioticPopulator populator)
            : base(populator)
        {
        }

        public void Populate(IReadOnlyList<NumericSpan> numericSpans)
        {
            PopulateVulgarFractions(numericSpans);
            PopulateNonVulgarFractions(numericSpans);
        }

        private VulgarFractionSpan? FindNextVulgarFraction(int from)
        {
            for (int i = from; i < _len; ++i)
            {
                ReadOnlyMemory<byte> codePoint = _text.Utf8CodePoint(i);
                VulgarFractionValue? vulgarOpt = GetVulgarFractionValue(codePoint.Span);
                if (vulgarOpt.HasValue)
                {
                    return new VulgarFractionSpan { VulgarValue = vulgarOpt.Value, VulgarIndex = i, IntPart = null };
                }
            }
            return null;
        }

        private void PopulateVulgarFractions(IReadOnlyList<NumericSpan> numericSpans)
        {
            int curSpan = 0;
            int nextFracFrom = 0;
            for (VulgarFractionSpan? fracOpt; (fracOpt = FindNextVulgarFraction(nextFracFrom)).HasValue;)
            {
                VulgarFractionSpan frac = fracOpt.Value;
                nextFracFrom = frac.VulgarIndex + 1;

                for (; curSpan < numericSpans.Count; ++curSpan)
                {
                    NumericSpan numSpan = numericSpans[curSpan];
                    if (numSpan.Span.End > frac.VulgarIndex) break;
                    if (IsValidIntPart(numSpan, frac.VulgarIndex))
                    {
                        frac.IntPart = numSpan;
                        break;
                    }
                }

                var span = new Span();
                span.End = (uint)(frac.VulgarIndex + 1);
                if (frac.IntPart != null)
                {
                    span.Begin = frac.IntPart.Span.Begin;
                    span.BeginWs = frac.IntPart.Span.BeginWs;
                }
                else
                {
                    span.Begin = (uint)frac.VulgarIndex;
                    span.BeginWs = (uint)FindLastPrecedingSpace((int)span.Begin);
                }
                try
                {
                    List<PronAndLexAccent> verbalization = VerbalizeFraction(
                        frac.IntPart == null ? new List<byte>() : frac.IntPart.Digits,
                        new List<byte> { frac.VulgarValue.Numerator },
                        frac.VulgarValue.Denominator == 10
                            ? new List<byte> { 1, 0 }
                            : new List<byte> { frac.VulgarValue.Denominator },
                        PronType);
                    AddOrUpdate(JapaneseSemioticType.FRACTION, span, verbalization);
                }
                catch (StatusException)
                {
                    LogWarning("Fraction verbalization failed for: " +
                               Encoding.UTF8.GetString(_text.Utf8Slice((int)span.Begin, (int)span.End).Span));
                }
            }
        }

        private void PopulateNonVulgarFractions(IReadOnlyList<NumericSpan> numericSpans)
        {
            if (numericSpans.Count == 0) return;
            for (int i = 0; i < numericSpans.Count - 1; ++i)
            {
                NumericSpan? intPart = null;
                NumericSpan numerator;
                NumericSpan denominator;
                Span span;
                if (i < numericSpans.Count - 2 &&
                    IsValidIntPart(numericSpans[i], (int)numericSpans[i + 1].Span.Begin) &&
                    IsValidNumeratorDenominator(numericSpans[i + 1], numericSpans[i + 2]))
                {
                    intPart = numericSpans[i];
                    numerator = numericSpans[i + 1];
                    denominator = numericSpans[i + 2];
                    span = Span.Merge(numericSpans[i].Span, numericSpans[i + 2].Span);
                    i += 2;
                }
                else if (IsValidNumeratorDenominator(numericSpans[i], numericSpans[i + 1]))
                {
                    numerator = numericSpans[i];
                    denominator = numericSpans[i + 1];
                    span = Span.Merge(numericSpans[i].Span, numericSpans[i + 1].Span);
                    ++i;
                }
                else
                {
                    continue;
                }
                try
                {
                    List<PronAndLexAccent> verbalization = VerbalizeFraction(
                        intPart != null ? intPart.Digits : new List<byte>(), numerator.Digits, denominator.Digits, PronType);
                    AddOrUpdate(JapaneseSemioticType.FRACTION, span, verbalization);
                }
                catch (StatusException)
                {
                    LogWarning("Fraction verbalization failed for: " +
                               Encoding.UTF8.GetString(_text.Utf8Slice((int)span.Begin, (int)span.End).Span));
                }
            }
        }

        private bool IsValidIntPart(NumericSpan numSpan, int fracBegin)
        {
            if (!numSpan.IsArabicCardinal) return false;
            Span span = numSpan.Span;
            return FindMatchFrom((int)span.End, Opt(Eq(' '))).Pos == fracBegin &&
                   !MatchBefore((int)span.Begin, FractionSeparator);
        }

        private bool IsValidNumeratorDenominator(NumericSpan numerator, NumericSpan denominator)
        {
            if (!numerator.IsArabicCardinal || !denominator.IsArabicCardinal)
            {
                return false;
            }

            // We allow "2 / 3" and "2/3", but not: "2 /3", "2/ 3".
            if (FindMatchFrom((int)numerator.Span.End,
                              AnyOf(FractionSeparator, Seq(Eq(' '), FractionSeparator, Eq(' '))))
                    .Pos != denominator.Span.Begin)
            {
                return false;
            }

            // Must not be preceded or followed by a fraction separator.
            return !MatchBefore((int)numerator.Span.BeginWs, FractionSeparator) &&
                   !MatchFrom((int)denominator.Span.End, Seq(Opt(Eq(' ')), FractionSeparator));
        }
    }
}
