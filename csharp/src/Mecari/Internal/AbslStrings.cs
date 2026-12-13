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


// Small byte-string helpers mirroring the absl::Str* functions used by the
// mecari/ sources (absl/strings/str_replace.h, escaping.h, match.h).

using System.Globalization;
using System.Text;

namespace Mecari.Internal;

/// <summary>Byte-string helpers with absl semantics.</summary>
public static class AbslStrings
{
    /// <summary>
    /// <c>absl::StrReplaceAll</c>: replaces all non-overlapping occurrences of the
    /// patterns, scanning left to right. When several patterns match at the same
    /// position the longest one wins (absl's ViableSubstitution ordering).
    /// </summary>
    public static byte[] StrReplaceAll(ReadOnlySpan<byte> s, IReadOnlyList<(byte[] From, byte[] To)> replacements)
    {
        var result = new List<byte>(s.Length);
        int pos = 0;
        while (true)
        {
            int bestOffset = -1;
            int bestIndex = -1;
            for (int i = 0; i < replacements.Count; ++i)
            {
                byte[] from = replacements[i].From;
                if (from.Length == 0) continue;
                int found = s[pos..].IndexOf(from);
                if (found < 0) continue;
                found += pos;
                if (bestOffset < 0 || found < bestOffset ||
                    (found == bestOffset && from.Length > replacements[bestIndex].From.Length))
                {
                    bestOffset = found;
                    bestIndex = i;
                }
            }
            if (bestOffset < 0) break;
            result.AddRange(s[pos..bestOffset]);
            result.AddRange(replacements[bestIndex].To);
            pos = bestOffset + replacements[bestIndex].From.Length;
        }
        result.AddRange(s[pos..]);
        return [.. result];
    }

    /// <summary>String-pattern convenience for <see cref="StrReplaceAll(ReadOnlySpan{byte}, IReadOnlyList{ValueTuple{byte[], byte[]}})"/>.</summary>
    public static (byte[] From, byte[] To)[] Utf8Replacements(params (string From, string To)[] replacements) =>
        Array.ConvertAll(replacements, r => (Encoding.UTF8.GetBytes(r.From), Encoding.UTF8.GetBytes(r.To)));

    /// <summary>
    /// <c>absl::CHexEscape</c> / <c>absl::Utf8SafeCHexEscape</c>: C-style escaping
    /// with hex escapes for non-printable bytes. When <paramref name="utf8Safe"/>
    /// is true, bytes &gt;= 0x80 are passed through unchanged.
    /// </summary>
    public static string CHexEscape(ReadOnlySpan<byte> src, bool utf8Safe = false)
    {
        var dest = new List<byte>(src.Length);
        bool lastHexEscape = false;
        foreach (byte c in src)
        {
            bool isHexEscape = false;
            switch (c)
            {
                case (byte)'\n': dest.Add((byte)'\\'); dest.Add((byte)'n'); break;
                case (byte)'\r': dest.Add((byte)'\\'); dest.Add((byte)'r'); break;
                case (byte)'\t': dest.Add((byte)'\\'); dest.Add((byte)'t'); break;
                case (byte)'"': dest.Add((byte)'\\'); dest.Add((byte)'"'); break;
                case (byte)'\'': dest.Add((byte)'\\'); dest.Add((byte)'\''); break;
                case (byte)'\\': dest.Add((byte)'\\'); dest.Add((byte)'\\'); break;
                default:
                    // Note that if we emit \xNN and the src character after that is a hex
                    // digit then that digit must be escaped too to prevent it being
                    // interpreted as part of the character code by C.
                    if ((!utf8Safe || c < 0x80) &&
                        (c < 0x20 || c >= 0x7F || (lastHexEscape && IsAsciiHexDigit(c))))
                    {
                        dest.Add((byte)'\\');
                        dest.Add((byte)'x');
                        dest.Add((byte)"0123456789abcdef"[c >> 4]);
                        dest.Add((byte)"0123456789abcdef"[c & 0xF]);
                        isHexEscape = true;
                    }
                    else
                    {
                        dest.Add(c);
                    }
                    break;
            }
            lastHexEscape = isHexEscape;
        }
        return Encoding.UTF8.GetString([.. dest]);
    }

    /// <summary><c>absl::Utf8SafeCHexEscape</c>.</summary>
    public static string Utf8SafeCHexEscape(ReadOnlySpan<byte> src) => CHexEscape(src, utf8Safe: true);

    /// <summary><c>absl::Utf8SafeCHexEscape</c> on a string (UTF-8 encoded first).</summary>
    public static string Utf8SafeCHexEscape(string src) => CHexEscape(Encoding.UTF8.GetBytes(src), utf8Safe: true);

    private static bool IsAsciiHexDigit(byte c) =>
        c is >= (byte)'0' and <= (byte)'9' or >= (byte)'a' and <= (byte)'f' or >= (byte)'A' and <= (byte)'F';

    /// <summary>
    /// <c>absl::StrCat</c> / <c>StrAppend</c> formatting of a float or double:
    /// "%.6g"-like (absl::SixDigitsToBuffer) with lower-case exponent, "inf", "nan".
    /// </summary>
    public static string SixDigits(double d)
    {
        if (double.IsNaN(d)) return "nan";
        if (double.IsPositiveInfinity(d)) return "inf";
        if (double.IsNegativeInfinity(d)) return "-inf";
        if (d == 0) return double.IsNegative(d) ? "-0" : "0";
        return d.ToString("G6", CultureInfo.InvariantCulture).Replace('E', 'e');
    }

    /// <summary>
    /// <c>absl::SimpleAtoi&lt;int&gt;</c>: optional surrounding ASCII
    /// whitespace, optional sign, decimal digits, no overflow.
    /// </summary>
    public static bool SimpleAtoi(string str, out int value) =>
        int.TryParse(str.Trim(' ', '\t', '\n', '\v', '\f', '\r'), NumberStyles.AllowLeadingSign,
                     CultureInfo.InvariantCulture, out value);
}
