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

// C# port of subako_nlp/unicode/utf8_decode.h/.cc.
//
// The decoding functions reproduce the C++ behavior on ill-formed input
// exactly (which byte patterns are rejected, the replacement value and the
// advance length of 1), because lattice construction depends on it.

using System.Runtime.CompilerServices;
using Mecari.Deps.Abseil;

namespace Subako.Nlp.Unicode;

/// <summary>UTF-8 decoding helpers (port of <c>utf8_decode.h</c>).</summary>
public static class Utf8Decode
{
    /// <summary><c>kMaxCodePoint</c>.</summary>
    public const int MaxCodePoint = 0x10FFFF;

    /// <summary><c>kReplacementCharacter</c> (U+FFFD).</summary>
    public const int ReplacementCharacter = 0xFFFD;

    /// <summary><c>kReplacementCharacterUtf8</c>: U+FFFD encoded as UTF-8.</summary>
    public static ReadOnlySpan<byte> ReplacementCharacterUtf8 => [0xEF, 0xBF, 0xBD];

    /// <summary>
    /// Return (x &amp; 0xC0) == 0x80;
    /// Since trail bytes are always in [0x80, 0xBF], we can optimize:
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsTrailByte(byte x) => (sbyte)x < -0x40;

    /// <summary>Returns <c>true</c> iff the <paramref name="c"/> is in the Unicode code points range.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsValidCodePoint(int c) =>
        ((uint)c < 0xD800) || ((uint)c >= 0xE000 && (uint)c <= MaxCodePoint);

    private static bool Is2ByteLead(byte c) => (c & 0xE0) == 0xC0;

    private static bool Is3ByteLead(byte c) => (c & 0xF0) == 0xE0;

    private static bool Is4ByteLead(byte c) => (c & 0xF8) == 0xF0;

    private static int Decode2Byte(byte c1, byte c2) =>
        ((c1 & 0x1F) << 6) | (c2 & 0x3F);

    private static int Decode3Byte(byte c1, byte c2, byte c3) =>
        ((c1 & 0x0F) << 12) | ((c2 & 0x3F) << 6) | (c3 & 0x3F);

    private static int Decode4Byte(byte c1, byte c2, byte c3, byte c4) =>
        ((c1 & 0x07) << 18) | ((c2 & 0x3F) << 12) | ((c3 & 0x3F) << 6) | (c4 & 0x3F);

    private static bool IsValid2Byte(int cp) => cp >= 0x0080 && IsValidCodePoint(cp);

    private static bool IsValid3Byte(int cp) => cp >= 0x0800 && IsValidCodePoint(cp);

    private static bool IsValid4Byte(int cp) => cp >= 0x10000 && IsValidCodePoint(cp);

    /// <summary>
    /// Checks that the input is well-formed UTF-8 and all code points are within
    /// the Unicode range.
    /// </summary>
    public static bool IsStructurallyValidUtf8(ReadOnlySpan<byte> str)
    {
        while (!str.IsEmpty)
        {
            if (!DecodeUtf8(str, out _, out int cpLen)) return false;
            str = str[cpLen..];
        }
        return true;
    }

    /// <summary>
    /// Decodes a single code point from the input.
    /// On error returns false.
    ///
    /// The input must not be empty.
    /// </summary>
    public static bool DecodeUtf8(ReadOnlySpan<byte> input, out int codePoint, out int utf8Len)
    {
        int len = input.Length;
        byte b0 = input[0];

        if (b0 < 0x80)
        {
            utf8Len = 1;
            codePoint = b0;
            return true;
        }
        if (len >= 2 && Is2ByteLead(b0))
        {
            int cp = Decode2Byte(b0, input[1]);
            if (IsTrailByte(input[1]) && IsValid2Byte(cp))
            {
                utf8Len = 2;
                codePoint = cp;
                return true;
            }
        }
        else if (len >= 3 && Is3ByteLead(b0))
        {
            int cp = Decode3Byte(b0, input[1], input[2]);
            if (IsTrailByte(input[1]) && IsTrailByte(input[2]) && IsValid3Byte(cp))
            {
                utf8Len = 3;
                codePoint = cp;
                return true;
            }
        }
        else if (len >= 4 && Is4ByteLead(b0))
        {
            int cp = Decode4Byte(b0, input[1], input[2], input[3]);
            if (IsTrailByte(input[1]) && IsTrailByte(input[2]) &&
                IsTrailByte(input[3]) && IsValid4Byte(cp))
            {
                utf8Len = 4;
                codePoint = cp;
                return true;
            }
        }
        codePoint = 0;
        utf8Len = 0;
        return false;
    }

