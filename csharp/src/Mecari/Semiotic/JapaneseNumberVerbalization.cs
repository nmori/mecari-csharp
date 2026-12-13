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

// C# port of mecari/semiotic/japanese_number_verbalization.h/.cc.
//
// C++ `Digits` (InlinedVector<uint8_t>) is `List<byte>`, `DigitsSpan` is
// `ReadOnlySpan<byte>`. Verbalizations are `List<PronAndLexAccent>`.
// `absl::StatusOr` results throw `StatusException`; `TryX` variants return
// false (with the error message) for use on hot paths.

using Mecari.Deps.Abseil;
using Mecari.Internal;
using Subako.Nlp.Unicode;
using static Mecari.Semiotic.JapaneseNumberFactorization;
using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

public static class JapaneseNumberVerbalization
{
    public static readonly PronAndLexAccent Zero = P("ぜろ", 1, "ゼロ");
    public static readonly PronAndLexAccent ZeroMaru = P("まる", 0, "丸");
    public static readonly PronAndLexAccent ZeroRei = P("れー", 1, "零");
    public static readonly PronAndLexAccent ZeroReiReading = P("れい", 1, "零");

    public static readonly PronAndLexAccent TwoLong = P("にー", 1, "二");
    public static readonly PronAndLexAccent TwoShort = P("に", 1, "二");
    public static readonly PronAndLexAccent FiveLong = P("ごー", 1, "五");
    public static readonly PronAndLexAccent FiveShort = P("ご", 1, "五");

    public static readonly PronAndLexAccent SevenShichi = P("しち", 2, "七");
    public static readonly PronAndLexAccent Ten = P("じゅー", 1, "十");
    public static readonly PronAndLexAccent TenReading = P("じゅう", 1, "十");

    public static readonly PronAndLexAccent DotTenPron = P("てん", 0, "点");

    // Some of the supported quantities for Decimal verbalization:
    public static ReadOnlySpan<byte> QuantityHundred => "百"u8;
    public static ReadOnlySpan<byte> QuantityThousand => "千"u8;
    public static ReadOnlySpan<byte> QuantityMillion => "百万"u8;
    public static ReadOnlySpan<byte> QuantityBillion => "十億"u8;
    public static ReadOnlySpan<byte> QuantityTrillion => "兆"u8;

    private static readonly PronAndLexAccent Hundred = P("ひゃく", 2, "百");
    private static readonly PronAndLexAccent Thousand = P("せん", 1, "千");
    private static readonly PronAndLexAccent TenThousand = P("まん", 1, "万");
    private static readonly PronAndLexAccent HundredMillion = P("おく", 0, "億");
    private static readonly PronAndLexAccent Trillion = P("ちょー", 0, "兆");
    private static readonly PronAndLexAccent TrillionReading = P("ちょう", 0, "兆");
    private static readonly PronAndLexAccent TenQuadrillion = P("けー", 1, "京");
    private static readonly PronAndLexAccent TenQuadrillionReading = P("けい", 1, "京");

    private static readonly PronAndLexAccent[] Hundreds =
    [
        Hundred,
        P("にひゃく", 3, "二百"),
        P("さんびゃく", 1, "三百"),
        P("よんひゃく", 1, "四百"),
        P("ごひゃく", 3, "五百"),
        P("ろっぴゃく", 4, "六百"),
        P("ななひゃく", 2, "七百"),
        P("はっぴゃく", 4, "八百"),
        P("きゅーひゃく", 1, "九百"),
    ];

    private static readonly PronAndLexAccent[] HundredsReadings =
    [
        Hundred,
        P("にひゃく", 3, "二百"),
        P("さんびゃく", 1, "三百"),
        P("よんひゃく", 1, "四百"),
        P("ごひゃく", 3, "五百"),
        P("ろっぴゃく", 4, "六百"),
        P("ななひゃく", 2, "七百"),
        P("はっぴゃく", 4, "八百"),
        P("きゅうひゃく", 1, "九百"),
    ];

    private static readonly PronAndLexAccent[] HundredsSokuon =
    [
        P("ひゃっ", 2, "百"),
        P("にひゃっ", 2, "二百"),
        P("さんびゃっ", 1, "三百"),
        P("よんひゃっ", 1, "四百"),
        P("ごひゃっ", 3, "五百"),
        P("ろっぴゃっ", 4, "六百"),
        P("ななひゃっ", 2, "七百"),
        P("はっぴゃっ", 4, "八百"),
        P("きゅーひゃっ", 1, "九百"),
    ];

