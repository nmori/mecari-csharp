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

// String and number formatting helpers used by the text format printer, with
// output identical to the C++ functions they replace:
//   absl::CEscape / absl::Utf8SafeCEscape
//   google::protobuf::io::SimpleDtoa / SimpleFtoa (strtod.cc)
//   printf("%.*g")

using System.Globalization;
using System.Numerics;
using System.Text;

namespace Subako.Nlp.Textproto;

public static class TextFormatStrings
{
    // absl::CEscape: escapes \n \r \t \" \' \\ and non-printable bytes (as
    // 3-digit octal). Bytes >= 0x80 are escaped too.
    public static void CEscapeAppend(ReadOnlySpan<byte> src, List<byte> dest) => CEscapeInternal(src, false, dest);

    // absl::Utf8SafeCEscape: like CEscape but bytes >= 0x80 are passed through.
    public static void Utf8SafeCEscapeAppend(ReadOnlySpan<byte> src, List<byte> dest) =>
        CEscapeInternal(src, true, dest);

    public static string CEscape(ReadOnlySpan<byte> src)
    {
        var dest = new List<byte>(src.Length);
        CEscapeAppend(src, dest);
        return Encoding.UTF8.GetString(dest.ToArray());
    }

    public static string Utf8SafeCEscape(ReadOnlySpan<byte> src)
    {
        var dest = new List<byte>(src.Length);
        Utf8SafeCEscapeAppend(src, dest);
        return Encoding.UTF8.GetString(dest.ToArray());
    }

    private static void CEscapeInternal(ReadOnlySpan<byte> src, bool utf8Safe, List<byte> dest)
    {
        foreach (byte c in src)
        {
            switch (c)
            {
                case (byte)'\n':
                    dest.Add((byte)'\\');
                    dest.Add((byte)'n');
                    break;
                case (byte)'\r':
                    dest.Add((byte)'\\');
                    dest.Add((byte)'r');
                    break;
                case (byte)'\t':
                    dest.Add((byte)'\\');
                    dest.Add((byte)'t');
                    break;
                case (byte)'"':
                    dest.Add((byte)'\\');
                    dest.Add((byte)'"');
                    break;
                case (byte)'\'':
                    dest.Add((byte)'\\');
                    dest.Add((byte)'\'');
                    break;
                case (byte)'\\':
                    dest.Add((byte)'\\');
                    dest.Add((byte)'\\');
                    break;
                default:
                    // Note that if we emit \xNN and the src character after that
                    // is a hex digit then that digit must be escaped too to prevent
                    // it being interpreted as part of the character code by C.
                    // (Octal escapes are always 3 digits, so this is not needed.)
                    if ((!utf8Safe || c < 0x80) && !(c >= 0x20 && c < 0x7f))
                    {
                        dest.Add((byte)'\\');
                        dest.Add((byte)('0' + (c / 64)));
                        dest.Add((byte)('0' + ((c % 64) / 8)));
                        dest.Add((byte)('0' + (c % 8)));
                    }
                    else
                    {
                        dest.Add(c);
                    }
                    break;
            }
        }
    }

    // google::protobuf::io::SimpleDtoa: shortest of "%.15g" / "%.17g" that
    // round-trips; "inf", "-inf", "nan".
    public static string SimpleDtoa(double value)
    {
        if (double.IsPositiveInfinity(value))
        {
            return "inf";
        }
        if (double.IsNegativeInfinity(value))
        {
            return "-inf";
        }
        if (double.IsNaN(value))
        {
            return "nan";
        }
        const int DblDig = 15;
        string buffer = FormatG(value, DblDig);
        if (double.Parse(buffer, NumberStyles.Float, CultureInfo.InvariantCulture) != value)
        {
            buffer = FormatG(value, DblDig + 2);
        }
        return buffer;
    }