    /// <summary>
    /// Decodes a single code point from the input.
    /// On error returns <see cref="ReplacementCharacter"/> and sets <paramref name="mblen"/> to 1.
    ///
    /// The input must not be empty.
    /// </summary>
    public static int DecodeUtf8(ReadOnlySpan<byte> input, out int mblen)
    {
        if (!DecodeUtf8(input, out int cp, out mblen))
        {
            mblen = 1;
            return ReplacementCharacter;
        }
        return cp;
    }

    /// <summary>
    /// Decodes the last code point from the input.
    /// On error returns false.
    ///
    /// The input must not be empty.
    /// </summary>
    public static bool DecodeLastUtf8(ReadOnlySpan<byte> input, out int codePoint, out int utf8Len)
    {
        codePoint = 0;
        utf8Len = 0;
        int last = input.Length - 1;
        byte c0 = input[last];
        if (c0 < 0x80)
        {
            utf8Len = 1;
            codePoint = c0;
            return true;
        }
        if (last == 0) return false;
        byte c1 = input[last - 1];
        if (IsTrailByte(c1))
        {
            if (last == 1) return false;
            byte c2 = input[last - 2];
            if (IsTrailByte(c2))
            {
                if (last == 2) return false;
                byte c3 = input[last - 3];
                if (IsTrailByte(c3)) return false;
                int cp = Decode4Byte(c3, c2, c1, c0);
                if (!IsValid4Byte(cp)) return false;
                utf8Len = 4;
                codePoint = cp;
                return true;
            }
            else
            {
                if (!Is3ByteLead(c2)) return false;
                int cp = Decode3Byte(c2, c1, c0);
                if (!IsValid3Byte(cp)) return false;
                utf8Len = 3;
                codePoint = cp;
                return true;
            }
        }
        else
        {
            if (!Is2ByteLead(c1)) return false;
            int cp = Decode2Byte(c1, c0);
            if (!IsValid2Byte(cp)) return false;
            utf8Len = 2;
            codePoint = cp;
            return true;
        }
    }

    /// <summary>
    /// Decodes the last code point from the input.
    /// On error returns <see cref="ReplacementCharacter"/> and sets <paramref name="mblen"/> to 1.
    ///
    /// The input must not be empty.
    /// </summary>
    public static int DecodeLastUtf8(ReadOnlySpan<byte> input, out int mblen)
    {
        if (!DecodeLastUtf8(input, out int cp, out mblen))
        {
            mblen = 1;
            return ReplacementCharacter;
        }
        return cp;
    }

    /// <summary>
    /// Returns the value of the first code point in the given UTF-8 input and
    /// removes it from the input.
    ///
    /// Throws InvalidArgument if the input does not begin with a valid UTF-8 code point.
    ///
    /// The input must not be empty.
    /// </summary>
    public static int ConsumeFirstUtf8CodePoint(ref ReadOnlySpan<byte> input)
    {
        if (!DecodeUtf8(input, out int result, out int len))
        {
            throw Status.InvalidArgument("Invalid UTF-8");
        }
        input = input[len..];
        return result;
    }

