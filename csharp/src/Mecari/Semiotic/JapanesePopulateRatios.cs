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

// C# port of mecari/semiotic/japanese_populate_ratios.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Subako.Nlp.TextMatchers;
using static Mecari.Semiotic.JapaneseRatioVerbalization;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public static class JapanesePopulateRatios
{
    public static void PopulateRatios(IReadOnlyList<NumericSpan> numericSpans, SemioticPopulator semioticPopulator) =>
        new RatioPopulator(semioticPopulator).Populate(numericSpans);

    private static readonly ITextMatcher RatioSeparator = AnyOf(Eq(':'), Eq('∶' /* U+2236 RATIO */), Eq('-'));

    private sealed class RatioPopulator : BasePopulator
    {
        public RatioPopulator(SemioticPopulator populator)
            : base(populator)
        {
        }

        public void Populate(IReadOnlyList<NumericSpan> numericSpans)
        {
            if (numericSpans.Count == 0) return;
            for (int i = 0; i < numericSpans.Count - 1; ++i)
            {
                if (!IsValidNumeratorDenominator(numericSpans[i], numericSpans[i + 1]))
                    continue;

                NumericSpan numerator = numericSpans[i];
                NumericSpan denominator = numericSpans[i + 1];
                Span span = Span.Merge(numericSpans[i].Span, numericSpans[i + 1].Span);
                ++i;
                try
                {
                    AddOrUpdate(JapaneseSemioticType.RATIO, span,
                                VerbalizeRatio(numerator.Digits, denominator.Digits, PronType));
                }
                catch (StatusException)
                {
                    LogWarning("Fraction verbalization failed for: " +
                               Encoding.UTF8.GetString(_text.Utf8Slice((int)span.Begin, (int)span.End).Span));
                }
            }
        }

        private bool IsValidNumeratorDenominator(NumericSpan numerator, NumericSpan denominator)
        {
            if (!numerator.IsArabicCardinal || !denominator.IsArabicCardinal)
            {
                return false;
            }

            // We allow "2 : 3" and "2:3", but not: "2 :3", "2: 3".
            if (FindMatchFrom((int)numerator.Span.End,
                              AnyOf(RatioSeparator, Seq(Eq(' '), RatioSeparator, Eq(' '))))
                    .Pos != denominator.Span.Begin)
            {
                return false;
            }

            // Must not be preceded or followed by another ratio separator.
            // Must not be followed by ".<number>".
            return !MatchBefore((int)numerator.Span.BeginWs, RatioSeparator) &&
                   !MatchFrom((int)denominator.Span.End,
                              Seq(Opt(Eq(' ')),
                                  AnyOf(RatioSeparator, Seq(Eq('.'), HasGeneralCategoryMask(UGcMask.N)))));
        }
    }
}