    private static readonly PronAndLexAccent[] HundredsSokuonReadings =
    [
        P("ひゃっ", 2, "百"),
        P("にひゃっ", 2, "二百"),
        P("さんびゃっ", 1, "三百"),
        P("よんひゃっ", 1, "四百"),
        P("ごひゃっ", 3, "五百"),
        P("ろっぴゃっ", 4, "六百"),
        P("ななひゃっ", 2, "七百"),
        P("はっぴゃっ", 4, "八百"),
        P("きゅうひゃっ", 1, "九百"),
    ];

    private static readonly PronAndLexAccent[] Thousands =
    [
        P("いっせん", 3, "一千"),
        P("にせん", 2, "二千"),
        P("さんぜん", 3, "三千"),
        P("よんせん", 3, "四千"),
        P("ごせん", 2, "五千"),
        P("ろくせん", 3, "六千"),
        P("ななせん", 3, "七千"),
        P("はっせん", 3, "八千"),
        P("きゅーせん", 3, "九千"),
    ];

    private static readonly PronAndLexAccent[] ThousandsReadings =
    [
        P("いっせん", 3, "一千"),
        P("にせん", 2, "二千"),
        P("さんぜん", 3, "三千"),
        P("よんせん", 3, "四千"),
        P("ごせん", 2, "五千"),
        P("ろくせん", 3, "六千"),
        P("ななせん", 3, "七千"),
        P("はっせん", 3, "八千"),
        P("きゅうせん", 3, "九千"),
    ];

    private static readonly PronAndLexAccent[] Trillions =
    [
        P("いっちょー", 0, "一兆"),
        P("にちょー", 1, "二兆"),
        P("さんちょー", 1, "三兆"),
        P("よんちょー", 1, "四兆"),
        P("ごちょー", 0, "五兆"),
        P("ろくちょー", 0, "六兆"),
        P("ななちょー", 2, "七兆"),
        P("はっちょー", 0, "八兆"),
        P("きゅーちょー", 0, "九兆"),
    ];

    private static readonly PronAndLexAccent[] TrillionsReadings =
    [
        P("いっちょう", 0, "一兆"),
        P("にちょう", 1, "二兆"),
        P("さんちょう", 1, "三兆"),
        P("よんちょう", 1, "四兆"),
        P("ごちょう", 0, "五兆"),
        P("ろくちょう", 0, "六兆"),
        P("ななちょう", 2, "七兆"),
        P("はっちょう", 0, "八兆"),
        P("きゅうちょう", 0, "九兆"),
    ];

    private static readonly PronAndLexAccent[] TenQuadrillions =
    [
        P("いっけー", 0, "一京"),
        P("にけー", 1, "二京"),
        P("さんけー", 1, "三京"),
        P("よんけー", 1, "四京"),
        P("ごけー", 0, "五京"),
        P("ろっけー", 0, "六京"),
        P("ななけー", 2, "七京"),
        P("はっけー", 0, "八京"),
        P("きゅーけー", 0, "九京"),
    ];

    private static readonly PronAndLexAccent[] TenQuadrillionsReadings =
    [
        P("いっけい", 0, "一京"),
        P("にけい", 1, "二京"),
        P("さんけい", 1, "三京"),
        P("よんけい", 1, "四京"),
        P("ごけい", 0, "五京"),
        P("ろっけい", 0, "六京"),
        P("ななけい", 2, "七京"),
        P("はっけい", 0, "八京"),
        P("きゅうけい", 0, "九京"),
    ];

    private static readonly PronAndLexAccent TenTrillion = P("じゅっちょー", 0, "十兆");
    private static readonly PronAndLexAccent TenTrillionReading = P("じゅっちょう", 0, "十兆");
    private static readonly PronAndLexAccent TenKei = P("じゅっけー", 0, "十京");
    private static readonly PronAndLexAccent TenKeiReading = P("じゅっけい", 0, "十京");

    private static ReadOnlySpan<byte> HundredKanji => "百"u8;
    private static ReadOnlySpan<byte> ThousandKanji => "千"u8;

    private static readonly PronAndLexAccent[] DigitsShort =
    [
        Zero,
        P("いち", 2, "一"),
        TwoShort,
        P("さん", 0, "三"),
        P("よん", 1, "四"),
        FiveShort,
        P("ろく", 2, "六"),
        P("なな", 1, "七"),
        P("はち", 2, "八"),
        P("きゅー", 1, "九"),
    ];

    private static readonly PronAndLexAccent[] DigitsShortReadings =
    [
        Zero,
        P("いち", 2, "一"),
        TwoShort,
        P("さん", 0, "三"),
        P("よん", 1, "四"),
        FiveShort,
        P("ろく", 2, "六"),
        P("なな", 1, "七"),
        P("はち", 2, "八"),
        P("きゅう", 1, "九"),
    ];