    /// <summary>
    /// Decodes the first code point, removes it from the input,
    /// and sets <paramref name="cpUtf8"/> to the removed input slice and
    /// <paramref name="cp"/> to the decoded code point.
    ///
    /// Throws InvalidArgument if the input does not begin with a valid UTF-8 code point.
    ///
    /// The input must not be empty.
    /// </summary>
    public static void ConsumeFirstUtf8CodePoint(ref ReadOnlySpan<byte> input, out ReadOnlySpan<byte> cpUtf8,
        out int cp)
    {
        if (!DecodeUtf8(input, out cp, out int len))
        {
            throw Status.InvalidArgument("Invalid UTF-8");
        }
        cpUtf8 = input[..len];
        input = input[len..];
    }

    /// <summary>
    /// Returns the value of the last code point in the given UTF-8 input and
    /// removes it from the input.
    ///
    /// Throws InvalidArgument if the input does not end with a valid UTF-8 code point.
    ///
    /// The input must not be empty.
    /// </summary>
    public static int ConsumeLastUtf8CodePoint(ref ReadOnlySpan<byte> input)
    {
        if (!DecodeLastUtf8(input, out int result, out int len))
        {
            throw Status.InvalidArgument("Invalid UTF-8");
        }
        input = input[..^len];
        return result;
    }

    /// <summary>
    /// Decodes the last code point, removes it from the input.
    /// Throws InvalidArgument on invalid UTF-8.
    ///
    /// The input must not be empty.
    /// </summary>
    public static void ConsumeLastUtf8CodePoint(ref ReadOnlySpan<byte> input, out ReadOnlySpan<byte> cpUtf8,
        out int cp)
    {
        if (!DecodeLastUtf8(input, out cp, out int len))
        {
            throw Status.InvalidArgument("Invalid UTF-8");
        }
        cpUtf8 = input[^len..];
        input = input[..^len];
    }

    /// <summary>
    /// Returns the position of the last UTF-8 code point.
    /// Input must be valid non-empty UTF-8.
    /// </summary>
    public static int UnsafeLastUtf8CodePointStart(ReadOnlySpan<byte> input)
    {
        int end = input.Length;
        while (IsTrailByte(input[--end]))
        {
        }
        return end;
    }

    /// <summary>Input must be non-empty and structurally valid.</summary>
    public static ReadOnlySpan<byte> UnsafeLastUtf8CodePointSlice(ReadOnlySpan<byte> input) =>
        input[UnsafeLastUtf8CodePointStart(input)..];

    /// <summary>
    /// Returns the value of the last code point in the given UTF-8 input.
    /// Input must be non-empty and structurally valid.
    /// </summary>
    public static int UnsafeLastUtf8CodePoint(ReadOnlySpan<byte> input) => DecodeLastUtf8(input, out _);

    /// <summary>
    /// Returns the value of the last code point in the given UTF-8 input and
    /// removes it. Input must be non-empty and structurally valid.
    /// </summary>
    public static int UnsafeConsumeLastUtf8CodePoint(ref ReadOnlySpan<byte> input)
    {
        int result = DecodeLastUtf8(input, out int len);
        input = input[..^len];
        return result;
    }

    /// <summary>
    /// Consumes the last UTF-8 code point from the input.
    /// The input must be non-empty and valid UTF-8.
    /// </summary>
    public static ReadOnlySpan<byte> UnsafeConsumeLastUtf8CodePointSlice(ref ReadOnlySpan<byte> input)
    {
        ReadOnlySpan<byte> result = UnsafeLastUtf8CodePointSlice(input);
        input = input[..^result.Length];
        return result;
    }

    /// <summary>
    /// Returns the value of the first code point in the given UTF-8 input
    /// and removes it from the input.
    ///
    /// The input must be non-empty and valid UTF-8.
    /// </summary>
    public static int UnsafeConsumeFirstUtf8CodePoint(ref ReadOnlySpan<byte> input)
    {
        int result = DecodeUtf8(input, out int len);
        input = input[len..];
        return result;
    }

