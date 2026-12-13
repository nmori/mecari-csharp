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


// C# port of mecari/counter_suffix/suffix_word_verbalizer_rules.h/.cc.

using System.Text;
using Mecari.Deps.Icu;
using Subako.Nlp.TextMatchers;
using Subako.Nlp.Unicode;
using static Mecari.Semiotic.JapaneseNumberFactorization;
using static Subako.Nlp.TextMatchers.TextMatcher;
using Fb = global::mecari.counter_suffix;

namespace Mecari.CounterSuffix;

public enum CounterSuffixChangeType
{
    NONE = 0,
    VOICE,
    DEVOICE,
    REPLACE,
}

/// <summary>
/// Views into the rules data / static strings (C++ <c>absl::string_view</c>),
/// hence a <c>ref struct</c>.
/// </summary>
public ref struct CounterSuffixChange
{
    public CounterSuffixChangeType Type;
    public ReadOnlySpan<byte> Replacement;
}

/// <summary>
/// Views into the rules data, the inputs and static strings (C++
/// <c>absl::string_view</c>), hence a <c>ref struct</c>.
/// </summary>
public ref struct NumberSuffixEuphony
{
    public readonly bool Found =>
        !NumberSuffixReplacement.IsEmpty || CounterChange.Type != CounterSuffixChangeType.NONE || Preserve;

    // The part of the number's last word's reading to replace.
    public ReadOnlySpan<byte> NumberSuffixToReplace;

    // What to replace the `NumberSuffixToReplace` reading with.
    public ReadOnlySpan<byte> NumberSuffixReplacement;

    // Whether to replace the counter, voice/devoice its first mora, or
    // leave it unchanged.
    public CounterSuffixChange CounterChange;

    // Whether to preserve the prons and abort further matching.
    public bool Preserve;
}

public static class SuffixWordVerbalizerRulesUtil
{
    // Compares an element of a flatbuffers vector of strings (exposed only as
    // `string` by the generated C# code) with UTF-8 bytes. The strings in the
    // data are valid UTF-8, so re-encoding them is exact.
    private static bool FbStringEquals(string? fbString, ReadOnlySpan<byte> bytes)
    {
        if (fbString is null) return bytes.IsEmpty;
        int len = Encoding.UTF8.GetByteCount(fbString);
        if (len != bytes.Length) return false;
        Span<byte> buffer = len <= 256 ? stackalloc byte[len] : new byte[len];
        Encoding.UTF8.GetBytes(fbString, buffer);
        return buffer.SequenceEqual(bytes);
    }

    private static readonly ITextMatcher KLatinPercentOrKatakanaMatcher =
        AnyOf(HasScript(UScriptCode.Latin), Eq("%"),
              // Katakana only if followed by katakana, because suffixes
              // such as ヶ月 are in other categories.
              Seq(HasScript(UScriptCode.Katakana),
                  AnyOf(HasScript(UScriptCode.Katakana), new IsAnchor())));

    private static readonly ITextMatcher KHanMatcher = HasScript(UScriptCode.Han);

