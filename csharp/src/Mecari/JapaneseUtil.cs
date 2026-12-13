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


// C# port of mecari/japanese_util.h/.cc (C++ namespace `mecari::japanese_util`).

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Mecari.Deps.Re2;
using Mecari.Internal;
using Subako.Nlp.Unicode;

namespace Mecari;

public enum VowelType
{
    None,

    /// <summary>あかさたなはまやらわがざだばぱぁゃゎ</summary>
    A,

    /// <summary>いきしちにひみりぎじぢびぴぃ</summary>
    I,

    /// <summary>うくすつぬふむゆるゔぐずづぶぷぅゅ</summary>
    U,

    /// <summary>えけせてねへめれげぜでべぺぇ</summary>
    E,

    /// <summary>おこそとのほもよろをごぞどぼぽぉょ</summary>
    O,
}

/// <summary>Japanese text helpers working on UTF-8 bytes (port of <c>japanese_util</c>).</summary>
public static class JapaneseUtil
{
    // C++ compares `char` values, which are signed on the reference platforms;
    // reading past the end yields the std::string NUL terminator.
    private static sbyte At(Span<byte> s, int i) => i < s.Length ? (sbyte)s[i] : (sbyte)0;

    /// <summary>Converts all Katakana characters to Hiragana where possible, in place.</summary>
    public static void ToHiraganaInPlace(Span<byte> s)
    {
        for (int i = 0; i < s.Length; ++i)
        {
            // Katakana block is from E3 82 A0 (U+30A0) to E3 83 BF (U+30FF).
            // https://en.wikipedia.org/wiki/Katakana_(Unicode_block)
            if (At(s, i) == unchecked((sbyte)0xE3) &&
                (At(s, i + 1) == unchecked((sbyte)0x82) || At(s, i + 1) == unchecked((sbyte)0x83)) &&
                At(s, i + 2) != 0)
            {
                sbyte s1 = At(s, i + 1);
                sbyte s2 = At(s, i + 2);
                // Corresponding Hiragana only exists for Katakana in these ranges:
                if ((s1 == unchecked((sbyte)0x82) && s2 >= unchecked((sbyte)0xA1)) ||
                    (s1 == unchecked((sbyte)0x83) &&
                     (s2 <= unchecked((sbyte)0xB6) ||
                      (/* ヽ and ヾ */ s2 == unchecked((sbyte)0xBD) || s2 == unchecked((sbyte)0xBE)))))
                {
                    if (s2 >= unchecked((sbyte)0xA0))
                    {
                        s[i + 1] = unchecked((byte)(s[i + 1] - 1));
                        s[i + 2] = unchecked((byte)(s[i + 2] - 0x20));
                    }
                    else
                    {
                        s[i + 1] = unchecked((byte)(s[i + 1] - 2));
                        s[i + 2] = unchecked((byte)(s[i + 2] + 0x20));
                    }
                }
                i += 2;
            }
        }
    }

    /// <summary>Converts all Katakana characters to Hiragana where possible.</summary>
    public static byte[] ToHiragana(ReadOnlySpan<byte> katakana)
    {
        byte[] output = katakana.ToArray();
        ToHiraganaInPlace(output);
        return output;
    }

    /// <inheritdoc cref="ToHiragana(ReadOnlySpan{byte})"/>
    public static string ToHiragana(string katakana) =>
        Encoding.UTF8.GetString(ToHiragana(Encoding.UTF8.GetBytes(katakana)));

    /// <summary>Converts all Hiragana characters to Katakana where possible, in place.</summary>
    public static void ToKatakanaInPlace(Span<byte> s)
    {
        for (int i = 0; i < s.Length; ++i)
        {
            // Hiragana block is from E3 81 81 (U+3041) to E3 82 9F (U+309F).
            // https://en.wikipedia.org/wiki/Katakana_(Unicode_block)
            if (At(s, i) == unchecked((sbyte)0xE3) &&
                (At(s, i + 1) == unchecked((sbyte)0x81) || At(s, i + 1) == unchecked((sbyte)0x82)) &&
                At(s, i + 2) != 0)
            {
                sbyte s1 = At(s, i + 1);
                sbyte s2 = At(s, i + 2);
                // Corresponding Katakana only exists for Hiragana in these ranges:
                if (s1 == unchecked((sbyte)0x81) ||
                    (s1 == unchecked((sbyte)0x82) &&
                     (s2 < unchecked((sbyte)0x97) ||
                      (/* ゝ and ゞ*/ s2 == unchecked((sbyte)0x9D) || s2 == unchecked((sbyte)0x9E)))))
                {
                    if (s2 < unchecked((sbyte)0xA0))
                    {
                        s[i + 1] = unchecked((byte)(s[i + 1] + 1));
                        s[i + 2] = unchecked((byte)(s[i + 2] + 0x20));
                    }
                    else
                    {
                        s[i + 1] = unchecked((byte)(s[i + 1] + 2));
                        s[i + 2] = unchecked((byte)(s[i + 2] - 0x20));
                    }
                }
                i += 2;
            }
        }
    }

