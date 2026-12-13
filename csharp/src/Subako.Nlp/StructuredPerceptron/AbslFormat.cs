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

// Not in C++: helpers reproducing the abseil / gloop number formatting and
// parsing used by subako_nlp/structured_perceptron (absl::StrCat on floating
// point values, absl::SimpleAtof, absl::SimpleAtoi,
// strings::SimpleItoaWithCommas).

using System.Globalization;

namespace Subako.Nlp.StructuredPerceptron;

internal static class AbslFormat
{
    /// <summary>
    /// absl::StrCat / StrAppend formatting of a float or double: "%.6g"-like
    /// (absl::SixDigitsToBuffer) with lower-case exponent, "inf", "nan".
    /// </summary>
    public static string SixDigits(double d)
    {
        if (double.IsNaN(d)) return "nan";
        if (double.IsPositiveInfinity(d)) return "inf";
        if (double.IsNegativeInfinity(d)) return "-inf";
        if (d == 0) return double.IsNegative(d) ? "-0" : "0";
        return d.ToString("G6", CultureInfo.InvariantCulture).Replace('E', 'e');
    }

    private static ReadOnlySpan<char> TrimAsciiWhitespace(ReadOnlySpan<char> s)
    {
        int b = 0, e = s.Length;
        while (b < e && IsAsciiSpace(s[b])) ++b;
        while (e > b && IsAsciiSpace(s[e - 1])) --e;
        return s[b..e];
    }

    private static bool IsAsciiSpace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f' or '\v';

    /// <summary>absl::SimpleAtof.</summary>
    public static bool SimpleAtof(ReadOnlySpan<char> text, out float value)
    {
        value = 0;
        var s = TrimAsciiWhitespace(text);
        if (s.IsEmpty) return false;
        var body = s[0] == '+' ? s[1..] : s;
        if (body.IsEmpty || body[0] == '+' || body[0] == '-' && body.Length > 1 && body[1] == '+') return false;
        var unsigned = body[0] == '-' ? body[1..] : body;
        bool negative = body[0] == '-';
        if (unsigned.Equals("inf", StringComparison.OrdinalIgnoreCase) ||
            unsigned.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            value = negative ? float.NegativeInfinity : float.PositiveInfinity;
            return true;
        }
        if (unsigned.Equals("nan", StringComparison.OrdinalIgnoreCase))
        {
            value = float.NaN;
            return true;
        }
        foreach (char c in unsigned)
        {
            if (!(c is >= '0' and <= '9' or '.' or 'e' or 'E' or '+' or '-')) return false;
        }
        return float.TryParse(body, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>absl::SimpleAtoi for uint32_t.</summary>
    public static bool SimpleAtoi(ReadOnlySpan<char> text, out uint value)
    {
        value = 0;
        var s = TrimAsciiWhitespace(text);
        if (!s.IsEmpty && s[0] == '+') s = s[1..];
        if (s.IsEmpty) return false;
        ulong v = 0;
        foreach (char c in s)
        {
            if (c is < '0' or > '9') return false;
            v = v * 10 + (ulong)(c - '0');
            if (v > uint.MaxValue) return false;
        }
        value = (uint)v;
        return true;
    }

    /// <summary>strings::SimpleItoaWithCommas.</summary>
    public static string ItoaWithCommas(long value) => value.ToString("#,0", CultureInfo.InvariantCulture);
}