    /// <summary>Throws <c>StatusException</c> if <paramref name="suffix"/> is not valid UTF-8.</summary>
    public static Fb.GeneralCategory GetGeneralCounterCategory(ReadOnlySpan<byte> suffix,
                                                               ReadOnlySpan<byte> suffixReading)
    {
        ReadOnlySpan<byte> s = suffix;
        ReadOnlySpan<byte> r = suffixReading;

        // "F" as in floor, 階 (e.g. 1F):
        if ((s.SequenceEqual("F"u8) || s.SequenceEqual("階"u8)) && r.SequenceEqual("かい"u8))
            return Fb.GeneralCategory.KAI_FLOOR;

        // キロ
        if ((s.StartsWith("キロ"u8) || s.StartsWith("k"u8) || s.StartsWith("K"u8)) && r.StartsWith("きろ"u8))
            return Fb.GeneralCategory.KILO;

        // Validate reading:
        // Reading is Hiragana, all Hiragana are 3 code units long and begin with the
        // '\xE3' code unit:
        const int kReadingCodePointSize = 3;
        if (r.Length < kReadingCodePointSize || r[0] != 0xE3) return Fb.GeneralCategory.NONE;

        // The second code unit is either \x81 or \x82 (except
        // "ー" but a reading can't start with it).
        bool isX81 = r[1] == 0x81;
        if (!isX81 && r[1] != 0x82) return Fb.GeneralCategory.NONE;

        // C++ uses `char` here; the `% 2 == 1` / `% 3` checks (and the C++ tests,
        // e.g. DEFAULT_7 for か and DEFAULT_8 for ち) require unsigned code units,
        // i.e. a build with unsigned `char` (-funsigned-char).
        byte u2 = r[kReadingCodePointSize - 1];
        ReadOnlySpan<byte> r1 = r.Length <= kReadingCodePointSize
            ? []
            : r.Slice(kReadingCodePointSize, Math.Min(kReadingCodePointSize, r.Length - kReadingCodePointSize));

        // Rule 1 matches many code points. In order to reduce binary size,
        // we match ranges directly instead of storing a set.
        //
        // UTF8 code units are matched as it's slightly easier here than matching
        // code points and we can avoid decoding.
        //
        // あいうえおがぎぐげござずぜぞだぢ:
        //   \xE3\x81[\x82-\xA2 ^\x98(じ) | mod 2 = 0].
        // ばびぶべぼ: \xE3\x81[\xB0-\xBC | mod 3 = 2].
        // づでどまみ: \xE3\x81[\xA5\xA7\xA9\xBE\xBF].
        // むめも:    \xE3\x82[\x80-\x82]
        // らりるれろ: \xE3\x82[\x89-\x8D].
        // TODO: We don't do anything with DEFAULT_1. Why match it?
        if ((isX81 &&
             ((u2 >= 0x82 && u2 <= 0xA2 && (u2 % 2) == 0 && u2 != 0x98) ||
              (u2 >= 0xB0 && u2 <= 0xBC && (u2 % 3) == 2) ||
              (u2 == 0xA5 || u2 == 0xA7 || u2 == 0xA9 || u2 == 0xBE || u2 == 0xBF))) ||
            (!isX81 && ((u2 == 0x80 || u2 == 0x81 || u2 == 0x82) ||
                        (u2 >= 0x89 && u2 <= 0x8D))))
        {
            return Fb.GeneralCategory.DEFAULT_1;
        }

        if (u2 == 0x98 /* じ */)
        {
            if (r1.SequenceEqual("ゃ"u8) || r1.SequenceEqual("ゅ"u8) || r1.SequenceEqual("ょ"u8))
            {
                return Fb.GeneralCategory.DEFAULT_2;
            }
            return Fb.GeneralCategory.DEFAULT_4;
        }

        // なにぬねの: \xE3\x81[\xAA-\xAE]
        if (isX81 && u2 >= 0xAA && u2 <= 0xAE)
        {
            if ((suffix.StartsWith("ナノ"u8) || suffix.StartsWith("n"u8)) && suffixReading.StartsWith("なの"u8))
            {
                // Sandhi does not apply to nano-.
                return Fb.GeneralCategory.NONE;
            }
            return Fb.GeneralCategory.DEFAULT_3;
        }

        var text = new Text();
        text.Set(suffix.ToArray());

        // かきくけこ: \xE3\x81[\x8B..\x93 | mod 2 == 1].
        bool isKaKiKuKeKo = isX81 && u2 >= 0x8B && u2 <= 0x93 && (u2 % 2 == 1);

        if (Matches(text, KLatinPercentOrKatakanaMatcher))
        {
            if (isKaKiKuKeKo) return Fb.GeneralCategory.DEFAULT_5;

            // ばびぶべぼ: \xE3\x81[\xB0-\xBC | mod 3 = 2].
            // ぱぴぷぺぽ: \xE3\x81[\xB1-\xBD | mod 3 = 0].
            if (isX81 && (u2 >= 0xB0 && u2 <= 0xBD && (u2 % 3 != 1)))
            {
                return Fb.GeneralCategory.DEFAULT_6;
            }
        }

        if (isKaKiKuKeKo) return Fb.GeneralCategory.DEFAULT_7;

        // さしすせそたち: \xE3\x81[\x95-\xA1 | mod 2 = 1]
        // つてと:        \xE3\x81[\xA4\xA6\xA8]
        if (isX81 && ((u2 >= 0x95 && u2 <= 0xA1 && (u2 % 2) == 1) ||
                      u2 == 0xA4 || u2 == 0xA6 || u2 == 0xA8))
            return Fb.GeneralCategory.DEFAULT_8;

        // はひふへほ: \xE3\x81[\xAF-\xBB | mod 3 = 1]
        if (isX81 && u2 >= 0xAF && u2 <= 0xBB && (u2 % 3) == 1 && !r1.SequenceEqual("ー"u8))
        {
            for (int i = 0; i < text.Size; ++i)
            {
                if (Matches(text, i, KHanMatcher))
                {
                    return Fb.GeneralCategory.DEFAULT_9;
                }
            }
        }
        if (s.SequenceEqual("羽"u8) && r.SequenceEqual("わ"u8)) return Fb.GeneralCategory.DEFAULT_10;
        return Fb.GeneralCategory.NONE;
    }