    /// <summary>Converts all Hiragana characters to Katakana where possible.</summary>
    public static byte[] ToKatakana(ReadOnlySpan<byte> hiragana)
    {
        byte[] output = hiragana.ToArray();
        ToKatakanaInPlace(output);
        return output;
    }

    /// <inheritdoc cref="ToKatakana(ReadOnlySpan{byte})"/>
    public static string ToKatakana(string hiragana) =>
        Encoding.UTF8.GetString(ToKatakana(Encoding.UTF8.GetBytes(hiragana)));

    private static readonly (byte[] From, byte[] To)[] SmallKanaReplacements = AbslStrings.Utf8Replacements(
        // Characters used to transcribe Ainu:
        ("ㇰ", "く"),
        ("ㇱ", "し"),
        ("ㇲ", "す"),
        ("ㇳ", "と"),
        ("ㇴ", "ぬ"),
        ("ㇵ", "は"),
        ("ㇶ", "ひ"),
        ("ㇷ", "ふ"),
        ("ㇸ", "へ"),
        ("ㇹ", "ほ"),
        ("ㇺ", "む"),
        ("ㇻ", "ら"),
        ("ㇼ", "り"),
        ("ㇽ", "る"),
        ("ㇾ", "れ"),
        ("ㇿ", "ろ"),
        ("ヵ", "か"),  // This is also used in Japanese, e.g. 一ヵ月
        ("ㇷ゚", "ぷ"),
        ("セ゚", "せ"),
        ("ツ゚", "とぅ"),
        ("ト゚", "とぅ"),
        // ヶ is commonly used as か, not け!
        // See https://en.wiktionary.org/wiki/%E3%83%B6.
        ("ヶ", "か"),
        // Not commonly used:
        ("ゕ", "か"),
        ("ゖ", "け"));

    /// <summary>
    /// Converts a kana sequence to hiragana.
    ///
    /// This is similar to converting all katakana to hiragana, except it
    /// also replace small form kana from the Katakana Phonetic Extensions block,
    /// and also ゕ and ゖ, with regular Hiragana.
    /// Note that this replaces ヶ with か rather than け.
    /// </summary>
    public static byte[] KanaToHiraganaReading(ReadOnlySpan<byte> kana)
    {
        // Convert small kana.
        byte[] result = AbslStrings.StrReplaceAll(kana, SmallKanaReplacements);
        // Convert remaining Katakana to Hiragana.
        ToHiraganaInPlace(result);
        return result;
    }

    /// <inheritdoc cref="KanaToHiraganaReading(ReadOnlySpan{byte})"/>
    public static string KanaToHiraganaReading(string kana) =>
        Encoding.UTF8.GetString(KanaToHiraganaReading(Encoding.UTF8.GetBytes(kana)));

    /// <summary>
    /// Returns true if a code point is a kana.
    /// The following code points are considered kana:
    /// * U'ー'
    /// * Primary script: USCRIPT_KATAKANA
    /// * Primary script: USCRIPT_HIRAGANA
    /// </summary>
    public static bool IsKana(int c)
    {
        if (c == 'ー') return true;
        UErrorCode err = UErrorCode.ZeroError;
        UScriptCode script = UScript.GetScript(c, ref err);
        return script == UScriptCode.Katakana || script == UScriptCode.Hiragana;
    }

    /// <summary>
    /// Returns true if the string is not empty and consists entirely of Hiragana
    /// and/or Katakana.
    /// </summary>
    public static bool IsKana(ReadOnlySpan<byte> input)
    {
        if (input.IsEmpty) return false;
        do
        {
            if (!IsKana(Utf8Decode.UnsafeConsumeFirstUtf8CodePoint(ref input))) return false;
        } while (!input.IsEmpty);
        return true;
    }

