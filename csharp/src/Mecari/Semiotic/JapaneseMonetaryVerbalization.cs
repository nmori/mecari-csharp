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

// C# port of mecari/semiotic/japanese_monetary_verbalization.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Internal;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Mecari.Semiotic.SemioticInternal;
using Fbs = global::mecari;

namespace Mecari.Semiotic;

public static class JapaneseMonetaryVerbalization
{
    public const int MonetaryVerbalizationInlineParts = JapaneseNumberFactorization.MaxCardinalDigits + 6;

    private const int UnitPronInlineSize = 4;

    private static readonly ReadOnlyMemory<byte> SpellingNihonEn = U8("日本円");
    private static readonly ReadOnlyMemory<byte> SpellingEn = U8("円");
    private static readonly ReadOnlyMemory<byte> SpellingDoru = U8("ドル");
    private static readonly ReadOnlyMemory<byte> SpellingPondo = U8("ポンド");
    private static readonly ReadOnlyMemory<byte> SpellingYuro = U8("ユーロ");
    private static readonly ReadOnlyMemory<byte> SpellingSen = U8("銭");
    private static readonly ReadOnlyMemory<byte> SpellingSento = U8("セント");
    private static readonly ReadOnlyMemory<byte> SpellingPensu = U8("ペンス");
    private static readonly ReadOnlyMemory<byte> SpellingPenii = U8("ペニー");
    private static readonly ReadOnlyMemory<byte> PronPenii = U8("ぺにー");
    private static readonly ReadOnlyMemory<byte> PronYo = U8("よ");
    private static readonly ReadOnlyMemory<byte> PronItt = U8("いっ");
    private static readonly ReadOnlyMemory<byte> PronHatt = U8("はっ");
    private static readonly ReadOnlyMemory<byte> PronJutt = U8("じゅっ");

    private static bool IsJpy(in Fbs.CurrencyInfo info) =>
        JapaneseMonetaryData.Iso4217Code(info).SequenceEqual("JPY"u8);

    // We don't have the data for unit spellings so we only set some common ones.
    private static void SetUnitSpelling(in Fbs.CurrencyInfo info, List<PronAndLexAccent> result)
    {
        if (IsJpy(info))
        {
            if (result.Count == 1)
            {
                if (PronIs(result[0], "にほんえん"u8))
                {
                    result[0] = result[0] with { Spelling = SpellingNihonEn };
                }
                else if (PronIs(result[0], "えん"u8))
                {
                    result[0] = result[0] with { Spelling = SpellingEn };
                }
            }
        }
        else if (result.Count == 1)
        {
            if (PronIs(result[0], "どる"u8))
            {
                result[0] = result[0] with { Spelling = SpellingDoru };
            }
            else if (PronIs(result[0], "ぽんど"u8))
            {
                result[0] = result[0] with { Spelling = SpellingPondo };
            }
            else if (PronIs(result[0], "ゆーろ"u8))
            {
                result[0] = result[0] with { Spelling = SpellingYuro };
            }
        }
    }

    // We don't have the data for subunit spellings so we only set some common ones.
    private static void SetSubunitSpelling(in Fbs.CurrencyInfo info, List<PronAndLexAccent> result)
    {
        if (IsJpy(info))
        {
            if (result.Count == 1) result[0] = result[0] with { Spelling = SpellingSen };
        }
        else if (result.Count == 1)
        {
            if (PronIs(result[0], "せんと"u8))
            {
                result[0] = result[0] with { Spelling = SpellingSento };
            }
            else if (PronIs(result[0], "ぺんす"u8))
            {
                result[0] = result[0] with { Spelling = SpellingPensu };
            }
        }
    }