    // Same as `DigitsShort` but 2 and 5 vowels are lengthened.
    // Used for digit-by-digit verbalization.
    private static readonly PronAndLexAccent[] DigitsLong =
    [
        Zero, DigitsShort[1], TwoLong, DigitsShort[3], DigitsShort[4],
        FiveLong, DigitsShort[6], DigitsShort[7], DigitsShort[8], DigitsShort[9],
    ];

    private static readonly PronAndLexAccent[] DigitsLongReadings =
    [
        Zero, DigitsShortReadings[1], TwoLong, DigitsShortReadings[3],
        DigitsShortReadings[4], FiveLong, DigitsShortReadings[6],
        DigitsShortReadings[7], DigitsShortReadings[8], DigitsShortReadings[9],
    ];

    private static readonly PronAndLexAccent[] EngrishDigits =
    [
        Zero,
        P("わん", 1, "ワン"),
        P("つー", 1, "ツー"),
        P("すりー", 2, "スリー"),
        P("ふぉー", 1, "フォー"),
        P("ふぁいぶ", 1, "ファイブ"),
        P("しっくす", 1, "シックス"),
        P("せぶん", 1, "セブン"),
        P("えいと", 1, "エイト"),
        P("ないん", 1, "ナイン"),
    ];

    private static PronAndLexAccent? GetPowerPron(int power, PronType pronType) => power switch
    {
        1 => pronType != PronType.Readings ? Ten : TenReading,
        2 => Hundred,
        3 => Thousand,
        4 => TenThousand,
        8 => HundredMillion,
        12 => pronType != PronType.Readings ? Trillion : TrillionReading,
        16 => pronType == PronType.Prons ? TenQuadrillion : TenQuadrillionReading,
        _ => null,
    };

    // Returns false if this digit produces empty verbalization.
    private static bool VerbalizeFactor(ReadOnlySpan<byte> digits, int digitI, int factorIndex,
                                        int prevNonzeroFactor, int prevNonzeroDigit, PronType pronType,
                                        List<PronAndLexAccent> result)
    {
        int digit = digits[digitI];
        int factor = DigitFactorization[factorIndex];

        // Zero-skipping logic. Valid for Japanese and Korean but not Chinese.
        if (digit == 0 && (factor <= 3 || prevNonzeroFactor >= 4))
        {
            return false;
        }

        // Special cases for 2, 3, 12, and 16 followed by the general case.
        if (factor == 2)
        {
            result.Add(pronType != PronType.Readings ? Hundreds[digit - 1] : HundredsReadings[digit - 1]);
        }
        else if (factor == 3)
        {
            // Verbalize 1 as いっせん only if the next 3 digits are 0.
            if (digit == 1 && (digits.Length <= digitI + 4 ||
                               !(digits[digitI + 1] == 0 && digits[digitI + 2] == 0 &&
                                 digits[digitI + 3] == 0)))
            {
                result.Add(Thousand);  // Use せん instead of いっせん.
            }
            else
            {
                result.Add(pronType != PronType.Readings ? Thousands[digit - 1] : ThousandsReadings[digit - 1]);
            }
        }
        else if (factor == 12)
        {
            if (digit == 0)
            {
                if (prevNonzeroFactor == 1)
                {
                    result[^1] = pronType != PronType.Readings ? TenTrillion : TenTrillionReading;
                }
                else
                {
                    result.Add(pronType != PronType.Readings ? Trillion : TrillionReading);
                }
            }
            else
            {
                result.Add(pronType != PronType.Readings ? Trillions[digit - 1] : TrillionsReadings[digit - 1]);
            }
        }
        else if (factor == 16)
        {
            if (digit == 0)
            {
                if (prevNonzeroFactor == 1)
                {
                    result[^1] = pronType == PronType.Prons ? TenKei : TenKeiReading;
                }
                else
                {
                    if (prevNonzeroFactor == 2)
                    {
                        result[^1] = pronType != PronType.Readings
                            ? HundredsSokuon[prevNonzeroDigit - 1]
                            : HundredsSokuonReadings[prevNonzeroDigit - 1];
                    }
                    result.Add(pronType == PronType.Prons ? TenQuadrillion : TenQuadrillionReading);
                }
            }
            else
            {
                result.Add(pronType == PronType.Prons
                    ? TenQuadrillions[digit - 1]
                    : TenQuadrillionsReadings[digit - 1]);
            }
        }
        else
        {
            if (digit != 0 && !(digit == 1 && factor == 1 /* factor 2 already handled above */))
            {
                result.Add(pronType == PronType.Prons ? DigitsShort[digit] : DigitsShortReadings[digit]);
            }
            if (factor != 0) result.Add(GetPowerPron(factor, pronType)!.Value);
        }
        return true;
    }