    /// <inheritdoc cref="IsKana(ReadOnlySpan{byte})"/>
    public static bool IsKana(string input) => IsKana(Encoding.UTF8.GetBytes(input));

    /// <summary>Returns true if a code point is Kanji (Primary script: <c>USCRIPT_HAN</c>).</summary>
    public static bool IsKanji(int c)
    {
        UErrorCode err = UErrorCode.ZeroError;
        return UScript.GetScript(c, ref err) == UScriptCode.Han;
    }

    /// <summary>
    /// Returns true if the code point is one of ーぁぃぅぇぉゃゅょゎ.
    /// These small kana are not allowed to start a pronunciation.
    /// </summary>
    public static bool IsHiraganaYoon(int c) =>
        c == 'ー' || c == 'ぁ' || c == 'ぃ' || c == 'ぅ' || c == 'ぇ' ||
        c == 'ぉ' || c == 'ゃ' || c == 'ゅ' || c == 'ょ' || c == 'ゎ';

    /// <summary>
    /// Whether the pron starts with one of ーぁぃぅぇぉゃゅょゎ.
    ///
    /// * Includes the prolonged sound mark ー, which isn't actually yōon.
    /// * Does not include ゐ and ゑ. They are obsolete and small kana for them are
    ///   not in Unicode.
    /// * Does not include other small kana that do not indicate yōon, such as
    /// っゕゖ.
    ///
    /// See https://en.wikipedia.org/wiki/Y%C5%8Don
    /// </summary>
    public static bool StartsWithHiraganaYoon(ReadOnlySpan<byte> pron)
    {
        const int kKanaUtf8Size = 3;
        return pron.Length >= kKanaUtf8Size && IsHiraganaYoon(Utf8Decode.UnsafeFirstUtf8CodePoint(pron));
    }

    /// <summary>
    /// Same as <see cref="IsValidPron(ReadOnlySpan{byte})"/> but throws an
    /// InvalidArgument <see cref="StatusException"/> with details about why the
    /// pron is invalid.
    /// </summary>
    public static void ValidatePron(ReadOnlySpan<byte> pron)
    {
        var errorMessage = new StringBuilder();
        if (StartsWithHiraganaYoon(pron))
        {
            errorMessage.Append("cannot start with ")
                .Append(Encoding.UTF8.GetString(Utf8Decode.UnsafeFirstUtf8CodePointSlice(pron)));
        }

        ReadOnlySpan<byte> remaining = pron;
        while (!remaining.IsEmpty)
        {
            int cp = Utf8Decode.DecodeUtf8(remaining, out int cpLen);
            UBlockCode block = UChar.GetBlockCode(cp);
            if (block != UBlockCode.Hiragana && cp != 'ー')
            {
                if (errorMessage.Length != 0) errorMessage.Append("; ");
                errorMessage.Append("expected Hiragana, got ")
                    .Append(UChar.GetPropertyValueName(UProperty.Block, (int)block,
                        UPropertyNameChoice.ShortPropertyName))
                    .Append(' ');
                if (UChar.IsPrint(cp))
                {
                    errorMessage.Append(Encoding.UTF8.GetString(remaining[..cpLen]));
                }
                else
                {
                    errorMessage.Append("U+").Append((uint)cp);
                }
                break;
            }
            remaining = remaining[cpLen..];
        }

        if (errorMessage.Length != 0) throw Status.InvalidArgument(errorMessage.ToString());
    }

    /// <inheritdoc cref="ValidatePron(ReadOnlySpan{byte})"/>
    public static void ValidatePron(string pron) => ValidatePron(Encoding.UTF8.GetBytes(pron));

    private static readonly Lazy<Re2Regex> HiraganaRe = new(() => new Re2Regex("[\\p{Hiragana}ー]+"));
    private static readonly Lazy<Re2Regex> NeverAllowedRe = new(() => new Re2Regex("[ゖゕゝゞ]"));

    /// <summary>
    /// Returns true if <paramref name="pron"/> is a valid pron.
    /// Valid prons are non-empty strings that consist of Hiragana and "ー" and
    /// do not start with yoon.
    /// </summary>
    public static bool IsValidPron(ReadOnlySpan<byte> pron) =>
        !StartsWithHiraganaYoon(pron) && Re2Regex.FullMatch(pron, HiraganaRe.Value) &&
        !Re2Regex.PartialMatch(pron, NeverAllowedRe.Value);