    private static List<PronAndLexAccent> VerbalizeUnit(in Fbs.CurrencyInfo info, bool useCountry)
    {
        ArraySegment<byte>? pron;
        if (useCountry)
        {
            pron = info.GetUnitPronWithCountryBytes();
            if (pron is null) pron = info.GetUnitPronWithoutCountryBytes();
        }
        else
        {
            pron = info.GetUnitPronWithoutCountryBytes();
            if (pron is null) pron = info.GetUnitPronWithCountryBytes();
        }
        if (pron is not null)
        {
            List<PronAndLexAccent> verbalization = JapaneseMonetaryData.GetVerbalization(pron);
            SetUnitSpelling(info, verbalization);
            return verbalization;
        }

        // If both pronunciations are missing, fall back to verbalizing the code
        // letter-by-letter.
        var result = new List<PronAndLexAccent>(UnitPronInlineSize);
        ReadOnlySpan<byte> isoCode = JapaneseMonetaryData.Iso4217Code(info);
        bool allAlpha = true;
        foreach (byte c in isoCode) allAlpha &= char.IsAsciiLetter((char)c);
        if (allAlpha)
        {
            foreach (byte c in isoCode) result.Add(JapaneseAsciiVerbalization.VerbalizeAsciiLetter(c)!.Value);
            return result;
        }

        throw Status.Internal($"Missing unit verbalization for currency {Encoding.UTF8.GetString(isoCode)}");
    }

    private static List<PronAndLexAccent> GetSubunitPron(in Fbs.CurrencyInfo info, bool useCountry)
    {
        if (useCountry)
        {
            if (info.GetSubunitPronWithCountryBytes() is { } withCountry)
                return JapaneseMonetaryData.GetVerbalization(withCountry);
            return JapaneseMonetaryData.GetVerbalization(info.GetSubunitPronWithoutCountryBytes());
        }
        else
        {
            if (info.GetSubunitPronWithoutCountryBytes() is { } withoutCountry)
                return JapaneseMonetaryData.GetVerbalization(withoutCountry);
            return JapaneseMonetaryData.GetVerbalization(info.GetSubunitPronWithCountryBytes());
        }
    }

    private static List<PronAndLexAccent> VerbalizeSubunit(in Fbs.CurrencyInfo info, bool useCountry)
    {
        List<PronAndLexAccent> result = GetSubunitPron(info, useCountry);
        SetSubunitSpelling(info, result);
        return result;
    }

    // A limited sandhi application.
    // We do not use the full suffix word verbalizer here because then
    // we'd need to produce a surface known to the suffix word map.
    private static void ApplyUnitSandhi(List<PronAndLexAccent> output, ReadOnlySpan<byte> firstUnit)
    {
        PronAndLexAccent lastNum = output[^1];
        if (firstUnit.SequenceEqual("えん"u8) && PronIs(lastNum, "よん"u8))
        {
            output[^1] = lastNum with { Pron = PronYo };
        }
        else if (firstUnit.SequenceEqual("ぽんど"u8) && PronIs(lastNum, "じゅー"u8))
        {
            output[^1] = lastNum with { Pron = PronJutt };
        }
    }

    private static void ApplySubunitSandhi(ReadOnlySpan<byte> digits, List<PronAndLexAccent> output,
                                           List<PronAndLexAccent> subunit)
    {
        ReadOnlySpan<byte> firstSubunit = subunit[0].Pron.Span;
        if (digits.Length == 1 && digits[0] == 1 && firstSubunit.SequenceEqual("ぺんす"u8))
        {
            // One penny is "ぺにー", not "ぺんす".
            subunit[0] = subunit[0] with { Pron = PronPenii, Spelling = SpellingPenii };
        }
        else if (firstSubunit.SequenceEqual("せん"u8) || firstSubunit.SequenceEqual("せんと"u8))
        {
            // Cents and sens (Yen subunits) have sokuon on 1, 8, and 10.
            PronAndLexAccent lastNum = output[^1];
            if (PronIs(lastNum, "いち"u8))
                output[^1] = lastNum with { Pron = PronItt };
            else if (PronIs(lastNum, "はち"u8))
                output[^1] = lastNum with { Pron = PronHatt };
            else if (PronIs(lastNum, "じゅー"u8))
                output[^1] = lastNum with { Pron = PronJutt };
        }
    }

