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

// C# port of mecari/semiotic/japanese_base_prefixed_digits_verbalization.h/.cc.

using Mecari.Deps.Abseil;
using Mecari.Internal;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

public static class JapaneseBasePrefixedDigitsVerbalization
{
    public const byte MaxBasePrefixedWords = 10;

    private static readonly PronAndLexAccent BaseNamePrefix2 = P("に", 0, "二");
    private static readonly PronAndLexAccent BaseNamePrefix8 = P("はっ", 0, "八");
    private static readonly PronAndLexAccent BaseNamePrefix16 = P("じゅーろく", 0, "十六");
    private static readonly PronAndLexAccent BaseNamePrefix16Reading = P("じゅうろく", 0, "十六");

    // 進数
    private static readonly PronAndLexAccent BaseNameSuffix = P("しんすー", 0, "進数");
    private static readonly PronAndLexAccent BaseNameSuffixReading = P("しんすう", 0, "進数");

    /// <summary>0110 => に しんすう ぜろ いち いち ぜろ</summary>
    public static List<PronAndLexAccent> VerbalizeBasePrefixedBinaryDigits(ReadOnlySpan<byte> digits,
                                                                           PronType pronType)
    {
        if (digits.IsEmpty) throw Status.InvalidArgument("digits must not be empty");
        var result = new List<PronAndLexAccent>(digits.Length + 2);
        result.Add(BaseNamePrefix2);
        result.Add(pronType != PronType.Readings ? BaseNameSuffix : BaseNameSuffixReading);
        foreach (byte digit in digits)
        {
            if (digit >= 2)
            {
                throw Status.InvalidArgument($"digits must be <= 2, got: {(int)digit}");
            }
            result.Add(GetNativeDigitPronLong(digit, pronType));
        }
        return result;
    }

    /// <summary>1237 => はっ しんすう いち にー さん なな</summary>
    public static List<PronAndLexAccent> VerbalizeBasePrefixedOctalDigits(ReadOnlySpan<byte> digits,
                                                                          PronType pronType)
    {
        if (digits.IsEmpty) throw Status.InvalidArgument("digits must not be empty");
        var result = new List<PronAndLexAccent>(digits.Length + 2);
        result.Add(BaseNamePrefix8);
        result.Add(pronType != PronType.Readings ? BaseNameSuffix : BaseNameSuffixReading);
        foreach (byte digit in digits)
        {
            if (digit >= 8)
            {
                throw Status.InvalidArgument($"digits must be <= 8, got: {(int)digit}");
            }
            result.Add(GetNativeDigitPronLong(digit, pronType));
        }
        return result;
    }

    /// <summary>0A1F => じゅうろく しんすう ぜろ えー いち えふ</summary>
    public static List<PronAndLexAccent> VerbalizeBasePrefixedHexadecimalDigits(ReadOnlySpan<byte> digits,
                                                                                PronType pronType)
    {
        if (digits.IsEmpty) throw Status.InvalidArgument("digits must not be empty");
        var result = new List<PronAndLexAccent>(digits.Length + 2);
        result.Add(pronType != PronType.Readings ? BaseNamePrefix16 : BaseNamePrefix16Reading);
        result.Add(pronType != PronType.Readings ? BaseNameSuffix : BaseNameSuffixReading);
        foreach (byte digit in digits)
        {
            if (digit >= '0' && digit <= '9')
            {
                result.Add(GetNativeDigitPronLong(digit - '0', pronType));
            }
            else if ((digit >= 'a' && digit <= 'f') || (digit >= 'A' && digit <= 'F'))
            {
                result.Add(JapaneseAsciiVerbalization.VerbalizeAsciiLetter(digit)!.Value);
            }
            else
            {
                throw Status.InvalidArgument(
                    $"digits must be in (0..9, a..f, A..F), got: '{AbslStrings.CHexEscape(digits)}'");
            }
        }
        return result;
    }
}