    // Multiplies a number by 10. As a result, `fracPart` may become empty.
    private static void MultiplyBy10(List<byte> intPart, List<byte> fracPart)
    {
        if (fracPart.Count == 0)
        {
            if (!IsEmptyOrAllZero(intPart.AsDigitsSpan())) intPart.Add(0);
        }
        else
        {
            if (!(IsEmptyOrAllZero(intPart.AsDigitsSpan()) && fracPart[0] == 0))
                intPart.Add(fracPart[0]);
            fracPart.RemoveAt(0);
        }
    }

    private static void MultiplyBy100(List<byte> intPart, List<byte> fracPart)
    {
        MultiplyBy10(intPart, fracPart);
        MultiplyBy10(intPart, fracPart);
    }

    private static void MultiplyBy1000(List<byte> intPart, List<byte> fracPart)
    {
        MultiplyBy100(intPart, fracPart);
        MultiplyBy10(intPart, fracPart);
    }

    // Returns the number of zeroes in the decimal representation of quantity.
    // Fails if quantity is not a power of 10 represented as kanji.
    private static uint QuantityLog10(ReadOnlySpan<byte> quantity)
    {
        uint totalPower = 0;
        int prevPower = -1;
        ReadOnlySpan<byte> remaining = quantity;
        while (!remaining.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(remaining, out int codePointLen);
            remaining = remaining[codePointLen..];
            int power = ToKanjiPower(codePoint);
            if (power == -1 || power <= prevPower)
            {
                throw Status.InvalidArgument($"Invalid quantity: {AbslStrings.CHexEscape(quantity, utf8Safe: true)}");
            }
            prevPower = power;
            totalPower += (uint)power;
        }
        return totalPower;
    }

    private static void MultiplyByQuantity(ReadOnlySpan<byte> quantity, List<byte> digits)
    {
        if (IsEmptyOrAllZero(digits.AsDigitsSpan()))
        {
            if (digits.Count == 0) digits.Add(0);
            return;
        }
        uint powerOf10 = QuantityLog10(quantity);
        for (uint i = 0; i < powerOf10; ++i) digits.Add(0);
    }

    // Process some quantities to better fit East Asian number factorization.
    private static void NormalizeQuantity(List<byte> intPart, List<byte> fracPart, ref ReadOnlySpan<byte> quantity)
    {
        if (quantity.SequenceEqual("百万"u8))
        {  // 10^6 => 10^4
            MultiplyBy100(intPart, fracPart);
            quantity = "万"u8;
        }
        else if (quantity.SequenceEqual("千万"u8))
        {  // 10^7 => 10^4
            MultiplyBy1000(intPart, fracPart);
            quantity = "万"u8;
        }
        else if (quantity.SequenceEqual("十億"u8))
        {  // 10^9 => 10^8
            MultiplyBy10(intPart, fracPart);
            quantity = "億"u8;
        }
        else
        {
            return;
        }
        if (IsEmptyOrAllZero(intPart.AsDigitsSpan()))
        {
            intPart.Clear();
            intPart.Add(0);
        }
        if (IsEmptyOrAllZero(fracPart.AsDigitsSpan())) fracPart.Clear();
    }

    /// <summary>Returns true if the digits are empty or all 0.</summary>
    public static bool IsEmptyOrAllZero(ReadOnlySpan<byte> digits)
    {
        foreach (byte d in digits)
        {
            if (d != 0) return false;
        }
        return true;
    }

    /// <summary>Removes trailing zeros, e.g. {1, 0, 0} => {1}.</summary>
    public static ReadOnlySpan<byte> RemoveZeroesTail(ReadOnlySpan<byte> digits)
    {
        while (digits.Length > 1 && digits[^1] == 0) digits = digits[..^1];
        return digits;
    }

    /// <summary>Removes leading zeros, e.g. {0, 0, 1} => {1}.</summary>
    public static ReadOnlySpan<byte> RemoveLeadingZeroes(ReadOnlySpan<byte> digits)
    {
        while (digits.Length > 1 && digits[0] == 0) digits = digits[1..];
        return digits;
    }

    /// <summary>2 -> {に, 1}</summary>
    public static PronAndLexAccent GetNativeDigitPron(int digit, PronType pronType) =>
        pronType != PronType.Readings ? DigitsShort[digit] : DigitsShortReadings[digit];

    /// <summary>2 -> {にー, 1}</summary>
    public static PronAndLexAccent GetNativeDigitPronLong(int digit, PronType pronType) =>
        pronType != PronType.Readings ? DigitsLong[digit] : DigitsLongReadings[digit];

    /// <summary>2 -> {ふぁいぶ, 0}</summary>
    public static PronAndLexAccent GetEnglishDigitPron(int digit) => EngrishDigits[digit];