    private static void AppendCardinal(ReadOnlySpan<byte> digits, PronType pronType, List<PronAndLexAccent> output)
    {
        output.AddRange(VerbalizeCardinalFromDigits(digits, zeroRei: false, pronType));
    }

    private static void AppendUnit(in Fbs.CurrencyInfo currencyInfo, bool preferCountryPron,
                                   List<PronAndLexAccent> output)
    {
        List<PronAndLexAccent> words = VerbalizeUnit(currencyInfo, preferCountryPron);

        if (output.Count != 0) ApplyUnitSandhi(output, words[0].Pron.Span);

        output.AddRange(words);
    }

    private static void AppendUnitWithAmount(ReadOnlySpan<byte> digits, in Fbs.CurrencyInfo currencyInfo,
                                             bool preferCountryPron, PronType pronType,
                                             List<PronAndLexAccent> output)
    {
        AppendCardinal(digits, pronType, output);
        AppendUnit(currencyInfo, preferCountryPron, output);
    }

    private static void AppendSubunitWithAmount(ReadOnlySpan<byte> digits, in Fbs.CurrencyInfo currencyInfo,
                                                bool preferCountryPron, PronType pronType,
                                                List<PronAndLexAccent> output)
    {
        AppendCardinal(digits, pronType, output);
        List<PronAndLexAccent> subunit = VerbalizeSubunit(currencyInfo, preferCountryPron);
        if (output.Count != 0) ApplySubunitSandhi(digits, output, subunit);
        output.AddRange(subunit);
    }

    private static bool HasCountrySubunit(in Fbs.CurrencyInfo info) => info.GetSubunitPronWithCountryBytes() is not null;

    private static List<byte>? DecimalFracPartToInt(ReadOnlySpan<byte> input, int numDigits)
    {
        ReadOnlySpan<byte> digits = RemoveZeroesTail(input);
        if (digits.Length > numDigits) return null;
        var result = new List<byte>(numDigits);
        result.AddRange(digits);
        while (result.Count < numDigits) result.Add(0);
        int firstNonZero = result.FindIndex(d => d != 0);
        result.RemoveRange(0, firstNonZero == -1 ? result.Count : firstNonZero);
        return result;
    }

    /// <summary>
    /// Returns the fraction part as an integral number of subunits.
    /// Requires: <c>!IsEmptyOrAllZero(fracPartDigits)</c>.
    /// </summary>
    public static List<byte>? GetAsSubunits(in Fbs.CurrencyInfo info, ReadOnlySpan<byte> fracPartDigits) =>
        info.SubunitType switch
        {
            Fbs.CurrencySubunitsType.HUNDRED => DecimalFracPartToInt(fracPartDigits, 2),
            Fbs.CurrencySubunitsType.THOUSAND => DecimalFracPartToInt(fracPartDigits, 3),
            // Currently not supported, always verbalized as decimal.
            Fbs.CurrencySubunitsType.FIVE => null,
            _ => null,
        };

