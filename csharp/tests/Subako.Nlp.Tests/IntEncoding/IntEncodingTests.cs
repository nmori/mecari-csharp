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

// C# port of subako_nlp/int_encoding/int_encoding_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Tests.IntEncoding;

public class CodingTest
{
    [Fact]
    public void Varint32Test()
    {
        var random = new Random(0);
        for (int n = 0; n < 100; ++n)
        {
            var expected = new List<uint>();
            var result = new List<uint>();
            for (uint i = 0; i < 32 * 32; i++)
            {
                uint v = (i / 32) << (int)(i % 32);
                expected.Add(v);
            }

            uint[] shuffled = expected.ToArray();
            random.Shuffle(shuffled);
            expected = [.. shuffled];

            var s = new List<byte>();
            foreach (uint v in expected)
            {
                IntEncode.EncodeVarint32(s, v);
            }

            ReadOnlySpan<byte> input = s.ToArray();
            for (uint i = 0; i < 32 * 32; i++)
            {
                Assert.True(IntDecode.DecodeVarint32(ref input, out uint v));
                result.Add(v);
            }
            Assert.True(input.IsEmpty);
            Assert.Equal(expected, result);
        }
    }

    [Fact]
    public void Varint64Test()
    {
        var random = new Random(0);
        for (int n = 0; n < 100; ++n)
        {
            var expected = new List<ulong>();
            var result = new List<ulong>();
            for (ulong i = 0; i < 64 * 64; i++)
            {
                ulong v = (i / 64) << (int)(i % 64);
                expected.Add(v);
            }

            ulong[] shuffled = expected.ToArray();
            random.Shuffle(shuffled);
            expected = [.. shuffled];

            var s = new List<byte>();
            foreach (ulong v in expected)
            {
                IntEncode.EncodeVarint64(s, v);
            }

            ReadOnlySpan<byte> input = s.ToArray();
            for (ulong i = 0; i < 64 * 64; i++)
            {
                Assert.True(IntDecode.DecodeVarint64(ref input, out ulong v));
                result.Add(v);
            }
            Assert.True(input.IsEmpty);
            Assert.Equal(expected, result);
        }
    }

    [Fact]
    public void Uint24()
    {
        var encoded = new byte[3];
        foreach (uint num in new uint[] { 0, 3, 0x7f24f9 })
        {
            IntEncode.EncodeUint24(encoded, num);
            Assert.Equal(num, IntDecode.DecodeUint24(encoded));
        }
    }

    [Fact]
    public void UintN()
    {
        const int kNumBitsPerElement = 17;
        uint[] kElements = [7, (1 << 12) + 300, 1 << 16, (1 << 16) + 1, (1 << 16) + 235];
        int kTotalBits = kElements.Length * kNumBitsPerElement;
        var encoded = new byte[kTotalBits / 8 + (kTotalBits % 8 == 0 ? 0 : 1)];
        Assert.Equal(11, encoded.Length);  // 17 * 5 = 85 (11 bytes = 88).
        for (int i = 0; i < kElements.Length; ++i)
        {
            IntEncode.EncodeUintN(encoded, i, kElements[i], kNumBitsPerElement);
        }
        for (int i = 0; i < kElements.Length; ++i)
        {
            Assert.Equal(kElements[i], IntDecode.DecodeUintN(encoded, i, kNumBitsPerElement));
        }
    }

    [Fact]
    public void Uint32ArrayWithSentinelBit()
    {
        uint[] kElements = [7, (1 << 12) + 300, 1 << 16, (1 << 16) + 1, (1 << 16) + 235];
        var outList = new List<byte>();
        IntEncode.EncodeUint32ArrayWithSentinelBit(outList, kElements);
        byte[] output = outList.ToArray();

        {
            ReadOnlySpan<byte> rest = output;
            var decoded = new List<uint>();
            IntDecode.DecodeUint32ArrayWithSentinelBit(ref rest, decoded);
            Assert.True(rest.IsEmpty);
            Assert.Equal(kElements, decoded);
        }
        {
            Assert.Equal(kElements, IntDecode.DecodeUint32ArrayWithSentinelBit(output).ToList());
        }

        Assert.Equal((5, output.Length), IntDecode.FindUint32ArrayWithSentinelBitSizeAndEnd(output));
    }

    // Additional tests (no C++ counterparts).

    [Fact]
    public void Uint32ArrayWithSentinelBitConsumesOnlyTheArray()
    {
        var outList = new List<byte>();
        IntEncode.EncodeUint32ArrayWithSentinelBit(outList, [1, 300]);
        int arrayLength = outList.Count;
        outList.AddRange([0xff, 0x01]);
        byte[] output = outList.ToArray();

        ReadOnlySpan<byte> rest = output;
        var decoded = new List<uint>();
        IntDecode.DecodeUint32ArrayWithSentinelBit(ref rest, decoded);
        Assert.Equal([1u, 300u], decoded);
        Assert.Equal(output.Length - arrayLength, rest.Length);
        Assert.Equal((2, arrayLength), IntDecode.FindUint32ArrayWithSentinelBitSizeAndEnd(output));
    }

    [Fact]
    public void EncodingIsByteExact()
    {
        var s = new List<byte>();
        IntEncode.EncodeVarint32(s, 300);
        IntEncode.EncodeVarint32(s, uint.MaxValue);
        IntEncode.EncodeVarint64(s, ulong.MaxValue);
        Assert.Equal(
            [0xac, 0x02, 0xff, 0xff, 0xff, 0xff, 0x0f, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x01],
            s);

        var sentinel = new List<byte>();
        IntEncode.EncodeUint32ArrayWithSentinelBit(sentinel, [1, 64]);
        Assert.Equal([0x02, 0x81, 0x01], sentinel);
    }

    [Fact]
    public void EncodeUint32ArrayWithSentinelBitErrors()
    {
        var dst = new List<byte>();
        Assert.Equal(StatusCode.Internal,
            Assert.Throws<StatusException>(() => IntEncode.EncodeUint32ArrayWithSentinelBit(dst, [])).Code);
        Assert.Equal(StatusCode.Internal,
            Assert.Throws<StatusException>(() =>
                IntEncode.EncodeUint32ArrayWithSentinelBit(dst, [uint.MaxValue >> 1, (uint.MaxValue >> 1) + 1])).Code);
    }

    [Fact]
    public void DecodeVarintFailsOnTruncatedInput()
    {
        ReadOnlySpan<byte> input = [0x80, 0x80];
        Assert.False(IntDecode.DecodeVarint32(ref input, out _));
        Assert.Equal(2, input.Length);
        Assert.False(IntDecode.DecodeVarint64(ref input, out _));
        Assert.Equal(2, input.Length);
    }
}