    /// <inheritdoc cref="IsValidPron(ReadOnlySpan{byte})"/>
    public static bool IsValidPron(string pron) => IsValidPron(Encoding.UTF8.GetBytes(pron));

    // NOTE: IsNumber and IsDecimal do not support "," group separators
    // because these are stripped by normalization.
    // Negative numbers are not supported because "-" is a separate token.

    private static readonly Lazy<Re2Regex> NumberRe =
        new(() => new Re2Regex("[0-9零〇一二三四五六七八九十百千万億兆参壱弐拾阡萬]+"));

    /// <summary>
    /// Whether the input is a Japanese or Arabic number.
    /// Returns false for negative numbers and decimals.
    /// </summary>
    public static bool IsNumber(ReadOnlySpan<byte> input) => Re2Regex.FullMatch(input, NumberRe.Value);

    /// <inheritdoc cref="IsNumber(ReadOnlySpan{byte})"/>
    public static bool IsNumber(string input) => IsNumber(Encoding.UTF8.GetBytes(input));

    private static readonly Lazy<Re2Regex> DecimalRe = new(() => new Re2Regex(@"\d+(\.\d+)?"));

    /// <summary>
    /// Whether the input is an Arabic number with an optional decimal part.
    /// Returns false for negative numbers.
    /// </summary>
    public static bool IsDecimal(ReadOnlySpan<byte> input) => Re2Regex.FullMatch(input, DecimalRe.Value);

    /// <inheritdoc cref="IsDecimal(ReadOnlySpan{byte})"/>
    public static bool IsDecimal(string input) => IsDecimal(Encoding.UTF8.GetBytes(input));

    private static readonly Lazy<Re2Regex> SpecialSoundRe = new(() => new Re2Regex("[ゃゅょーんっ]"));

    /// <summary>Whether the <paramref name="input"/> contains any of ゃゅょーんっ.</summary>
    public static bool IsSpecialSound(ReadOnlySpan<byte> input) => Re2Regex.PartialMatch(input, SpecialSoundRe.Value);

    /// <inheritdoc cref="IsSpecialSound(ReadOnlySpan{byte})"/>
    public static bool IsSpecialSound(string input) => IsSpecialSound(Encoding.UTF8.GetBytes(input));

    /// <summary>Whether the input starts with a hiragana that can be preceded by っ.</summary>
    public static bool StartsWithGeminatableHiragana(ReadOnlySpan<byte> input)
    {
        if (input.IsEmpty) return false;
        int cp = Utf8Decode.UnsafeFirstUtf8CodePoint(input);

        // To extract all of the geminated prons in the dictionary, run:
        /*
         rg -i '^.*?pron:[^\t]*っ([^_\t]).*$' \
            ~/mecari-cache/dic_*.ltsv --no-filename -r '$1' | sort | uniq
        */

        // See https://en.wikipedia.org/wiki/Hiragana_(Unicode_block)
        return (cp >= 'か' && cp <= 'ぢ') || (cp >= 'っ' && cp <= 'も') ||
               cp == 'や' || cp == 'ゆ' || cp == 'よ' ||
               (cp >= 'ら' && cp <= 'ろ') || (cp >= 'わ' && cp <= 'ゑ') ||
               cp == 'ん';
    }

    /// <inheritdoc cref="StartsWithGeminatableHiragana(ReadOnlySpan{byte})"/>
    public static bool StartsWithGeminatableHiragana(string input) =>
        StartsWithGeminatableHiragana(Encoding.UTF8.GetBytes(input));

    private static readonly HashSet<byte[]> IngBefore = new(
        new[] { "い", "き", "し", "ち", "に", "ひ", "み", "り", "ゐ", "ぎ", "じ", "ぢ", "び", "ぴ", "ぃ" }
            .Select(Encoding.UTF8.GetBytes),
        Mecari.Deps.Collections.ByteArrayComparer.Instance);

