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

// C# port of mecari/semiotic/japanese_date_verbalization.h/.cc.

using Mecari.Deps.Abseil;
using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

#pragma warning disable CA1707 // Identifiers should not contain underscores (kept as in C++).
public enum RegnalEra
{
    NONE = 0,
    MEIJI,
    TAISHO,
    SHOWA,
    HEISEI,
    REIWA,
}
#pragma warning restore CA1707

public static class JapaneseDateVerbalization
{
    public const int MaxDayWords = 4;
    public const int MaxMonthWords = 3;
    public const int MaxYearWords = 6;
    public const int MaxRegnalWords = 1;

    public static readonly PronAndLexAccent MonthPron = P("がつ", 0, "月");

    private static readonly PronAndLexAccent MonthFour = P("し", 0, "四");
    private static readonly PronAndLexAccent MonthSeven = P("しち", 0, "七");
    private static readonly PronAndLexAccent MonthNine = P("く", 1, "九");
    private static readonly PronAndLexAccent DayPronKa = P("か", 0, "日");
    private static readonly PronAndLexAccent DayPronNichi = P("にち", 0, "日");
    private static readonly PronAndLexAccent YearPron = P("ねん", 0, "年");
    private static readonly PronAndLexAccent YearYo = P("よ", 1);

    // `month` must in the [1, 12] interval.
    private static List<PronAndLexAccent> VerbalizeMonthNumberUnsafe(uint month, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxMonthWords);
        if (month == 4)
        {
            result.Add(MonthFour);
        }
        else if (month == 7)
        {
            result.Add(MonthSeven);
        }
        else if (month == 9)
        {
            result.Add(MonthNine);
        }
        else
        {
            result.AddRange(JapaneseNumberVerbalization.VerbalizeCardinal(month, pronType));
        }
        return result;
    }

    // Precomputed `BuildMonthDay` results, indexed by [readings ? 1 : 0][day].
    private static readonly PronAndLexAccent[][][] MonthDays =
    [
        [.. Enumerable.Range(0, 32).Select(d => BuildMonthDay((uint)d, PronType.Prons).ToArray())],
        [.. Enumerable.Range(0, 32).Select(d => BuildMonthDay((uint)d, PronType.Readings).ToArray())],
    ];

    // `day` must be in the [1, 31] interval.
    private static List<PronAndLexAccent> VerbalizeMonthDayUnsafe(uint day, PronType pronType) =>
        day < 32 ? [.. MonthDays[pronType == PronType.Readings ? 1 : 0][day]] : [];

    private static List<PronAndLexAccent> BuildMonthDay(uint day, PronType pronType)
    {
        string ju = pronType != PronType.Readings ? "じゅー" : "じゅう";
        return day switch
        {
            1 => [P("ついたち", 4, "一日")],
            2 => [P("ふつ", 1, "二"), DayPronKa],
            3 => [P("みっ", 0, "三"), DayPronKa],
            4 => [P("よっ", 0, "四"), DayPronKa],
            5 => [P("いつ", 0, "五"), DayPronKa],
            6 => [P("むい", 0, "六"), DayPronKa],
            7 => [P("なの", 0, "七"), DayPronKa],
            8 => [P(pronType != PronType.Readings ? "よー" : "よう", 0, "八"), DayPronKa],
            9 => [P("ここの", 0, "九"), DayPronKa],
            10 => [P(pronType != PronType.Readings ? "とー" : "とう", 0, "十"), DayPronKa],
            11 => [P(ju, 0, "十"), P("いち", 0, "一"), DayPronNichi],
            12 => [P(ju, 0, "十"), P("に", 0, "二"), DayPronNichi],
            13 => [P(ju, 0, "十"), P("さん", 0, "三"), DayPronNichi],
            14 => [P(ju, 0, "十"), P("よっ", 0, "四"), DayPronKa],
            15 => [P(ju, 0, "十"), P("ご", 0, "五"), DayPronNichi],
            16 => [P(ju, 0, "十"), P("ろく", 0, "六"), DayPronNichi],
            17 => [P(ju, 0, "十"), P("しち", 0, "七"), DayPronNichi],
            18 => [P(ju, 0, "十"), P("はち", 0, "八"), DayPronNichi],
            19 => [P(ju, 0, "十"), P("く", 0, "九"), DayPronNichi],
            20 => [P("はつか", 0, "二十日")],
            21 => [P("に", 0, "二"), P(ju, 0, "十"), P("いち", 0, "一"), DayPronNichi],
            22 => [P("に", 0, "二"), P(ju, 0, "十"), P("に", 0, "二"), DayPronNichi],
            23 => [P("に", 0, "二"), P(ju, 0, "十"), P("さん", 0, "三"), DayPronNichi],
            24 => [P("に", 0, "二"), P(ju, 0, "十"), P("よっ", 0, "四"), DayPronKa],
            25 => [P("に", 0, "二"), P(ju, 0, "十"), P("ご", 0, "五"), DayPronNichi],
            26 => [P("に", 0, "二"), P(ju, 0, "十"), P("ろく", 0, "六"), DayPronNichi],
            27 => [P("に", 0, "二"), P(ju, 0, "十"), P("しち", 0, "七"), DayPronNichi],
            28 => [P("に", 0, "二"), P(ju, 0, "十"), P("はち", 0, "八"), DayPronNichi],
            29 => [P("に", 0, "二"), P(ju, 0, "十"), P("く", 0, "九"), DayPronNichi],
            30 => [P("さん", 0, "三"), P(ju, 0, "十"), DayPronNichi],
            31 => [P("さん", 0, "三"), P(ju, 0, "十"), P("いち", 0, "一"), DayPronNichi],
            _ => [],
        };
    }

    private static List<PronAndLexAccent> VerbalizeRegnalEraUnsafe(RegnalEra regnalEra, PronType pronType) =>
        regnalEra switch
        {
            RegnalEra.MEIJI => [P(pronType == PronType.Prons ? "めーじ" : "めいじ", 1, "明治")],
            RegnalEra.TAISHO => [P(pronType != PronType.Readings ? "たいしょー" : "たいしょう", 0, "大正")],
            RegnalEra.SHOWA => [P(pronType != PronType.Readings ? "しょーわ" : "しょうわ", 0, "昭和")],
            RegnalEra.HEISEI => [P(pronType == PronType.Prons ? "へーせー" : "へいせい", 1, "平成")],
            RegnalEra.REIWA => [P(pronType == PronType.Prons ? "れーわ" : "れいわ", 1, "令和")],
            _ => [],
        };

    public static List<PronAndLexAccent> VerbalizeMonthNumber(uint month, PronType pronType)
    {
        Status.RetCheck(month >= 1);
        Status.RetCheck(month <= 12);
        return VerbalizeMonthNumberUnsafe(month, pronType);
    }

    /// <summary>Throws if <paramref name="month"/> is not in the [1, 12] interval.</summary>
    public static List<PronAndLexAccent> VerbalizeMonth(uint month, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxMonthWords);
        result.AddRange(VerbalizeMonthNumber(month, pronType));
        result.Add(MonthPron);
        return result;
    }

    /// <summary>Throws if <paramref name="day"/> is not in the [1, 31] interval.</summary>
    public static List<PronAndLexAccent> VerbalizeMonthDay(uint day, PronType pronType)
    {
        Status.RetCheck(day >= 1);
        Status.RetCheck(day <= 31);
        return VerbalizeMonthDayUnsafe(day, pronType);
    }

    /// <summary>
    /// Throws if <paramref name="month"/> is not in the [1, 12] interval or
    /// <paramref name="day"/> is not in the [1, 31] interval.
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeMonthAndDay(uint month, uint day, PronType pronType)
    {
        List<PronAndLexAccent> monthVerbalization = VerbalizeMonth(month, pronType);
        var result = new List<PronAndLexAccent>(MaxDayWords + MaxMonthWords);
        result.AddRange(monthVerbalization);
        result.AddRange(VerbalizeMonthDay(day, pronType));
        return result;
    }

    public static List<PronAndLexAccent> VerbalizeYear(uint year, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxYearWords);
        result.AddRange(JapaneseNumberVerbalization.VerbalizeCardinal(year, pronType));
        if (PronIs(result[^1], "よん"u8)) result[^1] = YearYo;
        result.Add(YearPron);
        return result;
    }

    private static List<PronAndLexAccent> VerbalizeRegnalEra(RegnalEra regnalEra, PronType pronType)
    {
        if (regnalEra == RegnalEra.NONE)
        {
            throw Status.InvalidArgument("Invalid regnal era.");
        }
        return VerbalizeRegnalEraUnsafe(regnalEra, pronType);
    }

    public static List<PronAndLexAccent> VerbalizeYearAndMonth(uint year, uint month, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxYearWords + MaxMonthWords);
        result.AddRange(VerbalizeYear(year, pronType));
        result.AddRange(VerbalizeMonth(month, pronType));
        return result;
    }

    /// <summary>
    /// Throws if <paramref name="month"/> is not in the [1, 12] interval or
    /// <paramref name="day"/> is not in the [1, 31] interval.
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeDate(uint year, uint month, uint day, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxDayWords + MaxMonthWords + MaxYearWords);
        result.AddRange(VerbalizeYear(year, pronType));
        result.AddRange(VerbalizeMonth(month, pronType));
        result.AddRange(VerbalizeMonthDay(day, pronType));
        return result;
    }

    public static RegnalEra ParseRegnalEraLatin(int regnalEra) => regnalEra switch
    {
        'm' or 'M' => RegnalEra.MEIJI,
        't' or 'T' => RegnalEra.TAISHO,
        's' or 'S' => RegnalEra.SHOWA,
        'h' or 'H' => RegnalEra.HEISEI,
        'r' or 'R' => RegnalEra.REIWA,
        _ => RegnalEra.NONE,
    };

    public static RegnalEra ParseRegnalEraJapanese(int regnalEra) => regnalEra switch
    {
        '明' => RegnalEra.MEIJI,
        '大' => RegnalEra.TAISHO,
        '昭' => RegnalEra.SHOWA,
        '平' => RegnalEra.HEISEI,
        '令' => RegnalEra.REIWA,
        _ => RegnalEra.NONE,
    };

    /// <summary>
    /// Throws if <paramref name="regnalEra"/> is invalid, <paramref name="month"/> is not in
    /// the [1, 12] interval or <paramref name="day"/> is not in the [1, 31] interval.
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeRegnalDate(RegnalEra regnalEra, uint year, uint month, uint day,
                                                             PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxDayWords + MaxMonthWords + MaxYearWords + MaxRegnalWords);
        result.AddRange(VerbalizeRegnalEra(regnalEra, pronType));
        result.AddRange(VerbalizeDate(year, month, day, pronType));
        return result;
    }
}