    /// <summary>
    /// {7, 6} -> {{なな, 1}, {じゅー, 1}, {ろく, 2}}
    /// If <paramref name="zeroRei"/> is false, 0 is verbalized as ぜろ, otherwise れー.
    /// Fails only if the number is greater than the maximum supported cardinal.
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeCardinalFromDigits(ReadOnlySpan<byte> digits, bool zeroRei,
                                                                     PronType pronType)
    {
        if (digits.Length > MaxCardinalDigits)
        {
            throw Status.InvalidArgument(
                $"Number too big (more than {MaxCardinalDigits} digits): {DigitsExtensions.DigitsToString(digits)}");
        }
        return UnsafeVerbalizeCardinalFromDigits(digits, zeroRei, pronType);
    }

    /// <summary>
    /// {7, 6} -> {{なな, 1}, {じゅー, 1}, {ろく, 2}}
    /// The number must be less than or equal to the maximum supported cardinal.
    /// </summary>
    public static List<PronAndLexAccent> UnsafeVerbalizeCardinalFromDigits(ReadOnlySpan<byte> digits, bool zeroRei,
                                                                           PronType pronType)
    {
        var result = new List<PronAndLexAccent>(MaxCardinalDigits);
        if (digits.Length == 1 && digits[0] == 0)
        {
            result.Add(zeroRei ? (pronType == PronType.Prons ? ZeroRei : ZeroReiReading) : Zero);
            return result;
        }
        int factorIndex = MaxCardinalDigits - digits.Length;
        int prevFactor = -1;
        int prevDigit = -1;
        for (int i = 0; i < digits.Length; ++i)
        {
            if (VerbalizeFactor(digits, i, factorIndex++, prevFactor, prevDigit, pronType, result))
            {
                prevFactor = DigitFactorization[factorIndex - 1];
                prevDigit = digits[i];
            }
        }
        return result;
    }

    /// <summary>3,005 -> {3, 0, 0, 0, 5}</summary>
    public static List<byte> ParseArabicCardinal(ReadOnlySpan<byte> input) =>
        TryParseArabicCardinal(input, out List<byte> digits, out string? error)
            ? digits
            : throw Status.InvalidArgument(error!);

    public static bool TryParseArabicCardinal(ReadOnlySpan<byte> input, out List<byte> digits, out string? error)
    {
        digits = new List<byte>(MaxCardinalDigits);
        error = null;
        if (input.IsEmpty)
        {
            error = "Empty input";
            return false;
        }
        ReadOnlySpan<byte> remaining = input;
        int codePointLen;
        {
            int first = Utf8Decode.DecodeUtf8(remaining, out codePointLen);
            remaining = remaining[codePointLen..];

            int digit = ToArabicDigit(first);
            if (digit == 0 && !remaining.IsEmpty)
            {
                error = $"Number starts with 0: {Str(input)}";
                return false;
            }
            if (digit == -1)
            {
                error = $"Number does not start with a digit: {Str(input)}";
                return false;
            }
            digits.Add((byte)digit);
        }
        while (!remaining.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(remaining, out codePointLen);
            remaining = remaining[codePointLen..];

            if (IsDigitGroupSeparator(codePoint)) continue;
            int digit = ToArabicDigit(codePoint);
            if (digit == -1)
            {
                error = $"Unexpected [{Str(Utf8Encode.UnsafeEncodeUtf8(codePoint))}] in: {Str(input)}";
                return false;
            }
            if (digits.Count == MaxCardinalDigits)
            {
                error = $"Number too big (more than {MaxCardinalDigits} digits): {Str(input)}";
                return false;
            }
            digits.Add((byte)digit);
        }
        return true;
    }

    /// <summary>
    /// 76 -> {{なな, 1}, {じゅー, 1}, {ろく, 2}}
    /// Internal commas are allowed (, and 、).
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeArabicCardinal(ReadOnlySpan<byte> input, PronType pronType)
    {
        List<byte> digits = ParseArabicCardinal(input);
        return UnsafeVerbalizeCardinalFromDigits(digits.AsDigitsSpan(), zeroRei: false, pronType);
    }

    /// <summary>3万5 -> {3, 0, 0, 0, 5}</summary>
    public static List<byte> ParseMixedKanjiCardinal(ReadOnlySpan<byte> input) =>
        TryParseMixedKanjiCardinal(input, out List<byte> digits, out string? error)
            ? digits
            : throw Status.InvalidArgument(error!);

