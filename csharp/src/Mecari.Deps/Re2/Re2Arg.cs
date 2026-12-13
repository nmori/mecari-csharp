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

// Typed capture arguments of the RE2 facade (re2::RE2::Arg), following the
// parsing rules of re2.cc: strings receive the submatch (empty if the group
// did not participate); numbers are parsed like strtol/strtoul/strtod but
// without leading whitespace for integers, and fail on overflow, trailing
// junk, or an unmatched group.

using System.Globalization;
using System.Text;

namespace Mecari.Deps.Re2;

/// <summary>A capture destination for FullMatch/PartialMatch/Consume/FindAndConsume.</summary>
public abstract class Re2Arg
{
    /// <summary>Whether the corresponding group participated in the last successful parse.</summary>
    public bool Matched { get; protected set; }

    /// <summary>Parses the submatch <paramref name="group"/> of <paramref name="text"/>.</summary>
    internal abstract bool Parse(ReadOnlySpan<byte> text, Re2Group group);

    /// <summary>Creates a hexadecimal integer capture (<c>RE2::Hex</c>).</summary>
    public static Re2Arg<T> Hex<T>() => new() { Radix = 16 };

    /// <summary>Creates an octal integer capture (<c>RE2::Octal</c>).</summary>
    public static Re2Arg<T> Octal<T>() => new() { Radix = 8 };

    /// <summary>Creates a C-radix integer capture (<c>RE2::CRadix</c>: 0x hex, 0 octal, else decimal).</summary>
    public static Re2Arg<T> CRadix<T>() => new() { Radix = 0 };
}

/// <summary>
/// A typed capture. Supported <typeparamref name="T"/>: string, byte[],
/// short, ushort, int, uint, long, ulong, float, double.
/// </summary>
public sealed class Re2Arg<T> : Re2Arg
{
    private const int MaxNumberLength = 32;
    private const int MaxFloatLength = 200;

    public Re2Arg()
    {
        Type t = typeof(T);
        if (t != typeof(string) && t != typeof(byte[]) && t != typeof(short) && t != typeof(ushort) &&
            t != typeof(int) && t != typeof(uint) && t != typeof(long) && t != typeof(ulong) &&
            t != typeof(float) && t != typeof(double))
        {
            throw new NotSupportedException("Unsupported RE2 argument type " + t);
        }
    }

    /// <summary>The parsed value.</summary>
    public T Value { get; set; } = default!;

    /// <summary>Integer radix: 10 (default), 16, 8 or 0 (C radix).</summary>
    public int Radix { get; init; } = 10;

    internal override bool Parse(ReadOnlySpan<byte> text, Re2Group group)
    {
        ReadOnlySpan<byte> s = group.Slice(text);
        Matched = group.Matched;
        object? value;
        Type t = typeof(T);
        if (t == typeof(string))
        {
            value = Encoding.UTF8.GetString(s);
        }
        else if (t == typeof(byte[]))
        {
            value = s.ToArray();
        }
        else if (t == typeof(float) || t == typeof(double))
        {
            if (!ParseDouble(s, t == typeof(float), out double d)) return false;
            value = t == typeof(float) ? (object)(float)d : (object)d;
        }
        else
        {
            bool unsigned = t == typeof(ushort) || t == typeof(uint) || t == typeof(ulong);
            if (!ParseInteger(s, Radix, unsigned, out bool negative, out ulong magnitude)) return false;
            if (unsigned)
            {
                ulong max = t == typeof(ushort) ? ushort.MaxValue : t == typeof(uint) ? uint.MaxValue : ulong.MaxValue;
                if (negative || magnitude > max) return false;
                value = t == typeof(ushort) ? (object)(ushort)magnitude :
                        t == typeof(uint) ? (object)(uint)magnitude : (object)magnitude;
            }
            else
            {
                long min = t == typeof(short) ? short.MinValue : t == typeof(int) ? int.MinValue : long.MinValue;
                long max = t == typeof(short) ? short.MaxValue : t == typeof(int) ? int.MaxValue : long.MaxValue;
                long v;
                if (negative)
                {
                    if (magnitude > (ulong)long.MaxValue + 1) return false;
                    v = magnitude == (ulong)long.MaxValue + 1 ? long.MinValue : -(long)magnitude;
                }
                else
                {
                    if (magnitude > long.MaxValue) return false;
                    v = (long)magnitude;
                }
                if (v < min || v > max) return false;
                value = t == typeof(short) ? (object)(short)v : t == typeof(int) ? (object)(int)v : (object)v;
            }
        }
        Value = (T)value!;
        return true;
    }

