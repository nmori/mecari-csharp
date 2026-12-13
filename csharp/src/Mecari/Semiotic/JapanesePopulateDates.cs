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

// C# port of mecari/semiotic/japanese_populate_dates.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Subako.Nlp.TextMatchers;
using static Mecari.Semiotic.JapaneseDateVerbalization;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public static class JapanesePopulateDates
{
    public static void PopulateDates(IReadOnlyList<NumericSpan> numericSpans, SemioticPopulator semioticPopulator) =>
        new DatePopulator(semioticPopulator).Populate(numericSpans);

    private static readonly ITextMatcher DateSeparator = AnyOf(Eq('/'), Eq('-'), Eq('.'));

    // C++ `CodePointIs(absl::ascii_isdigit)`: the code point is converted to
    // `unsigned char` (truncated) before the test.
    private static readonly ITextMatcher Digit = CodePointIs((int c) => (byte)c is >= (byte)'0' and <= (byte)'9');

    [Flags]
    private enum PossiblePart : byte
    {
        DAY = 1,
        MONTH = 1 << 1,
        YEAR = 1 << 2,
    }

    private static readonly PossiblePart[] Parts = [PossiblePart.DAY, PossiblePart.MONTH, PossiblePart.YEAR];

    private static string PossiblePartToString(PossiblePart part) => part switch
    {
        PossiblePart.DAY => "DAY",
        PossiblePart.MONTH => "MONTH",
        PossiblePart.YEAR => "YEAR",
        _ => "INVALID",
    };

    private struct PossibleParts
    {
        public PossiblePart Bits;

        public void Add(PossiblePart part) => Bits |= part;

        public readonly bool Has(PossiblePart part) => (Bits & part) != 0;

        public readonly string DebugString()
        {
            var result = new StringBuilder();
            foreach (PossiblePart part in Parts)
            {
                if (!Has(part)) continue;
                result.Append(result.Length == 0 ? "" : " ").Append(PossiblePartToString(part));
            }
            return result.ToString();
        }
    }

    private static PossibleParts Analyze(NumericSpan numericSpan)
    {
        var result = new PossibleParts();
        if (numericSpan.Digits.Count == 0 || numericSpan.HasDecimalQuantity)
        {
            return result;
        }
        List<byte> digits = numericSpan.Digits;
        if (digits[0] == 0)
        {
            if (digits.Count == 2 && digits[1] != 0)
            {
                result.Add(PossiblePart.DAY);
                result.Add(PossiblePart.MONTH);
                result.Add(PossiblePart.YEAR);
            }
        }
        else if (digits.Count < 5)
        {
            if (digits.Count >= 2) result.Add(PossiblePart.YEAR);
            if (digits.Count <= 2)
            {
                if (numericSpan.AsInt() <= 31)
                {
                    result.Add(PossiblePart.DAY);
                    if (numericSpan.AsInt() <= 12)
                    {
                        result.Add(PossiblePart.MONTH);
                    }
                }
            }
        }
        return result;
    }

    private static RegnalEra ParseRegnalEra(NumericSpan year, int potentialRegnalEra, int leftCodePoint)
    {
        if (year.Digits.Count > 2) return RegnalEra.NONE;
        RegnalEra regnalEra = ParseRegnalEraLatin(potentialRegnalEra);
        if (regnalEra != RegnalEra.NONE)
        {
            if (UChar.IsDigit(leftCodePoint) || UScript.HasScript(leftCodePoint, UScriptCode.Latin))
                return RegnalEra.NONE;
            return regnalEra;
        }
        return ParseRegnalEraJapanese(potentialRegnalEra);
    }

    // Whether a sequence of numeric spans is a potential list of years,
    // e.g. "1966、1970、1978".
    private static bool IsYearLikeSequence(NumericSpan numericSpan)
    {
        if (numericSpan.GroupSeparator != '、' || (numericSpan.Digits.Count % 4) != 0 ||
            numericSpan.HasDecimalQuantity || numericSpan.HasKanji || numericSpan.IsDecimalPart)
        {
            return false;
        }
        for (int i = 0; i < numericSpan.Digits.Count; i += 4)
        {
            if (numericSpan.Digits[i] != 1 && numericSpan.Digits[i] != 2)
            {
                return false;
            }
        }
        return true;
    }

    private sealed class DatePopulator : BasePopulator
    {
        private static readonly PronAndLexAccent Pause = new()
        {
            Pron = "sil-s"u8.ToArray(),
            Accent = PronAndLexAccent.NoAccent,
        };

        public DatePopulator(SemioticPopulator populator)
            : base(populator)
        {
        }

        public void Populate(IReadOnlyList<NumericSpan> numericSpans)
        {
            PopulateThreePartDates(numericSpans);
            PopulateTwoPartDates(numericSpans);
            PopulateYearLists(numericSpans);
        }

        private void PopulateTwoPartDates(IReadOnlyList<NumericSpan> numericSpans)
        {
            if (numericSpans.Count < 2) return;
            for (int i = 0; i < numericSpans.Count - 1; ++i)
            {
                try
                {
                    PopulateTwoPartDate(numericSpans[i], numericSpans[i + 1]);
                }
                catch (StatusException e)
                {
                    LogError(e.ToString());
                }
            }
        }

        private void PopulateThreePartDates(IReadOnlyList<NumericSpan> numericSpans)
        {
            if (numericSpans.Count < 3) return;
            for (int i = 0; i < numericSpans.Count - 2; ++i)
            {
                try
                {
                    PopulateThreePartDate(numericSpans[i], numericSpans[i + 1], numericSpans[i + 2]);
                }
                catch (StatusException e)
                {
                    LogError(e.ToString());
                }
            }
        }

        private void PopulateYearLists(IReadOnlyList<NumericSpan> numericSpans)
        {
            foreach (NumericSpan numericSpan in numericSpans)
            {
                if (!IsYearLikeSequence(numericSpan)) continue;
                try
                {
                    PopulateYearList(numericSpan);
                }
                catch (StatusException e)
                {
                    LogError(e.ToString());
                }
            }
        }

        private void PopulateYearList(NumericSpan numericSpan)
        {
            var verbalization = new List<PronAndLexAccent>();
            ReadOnlySpan<byte> digits = numericSpan.Digits.AsDigitsSpan();
            for (int i = 0; i < digits.Length; i += 4)
            {
                List<PronAndLexAccent> yearVerbalization =
                    VerbalizeCardinalFromDigits(digits.Slice(i, 4), zeroRei: false, PronType);
                verbalization.AddRange(yearVerbalization);
                if (i + 4 != digits.Length)
                {
                    verbalization.Add(Pause);
                }
            }
            AddOrUpdate(JapaneseSemioticType.YEARS_LIST, numericSpan.Span, verbalization);
        }

        private void PopulateTwoPartDate(NumericSpan first, NumericSpan second)
        {
            if (!AdjacentWithSeparator(first, second, DateSeparator))
            {
                return;
            }

            ReadOnlyMemory<byte> separator = _text.Utf8Slice((int)first.Span.End, (int)second.Span.Begin);
            Span span = Span.Merge(first.Span, second.Span);
            if (!IsValidContext(span, separator)) return;

            PossibleParts firstPossible = Analyze(first);
            PossibleParts secondPossible = Analyze(second);
            PronType pronType = PronType;
            if (firstPossible.Has(PossiblePart.MONTH) && secondPossible.Has(PossiblePart.DAY))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_MD, span,
                            () => VerbalizeMonthAndDay((uint)first.AsInt(), (uint)second.AsInt(), pronType));
            }
            if (first.Digits.Count == 1 && second.Digits.Count == 1)
            {
                // If both are single-digit, we only populate MONTH/DAY, a common
                // format in Japan.
                return;
            }

            if (firstPossible.Has(PossiblePart.DAY) && secondPossible.Has(PossiblePart.MONTH))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_DM, span,
                            () => VerbalizeMonthAndDay((uint)second.AsInt(), (uint)first.AsInt(), pronType));
            }
            if (firstPossible.Has(PossiblePart.MONTH) && secondPossible.Has(PossiblePart.YEAR))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_MY, span,
                            () => VerbalizeYearAndMonth((uint)second.AsInt(), (uint)first.AsInt(), pronType));
            }
            if (firstPossible.Has(PossiblePart.YEAR) && first.Digits.Count > 2 &&
                secondPossible.Has(PossiblePart.MONTH))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_YM, span,
                            () => VerbalizeYearAndMonth((uint)first.AsInt(), (uint)second.AsInt(), pronType));
            }
        }

        private void PopulateThreePartDate(NumericSpan first, NumericSpan second, NumericSpan third)
        {
            if (!AdjacentWithSeparator(first, second, DateSeparator))
            {
                return;
            }
            ReadOnlyMemory<byte> separator = _text.Utf8Slice((int)first.Span.End, (int)second.Span.Begin);
            Span span = Span.Merge(first.Span, third.Span);
            if (!AdjacentWithSeparator(second, third, Eq(separator)) || !IsValidContext(span, separator))
            {
                return;
            }

            PossibleParts firstPossible = Analyze(first);
            PossibleParts secondPossible = Analyze(second);
            PossibleParts thirdPossible = Analyze(third);

            int potentialRegnalEra = first.PrevCodePoint(_text);
            int leftContextIndex = (int)first.Span.Begin - 2;
            int regnalEraLeftCodePoint = leftContextIndex >= 0 ? _text.CodePoint(leftContextIndex) : '\0';
            RegnalEra regnalEra = ParseRegnalEra(first, potentialRegnalEra, regnalEraLeftCodePoint);

            // At least one of the parts should have more than 1 digit,
            // unless there is a regnal era which is a strong date indicator.
            if (regnalEra == RegnalEra.NONE && first.Digits.Count <= 1 && second.Digits.Count <= 1 &&
                third.Digits.Count <= 1)
            {
                return;
            }

            PronType pronType = PronType;
            if (regnalEra != RegnalEra.NONE && secondPossible.Has(PossiblePart.MONTH) &&
                thirdPossible.Has(PossiblePart.DAY) && !separator.Span.SequenceEqual("/"u8))
            {
                var regnalDateSpan = new Span();
                regnalDateSpan.Begin = first.Span.Begin - 1;
                regnalDateSpan.BeginWs = (uint)FindLastPrecedingSpace((int)regnalDateSpan.Begin);
                regnalDateSpan.End = third.Span.End;
                AddOrUpdate(JapaneseSemioticType.DATE_RYMD, regnalDateSpan,
                            () => VerbalizeRegnalDate(regnalEra, (uint)first.AsInt(), (uint)second.AsInt(),
                                                      (uint)third.AsInt(), pronType));
            }
            if (firstPossible.Has(PossiblePart.YEAR) && secondPossible.Has(PossiblePart.MONTH) &&
                thirdPossible.Has(PossiblePart.DAY))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_YMD, span,
                            () => VerbalizeDate((uint)first.AsInt(), (uint)second.AsInt(), (uint)third.AsInt(),
                                                pronType));
            }
            if (firstPossible.Has(PossiblePart.DAY) && secondPossible.Has(PossiblePart.MONTH) &&
                thirdPossible.Has(PossiblePart.YEAR))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_DMY, span,
                            () => VerbalizeDate((uint)third.AsInt(), (uint)second.AsInt(), (uint)first.AsInt(),
                                                pronType));
            }
            if (firstPossible.Has(PossiblePart.MONTH) && secondPossible.Has(PossiblePart.DAY) &&
                thirdPossible.Has(PossiblePart.YEAR))
            {
                AddOrUpdate(JapaneseSemioticType.DATE_MDY, span,
                            () => VerbalizeDate((uint)third.AsInt(), (uint)first.AsInt(), (uint)second.AsInt(),
                                                pronType));
            }
        }

        private bool IsValidContext(Span span, ReadOnlyMemory<byte> separator)
        {
            ITextMatcher disallowedSeparator = AnyOf(Eq(separator), Eq('/'), Eq(':'));
            return !MatchBefore((int)span.Begin, Seq(Digit, disallowedSeparator)) &&
                   !MatchFrom((int)span.End, Seq(disallowedSeparator, Digit));
        }

        private bool AdjacentWithSeparator<TM>(NumericSpan first, NumericSpan second, TM matcher)
            where TM : ITextMatcher
        {
            MatchResult matchResult = FindMatchFrom((int)first.Span.End, matcher);
            return matchResult.Ok && matchResult.Pos == second.Span.Begin;
        }
    }
}