    public static bool TryParseMixedKanjiCardinal(ReadOnlySpan<byte> input, out List<byte> digits,
                                                  out string? error)
    {
        digits = new List<byte>(MaxCardinalDigits);
        error = null;
        if (input.IsEmpty)
        {
            error = "Empty input";
            return false;
        }
        int first = Utf8Decode.DecodeUtf8(input, out int codePointLen);

        if (ToDigitArabicOrKanji(first) == 0)
        {
            if (codePointLen != input.Length)
            {
                error = $"Number starts with 0: {Str(input)}";
                return false;
            }
            digits.Add(0);
            return true;
        }

        int factorIndex = MaxCardinalDigits;
        ReadOnlySpan<byte> remaining = input;
        int kanjiPower = -1;
        while (!remaining.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(Utf8Decode.UnsafeLastUtf8CodePointSlice(remaining),
                                                   out codePointLen);
            remaining = remaining[..^codePointLen];

            if (IsDigitGroupSeparator(codePoint)) continue;
            int digit = ToDigitArabicOrKanji(codePoint);
            if (digit != -1)
            {
                if (kanjiPower != -1)
                {
                    digits[^1] = (byte)digit;
                    kanjiPower = -1;
                }
                else
                {
                    if (factorIndex == 0)
                    {
                        error = $"Number too big for cardinal verbalization: {Str(input)}";
                        return false;
                    }
                    digits.Add((byte)digit);
                    --factorIndex;
                }
            }
            else
            {
                int prevKanjiPower = kanjiPower;
                kanjiPower = ToKanjiPower(codePoint);
                if (kanjiPower == -1)
                {
                    error = $"Unsupported code point [{Str(Utf8Encode.UnsafeEncodeUtf8(codePoint))}] in {Str(input)}";
                    return false;
                }
                if (prevKanjiPower != -1 && prevKanjiPower < 4)
                {
                    digits[^1] = 1;
                }

                bool powerAllowed = false;
                for (int i = factorIndex; i > 0; --i)
                {
                    digits.Add(0);
                    --factorIndex;
                    if (DigitFactorization[i - 1] == kanjiPower)
                    {
                        powerAllowed = true;
                        break;
                    }
                }
                if (!powerAllowed)
                {
                    error = $"Power {kanjiPower}({Str(Utf8Encode.UnsafeEncodeUtf8(codePoint))}) in invalid position: {Str(input)}";
                    return false;
                }
            }
        }

        if (kanjiPower > 3)
        {
            error = $"A number cannot start with a kanji power >3: {Str(input)}";
            return false;
        }
        if (digits.Count == 0)
        {
            error = $"Empty number: [{Str(input)}]";
            return false;
        }

        digits.Reverse();
        if (digits[0] == 0) digits[0] = 1;
        return true;
    }

    /// <summary>
    /// 3万 -> {{さん, 1}, {まん, 0}}
    /// Internal commas are allowed (, and 、).
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeMixedKanjiCardinal(ReadOnlySpan<byte> input, PronType pronType)
    {
        List<byte> digits = ParseMixedKanjiCardinal(input);
        return UnsafeVerbalizeCardinalFromDigits(digits.AsDigitsSpan(), zeroRei: false, pronType);
    }

    /// <summary>
    /// 4.9 -> {{よん, 1}, {てん, 0}, {きゅー, 1}}
    /// Integer part may be empty. Fractional part and a dot (.) are required.
    /// Internal commas are allowed in the integer part only (, and 、).
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeArabicDecimal(ReadOnlySpan<byte> number, ReadOnlySpan<byte> quantity,
                                                                bool omitNilFracPart,
                                                                bool omitTrailingFracPartZeroes, PronType pronType)
    {
        int dotPos = number.IndexOf((byte)'.');
        const int dotSize = 1;
        if (dotPos == -1 || dotPos == number.Length - dotSize)
        {
            throw Status.InvalidArgument($"Decimal is missing fractional part: {Str(number)}");
        }
        return VerbalizeArabicDecimal(number[..dotPos], number[(dotPos + dotSize)..], quantity, omitNilFracPart,
                                      omitTrailingFracPartZeroes, pronType);
    }

    /// <summary>
    /// 3万.9 -> {{さん, 1}, {まん, 0}, {てん, 0}, {きゅー, 1}}
    /// Integer part may be empty. Fractional part and a dot (. or ・) are required.
    /// Internal commas are allowed in the integer part only (, and 、).
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeMixedKanjiDecimal(ReadOnlySpan<byte> number,
                                                                    ReadOnlySpan<byte> quantity,
                                                                    bool omitNilFracPart,
                                                                    bool omitTrailingFracPartZeroes,
                                                                    PronType pronType)
    {
        int dotPos = number.IndexOf((byte)'.');
        int dotSize = 1;
        if (dotPos == -1)
        {
            dotPos = number.IndexOf("・"u8);
            dotSize = 3;
        }
        if (dotPos == -1 || dotPos == number.Length - dotSize)
        {
            throw Status.InvalidArgument($"Decimal is missing fractional part: {Str(number)}");
        }
        return VerbalizeMixedKanjiDecimal(number[..dotPos], number[(dotPos + dotSize)..], quantity,
                                          omitNilFracPart, omitTrailingFracPartZeroes, pronType);
    }