    private static ReadOnlySpan<byte> KZero => "ぜろ"u8;
    private static ReadOnlySpan<byte> KIchi => "いち"u8;
    private static ReadOnlySpan<byte> KSan => "さん"u8;
    private static ReadOnlySpan<byte> KYon => "よん"u8;
    private static ReadOnlySpan<byte> KRoku => "ろく"u8;
    private static ReadOnlySpan<byte> KNana => "なな"u8;
    private static ReadOnlySpan<byte> KHachi => "はち"u8;
    private static ReadOnlySpan<byte> KSen => "せん"u8;
    private static ReadOnlySpan<byte> KMan => "まん"u8;
    private static ReadOnlySpan<byte> KNani => "なに"u8;
    private static ReadOnlySpan<byte> KNann => "なん"u8;
    private static ReadOnlySpan<byte> KIxtu => "いっ"u8;
    private static ReadOnlySpan<byte> KYoxtu => "よっ"u8;
    private static ReadOnlySpan<byte> KRoxtu => "ろっ"u8;
    private static ReadOnlySpan<byte> KHaxtu => "はっ"u8;
    private static ReadOnlySpan<byte> KKyuuLong => "きゅー"u8;
    private static ReadOnlySpan<byte> KKyuu => "きゅう"u8;
    private static ReadOnlySpan<byte> KJyuuLong => "じゅー"u8;
    private static ReadOnlySpan<byte> KJyuu => "じゅう"u8;
    private static ReadOnlySpan<byte> KJuxtu => "じゅっ"u8;
    private static ReadOnlySpan<byte> KHyaku => "ひゃく"u8;
    private static ReadOnlySpan<byte> KHyaxtu => "ひゃっ"u8;
    private static ReadOnlySpan<byte> KByaku => "びゃく"u8;
    private static ReadOnlySpan<byte> KByaxtu => "びゃっ"u8;
    private static ReadOnlySpan<byte> KPyaku => "ぴゃく"u8;
    private static ReadOnlySpan<byte> KPyaxtu => "ぴゃっ"u8;

    private static NumberSuffixEuphony Apply(Fb.NumPronSuffixMatcher m, int numDecimalFractionDigits,
                                             ReadOnlySpan<byte> numReadingToReplace,
                                             ReadOnlySpan<byte> sokuonPron = default)
    {
        var result = new NumberSuffixEuphony();
        if (m.DecimalFractionDigitsCountLt != 0 && numDecimalFractionDigits >= m.DecimalFractionDigitsCountLt)
        {
            return result;
        }
        if (m.Suf == Fb.CounterSuffixModificationType.VOICE)
        {
            result.CounterChange.Type = CounterSuffixChangeType.VOICE;
        }
        else if (m.Suf == Fb.CounterSuffixModificationType.DEVOICE)
        {
            result.CounterChange.Type = CounterSuffixChangeType.DEVOICE;
        }
        else if (m.GetSufReplaceBytes() is { } sufReplace)
        {
            result.CounterChange.Type = CounterSuffixChangeType.REPLACE;
            result.CounterChange.Replacement = sufReplace.AsSpan();
        }
        if (m.GetReplaceBytes() is { } replace)
        {
            result.NumberSuffixToReplace = numReadingToReplace;
            result.NumberSuffixReplacement = replace.AsSpan();
        }
        else if (m.Sokuon)
        {
            if (sokuonPron.IsEmpty) return result;
            result.NumberSuffixToReplace = numReadingToReplace;
            result.NumberSuffixReplacement = sokuonPron;
        }
        return result;
    }

