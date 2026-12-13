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

// C# port of mecari/semiotic/japanese_populate_times.h/.cc.

using Mecari.CharCategory;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Subako.Nlp.TextMatchers;
using static Mecari.Semiotic.JapaneseAsciiVerbalization;
using static Mecari.Semiotic.JapaneseTimeVerbalization;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public static class JapanesePopulateTimes
{
    public static void PopulateTimes(TimeZoneData? tzData, IReadOnlyList<NumericSpan> numericSpans,
                                     SemioticPopulator semioticPopulator) =>
        new TimesPopulator(tzData, semioticPopulator).Populate(numericSpans);

    private static readonly ITextMatcher LatinPM =
        AnyOf(Seq(Eq('p'), Opt(Eq('.')), Opt(Eq(' ')), Eq('m'), Opt(Eq('.'))),
              Seq(Eq('P'), Opt(Eq('.')), Opt(Eq(' ')), Eq('M'), Opt(Eq('.'))));

    private static readonly ITextMatcher LatinAM =
        AnyOf(Seq(Eq('a'), Opt(Eq('.')), Opt(Eq(' ')), Eq('m'), Opt(Eq('.'))),
              Seq(Eq('A'), Opt(Eq('.')), Opt(Eq(' ')), Eq('M'), Opt(Eq('.'))));

    private static readonly ITextMatcher NonLatinThenLatinAM =
        Seq(Peek(Not(HasScript(UScriptCode.Latin))), LatinAM);

    private static readonly ITextMatcher NonLatinThenLatinPM =
        Seq(Peek(Not(HasScript(UScriptCode.Latin))), LatinPM);

    private static readonly ITextMatcher LatinAMThenNonLatin =
        Seq(Star(Eq(' ')), LatinAM, Peek(Not(HasScript(UScriptCode.Latin))));

    private static readonly ITextMatcher LatinPMThenNonLatin =
        Seq(Star(Eq(' ')), LatinPM, Peek(Not(HasScript(UScriptCode.Latin))));

    private static readonly ITextMatcher JapaneseTimeOfDayPeriod = AnyOf(Eq(PeriodAM.Pron), Eq(PeriodPM.Pron));

    // C++ `absl::StripLeadingAsciiWhitespace`.
    internal static ReadOnlyMemory<byte> StripLeadingAsciiWhitespace(ReadOnlyMemory<byte> str)
    {
        ReadOnlySpan<byte> span = str.Span;
        int i = 0;
        while (i < span.Length && span[i] is (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\v' or (byte)'\f' or
                   (byte)'\r')
        {
            ++i;
        }
        return str[i..];
    }

    private sealed class TimesPopulator : BasePopulator
    {
        private readonly TimeZoneData? _tzData;

        public TimesPopulator(TimeZoneData? tzData, SemioticPopulator semioticPopulator)
            : base(semioticPopulator)
        {
            _tzData = tzData;
        }

        public void Populate(IReadOnlyList<NumericSpan> numericSpans)
        {
            for (int i = 1; i < numericSpans.Count; ++i)
            {
                NumericSpan hoursSpan = numericSpans[i - 1];
                NumericSpan minutesSpan = numericSpans[i];
                if (!AreTimeOfDaySpans(hoursSpan, minutesSpan)) continue;
                int hours = hoursSpan.AsInt();
                int minutes = minutesSpan.AsInt();

                // In Japanese, time is often listed beyond 24h, most commonly in time
                // ranges. E.g. 20:00 - 30:00 mean 8pm - 6am.
                if (hours > MaxTimeHour || minutes >= 60) continue;

                Span span = Span.Merge(hoursSpan.Span, minutesSpan.Span);

                // Optionally followed by seconds:
                int? seconds = null;
                if (i + 1 < numericSpans.Count &&
                    AreAdjacentWithSeparator(minutesSpan.Span, numericSpans[i + 1].Span, ':', '.') &&
                    !numericSpans[i + 1].HasKanji)
                {
                    NumericSpan secondsSpan = numericSpans[i + 1];
                    if (secondsSpan.Digits.Count > 2) continue;
                    seconds = secondsSpan.AsInt();
                    if (seconds.Value > 60) continue;
                    span = Span.Merge(span, secondsSpan.Span);
                }

                MatchResult latinAmPrefix = FindMatchBefore((int)hoursSpan.Span.BeginWs, NonLatinThenLatinAM);
                MatchResult latinPmPrefix = FindMatchBefore((int)hoursSpan.Span.BeginWs, NonLatinThenLatinPM);
                MatchResult latinAmSuffix = FindMatchFrom((int)minutesSpan.Span.End, LatinAMThenNonLatin);
                MatchResult latinPmSuffix = FindMatchFrom((int)minutesSpan.Span.End, LatinPMThenNonLatin);

                if (latinAmPrefix.Ok)
                {
                    span.Begin = (uint)latinAmPrefix.Pos;
                    span.BeginWs = (uint)FindLastPrecedingSpace((int)span.Begin);
                }
                else if (latinPmPrefix.Ok)
                {
                    span.Begin = (uint)latinPmPrefix.Pos;
                    span.BeginWs = (uint)FindLastPrecedingSpace((int)span.Begin);
                }
                else if (latinAmSuffix.Ok)
                {
                    span.End = (uint)latinAmSuffix.Pos;
                }
                else if (latinPmSuffix.Ok)
                {
                    span.End = (uint)latinPmSuffix.Pos;
                }

                bool hasAmPmAffix = latinAmPrefix.Ok || latinPmPrefix.Ok || latinAmSuffix.Ok || latinPmSuffix.Ok;

                TimeZoneData.Match? tzMatch = null;
                if (!hasAmPmAffix && _tzData != null && span.End != _len)
                {
                    ReadOnlyMemory<byte> rest = _text.Utf8Slice((int)span.End, _len);
                    ReadOnlyMemory<byte> suffix = StripLeadingAsciiWhitespace(rest);
                    tzMatch = _tzData.MatchPrefix(suffix);
                    if (tzMatch.HasValue)
                    {
                        // `suffix` and the match start at the same position.
                        int suffixUtf8Begin = _text.CodePointToUtf8Index((int)span.End) + (rest.Length - suffix.Length);
                        span.End = (uint)_text.Utf8ToCodePointIndex(suffixUtf8Begin + tzMatch.Value.Matched.Length);
                    }
                }

                // Only add 24h and possibly time zone verbalization if there is no
                // explicit AM/PM prefix/suffix.
                if (!hasAmPmAffix)
                {
                    var verbalization = new List<PronAndLexAccent>(20);

                    // Prepend timezone if we have a verbalization for it.
                    // Otherwise, appends timezone name as LSEQ instead (below).
                    bool hasTzVerbalization = false;
                    if (tzMatch.HasValue)
                    {
                        List<PronAndLexAccent> tzVerbalization =
                            TimeZoneData.GetJapaneseVerbalization(tzMatch.Value.Entry);
                        hasTzVerbalization = tzVerbalization.Count != 0;
                        verbalization.AddRange(tzVerbalization);
                        if (tzMatch.Value.UtcOffset.HasValue)
                        {
                            try
                            {
                                verbalization.AddRange(VerbalizeUtcOffset(tzMatch.Value.UtcOffset.Value, PronType));
                            }
                            catch (StatusException)
                            {
                                // C++ ignores a failed UTC offset verbalization.
                            }
                        }
                    }

                    List<PronAndLexAccent>? timeVerbalization = null;
                    try
                    {
                        timeVerbalization =
                            VerbalizeTime(hours, minutes, seconds, TimeVerbalizationStyle.TWENTY_FOUR, PronType);
                    }
                    catch (StatusException)
                    {
                    }
                    if (timeVerbalization != null)
                    {
                        verbalization.AddRange(timeVerbalization);

                        if (tzMatch.HasValue && !hasTzVerbalization)
                        {
                            verbalization.AddRange(VerbalizeAsciiLetters(tzMatch.Value.Symbol.Span));
                        }

                        AddOrUpdate(JapaneseSemioticType.TIME_OF_DAY_24, span, verbalization);
                    }
                }

                // Only add 12h verbalization if there is no explicit Japanese AM/PM
                // prefix and no time zone.
                if (!PrecededByJapaneseTimeOfDayPeriod((int)hoursSpan.Span.BeginWs) && !tzMatch.HasValue)
                {
                    List<PronAndLexAccent>? verbalization = null;
                    try
                    {
                        verbalization = VerbalizeTime(
                            ((latinPmPrefix.Ok || latinPmSuffix.Ok) && hours < 12) ? hours + 12 : hours,
                            minutes, seconds, TimeVerbalizationStyle.TWELVE, PronType);
                    }
                    catch (StatusException)
                    {
                    }
                    if (verbalization != null)
                    {
                        AddOrUpdate(JapaneseSemioticType.TIME_OF_DAY_12, span, verbalization);
                    }
                }

                // Skip all but one number span here, and the loop post-increment will
                // skip the last one.
                ++i;
                if (seconds.HasValue) ++i;
            }
        }

        private bool PrecededByJapaneseTimeOfDayPeriod(int pos) => MatchBefore(pos, JapaneseTimeOfDayPeriod);

        private bool AreTimeOfDaySpans(NumericSpan hoursSpan, NumericSpan minutesSpan) =>
            !hoursSpan.HasKanji && !minutesSpan.HasKanji &&
            AreAdjacentWithSeparator(hoursSpan.Span, minutesSpan.Span, ':') &&
            // Can be preceded by : but not \d:
            !(hoursSpan.PrevCodePoint(_text) == ':' && hoursSpan.Span.Begin >= 2 &&
              CharacterCategory((int)hoursSpan.Span.Begin - 2) ==
                  CharCategories.CharacterCategoryAsChar(Mecari.CharCategory.CharacterCategory.U_General_Nd)) &&
            hoursSpan.Digits.Count <= 2 && minutesSpan.Digits.Count == 2;

        private bool AreAdjacentWithSeparator(Span a, Span b, int separator) =>
            a.End + 1 == b.Begin && _text.CodePoint((int)a.End) == separator;

        private bool AreAdjacentWithSeparator(Span a, Span b, int separator, int altSeparator)
        {
            if (a.End + 1 != b.Begin) return false;
            int cp = _text.CodePoint((int)a.End);
            return cp == separator || cp == altSeparator;
        }
    }
}
