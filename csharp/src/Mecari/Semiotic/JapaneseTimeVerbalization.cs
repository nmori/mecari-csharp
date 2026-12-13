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

// C# port of mecari/semiotic/japanese_time_verbalization.h/.cc.

using Mecari.Deps.Abseil;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

#pragma warning disable CA1707 // Identifiers should not contain underscores (kept as in C++).
public enum TimeVerbalizationStyle
{
    TWENTY_FOUR = 0,
    TWELVE = 1,
}
#pragma warning restore CA1707

public static class JapaneseTimeVerbalization
{
    public static readonly PronAndLexAccent PeriodAM = P("ごぜん", 1, "午前");
    public static readonly PronAndLexAccent PeriodPM = P("ごご", 1, "午後");

    /// <summary>The maximum hour supported by Japanese time verbalization.</summary>
    public const int MaxTimeHour = 32;

    public const int TimeVerbalizationInlineParts = 11;

    private static readonly PronAndLexAccent HalfPron = P("はん", 1, "半");
    private static readonly PronAndLexAccent HoursYo = P("よ", 0, "四");
    private static readonly PronAndLexAccent HoursKu = P("く", 0, "九");
    private static readonly PronAndLexAccent HoursJi = P("じ", 0, "時");
    private static readonly PronAndLexAccent Fun = P("ふん", 0, "分");
    private static readonly PronAndLexAccent Pun = P("ぷん", 0, "分");
    private static readonly PronAndLexAccent Jutt = P("じゅっ", 0, "十");
    private static readonly PronAndLexAccent Itt = P("いっ", 1, "一");
    private static readonly PronAndLexAccent Rott = P("ろっ", 1, "六");
    private static readonly PronAndLexAccent Hatt = P("はっ", 1, "八");
    private static readonly PronAndLexAccent Byo = P("びょー", 1, "秒");
    private static readonly PronAndLexAccent ByoReading = P("びょう", 1, "秒");

    private static List<PronAndLexAccent> VerbalizeHoursNum(uint hours, PronType pronType)
    {
        if (hours == 0) return [pronType == PronType.Prons ? ZeroRei : ZeroReiReading];
        List<PronAndLexAccent> verbalization = VerbalizeCardinal(hours, pronType);
        switch (hours % 10)
        {
            case 4:
                verbalization[^1] = HoursYo;
                break;
            case 7:
                verbalization[^1] = SevenShichi;
                break;
            case 9:
                verbalization[^1] = HoursKu;
                break;
        }
        return verbalization;
    }

    /// <summary>
    /// Verbalize hours. Example:
    ///   VerbalizeHours(24) => {{"に", 0}, {"じゅー", 0}, {"よ", 1}, {じ, 0}};
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeHours(uint hours, PronType pronType)
    {
        List<PronAndLexAccent> result = VerbalizeHoursNum(hours, pronType);
        result.Add(HoursJi);
        return result;
    }

    /// <summary>
    /// Verbalize minutes.
    ///
    /// <paramref name="minutes"/> must be in the [0, 60] range, otherwise the result is undefined.
    ///
    /// Example:
    ///   VerbalizeMinutes(3) => {{"さん", 0}, {"じゅっ", 0}, {"ぷん", 0}};
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeMinutes0To60(uint minutes, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(4);
        if (minutes == 0) return [pronType == PronType.Prons ? ZeroRei : ZeroReiReading, Fun];
        int firstDigit = (int)(minutes / 10);
        int lastDigit = (int)(minutes % 10);
        if (minutes >= 10)
        {
            if (firstDigit != 1)
            {
                result.Add(GetNativeDigitPron(firstDigit, pronType));
            }
            if (lastDigit == 0)
            {
                result.Add(Jutt);
                result.Add(Pun);
                return result;
            }
            else
            {
                result.Add(pronType != PronType.Readings ? Ten : TenReading);
            }
        }
        switch (lastDigit)
        {
            case 1:
                result.Add(Itt);
                result.Add(Pun);
                break;
            case 3:
            case 4:
                result.Add(GetNativeDigitPron(lastDigit, pronType));
                result.Add(Pun);
                break;
            case 6:
                result.Add(Rott);
                result.Add(Pun);
                break;
            case 8:
                result.Add(Hatt);
                result.Add(Pun);
                break;
            default:
                result.Add(GetNativeDigitPron(lastDigit, pronType));
                result.Add(Fun);
                break;
        }
        return result;
    }

    /// <summary>
    /// <paramref name="hours"/> range [0, MaxTimeHour].
    /// <paramref name="minutes"/> range [0, 60].
    /// <paramref name="seconds"/> range [0, 60].
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeTime(int hours, int minutes, int? seconds = null,
                                                       TimeVerbalizationStyle style =
                                                           TimeVerbalizationStyle.TWENTY_FOUR,
                                                       PronType pronType = PronType.Prons)
    {
        if (hours < 0 || hours > MaxTimeHour)
        {
            throw Status.InvalidArgument($"`hours` must be in [0, 32], got {hours}");
        }
        if (minutes < 0 || minutes > 60)
        {
            throw Status.InvalidArgument($"`minutes` must be in [0, 60], got {minutes}");
        }
        if (seconds.HasValue && (seconds.Value < 0 || seconds.Value > 60))
        {
            throw Status.InvalidArgument($"`seconds` must be in [0, 60], got {seconds.Value}");
        }

        var result = new List<PronAndLexAccent>(TimeVerbalizationInlineParts);

        if (style == TimeVerbalizationStyle.TWELVE)
        {
            hours %= 24;
            result.Add(hours < 13 ? PeriodAM : PeriodPM);
            if (hours == 0)
            {
                hours = 12;
            }
            else if (hours > 12)
            {
                hours -= 12;
            }
        }

        result.AddRange(VerbalizeHours((uint)hours, pronType));
        if (minutes > 0)
        {
            result.AddRange(VerbalizeMinutes0To60((uint)minutes, pronType));
        }

        if (seconds.HasValue)
        {
            result.AddRange(VerbalizeCardinal((uint)seconds.Value, pronType));
            result.Add(pronType != PronType.Readings ? Byo : ByoReading);
        }
        return result;
    }

    /// <summary>Verbalize time zone, such as GMT+11.</summary>
    public static List<PronAndLexAccent> VerbalizeUtcOffset(in TimeZoneData.UtcOffset utcOffset, PronType pronType)
    {
        var result = new List<PronAndLexAccent>(6);
        result.Add(utcOffset.Positive ? JapaneseAsciiVerbalization.PlusPron : JapaneseAsciiVerbalization.MinusPron);

        bool verbalizeMinutes = utcOffset.UtcMinute.HasValue && utcOffset.UtcMinute.Value != 0;
        if (verbalizeMinutes)
        {
            result.AddRange(VerbalizeHours(utcOffset.UtcHour, pronType));
            if (utcOffset.UtcMinute == 30)
            {
                result.Add(HalfPron);
            }
            else if (utcOffset.UtcMinute!.Value < 60)
            {
                result.AddRange(VerbalizeMinutes0To60(utcOffset.UtcMinute.Value, pronType));
            }
        }
        else
        {
            result.AddRange(VerbalizeCardinal(utcOffset.UtcHour, pronType));
        }

        return result;
    }
}