    // One iteration of the C++ `ApplyRule` loop. Returns true if the loop
    // returns `result`.
    private static bool ApplyMatcher(Fb.NumPronSuffixMatcher m, int numDecimalFractionDigits,
                                     ReadOnlySpan<byte> r, out NumberSuffixEuphony result)
    {
        result = default;
        switch (m.Val)
        {
            case Fb.NumPronSuffix.ICHI:
                if (r.EndsWith(KIchi)) { result = Apply(m, numDecimalFractionDigits, KIchi, KIxtu); return true; }
                break;
            case Fb.NumPronSuffix.SAN:
                if (r.EndsWith(KSan)) { result = Apply(m, numDecimalFractionDigits, KSan); return true; }
                break;
            case Fb.NumPronSuffix.YON:
                if (r.EndsWith(KYon)) { result = Apply(m, numDecimalFractionDigits, KYon, KYoxtu); return true; }
                break;
            case Fb.NumPronSuffix.ROKU:
                if (r.EndsWith(KRoku)) { result = Apply(m, numDecimalFractionDigits, KRoku, KRoxtu); return true; }
                break;
            case Fb.NumPronSuffix.NANA:
                if (r.EndsWith(KNana)) { result = Apply(m, numDecimalFractionDigits, KNana); return true; }
                break;
            case Fb.NumPronSuffix.HACHI:
                if (r.EndsWith(KHachi)) { result = Apply(m, numDecimalFractionDigits, KHachi, KHaxtu); return true; }
                break;
            case Fb.NumPronSuffix.KYUU:
                if (r.Length >= 9 && r[..(r.Length - 3)].EndsWith("きゅ"u8))
                {
                    if (r.EndsWith("ー"u8)) { result = Apply(m, numDecimalFractionDigits, KKyuuLong); return true; }
                    if (r.EndsWith("う"u8)) { result = Apply(m, numDecimalFractionDigits, KKyuu); return true; }
                }
                break;
            case Fb.NumPronSuffix.JYUU:
                if (r.Length >= 9 && r[..(r.Length - 3)].EndsWith("じゅ"u8))
                {
                    if (r.EndsWith("ー"u8))
                    {
                        result = Apply(m, numDecimalFractionDigits, KJyuuLong, KJuxtu);
                        return true;
                    }
                    if (r.EndsWith("う"u8))
                    {
                        result = Apply(m, numDecimalFractionDigits, KJyuu, KJuxtu);
                        return true;
                    }
                }
                break;
            case Fb.NumPronSuffix.HYAKU:
            {
                if (r.Length < 9 || !r.EndsWith("ゃく"u8)) break;
                ReadOnlySpan<byte> c = r.Slice(r.Length - 9, 3);
                if (c.SequenceEqual("ひ"u8)) { result = Apply(m, numDecimalFractionDigits, KHyaku, KHyaxtu); return true; }
                if (c.SequenceEqual("び"u8)) { result = Apply(m, numDecimalFractionDigits, KByaku, KByaxtu); return true; }
                if (c.SequenceEqual("ぴ"u8)) { result = Apply(m, numDecimalFractionDigits, KPyaku, KPyaxtu); return true; }
                break;
            }
            case Fb.NumPronSuffix.SEN:
                if (r.EndsWith(KSen)) { result = Apply(m, numDecimalFractionDigits, KSen); return true; }
                break;
            case Fb.NumPronSuffix.MAN:
                if (r.EndsWith(KMan)) { result = Apply(m, numDecimalFractionDigits, KMan); return true; }
                break;
            case Fb.NumPronSuffix.ZERO:
                if (r.EndsWith(KZero)) { result = Apply(m, numDecimalFractionDigits, KZero); return true; }
                break;
            case Fb.NumPronSuffix.NANI:
                if (r.EndsWith(KNani)) { result = Apply(m, numDecimalFractionDigits, KNani); return true; }
                break;
            case Fb.NumPronSuffix.NANN:
                if (r.EndsWith(KNann)) { result = Apply(m, numDecimalFractionDigits, KNann); return true; }
                break;
            default:
                return true;
        }
        return false;
    }

    /// <summary>C++ <c>ApplyRule(*rule->num_pron(), ...)</c> for a UniDic category rule.</summary>
    public static NumberSuffixEuphony ApplyRule(Fb.UniDicCategoryRuleValue rule, int numDecimalFractionDigits,
                                                ReadOnlySpan<byte> numberReading)
    {
        for (int i = 0; i < rule.NumPronLength; ++i)
        {
            if (ApplyMatcher(rule.NumPron(i)!.Value, numDecimalFractionDigits, numberReading, out var result))
                return result;
        }
        return default;
    }

    /// <summary>C++ <c>ApplyRule(*rule->num_pron(), ...)</c> for a general category rule.</summary>
    public static NumberSuffixEuphony ApplyRule(Fb.GeneralCategoryRule rule, int numDecimalFractionDigits,
                                                ReadOnlySpan<byte> numberReading)
    {
        for (int i = 0; i < rule.NumPronLength; ++i)
        {
            if (ApplyMatcher(rule.NumPron(i)!.Value, numDecimalFractionDigits, numberReading, out var result))
                return result;
        }
        return default;
    }

