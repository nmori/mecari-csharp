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

// C# port of mecari/util.h/.cc (C++ namespace `mecari_util`).

using System.Text;
using Mecari.Deps.Icu;
using Subako.Nlp.Unicode;

namespace Mecari;

/// <summary>Miscellaneous Unicode helpers (port of <c>mecari_util</c>).</summary>
public static class Util
{
    /// <summary>Whether the code point is a Unicode combining mark (U+20D0..U+20F0).</summary>
    public static bool IsCombiningMark(int c) => c >= 0x20D0 && c <= 0x20F0;

    /// <summary>Whether the code point is a text/emoji variation selector (U+FE00..U+FE0F).</summary>
    public static bool IsVariationSelector(int c) => c >= 0xFE00 && c <= 0xFE0F;

    /// <summary>Whether the code point is an Emoji modifier (U+1F3FB..U+1F3FF).</summary>
    public static bool IsEmojiModifier(int c) => c >= 0x1F3FB && c <= 0x1F3FF;

    /// <summary>
    /// Whether the code point is an Emoji tag code point.
    /// Tag code points are U+E0020..U+E0040 and U+E005B..U+E007F.
    /// </summary>
    public static bool IsEmojiTag(int c) =>
        (c >= 0xE0020 && c <= 0xE0040) || (c >= 0xE005B && c <= 0xE007F);

    /// <summary>
    /// Whether the text contains code points of more than 1 script (ignoring
    /// USCRIPT_INHERITED and USCRIPT_COMMON).
    /// </summary>
    public static bool IsMultipleScripts(ReadOnlySpan<byte> text)
    {
        UErrorCode err = UErrorCode.ZeroError;
        UScriptCode script = UScriptCode.Inherited;
        while (!text.IsEmpty && (script == UScriptCode.Inherited || script == UScriptCode.Common))
        {
            int codePoint = Utf8Decode.DecodeUtf8(text, out int cpLen);
            text = text[cpLen..];
            script = UScript.GetScript(codePoint, ref err);
        }
        while (!text.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(text, out int cpLen);
            text = text[cpLen..];
            UScriptCode cpScript = UScript.GetScript(codePoint, ref err);
            if (cpScript != script && cpScript != UScriptCode.Inherited && cpScript != UScriptCode.Common)
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc cref="IsMultipleScripts(ReadOnlySpan{byte})"/>
    public static bool IsMultipleScripts(string text) => IsMultipleScripts(Encoding.UTF8.GetBytes(text));

    /// <summary>
    /// Whether the text contains any code points that are "case-sensitive"
    /// (modifiable by case conversions).
    /// </summary>
    public static bool IsCaseSensitive(ReadOnlySpan<byte> text)
    {
        while (!text.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(text, out int len);
            text = text[len..];
            if (UChar.HasBinaryProperty(codePoint, UProperty.CaseSensitive)) return true;
        }
        return false;
    }

    /// <inheritdoc cref="IsCaseSensitive(ReadOnlySpan{byte})"/>
    public static bool IsCaseSensitive(string text) => IsCaseSensitive(Encoding.UTF8.GetBytes(text));

    /// <summary>Whether all the codepoint in text are uppercase (UCHAR_UPPERCASE).</summary>
    public static bool IsAllCaps(ReadOnlySpan<byte> text)
    {
        while (!text.IsEmpty)
        {
            int codePoint = Utf8Decode.DecodeUtf8(text, out int len);
            text = text[len..];
            if (!UChar.HasBinaryProperty(codePoint, UProperty.Uppercase)) return false;
        }
        return true;
    }

    /// <inheritdoc cref="IsAllCaps(ReadOnlySpan{byte})"/>
    public static bool IsAllCaps(string text) => IsAllCaps(Encoding.UTF8.GetBytes(text));

    public static bool IsAsciiVowel(byte ch)
    {
        byte c = ch is >= (byte)'a' and <= (byte)'z' ? (byte)(ch - 'a' + 'A') : ch;
        return c == 'A' || c == 'E' || c == 'I' || c == 'O' || c == 'U' || c == 'Y';
    }

    public static bool IsAsciiVowel(char ch) => ch < 0x80 && IsAsciiVowel((byte)ch);

    /// <summary>
    /// Returns true when the arguments are a lowercase Unicode category
    /// and an uppercase Unicode category.
    /// </summary>
    public static bool IsLowerThenUpper(sbyte category1, sbyte category2) =>
        category1 == (sbyte)UCharCategory.LowercaseLetter &&
        (category2 == (sbyte)UCharCategory.UppercaseLetter || category2 == (sbyte)UCharCategory.TitlecaseLetter);

    /// <summary>
    /// Returns true if this script is used by a language that does not require
    /// spaces between words.
    /// </summary>
    public static bool IsNonSpaceSegmentedScript(UScriptCode script) =>
        script == UScriptCode.Han ||
        script == UScriptCode.Hiragana ||
        script == UScriptCode.Japanese ||
        script == UScriptCode.Katakana ||
        script == UScriptCode.KatakanaOrHiragana ||
        script == UScriptCode.Thai ||
        script == UScriptCode.Lao ||
        script == UScriptCode.Khmer ||
        script == UScriptCode.Myanmar;

    /// <summary>
    /// Whether the code point is considered whitespace by Mecari.
    ///
    /// This matches the Unicode <c>White_Space</c> binary property (ICU
    /// <c>u_isUWhiteSpace</c>) and the definition in <c>char_category.cc</c>.
    /// </summary>
    // NB: This definition must match `char_category.cc`.
    public static bool IsWhitespace(int cp) => UChar.IsUWhiteSpace(cp);

    /// <summary>Strips Unicode whitespace according to what Mecari considers whitespace.</summary>
    public static ReadOnlySpan<byte> StripTrailingWhitespace(ReadOnlySpan<byte> input)
    {
        while (!input.IsEmpty)
        {
            int cp = Utf8Decode.DecodeUtf8(Utf8Decode.UnsafeLastUtf8CodePointSlice(input), out int cpLen);
            if (!IsWhitespace(cp)) return input;
            input = input[..^cpLen];
        }
        return input;
    }

    public static ReadOnlySpan<byte> StripLeadingWhitespace(ReadOnlySpan<byte> input)
    {
        while (!input.IsEmpty)
        {
            int cp = Utf8Decode.DecodeUtf8(input, out int cpLen);
            if (!IsWhitespace(cp)) return input;
            input = input[cpLen..];
        }
        return input;
    }

    public static ReadOnlySpan<byte> StripWhitespace(ReadOnlySpan<byte> input) =>
        StripTrailingWhitespace(StripLeadingWhitespace(input));

    /// <summary>Memory variant of <see cref="StripWhitespace(ReadOnlySpan{byte})"/>.</summary>
    public static ReadOnlyMemory<byte> StripWhitespace(ReadOnlyMemory<byte> input)
    {
        ReadOnlySpan<byte> span = input.Span;
        ReadOnlySpan<byte> leading = StripLeadingWhitespace(span);
        int start = span.Length - leading.Length;
        return input.Slice(start, StripTrailingWhitespace(leading).Length);
    }
}
