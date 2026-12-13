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

// C# port of subako_nlp/int_encoding/int_encode.h/.cc.
//
// The C++ functions append to a std::string; here they append to a
// List<byte> (or any IBufferWriter<byte>), or write into a Span<byte>.

using System.Buffers;
using Mecari.Deps.Abseil;

namespace Subako.Nlp.IntEncoding;

/// <summary>Varint / fixed-width integer encoding helpers.</summary>
public static class IntEncode
{
    // Max bytes of a varint32 / varint64.
    public const int MaxVarint32Bytes = 5;
    public const int MaxVarint64Bytes = 10;

    // Writes the encoded value to `dst` and returns the number of bytes written.
    public static int EncodeVarint32(Span<byte> dst, uint v)
    {
        const int B = 128;
        int p = 0;
        if (v < (1 << 7))
        {
            dst[p++] = (byte)v;
        }
        else if (v < (1 << 14))
        {
            dst[p++] = (byte)(v | B);
            dst[p++] = (byte)(v >> 7);
        }
        else if (v < (1 << 21))
        {
            dst[p++] = (byte)(v | B);
            dst[p++] = (byte)((v >> 7) | B);
            dst[p++] = (byte)(v >> 14);
        }
        else if (v < (1 << 28))
        {
            dst[p++] = (byte)(v | B);
            dst[p++] = (byte)((v >> 7) | B);
            dst[p++] = (byte)((v >> 14) | B);
            dst[p++] = (byte)(v >> 21);
        }
        else
        {
            dst[p++] = (byte)(v | B);
            dst[p++] = (byte)((v >> 7) | B);
            dst[p++] = (byte)((v >> 14) | B);
            dst[p++] = (byte)((v >> 21) | B);
            dst[p++] = (byte)(v >> 28);
        }
        return p;
    }

    // Writes the encoded value to `dst` and returns the number of bytes written.
    public static int EncodeVarint64(Span<byte> dst, ulong v)
    {
        const int B = 128;
        int p = 0;
        while (v >= B)
        {
            dst[p++] = (byte)((v & (B - 1)) | B);
            v >>= 7;
        }
        dst[p++] = (byte)v;
        return p;
    }

    // Appends encoded value to `dst`.
    public static void EncodeVarint32(List<byte> dst, uint v)
    {
        Span<byte> buf = stackalloc byte[MaxVarint32Bytes];
        int n = EncodeVarint32(buf, v);
        dst.AddRange(buf[..n]);
    }

    // Appends encoded value to `dst`.
    public static void EncodeVarint64(List<byte> dst, ulong v)
    {
        Span<byte> buf = stackalloc byte[MaxVarint64Bytes];
        int n = EncodeVarint64(buf, v);
        dst.AddRange(buf[..n]);
    }

    // Appends encoded value to `dst`.
    public static void EncodeVarint32(IBufferWriter<byte> dst, uint v)
    {
        int n = EncodeVarint32(dst.GetSpan(MaxVarint32Bytes), v);
        dst.Advance(n);
    }

    // Appends encoded value to `dst`.
    public static void EncodeVarint64(IBufferWriter<byte> dst, ulong v)
    {
        int n = EncodeVarint64(dst.GetSpan(MaxVarint64Bytes), v);
        dst.Advance(n);
    }

    public static void EncodeUint24(Span<byte> dst, uint value)
    {
        Status.Check(value <= 0xffffff);
        dst[0] = (byte)value;
        dst[1] = (byte)(value >> 8);
        dst[2] = (byte)(value >> 16);
    }

    // Encodes an n-bit integer into the i-th array position.
    // `dst` must be zero-initialized at the bits being written.
    public static void EncodeUintN(Span<byte> dst, int i, uint value, int n)
    {
        long bitI = (long)n * i;
        for (int j = 0; j < n; ++j, ++bitI)
        {
            dst[(int)(bitI >> 3)] |= (byte)(((value >> (j % 32)) & 1) << (int)(bitI & 7));
        }
    }

    // Encodes a non-empty uint32 array with an encoding that doesn't need to
    // store the array size.
    //
    // The last bit of each item is used as an end-of-array sentinel,
    // so the maximum element value that can be encoded is
    // `uint.MaxValue >> 1`.
    //
    // Throws a StatusException if any of the elements cannot be encoded.
    public static void EncodeUint32ArrayWithSentinelBit(List<byte> dst, ReadOnlySpan<uint> value)
    {
        uint[] copy = value.ToArray();
        EncodeUint32ArrayWithSentinelBit(dst, copy.Length, i => copy[i]);
    }

    // Encodes a non-empty uint32 array (from array size and a generator
    // function) with an encoding that doesn't need to store the array size.
    //
    // The last bit of each item is used as an end-of-array sentinel,
    // so the maximum element value that can be encoded is
    // `uint.MaxValue >> 1`.
    //
    // Throws a StatusException if any of the elements cannot be encoded (or
    // if `gen` throws).
    public static void EncodeUint32ArrayWithSentinelBit(List<byte> dst, int size, Func<int, uint> gen)
    {
        Status.RetCheck(size >= 1);
        int i = 0;
        for (; i < size - 1; ++i)
        {
            uint x = gen(i);
            Status.RetCheck(x <= uint.MaxValue >> 1);
            EncodeVarint32(dst, x << 1);
        }
        uint last = gen(i);
        Status.RetCheck(last <= uint.MaxValue >> 1);
        EncodeVarint32(dst, (last << 1) | 1);
    }
}