    /// <summary>
    /// "3万", "9" -> {{さん, 1}, {まん, 0}, {てん, 0}, {きゅー, 1}}
    /// Integer part and quantity may be empty. Fractional part is required.
    /// Internal commas are allowed in the integer part only (, and 、).
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeMixedKanjiDecimal(ReadOnlySpan<byte> intPart,
                                                                    ReadOnlySpan<byte> fracPart,
                                                                    ReadOnlySpan<byte> quantity,
                                                                    bool omitNilFracPart,
                                                                    bool omitTrailingFracPartZeroes,
                                                                    PronType pronType)
    {
        List<byte> intDigits = ParseMixedKanjiCardinal(intPart);
        List<byte> fracDigits = ParseDecimalFractionalPart(fracPart, ToDigitArabicOrKanji);
        return VerbalizeDecimalFromDigits(intDigits.AsDigitsSpan(), fracDigits.AsDigitsSpan(), quantity,
                                          omitNilFracPart, omitTrailingFracPartZeroes, pronType);
    }

    /// <summary>
    /// "4", "9" -> {{よん, 1}, {てん, 0}, {きゅー, 1}}
    /// Integer part and quantity may be empty. Fractional part is required.
    /// Internal commas are allowed in the integer part only (, and 、).
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeArabicDecimal(ReadOnlySpan<byte> intPart,
                                                                ReadOnlySpan<byte> fracPart,
                                                                ReadOnlySpan<byte> quantity, bool omitNilFracPart,
                                                                bool omitTrailingFracPartZeroes, PronType pronType)
    {
        List<byte> intDigits = ParseArabicCardinal(intPart);
        List<byte> fracDigits = ParseDecimalFractionalPart(fracPart, ToArabicDigit);
        return VerbalizeDecimalFromDigits(intDigits.AsDigitsSpan(), fracDigits.AsDigitsSpan(), quantity,
                                          omitNilFracPart, omitTrailingFracPartZeroes, pronType);
    }