    /// <summary>
    /// Returns predicted accent type of adopted word given <paramref name="pronHiragana"/>
    /// using a set of rules. The pron must be in hiragana.
    /// </summary>
    public static uint DefaultForeignWordAccentType(ReadOnlySpan<byte> pronHiragana)
    {
        // Simple rule to predict accent type for foreign words:
        // 1. set atype = N - 2 (atype = accent type, N = number of moras).
        // 2. if N <= 3, atype = 1.
        // 3. if N > 4 && pron is ending with い行 + んぐ (ing), atype = 0.
        // 4. if the word is not ending with "ーん" but the last mora is ん,
        // っ or ー, --atype.
        // 5. if mora specified by atype (accent position) is either ん, ー, or っ,
        // --atype.
        // 6. if atype < 1, atype = 1.
        static bool IsSuffixIng(ReadOnlySpan<byte> pron)
        {
            const int kBeforeSize = 3;  // 1 hiragana
            ReadOnlySpan<byte> kEnd = "んぐ"u8;
            int kSize = kBeforeSize + kEnd.Length;
            return pron.Length >= kSize &&
                   IngBefore.Contains(pron.Slice(pron.Length - kSize, kBeforeSize).ToArray()) &&
                   pron.EndsWith(kEnd);
        }
        static bool IsNonAccentMora(ReadOnlySpan<byte> m) =>
            m.SequenceEqual("ん"u8) || m.SequenceEqual("ー"u8) || m.SequenceEqual("っ"u8);

        var mora = new List<(int Offset, int Length)>();
        for (var it = new MoraIterator(pronHiragana, NonMoraHandling.OmitNonMora); !it.AtEnd; it.Increment())
        {
            mora.Add((it.CurrentOffset, it.CurrentLength));
        }
        int numMora = mora.Count;
        if (numMora <= 3) return 1;  // num_mora <= 3 --> type 1.
        if (numMora > 4 && IsSuffixIng(pronHiragana)) return 0;
        int accentPosition = mora.Count - 3;  // 0-based index.
        if (!pronHiragana.EndsWith("ーん"u8) &&
            IsNonAccentMora(pronHiragana.Slice(mora[^1].Offset, mora[^1].Length)))
        {
            --accentPosition;
        }
        while (accentPosition >= 1 &&
               IsNonAccentMora(pronHiragana.Slice(mora[accentPosition].Offset, mora[accentPosition].Length)))
        {
            --accentPosition;
        }
        return (uint)(Math.Max(accentPosition, 0) + 1);  // 1-based index.
    }

    /// <inheritdoc cref="DefaultForeignWordAccentType(ReadOnlySpan{byte})"/>
    public static uint DefaultForeignWordAccentType(string pronHiragana) =>
        DefaultForeignWordAccentType(Encoding.UTF8.GetBytes(pronHiragana));

    /// <summary>
    /// Returns the vowel type of a Hiragana code point.
    /// E.g. GetHiraganaVowelType('か') == VowelType.A
    /// </summary>
    public static VowelType GetHiraganaVowelType(int cp) => cp switch
    {
        // あかさたなはまやらわがざだばぱぁゃゎ
        'あ' or 'か' or 'さ' or 'た' or 'な' or 'は' or 'ま' or 'や' or 'ら' or 'わ' or
            'が' or 'ざ' or 'だ' or 'ば' or 'ぱ' or 'ぁ' or 'ゃ' or 'ゎ' => VowelType.A,
        // いきしちにひみりぎじぢびぴぃ
        'い' or 'き' or 'し' or 'ち' or 'に' or 'ひ' or 'み' or 'り' or 'ぎ' or 'じ' or
            'ぢ' or 'び' or 'ぴ' or 'ぃ' => VowelType.I,
        // うくすつぬふむゆるゔぐずづぶぷぅゅ
        'う' or 'く' or 'す' or 'つ' or 'ぬ' or 'ふ' or 'む' or 'ゆ' or 'る' or 'ゔ' or
            'ぐ' or 'ず' or 'づ' or 'ぶ' or 'ぷ' or 'ぅ' or 'ゅ' => VowelType.U,
        // えけせてねへめれげぜでべぺぇ
        'え' or 'け' or 'せ' or 'て' or 'ね' or 'へ' or 'め' or 'れ' or 'げ' or 'ぜ' or
            'で' or 'べ' or 'ぺ' or 'ぇ' => VowelType.E,
        // おこそとのほもよろをごぞどぼぽぉょ
        'お' or 'こ' or 'そ' or 'と' or 'の' or 'ほ' or 'も' or 'よ' or 'ろ' or 'を' or
            'ご' or 'ぞ' or 'ど' or 'ぼ' or 'ぽ' or 'ぉ' or 'ょ' => VowelType.O,
        _ => VowelType.None,
    };
}
