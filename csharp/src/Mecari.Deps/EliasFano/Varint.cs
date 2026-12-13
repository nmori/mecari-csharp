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

// Minimal port of the varint parts of gloop/util/coding/varint.h and coder.h
// (Encoder::put_varint32/64, Decoder::get_varint32/64 with limit,
// Varint::Length32/64) needed by the Elias-Fano coding.

namespace Mecari.Deps.EliasFano;

internal static class Varint
{
    public const int Max32 = 5;
    public const int Max64 = 10;

    public static int Length32(uint v) => Length64(v);

    public static int Length64(ulong v)
    {
        int n = 1;
        while (v >= 128)
        {
            v >>= 7;
            n++;
        }
        return n;
    }

    public static int Encode32(Span<byte> dst, uint v) => Encode64(dst, v);

    public static int Encode64(Span<byte> dst, ulong v)
    {
        int p = 0;
        while (v >= 128)
        {
            dst[p++] = (byte)(v | 0x80);
            v >>= 7;
        }
        dst[p++] = (byte)v;
        return p;
    }

    /// <summary>Varint::Parse32WithLimit: at most 5 bytes, last byte &lt; 16.</summary>
    public static bool TryParse32(ReadOnlySpan<byte> src, ref int pos, out uint value)
    {
        uint result = 0;
        int p = pos;
        for (int i = 0; i < Max32; i++)
        {
            if (p >= src.Length)
            {
                value = 0;
                return false;
            }
            uint b = src[p++];
            result |= (b & 127) << (7 * i);
            if (i == Max32 - 1 ? b < 16 : b < 128)
            {
                value = result;
                pos = p;
                return true;
            }
        }
        // Value is too long to be a varint32.
        value = 0;
        return false;
    }

    /// <summary>Varint::Parse64WithLimit: at most 10 bytes, last byte &lt; 2.</summary>
    public static bool TryParse64(ReadOnlySpan<byte> src, ref int pos, out ulong value)
    {
        ulong result = 0;
        int p = pos;
        for (int i = 0; i < Max64; i++)
        {
            if (p >= src.Length)
            {
                value = 0;
                return false;
            }
            ulong b = src[p++];
            result |= (b & 127) << (7 * i);
            if (i == Max64 - 1 ? b < 2 : b < 128)
            {
                value = result;
                pos = p;
                return true;
            }
        }
        // Value is too long to be a varint64.
        value = 0;
        return false;
    }
}