    /// <summary>
    /// Arguments:
    /// <paramref name="iso4217Code"/>: Must be uppercase.
    ///
    /// <paramref name="allowSubunits"/>: If true, subunits can be verbalized separately, e.g.:
    ///     $2.2 => 2 dollars and 20 cents
    ///
    /// <paramref name="allowNonCountryStandaloneSubunits"/> If true, and the integer part is nil,
    ///   and there is a pron of the subunit with country:
    ///     0.2米ドル => 20 あめりか せんと
    ///   else:
    ///     0.2米ドル => 0.2 あめりかどる
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeMonetaryFromIso4217Code(
        JapaneseMonetaryData monetaryData,
        Fbs.CurrencyUnitCountryVerbalizationType countryVerbalizationType,
        ReadOnlySpan<byte> iso4217Code, ReadOnlySpan<byte> intPart,
        ReadOnlySpan<byte> fracPart, ReadOnlySpan<byte> quantity,
        bool allowSubunits = true,
        bool allowNonCountryStandaloneSubunits = true,
        PronType pronType = PronType.Prons)
    {
        _ = pronType;  // Not forwarded, as in C++.
        Fbs.CurrencyInfo? currencyInfo = monetaryData.FindByIso4217Code(iso4217Code);
        if (!currencyInfo.HasValue)
            throw Status.InvalidArgument($"Unknown ISO 4217 code: {AbslStrings.Utf8SafeCHexEscape(iso4217Code)}");
        List<byte> intPartDigits = [];
        if (!intPart.IsEmpty)
        {
            intPartDigits = ParseArabicCardinal(intPart);
        }
        List<byte> fracPartDigits = ParseDecimalFractionalPart(fracPart, JapaneseNumberFactorization.ToArabicDigit);
        return VerbalizeMonetary(currencyInfo.Value, countryVerbalizationType, intPartDigits.AsDigitsSpan(),
                                 fracPartDigits.AsDigitsSpan(), quantity, allowSubunits,
                                 allowNonCountryStandaloneSubunits);
    }

    public static List<PronAndLexAccent> VerbalizeMonetary(
        in Fbs.CurrencyInfo currencyInfo,
        Fbs.CurrencyUnitCountryVerbalizationType countryVerbalizationType,
        ReadOnlySpan<byte> intPart, ReadOnlySpan<byte> fracPart, ReadOnlySpan<byte> quantity,
        bool allowSubunits = true,
        bool allowNonCountryStandaloneSubunits = true,
        PronType pronType = PronType.Prons)
    {
        var result = new List<PronAndLexAccent>(MonetaryVerbalizationInlineParts);
        bool zeroFracPart = IsEmptyOrAllZero(fracPart);
        bool zeroIntPart = IsEmptyOrAllZero(intPart);
        bool preferCountryPron =
            countryVerbalizationType == Fbs.CurrencyUnitCountryVerbalizationType.WITH_COUNTRY;

        if (currencyInfo.GetSubunitPronWithCountryBytes() is null &&
            currencyInfo.GetSubunitPronWithoutCountryBytes() is null)
        {
            // We're missing subunit pronunciation, so we cannot verbalize with subunit.
            allowSubunits = false;
        }

        // Subunit verbalization (e.g. 20 cents) can happen when there is no
        // quantity and the subunits can be converted appropriately.
        List<byte>? subunits = null;
        if (allowSubunits && !zeroFracPart && quantity.IsEmpty)
            subunits = GetAsSubunits(currencyInfo, fracPart);
        if (subunits is not null)
        {
            // `quantity.IsEmpty` is implied here.

            if (zeroIntPart)
            {
                // This condition ensures that we don't verbalize only the subunit if a
                // `WITH_COUNTRY` verbalization was requested but we do not have a
                // country-indicating subunit pronunciation.
                //
                // This behaviour can be overridden by setting
                // `allowNonCountryStandaloneSubunits` to true.
                bool canVerbalizeAsSubunitOnly = !preferCountryPron ||
                                                 HasCountrySubunit(currencyInfo) ||
                                                 allowNonCountryStandaloneSubunits;
                if (canVerbalizeAsSubunitOnly)
                {
                    AppendSubunitWithAmount(subunits.AsDigitsSpan(), currencyInfo, preferCountryPron, pronType,
                                            result);
                    return result;
                }
            }
            else
            {
                AppendUnitWithAmount(intPart, currencyInfo, preferCountryPron, pronType, result);
                AppendSubunitWithAmount(subunits.AsDigitsSpan(), currencyInfo, preferCountryPron, pronType,
                                        result);
                return result;
            }
        }

        // Verbalize as decimal.
        result.AddRange(VerbalizeDecimalFromDigits(intPart, fracPart, quantity,
                                                   omitNilFracPart: true,
                                                   omitTrailingFracPartZeroes: true,
                                                   pronType));
        AppendUnit(currencyInfo, preferCountryPron, result);
        return result;
    }
}
