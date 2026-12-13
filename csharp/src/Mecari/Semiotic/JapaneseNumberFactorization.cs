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

// C# port of mecari/semiotic/japanese_number_factorization.h/.cc.

namespace Mecari.Semiotic;

public static class JapaneseNumberFactorization
{
    public const int MaxCardinalDigits = 20;

    // The factor (verbalized powers of 10) for each digit position:
    public static ReadOnlySpan<int> DigitFactorization =>
        [3, 2, 1, 16, 3, 2, 1, 12, 3, 2, 1, 8, 3, 2, 1, 4, 3, 2, 1, 0];

    /// <summary>
    /// Returns kanji's digit value, or -1 if the given code point is not a kanji
    /// digit.
    /// </summary>
    public static int ToKanjiDigit(int codePoint) => codePoint switch
    {
        '零' or '〇' => 0,
        '一' or '壱' => 1,
        '二' or '弐' => 2,
        '三' or '参' => 3,
        '四' => 4,
        '五' => 5,
        '六' => 6,
        '七' => 7,
        '八' => 8,
        '九' => 9,
        _ => -1,
    };

    public static bool IsKanjiDigit(int codePoint) => ToKanjiDigit(codePoint) != -1;

    /// <summary>
    /// Returns kanji's power factor (as the power of 10), or -1 if the given code
    /// point is not a kanji power.
    /// </summary>
    public static int ToKanjiPower(int codePoint) => codePoint switch
    {
        '十' or '拾' => 1,
        '百' => 2,
        '千' => 3,
        '万' or '萬' => 4,
        '億' => 8,
        '兆' => 12,
        '京' => 16,
        _ => -1,
    };

    public static bool IsKanjiPower(int codePoint) => ToKanjiPower(codePoint) != -1;

    public static bool IsArabicDigit(int codePoint) => codePoint >= '0' && codePoint <= '9';

    public static int ToArabicDigit(int codePoint) => IsArabicDigit(codePoint) ? codePoint - '0' : -1;

    public static int ToDigitArabicOrKanji(int codePoint)
    {
        int digit = ToArabicDigit(codePoint);
        if (digit == -1) digit = ToKanjiDigit(codePoint);
        return digit;
    }

    public static bool IsDigitArabicOrKanji(int codePoint) => IsArabicDigit(codePoint) || IsKanjiDigit(codePoint);

    public static bool IsDigitGroupSeparator(int codePoint) =>
        codePoint == ',' || codePoint == '、' || codePoint == ' ';
}