    // strtol/strtoul-like parsing with RE2's TerminateNumber restrictions.
    private static bool ParseInteger(ReadOnlySpan<byte> s, int radix, bool unsigned, out bool negative,
                                     out ulong magnitude)
    {
        negative = false;
        magnitude = 0;
        if (s.IsEmpty) return false;
        if (IsSpace(s[0])) return false;  // No leading spaces.
        if (s.Length > MaxNumberLength)
        {
            // Omit leading zeros to handle long numbers (RE2 TerminateNumber).
            bool neg = s[0] == '-';
            int i = neg ? 1 : 0;
            while (s.Length - i >= 3 && s[i] == '0' && s[i + 1] == '0') ++i;
            int len = s.Length - i + (neg ? 1 : 0);
            if (len > MaxNumberLength) return false;
            var buf = new byte[len];
            if (neg) buf[0] = (byte)'-';
            s[i..].CopyTo(buf.AsSpan(neg ? 1 : 0));
            s = buf;
        }
        if (unsigned && s[0] == '-') return false;
        int p = 0;
        if (s[p] == '+' || s[p] == '-')
        {
            negative = s[p] == '-';
            ++p;
        }
        int @base = radix;
        if ((@base == 0 || @base == 16) && s.Length - p >= 3 && s[p] == '0' && (s[p + 1] == 'x' || s[p + 1] == 'X') &&
            DigitValue(s[p + 2]) < 16)
        {
            p += 2;
            @base = 16;
        }
        else if (@base == 0)
        {
            @base = s.Length - p >= 1 && s[p] == '0' ? 8 : 10;
        }
        int digitsStart = p;
        ulong value = 0;
        bool overflow = false;
        while (p < s.Length)
        {
            int d = DigitValue(s[p]);
            if (d >= @base) break;
            ulong next = value * (ulong)@base + (ulong)d;
            if (value > (ulong.MaxValue - (ulong)d) / (ulong)@base) overflow = true;
            value = next;
            ++p;
        }
        if (p == digitsStart || p != s.Length || overflow) return false;
        magnitude = value;
        if (unsigned && negative)
        {
            // strtoul accepts "-N" (handled above as an error).
            return false;
        }
        return true;
    }

    private static int DigitValue(byte c) => c switch
    {
        >= (byte)'0' and <= (byte)'9' => c - '0',
        >= (byte)'a' and <= (byte)'z' => c - 'a' + 10,
        >= (byte)'A' and <= (byte)'Z' => c - 'A' + 10,
        _ => 99,
    };

    private static bool IsSpace(byte c) => c == ' ' || (c >= '\t' && c <= '\r');

    // strtod-like parsing (decimal, inf, nan). Leading whitespace is accepted
    // (RE2 passes accept_spaces=true for floating point types).
    private static bool ParseDouble(ReadOnlySpan<byte> s, bool isFloat, out double result)
    {
        result = 0;
        if (s.IsEmpty || s.Length > MaxFloatLength) return false;
        int p = 0;
        while (p < s.Length && IsSpace(s[p])) ++p;
        string str = Encoding.ASCII.GetString(s[p..]);
        if (str.Length == 0) return false;
        string body = str[0] == '+' || str[0] == '-' ? str[1..] : str;
        bool neg = str[0] == '-';
        string lower = body.ToLowerInvariant();
        if (lower is "inf" or "infinity")
        {
            result = neg ? double.NegativeInfinity : double.PositiveInfinity;
            return true;
        }
        if (lower == "nan" || (lower.StartsWith("nan(", StringComparison.Ordinal) && lower.EndsWith(')')))
        {
            result = double.NaN;
            return true;
        }
        if (body.Length == 0 || !(char.IsAsciiDigit(body[0]) || body[0] == '.')) return false;
        foreach (char c in body)
        {
            if (!(char.IsAsciiDigit(c) || c is '.' or 'e' or 'E' or '+' or '-')) return false;
        }
        if (!double.TryParse(str, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
                                  NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out double d))
        {
            return false;
        }
        bool hasNonZeroDigit = false;
        foreach (char c in body)
        {
            if (c is 'e' or 'E') break;
            if (c is >= '1' and <= '9') hasNonZeroDigit = true;
        }
        if (isFloat)
        {
            float f = (float)d;
            if (float.IsInfinity(f)) return false;  // ERANGE
            if (f == 0 && hasNonZeroDigit) return false;  // underflow
            result = f;
            return true;
        }
        if (double.IsInfinity(d)) return false;  // ERANGE
        if (d == 0 && hasNonZeroDigit) return false;  // underflow
        result = d;
        return true;
    }
}
