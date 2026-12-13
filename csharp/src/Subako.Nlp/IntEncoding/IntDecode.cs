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

// C# port of subako_nlp/int_encoding/int_decode.h/.cc.

using System.Diagnostics;

namespace Subako.Nlp.IntEncoding;

/// <summary>Varint / fixed-width integer decoding helpers.</summary>
public static class IntDecode
{
    // Decodes value from `input`. Decoded value in `input` is consumed.
    public static bool DecodeVarint32(ref ReadOnlySpan<byte> input, out uint value)
    {
        int q = DecodeVarint32Ptr(input, out value);
        if (q < 0)
        {
            return false;
        }
        input = input[q..];
        return true;
    }

    // Decodes value from `input`. Decoded value in `input` is consumed.
    public static bool DecodeVarint64(ref ReadOnlySpan<byte> input, out ulong value)
    {
        int q = DecodeVarint64Ptr(input, out value);
        if (q < 0)
        {
            return false;
        }
        input = input[q..];
        return true;
    }

    // Whether the given byte is the last byte of the varint encoding.
    public static bool IsVarintTrailByte(byte b) => (b & (1 << 7)) == 0;

    public static uint DecodeUint24(ReadOnlySpan<byte> input) =>
        (uint)(input[0] | (input[1] << 8) | (input[2] << 16));

    // Decodes the i-th n-bit integer from the array.
    public static uint DecodeUintN(ReadOnlySpan<byte> input, int i, int n)
    {
        // A naive implementation is OK as this is not a bottleneck.
        long bitI = (long)n * i;
        uint result = 0;
        for (int j = 0; j < n; ++j, ++bitI)
        {
            result |= (uint)((input[(int)(bitI >> 3)] >> (int)(bitI & 7)) & 1) << (j % 32);
        }
        return result;
    }

    // Decodes the array from the input (varint32-with-sentinel-bit encoding).
    public static Uint32ArrayWithSentinelBitEnumerable DecodeUint32ArrayWithSentinelBit(ReadOnlySpan<byte> input) =>
        new(input);

    // Decodes the array from the input and consumes the decoded part.
    public static void DecodeUint32ArrayWithSentinelBit(ref ReadOnlySpan<byte> input, ICollection<uint> output)
    {
        var current = new Uint32ArrayWithSentinelBitIterator(input);
        int decodedEnd = 0;
        while (current.MoveNext())
        {
            output.Add(current.Current);
            decodedEnd = current.Position;
        }
        input = input[decodedEnd..];
    }

    // Returns:
    // 1. Number of values in the array.
    // 2. One-past-the-end index of the end of the array in `data`.
    public static (int Count, int End) FindUint32ArrayWithSentinelBitSizeAndEnd(ReadOnlySpan<byte> data)
    {
        bool prevTrail = true;
        int i = 0;
        int count = 1;
        while (true)
        {
            byte b = data[i];
            if (prevTrail)
            {
                // We're at the start of the next varint.
                if ((b & 1) == 1)
                {
                    // It has the sentinel bit, meaning this is the last varint.
                    // Seek to its end.
                    while (!IsVarintTrailByte(b))
                    {
                        b = data[++i];
                    }
                    break;
                }
            }
            prevTrail = IsVarintTrailByte(b);
            count += prevTrail ? 1 : 0;
            ++i;
        }
        return (count, i + 1);
    }

    // Returns the index one past the decoded varint, or -1 on failure.
    private static int DecodeVarint64Ptr(ReadOnlySpan<byte> input, out ulong value)
    {
        ulong result = 0;
        int p = 0;
        for (int shift = 0; shift <= 63 && p < input.Length; shift += 7)
        {
            ulong b = input[p];
            p++;
            if ((b & 128) != 0)
            {
                // More bytes are present
                result |= (b & 127) << shift;
            }
            else
            {
                result |= b << shift;
                value = result;
                return p;
            }
        }
        value = 0;
        return -1;
    }

    private static int DecodeVarint32PtrFallback(ReadOnlySpan<byte> input, out uint value)
    {
        uint result = 0;
        int p = 0;
        for (int shift = 0; shift <= 28 && p < input.Length; shift += 7)
        {
            uint b = input[p];
            p++;
            if ((b & 128) != 0)
            {
                // More bytes are present
                result |= (b & 127) << shift;
            }
            else
            {
                result |= b << shift;
                value = result;
                return p;
            }
        }
        value = 0;
        return -1;
    }

    private static int DecodeVarint32Ptr(ReadOnlySpan<byte> input, out uint value)
    {
        if (input.Length > 0)
        {
            uint result = input[0];
            if ((result & 128) == 0)
            {
                value = result;
                return 1;
            }
        }
        return DecodeVarint32PtrFallback(input, out value);
    }
}

/// <summary>Enumerable returned by <see cref="IntDecode.DecodeUint32ArrayWithSentinelBit(ReadOnlySpan{byte})"/>.</summary>
public readonly ref struct Uint32ArrayWithSentinelBitEnumerable
{
    private readonly ReadOnlySpan<byte> _input;

    public Uint32ArrayWithSentinelBitEnumerable(ReadOnlySpan<byte> input)
    {
        _input = input;
    }

    public Uint32ArrayWithSentinelBitIterator GetEnumerator() => new(_input);

    public List<uint> ToList()
    {
        var result = new List<uint>();
        foreach (uint x in this)
        {
            result.Add(x);
        }
        return result;
    }
}

// Iterator that decodes varint32-with-sentil-bit-encoded array.
public ref struct Uint32ArrayWithSentinelBitIterator
{
    private readonly ReadOnlySpan<byte> _data;
    private int _pos;
    private bool _done;

    public Uint32ArrayWithSentinelBitIterator(ReadOnlySpan<byte> input)
    {
        _data = input;
        _pos = 0;
        _done = false;
        Current = 0;
    }

    public uint Current { get; private set; }

    // Offset of the end of the currently decoded data in the input.
    public readonly int Position => _pos;

    public bool MoveNext()
    {
        if (_done || _pos == _data.Length)
        {
            _done = true;
            return false;
        }
        ReadOnlySpan<byte> rest = _data[_pos..];
        if (!IntDecode.DecodeVarint32(ref rest, out uint value))
        {
            Debug.Fail("varint32 decoding failed for 0x" + Convert.ToHexString(rest));
            _done = true;
            return false;
        }
        _pos = _data.Length - rest.Length;
        bool last = (value & 1) != 0;
        Current = value >> 1;
        if (last)
        {
            // The next increment ends the iteration.
            _done = true;
        }
        return true;
    }
}