    /// <summary>
    /// Arguments:
    ///   <paramref name="quantity"/>: The "unit" specified as a Kanji number, e.g. 十億.
    ///   <paramref name="omitNilFracPart"/>: If the fractional part is zero or empty, it is
    ///     omitted.
    ///   <paramref name="omitTrailingFracPartZeroes"/>: Trailing zeroes are omitted.
    ///      The last trailing zero is only omitted if <paramref name="omitNilFracPart"/> is also
    ///      true.
    /// Example:
    ///    4.9 -> {{よん, 1}, {てん, 0}, {きゅー, 1}}
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeDecimalFromDigits(ReadOnlySpan<byte> intPartView,
                                                                    ReadOnlySpan<byte> fracPartView,
                                                                    ReadOnlySpan<byte> quantity,
                                                                    bool omitNilFracPart,
                                                                    bool omitTrailingFracPartZeroes,
                                                                    PronType pronType)
    {
        var intPart = new List<byte>(intPartView.Length + MaxCardinalDigits);
        intPart.AddRange(intPartView);
        var fracPart = new List<byte>(fracPartView.Length);
        fracPart.AddRange(fracPartView);
        NormalizeQuantity(intPart, fracPart, ref quantity);
        List<PronAndLexAccent> result;

        bool hasFracDigits = omitNilFracPart ? !IsEmptyOrAllZero(fracPart.AsDigitsSpan()) : fracPart.Count != 0;
        if (!hasFracDigits)
        {
            if (!quantity.IsEmpty) MultiplyByQuantity(quantity, intPart);
            return VerbalizeCardinalFromDigits(intPart.AsDigitsSpan(), zeroRei: false, pronType);
        }

        bool useZeroRei = IsEmptyOrAllZero(intPart.AsDigitsSpan());
        if (useZeroRei)
        {
            result = new List<PronAndLexAccent>(MaxCardinalDigits);
            result.Add(pronType == PronType.Prons ? ZeroRei : ZeroReiReading);
        }
        else
        {
            result = VerbalizeCardinalFromDigits(intPart.AsDigitsSpan(), zeroRei: false, pronType);
            PronAndLexAccent last = result[^1];
            // Apply 10 and 1/8 sandhi, and 2/5 elongation before the dot.
            if (PronIs(last, "いち"u8))
            {
                last = last with { Pron = U8("いっ") };
            }
            else if (PronIs(last, "はち"u8))
            {
                last = last with { Pron = U8("はっ") };
            }
            else if (PronIs(last, (pronType != PronType.Readings ? Ten.Pron : TenReading.Pron).Span))
            {
                last = last with { Pron = U8("じゅっ") };
            }
            else if (PronIs(last, "に"u8))
            {
                last = TwoLong;
            }
            else if (PronIs(last, "ご"u8))
            {
                last = FiveLong;
            }
            result[^1] = last;
        }

        result.Add(DotTenPron);

        ReadOnlySpan<byte> digits = omitTrailingFracPartZeroes
            ? RemoveZeroesTail(fracPart.AsDigitsSpan())
            : fracPart.AsDigitsSpan();

        foreach (byte digit in digits)
        {
            if (digit == 0 && useZeroRei)
            {
                result.Add(pronType == PronType.Prons ? ZeroRei : ZeroReiReading);
            }
            else
            {
                result.Add(pronType == PronType.Prons ? DigitsLong[digit] : DigitsLongReadings[digit]);
            }
        }

        // Use short digit pron in the fractional part if there is only one digit.
        if (digits.Length == 1 && digits[0] != 0)
        {
            result[^1] = pronType == PronType.Prons ? DigitsShort[digits[0]] : DigitsShortReadings[digits[0]];
        }
        int lastDigit = digits.IsEmpty ? 0 : digits[^1];

        if (!quantity.IsEmpty)
        {
            // Sandhi between last fractional digit and the quantity:
            if (lastDigit == 2 || lastDigit == 5)
            {
                result[^1] = pronType == PronType.Prons ? DigitsShort[lastDigit] : DigitsShortReadings[lastDigit];
            }
            else if (quantity.StartsWith(HundredKanji) && (lastDigit == 3 || lastDigit == 6 || lastDigit == 8))
            {
                result[^1] = pronType == PronType.Prons ? Hundreds[lastDigit - 1] : HundredsReadings[lastDigit - 1];
                quantity = quantity[HundredKanji.Length..];
            }
            else if (quantity.StartsWith(ThousandKanji))
            {
                if (lastDigit == 0)
                {
                    result[^1] = Zero;
                }
                else if (lastDigit == 1)
                {
                    result[^1] = Thousands[0];
                    quantity = quantity[ThousandKanji.Length..];
                }
                else if (lastDigit == 3 || lastDigit == 8)
                {
                    result[^1] = pronType == PronType.Prons
                        ? Thousands[lastDigit - 1]
                        : ThousandsReadings[lastDigit - 1];
                    quantity = quantity[ThousandKanji.Length..];
                }
            }
            while (!quantity.IsEmpty)
            {
                int codePoint = Utf8Decode.DecodeUtf8(quantity, out int codePointLen);
                int power = ToKanjiPower(codePoint);
                if (power == -1)
                {
                    throw Status.InvalidArgument($"Not a decimal quantity kanji: {Str(quantity[..codePointLen])}");
                }
                result.Add(GetPowerPron(power, pronType)!.Value);
                quantity = quantity[codePointLen..];
            }
        }
        return result;
    }

    /// <summary>
    /// 76 -> {{なな, 1}, {じゅー, 1}, {ろく, 2}}
    /// Fails only if the number is greater than the maximum supported cardinal.
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeCardinal(uint num, PronType pronType)
    {
        Span<byte> buffer = stackalloc byte[10];
        int n = 0;
        do
        {
            buffer[n++] = (byte)(num % 10);
        } while ((num /= 10) != 0);
        Span<byte> digits = buffer[..n];
        digits.Reverse();
        return VerbalizeCardinalFromDigits(digits, zeroRei: false, pronType);
    }

    /// <summary>C++ template <c>ParseDecimalFractionalPart</c>.</summary>
    public static List<byte> ParseDecimalFractionalPart(ReadOnlySpan<byte> input, Func<int, int> parseDigit) =>
        TryParseDecimalFractionalPart(input, parseDigit, out List<byte> digits, out string? error)
            ? digits
            : throw Status.InvalidArgument(error!);

    public static bool TryParseDecimalFractionalPart(ReadOnlySpan<byte> input, Func<int, int> parseDigit,
                                                     out List<byte> result, out string? error)
    {
        result = new List<byte>(Math.Max(input.Length, 4));
        error = null;
        ReadOnlySpan<byte> remainingFrac = input;
        while (!remainingFrac.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(remainingFrac, out int codePointLen);
            remainingFrac = remainingFrac[codePointLen..];

            int digit = parseDigit(codePoint);
            if (digit == -1)
            {
                error = $"Non-digit [{Str(Utf8Encode.UnsafeEncodeUtf8(codePoint))}] in fractional part";
                return false;
            }
            result.Add((byte)digit);
        }
        return true;
    }
}