    /// <summary>
    /// Returns the number of code units in the first code point of
    /// UTF-8-encoded text starting with <paramref name="firstByte"/>.
    ///
    /// Returns 1 if it is not a valid UTF-8 leading byte.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FirstUtf8CodePointLen(byte firstByte)
    {
        // A lookup table of 2-bit values in [0, 3] range, representing code point
        // length - 1. Generated with the following code:
        // $ ruby -e 'p "0000000000000000000000001111223".reverse.to_i(4).to_s(16)'
        const ulong kLookup = 0x3a55000000000000UL;
        return (int)((kLookup >> (2 * (firstByte >> 3))) & 0x3) + 1;
    }

    /// <summary>
    /// Returns the number of code units in the first code point of UTF-8-encoded
    /// <paramref name="src"/>. <paramref name="src"/> must not be empty.
    ///
    /// Returns 1 if <paramref name="src"/> does not start with a valid UTF-8 leading byte.
    /// </summary>
    public static int FirstUtf8CodePointLen(ReadOnlySpan<byte> src) => FirstUtf8CodePointLen(src[0]);

    /// <summary>
    /// Returns the substring of the first code point in the given UTF-8 input.
    /// The input must be non-empty and valid UTF-8.
    /// </summary>
    public static ReadOnlySpan<byte> UnsafeFirstUtf8CodePointSlice(ReadOnlySpan<byte> input) =>
        input[..Math.Min(FirstUtf8CodePointLen(input[0]), input.Length)];

    /// <summary>
    /// Returns the value of the first code point in the given UTF-8 input.
    /// Input must be non-empty and structurally valid.
    /// </summary>
    public static int UnsafeFirstUtf8CodePoint(ReadOnlySpan<byte> input) =>
        DecodeUtf8(UnsafeFirstUtf8CodePointSlice(input), out _);

    /// <summary>
    /// Consumes the first UTF-8 code point from the input.
    /// The input must be non-empty and valid UTF-8.
    /// </summary>
    public static ReadOnlySpan<byte> UnsafeConsumeFirstUtf8CodePointSlice(ref ReadOnlySpan<byte> input)
    {
        int len = Math.Min(FirstUtf8CodePointLen(input[0]), input.Length);
        ReadOnlySpan<byte> result = input[..len];
        input = input[len..];
        return result;
    }

    /// <summary>
    /// Returns number of Unicode code points in UTF-8 string. Throws
    /// InvalidArgument on invalid UTF-8 string.
    /// </summary>
    public static int Utf8StrLen(ReadOnlySpan<byte> input)
    {
        int length = 0;
        ReadOnlySpan<byte> remaining = input;
        while (!remaining.IsEmpty)
        {
            if (!DecodeUtf8(remaining, out _, out int cpLen))
            {
                throw Status.InvalidArgument($"Invalid UTF-8 at byte {input.Length - remaining.Length}");
            }
            remaining = remaining[cpLen..];
            ++length;
        }
        return length;
    }

    /// <summary>
    /// Converts an input UTF-8 string into a list of slices representing
    /// individual Unicode code points. Throws InvalidArgument on invalid UTF-8.
    /// </summary>
    public static List<ReadOnlyMemory<byte>> Utf8CodePointSlices(ReadOnlyMemory<byte> input)
    {
        var characters = new List<ReadOnlyMemory<byte>>();
        int offset = 0;
        ReadOnlySpan<byte> span = input.Span;
        while (offset < span.Length)
        {
            if (!DecodeUtf8(span[offset..], out _, out int len))
            {
                // ABSL_RETURN_IF_ERROR(...) << " at byte " << offset annotates the
                // original message (absl::StatusBuilder's default join style).
                throw Status.InvalidArgument($"Invalid UTF-8;  at byte {offset}");
            }
            characters.Add(input.Slice(offset, len));
            offset += len;
        }
        return characters;
    }
}