    // google::protobuf::io::SimpleFtoa: shortest of "%.6g" / "%.9g" that
    // round-trips; "inf", "-inf", "nan".
    public static string SimpleFtoa(float value)
    {
        if (float.IsPositiveInfinity(value))
        {
            return "inf";
        }
        if (float.IsNegativeInfinity(value))
        {
            return "-inf";
        }
        if (float.IsNaN(value))
        {
            return "nan";
        }
        const int FltDig = 6;
        string buffer = FormatG(value, FltDig);
        // safe_strtof() fails (ERANGE) when the result is subnormal.
        if (!float.TryParse(buffer, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ||
            float.IsSubnormal(parsed) || parsed != value)
        {
            buffer = FormatG(value, FltDig + 3);
        }
        return buffer;
    }

    // C printf("%.*g", precision, value) for finite values, using the exact
    // decimal expansion of the binary value and round-half-to-even (as glibc).
    public static string FormatG(double value, int precision)
    {
        if (precision == 0)
        {
            precision = 1;
        }
        var sb = new StringBuilder();
        long bits = BitConverter.DoubleToInt64Bits(value);
        if (bits < 0)
        {
            sb.Append('-');
        }
        if (value == 0)
        {
            sb.Append('0');
            return sb.ToString();
        }

        // value = mantissa * 2^exponent exactly.
        int biasedExponent = (int)((bits >> 52) & 0x7ff);
        ulong mantissa = (ulong)bits & 0xfffffffffffffUL;
        int exponent;
        if (biasedExponent == 0)
        {
            exponent = -1074;
        }
        else
        {
            mantissa |= 1UL << 52;
            exponent = biasedExponent - 1075;
        }

        // Exact decimal digits: value = digits * 10^(pointPos - digits.Length).
        string digits;
        int pointPos;
        if (exponent >= 0)
        {
            digits = (new BigInteger(mantissa) << exponent).ToString(CultureInfo.InvariantCulture);
            pointPos = digits.Length;
        }
        else
        {
            digits = (new BigInteger(mantissa) * BigInteger.Pow(5, -exponent)).ToString(CultureInfo.InvariantCulture);
            pointPos = digits.Length + exponent;
        }

        // Round to `precision` significant digits (round half to even).
        char[] d;
        if (digits.Length > precision)
        {
            d = digits.ToCharArray(0, precision);
            char next = digits[precision];
            bool roundUp;
            if (next > '5')
            {
                roundUp = true;
            }
            else if (next < '5')
            {
                roundUp = false;
            }
            else
            {
                bool restNonZero = false;
                for (int i = precision + 1; i < digits.Length; ++i)
                {
                    if (digits[i] != '0')
                    {
                        restNonZero = true;
                        break;
                    }
                }
                roundUp = restNonZero || ((d[precision - 1] - '0') % 2 == 1);
            }
            if (roundUp)
            {
                int i = precision - 1;
                while (i >= 0)
                {
                    if (d[i] == '9')
                    {
                        d[i] = '0';
                        --i;
                    }
                    else
                    {
                        d[i]++;
                        break;
                    }
                }
                if (i < 0)
                {
                    // Carry out of the most significant digit: 999 -> 1000.
                    d[0] = '1';
                    for (int j = 1; j < d.Length; ++j)
                    {
                        d[j] = '0';
                    }
                    ++pointPos;
                }
            }
        }
        else
        {
            d = digits.PadRight(precision, '0').ToCharArray();
        }

        int x = pointPos - 1;  // Decimal exponent of the first digit.
        if (precision > x && x >= -4)
        {
            // Fixed notation with precision - 1 - x fraction digits.
            if (x >= 0)
            {
                sb.Append(d, 0, x + 1);
                string frac = new string(d, x + 1, precision - 1 - x).TrimEnd('0');
                if (frac.Length > 0)
                {
                    sb.Append('.').Append(frac);
                }
            }
            else
            {
                string frac = (new string('0', -x - 1) + new string(d)).TrimEnd('0');
                sb.Append('0');
                if (frac.Length > 0)
                {
                    sb.Append('.').Append(frac);
                }
            }
        }
        else
        {
            // Exponential notation with precision - 1 fraction digits.
            sb.Append(d[0]);
            string frac = new string(d, 1, precision - 1).TrimEnd('0');
            if (frac.Length > 0)
            {
                sb.Append('.').Append(frac);
            }
            sb.Append('e').Append(x < 0 ? '-' : '+');
            int absX = Math.Abs(x);
            if (absX < 10)
            {
                sb.Append('0');
            }
            sb.Append(absX.ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
