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

// C# port of subako_nlp/unicode/utf8_encode.h/.cc.

namespace Subako.Nlp.Unicode;

/// <summary>UTF-8 encoding helpers (port of <c>utf8_encode.h</c>).</summary>
public static class Utf8Encode
{
    /// <summary>
    /// Encodes a single code point.
    /// Output must be at least 4 bytes long.
    /// Returns the number of code units in the encoded code point.
    ///
    /// <paramref name="c"/> must be a valid code point.
    /// </summary>
    public static int UnsafeEncodeUtf8(int c, Span<byte> output)
    {
        // C++ takes char32_t (unsigned).
        uint u = (uint)c;
        if (u <= 0x7F)
        {
            output[0] = (byte)u;
            return 1;
        }
        if (u <= 0x7FF)
        {
            output[1] = (byte)(0x80 | (u & 0x3F));
            u >>= 6;
            output[0] = (byte)(0xC0 | u);
            return 2;
        }
        if (u <= 0xFFFF)
        {
            output[2] = (byte)(0x80 | (u & 0x3F));
            u >>= 6;
            output[1] = (byte)(0x80 | (u & 0x3F));
            u >>= 6;
            output[0] = (byte)(0xE0 | u);
            return 3;
        }

        // Sanity check.
        if (u > Utf8Decode.MaxCodePoint) u = Utf8Decode.ReplacementCharacter;

        output[3] = (byte)(0x80 | (u & 0x3F));
        u >>= 6;
        output[2] = (byte)(0x80 | (u & 0x3F));
        u >>= 6;
        output[1] = (byte)(0x80 | (u & 0x3F));
        u >>= 6;
        output[0] = (byte)(0xF0 | u);
        return 4;
    }

    /// <summary>
    /// Encodes a single code point.
    ///
    /// <paramref name="c"/> must be a valid code point.
    /// </summary>
    public static byte[] UnsafeEncodeUtf8(int c)
    {
        Span<byte> buf = stackalloc byte[4];
        return buf[..UnsafeEncodeUtf8(c, buf)].ToArray();
    }

    /// <summary>Encodes a sequence of valid code points.</summary>
    public static byte[] UnsafeEncodeUtf8(ReadOnlySpan<int> codePoints)
    {
        var output = new List<byte>(codePoints.Length);
        Span<byte> buf = stackalloc byte[4];
        foreach (int cp in codePoints)
        {
            int len = UnsafeEncodeUtf8(cp, buf);
            output.AddRange(buf[..len]);
        }
        return output.ToArray();
    }

    /// <summary>
    /// Encodes a single code point.
    /// Output must be at least 4 bytes long.
    /// <paramref name="len"/> is set to the number of code units written.
    ///
    /// If <paramref name="c"/> is not a valid code point, writes REPLACEMENT
    /// CHARACTER (U+FFFD) to the output and returns <c>false</c>.
    /// </summary>
    public static bool EncodeUtf8(int c, Span<byte> output, out int len)
    {
        if (!Utf8Decode.IsValidCodePoint(c))
        {
            len = Utf8Decode.ReplacementCharacterUtf8.Length;
            Utf8Decode.ReplacementCharacterUtf8.CopyTo(output);
            return false;
        }
        len = UnsafeEncodeUtf8(c, output);
        return true;
    }

    /// <summary>
    /// Appends the given code point as UTF-8 if it is a valid code point.
    /// If invalid, does not append anything and returns <c>false</c>.
    /// </summary>
    public static bool AppendUtf8(int c, out int len, List<byte> output)
    {
        Span<byte> buf = stackalloc byte[4];
        if (!EncodeUtf8(c, buf, out len)) return false;
        output.AddRange(buf[..len]);
        return true;
    }
}