    private static NumberSuffixEuphony ApplyPron(Fb.PronReplacements p, ReadOnlySpan<byte> numberReadingLastWord)
    {
        var result = new NumberSuffixEuphony();
        if (p.Preserve)
        {
            result.Preserve = true;
        }
        else
        {
            if (p.GetNumBytes() is { } num)
            {
                result.NumberSuffixToReplace = numberReadingLastWord;
                result.NumberSuffixReplacement = num.AsSpan();
            }
            if (p.GetSufBytes() is { } suf)
            {
                result.CounterChange.Type = CounterSuffixChangeType.REPLACE;
                result.CounterChange.Replacement = suf.AsSpan();
            }
        }
        return result;
    }

    private static readonly (byte[] Arabic, byte[] Kanji, int Num)[] KSpecialNumbers =
    [
        ("10"u8.ToArray(), "十"u8.ToArray(), 10),
        ("14"u8.ToArray(), "十四"u8.ToArray(), 14),
        ("17"u8.ToArray(), "十七"u8.ToArray(), 17),
        ("24"u8.ToArray(), "二十四"u8.ToArray(), 24),
        ("27"u8.ToArray(), "二十七"u8.ToArray(), 27),
    ];

    public static NumberSuffixEuphony ApplyExceptionRule(Fb.ExceptionRuleValue rule, ReadOnlySpan<byte> number,
                                                         ReadOnlySpan<byte> numberReadingLastWord,
                                                         ReadOnlySpan<byte> codePointBefore)
    {
        var result = new NumberSuffixEuphony();

        if (rule.CodePointBeforeNeLength != 0 && !codePointBefore.IsEmpty)
        {
            for (int i = 0; i < rule.CodePointBeforeNeLength; ++i)
            {
                if (FbStringEquals(rule.CodePointBeforeNe(i), codePointBefore)) return result;
            }
        }

        if (rule.NumLength != 0)
        {
            int num = -1;
            bool special = false;
            foreach ((byte[] arabic, byte[] kanji, int n) in KSpecialNumbers)
            {
                if (number.SequenceEqual(arabic) || number.SequenceEqual(kanji))
                {
                    num = n;
                    special = true;
                    break;
                }
            }
            if (!special)
            {
                if (number.Length > 1 && number[0] == (byte)'0') number = number[1..];
                if (!number.IsEmpty)
                {
                    int codePoint = Utf8Decode.DecodeUtf8(number, out int codePointLen);
                    if (codePointLen == number.Length)
                    {
                        num = ToDigitArabicOrKanji(codePoint);
                    }
                }
            }
            if (num != -1)
            {
                for (int i = 0; i < rule.NumLength; ++i)
                {
                    Fb.NumberMatcher m = rule.Num(i)!.Value;
                    if (m.GetCodePointBeforeBytes() is not { } cpb || cpb.AsSpan().SequenceEqual(codePointBefore))
                    {
                        for (int j = 0; j < m.EqLength; ++j)
                        {
                            if (num == m.Eq(j))
                            {
                                return ApplyPron(m.Pron!.Value, numberReadingLastWord);
                            }
                        }
                    }
                }
            }
        }

        if (rule.LastDigitLength != 0)
        {
            int lastDigit = number.IsEmpty ? -1 : ToDigitArabicOrKanji(Utf8Decode.UnsafeLastUtf8CodePoint(number));
            if (lastDigit != -1)
            {
                for (int i = 0; i < rule.LastDigitLength; ++i)
                {
                    Fb.LastDigitMatcher m = rule.LastDigit(i)!.Value;
                    for (int j = 0; j < m.EqLength; ++j)
                    {
                        if (lastDigit == m.Eq(j))
                        {
                            return ApplyPron(m.Pron!.Value, numberReadingLastWord);
                        }
                    }
                }
            }
        }

        if (rule.NumTextLength != 0)
        {
            for (int i = 0; i < rule.NumTextLength; ++i)
            {
                Fb.NumTextMatcher m = rule.NumText(i)!.Value;
                for (int j = 0; j < m.EqLength; ++j)
                {
                    if (FbStringEquals(m.Eq(j), number)) return ApplyPron(m.Pron!.Value, numberReadingLastWord);
                }
            }
        }

        if (rule.Otherwise is { } otherwise) return ApplyPron(otherwise.Pron!.Value, numberReadingLastWord);
        return result;
    }
}
