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

// C# port of mecari/semiotic/japanese_semiotic_type.h.

using Mecari.Deps.Abseil;
using TokenSemioticType = Mecari.Token.Types.SemioticType;

namespace Mecari.Semiotic;

/// <summary>Member names are kept verbatim from C++.</summary>
#pragma warning disable CA1707 // Identifiers should not contain underscores (kept as in C++).
public enum JapaneseSemioticType : byte
{
    NONE = 0,

    // An integer, using Arabic numbers, Kanji, or both, e.g. 3万.
    INTEGER = 1,

    // A decimal number, possibly with a quantity, e.g. 3.9万.
    DECIMAL = 2,

    // Digit sequence where 0 is verbalized as ぜろ.
    DIGITS = 3,

    // Digit sequence where 0 is verbalized as れー.
    DIGITS_ZERO_REI = 4,

    // Digit sequence where 0 is verbalized as まる.
    DIGITS_ZERO_MARU = 5,

    // Digit sequence where digits are verbalized in "Engrish", e.g.
    // 5 is verbalized as ふぁいぶ.
    DIGITS_EN = 6,

    // Fraction, such as 2/3 or 1⅔.
    // Example verbalization for "2 4/9": に と きゅー ぶん の よん.
    FRACTION = 7,

    // Time of day, verbalized as 24h.
    TIME_OF_DAY_24 = 8,

    // Time of day, verbalized as 12h with PM/AM (ごご/ごぜん).
    TIME_OF_DAY_12 = 9,

    // Various date formats:
    DATE_DM = 10,
    DATE_MD = 11,
    DATE_MY = 12,
    DATE_YM = 13,
    DATE_YMD = 14,
    DATE_DMY = 15,
    DATE_MDY = 16,
    DATE_RYMD = 17,

    // Integer ratio, such as 16:9.
    RATIO = 18,

    // Monetary amounts, such as $300.
    MONEY = 19,                          // four dollars and two cents
    MONEY_AS_DECIMAL = 20,               // four point zero two dollars
    MONEY_WITH_COUNTRY = 21,             // four US dollars and two cents
    MONEY_WITH_COUNTRY_AS_DECIMAL = 22,  // four point zero two US dollars

    // Digits with non-elongated final 2 or 5.
    DIGITS_S = 23,
    DIGITS_ZERO_REI_S = 24,
    DIGITS_ZERO_MARU_S = 25,
    DECIMAL_S = 26,

    // Base prefixed digits. Supported formats:
    // 1. Binary: 0b100101
    // 2. Octal: 0o7654321
    // 3. Hexadecimal: 0x10AF
    BASE_PREFIXED_DIGITS = 27,

    // A list of years, e.g. 1966、1970、1978.
    YEARS_LIST = 28,
}
#pragma warning restore CA1707

public static class JapaneseSemioticTypes
{
    /// <summary>C++ <c>JapaneseSemioticTypeString</c> (also <c>operator&lt;&lt;</c>).</summary>
    public static string JapaneseSemioticTypeString(JapaneseSemioticType semioticType) => semioticType switch
    {
        JapaneseSemioticType.NONE => "NONE",
        JapaneseSemioticType.BASE_PREFIXED_DIGITS => "BASE_PREFIXED_DIGITS",
        JapaneseSemioticType.INTEGER => "INTEGER",
        JapaneseSemioticType.DECIMAL => "DECIMAL",
        JapaneseSemioticType.DECIMAL_S => "DECIMAL_S",
        JapaneseSemioticType.DIGITS => "DIGITS",
        JapaneseSemioticType.DIGITS_S => "DIGITS_S",
        JapaneseSemioticType.DIGITS_ZERO_REI => "DIGITS_ZERO_REI",
        JapaneseSemioticType.DIGITS_ZERO_REI_S => "DIGITS_ZERO_REI_S",
        JapaneseSemioticType.DIGITS_ZERO_MARU => "DIGITS_ZERO_MARU",
        JapaneseSemioticType.DIGITS_ZERO_MARU_S => "DIGITS_ZERO_MARU_S",
        JapaneseSemioticType.DIGITS_EN => "DIGITS_EN",
        JapaneseSemioticType.FRACTION => "FRACTION",
        JapaneseSemioticType.TIME_OF_DAY_24 => "TIME_OF_DAY_24",
        JapaneseSemioticType.TIME_OF_DAY_12 => "TIME_OF_DAY_12",
        JapaneseSemioticType.DATE_DM => "DATE_DM",
        JapaneseSemioticType.DATE_MD => "DATE_MD",
        JapaneseSemioticType.DATE_MY => "DATE_MY",
        JapaneseSemioticType.DATE_YM => "DATE_YM",
        JapaneseSemioticType.DATE_YMD => "DATE_YMD",
        JapaneseSemioticType.DATE_DMY => "DATE_DMY",
        JapaneseSemioticType.DATE_MDY => "DATE_MDY",
        JapaneseSemioticType.DATE_RYMD => "DATE_RYMD",
        JapaneseSemioticType.RATIO => "RATIO",
        JapaneseSemioticType.MONEY => "MONEY",
        JapaneseSemioticType.MONEY_AS_DECIMAL => "MONEY_AS_DECIMAL",
        JapaneseSemioticType.MONEY_WITH_COUNTRY => "MONEY_WITH_COUNTRY",
        JapaneseSemioticType.MONEY_WITH_COUNTRY_AS_DECIMAL => "MONEY_WITH_COUNTRY_AS_DECIMAL",
        JapaneseSemioticType.YEARS_LIST => "YEARS_LIST",
        _ => "",
    };

    /// <summary>
    /// C++ <c>JapaneseTokenToNodeSemioticType</c>: maps a <c>Token::SemioticType</c>
    /// value to the node semiotic type. Throws <c>InvalidArgument</c> otherwise.
    /// </summary>
    public static JapaneseSemioticType JapaneseTokenToNodeSemioticType(int semioticType) =>
        (TokenSemioticType)semioticType switch
        {
            TokenSemioticType.Integer => JapaneseSemioticType.INTEGER,
            TokenSemioticType.Decimal => JapaneseSemioticType.DECIMAL,
            TokenSemioticType.DecimalS => JapaneseSemioticType.DECIMAL_S,
            TokenSemioticType.Digits => JapaneseSemioticType.DIGITS,
            TokenSemioticType.DigitsS => JapaneseSemioticType.DIGITS_S,
            TokenSemioticType.DigitsZeroRei => JapaneseSemioticType.DIGITS_ZERO_REI,
            TokenSemioticType.DigitsZeroReiS => JapaneseSemioticType.DIGITS_ZERO_REI_S,
            TokenSemioticType.DigitsZeroMaru => JapaneseSemioticType.DIGITS_ZERO_MARU,
            TokenSemioticType.DigitsZeroMaruS => JapaneseSemioticType.DIGITS_ZERO_MARU_S,
            TokenSemioticType.DigitsEn => JapaneseSemioticType.DIGITS_EN,
            TokenSemioticType.Fraction => JapaneseSemioticType.FRACTION,
            TokenSemioticType.TimeOfDay24 => JapaneseSemioticType.TIME_OF_DAY_24,
            TokenSemioticType.TimeOfDay12 => JapaneseSemioticType.TIME_OF_DAY_12,
            TokenSemioticType.Ratio => JapaneseSemioticType.RATIO,
            TokenSemioticType.BasePrefixedDigits => JapaneseSemioticType.BASE_PREFIXED_DIGITS,
            // YEARS_LIST cannot be specified via the Token annotation.
            _ => throw Status.InvalidArgument($"Invalid semiotic type: {semioticType}"),
        };
}
