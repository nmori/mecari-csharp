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

// C# port of gloop/util/coding/elias_fano/coding_test.cc (benchmarks are not
// ported). FUZZ_TESTs are ported as deterministic randomized tests.

using System.Numerics;
using Mecari.Deps.EliasFano;

namespace Mecari.Deps.Tests.EliasFano;

// testing::CodecAccess.
internal static class CodecAccess
{
    // Encoder.
    public static void SetBit(Encoder enc, ulong pos) => enc.SetBit(pos);

    public static long ForceFinalize(Encoder enc)
    {
        enc.SizeForTesting = enc.Options.Size;
        enc.LastValueForTesting = enc.Options.MaxValue;
        return enc.Finalize();
    }

    // Decoder.
    public static ulong SelectOne(Decoder dec, uint rank) => dec.SelectForTesting(1, rank);

    public static ulong SelectZero(Decoder dec, uint rank) => dec.SelectForTesting(0, rank);
}

internal static class CodingTestUtil
{
    public static uint NumOnes(ReadOnlySpan<ulong> bitmap)
    {
        uint res = 0;
        foreach (ulong word in bitmap) res += (uint)BitOperations.PopCount(word);
        return res;
    }

    public static Decoder EncodeIndex(ReadOnlySpan<ulong> bitmap)
    {
        uint numOnes = NumOnes(bitmap);  // aka size of Elias-Fano array
        uint numBits = (uint)bitmap.Length * 64;
        uint numZeros = numBits - numOnes;
        var opts = new Options(numOnes, numZeros);
        opts.OverrideWidth(0).SetIndexes(Options.Index.Ones | Options.Index.Zeros);
        Assert.Equal(numOnes, opts.OneBits);
        Assert.Equal(numZeros, opts.ZeroBits);

        var mem = new byte[Encoder.MaxEncodingBytes(opts)];
        var encoder = new Encoder(opts, mem);
        for (ulong pos = 0; pos != numBits; ++pos)
        {
            if ((bitmap[(int)(pos / 64)] & (1UL << (int)(pos % 64))) != 0)
                CodecAccess.SetBit(encoder, pos);
        }
        long size = CodecAccess.ForceFinalize(encoder);
        return Decoder.Make(mem.AsMemory(0, (int)size));
    }

    public static void TestIteration(ReadOnlyMemory<byte> mem, IReadOnlyList<ulong> values)
    {
        var dec = Decoder.Make(mem);
        Assert.Equal((uint)values.Count, dec.Size);
        for (Decoder.Iterator i = dec.Begin(), e = dec.End(); i != e; i.Increment())
        {
            Assert.Equal(values[(int)i.Index], i.Value);
        }
        var fdec = ForwardDecoder.Make(mem);
        Assert.Equal((uint)values.Count, fdec.Size);
        for (; fdec.Index != fdec.Size; fdec.Next())
        {
            Assert.Equal(values[(int)fdec.Index], fdec.Value);
        }
    }

    public static void CheckOneIndexOps(ReadOnlyMemory<byte> mem, IReadOnlyList<ulong> values)
    {
        var dec = Decoder.Make(mem);
        Assert.Equal((uint)values.Count, dec.Size);
        for (int i = 0; i != values.Count; ++i)
        {
            Assert.Equal(values[i], dec.IteratorAt((uint)i).Value);
        }
        var fdec = ForwardDecoder.Make(mem);
        Assert.Equal((uint)values.Count, fdec.Size);
        for (int i = 0; i != values.Count; ++i)
        {
            fdec.AdvanceToIndex((uint)i);
            Assert.Equal(values[i], fdec.Value);
        }
        if (values.Count != 0) fdec.Next();
        Assert.True(fdec.Done);
    }

    public static void CheckZeroIndexOps(ReadOnlyMemory<byte> mem, IReadOnlyList<ulong> values)
    {
        var dec = Decoder.Make(mem);
        Assert.Equal((uint)values.Count, dec.Size);
        int i = 0;
        foreach (ulong x in dec)
        {
            Assert.True(i <= values.Count);
            Assert.Equal(values[i], x);
            if (i > 0 && values[i - 1] < values[i])
            {
                ulong diff = values[i] - values[i - 1];
                // Get a pseudorandom value in between 'values[i-1]' and 'values[i]'
                ulong midVal = values[i - 1] + unchecked((ulong)i * 0x9ddfea08eb382d69) % diff;
                Assert.Equal((uint)i, dec.UpperBound(midVal));
                if (midVal != values[i - 1])
                {
                    Assert.Equal((uint)i, dec.LowerBound(midVal));
                    Assert.False(dec.Exists(midVal));
                }
                else
                {
                    Assert.True(dec.Exists(midVal));
                }
                Assert.Equal((uint)i, dec.LowerBound(values[i]));
            }
            else
            {
                Assert.True(dec.Exists(values[i]));
            }
            ++i;
        }
    }

    public static void Roundtrip(List<ulong> values, Options.Index indexes = Options.Index.All)
    {
        values.Sort();

        var enc = new Encoder2(indexes);
        Assert.True(enc.Append(values.ToArray()));

        byte[] mem = enc.Finalize();
        _ = Coding.GetInfo(mem);

        var opts = Options.Decode(mem);

        TestIteration(mem, values);
        bool SupportsIndexOps(Options.Index index) =>
            opts.Bits <= Options.MaxBitsNoIndex || opts.HasIndex(index);
        if (SupportsIndexOps(Options.Index.Ones)) CheckOneIndexOps(mem, values);
        if (SupportsIndexOps(Options.Index.Zeros)) CheckZeroIndexOps(mem, values);
    }
}

public class SelectIndexTest
{
    private readonly Random _rng = new(20260101);

    private void Test(params uint[] positions) =>
        TestBitmap(BitmapFromPositions((int)positions[^1] + 1, positions));

    private static void TestBitmap(ulong[] bitmap)
    {
        var decoder = CodingTestUtil.EncodeIndex(bitmap);

        uint zeros = 0, ones = 0;
        for (int maskNo = 0; maskNo < bitmap.Length; ++maskNo)
        {
            for (int bitNo = 0; bitNo < 64; bitNo++)
            {
                bool bit = (bitmap[maskNo] & (1UL << bitNo)) != 0;
                ulong position = (ulong)maskNo * 64 + (ulong)bitNo;

                if (bit)
                {
                    Assert.Equal(position, CodecAccess.SelectOne(decoder, ones));
                    ones++;
                }
                else
                {
                    Assert.Equal(position, CodecAccess.SelectZero(decoder, zeros));
                    zeros++;
                }
            }
        }
    }

    private static ulong[] BitmapFromPositions(int size, IEnumerable<uint> positions)
    {
        long numWords = (size - 1) / 64 + 1;
        var bitmap = new ulong[numWords];
        foreach (ulong pos in positions) bitmap[pos >> 6] |= 1UL << (int)(pos % 64);
        return bitmap;
    }

    private ulong[] RandomBitmapWithJumps(uint size, uint jumpSize)
    {
        // absl::uniform_int_distribution<uint32_t> jumps(0, jump_size - 1):
        // jump_size == 0 wraps around to the full uint32 range.
        long jumpLimit = (long)unchecked(jumpSize - 1) + 1;
        var positions = new List<uint>();
        for (uint position = 0; position < size; position++)
        {
            if (_rng.Next(2) != 0) positions.Add(position);
            if (_rng.Next(2) != 0) position = unchecked(position + (uint)_rng.NextInt64(0, jumpLimit));
        }
        return BitmapFromPositions((int)size, positions);
    }

    [Fact]
    public void SingleBit() => Test(1);

    [Fact]
    public void LastBit() => Test(63);

    [Fact]
    public void SingleWord() => Test(1, 2, 3, 4, 6, 7, 9, 10, 12, 13, 17, 20, 21, 25, 32, 40, 43, 55);

    [Fact]
    public void SingleWordLateBits() => Test(20, 21, 25, 32, 40, 43, 55);

    [Fact]
    public void TwoWords() => Test(0, 10, 74, 120);

    [Fact]
    public void TenWords() => Test(0, 10, 64, 523, 600);

    [Fact]
    public void EmptyBitmap() => TestBitmap([0, 0]);

    [Fact]
    public void SparseOrDense()
    {
        var positions = new List<uint>();
        for (uint i = 0; i <= 254; ++i) positions.Add(i);
        positions.Add(64000);
        positions.Add(100000);
        Test([.. positions]);
    }

    [Fact]
    public void FullBitmap() => TestBitmap([0xFFFFFFFFFFFFFFFF, 0xFFFFFFFFFFFFFFFF]);

    [Fact]
    public void SparseTest1()
    {
        // Set rare positions, so 256 ones span on more than 1 << 16 positions.
        var positions = new List<uint> { 0 };
        for (int i = 0; i < 600; i++) positions.Add(positions[^1] + 512);
        Test([.. positions]);
    }

    [Fact]
    public void SparseTest2()
    {
        // Set rare positions, so 256 ones span on a bit less than 1 << 16
        // positions.
        var positions = new List<uint> { 0 };
        for (int i = 0; i < 600; i++) positions.Add(positions[^1] + 220);
        Test([.. positions]);
    }

    [Fact]
    public void RandomTestsWithVariousDistribution()
    {
        TestBitmap(RandomBitmapWithJumps(1000000, 0));
        TestBitmap(RandomBitmapWithJumps(1000000, 1));
        TestBitmap(RandomBitmapWithJumps(1000000, 10));
        TestBitmap(RandomBitmapWithJumps(1000000, 100));
        TestBitmap(RandomBitmapWithJumps(1000000, 1000));
        TestBitmap(RandomBitmapWithJumps(1000000, 10000));
        TestBitmap(RandomBitmapWithJumps(1000000, 100000));
        TestBitmap(RandomBitmapWithJumps(1000000, 1000000));
    }
}

public class CodingTest
{
    // FUZZ_TEST(CodingTest, Roundtrip)
    //   .WithDomains(VectorOf(Arbitrary<uint64_t>()),
    //                BitFlagCombinationOf({Options::ONES, Options::ZEROS}));
    // Ported as a deterministic randomized test over several value
    // distributions (fuzztest's Arbitrary<uint64_t> also favors small and
    // special values) and all index flag combinations.
    [Fact]
    public void Roundtrip()
    {
        var rng = new Random(7);
        Options.Index[] indexes = [Options.Index.None, Options.Index.Ones, Options.Index.Zeros, Options.Index.All];
        for (int trial = 0; trial < 400; ++trial)
        {
            int n = trial % 10 == 0 ? rng.Next(0, 3) : rng.Next(0, trial < 300 ? 300 : 5000);
            var values = new List<ulong>(n);
            int kind = trial % 6;
            for (int k = 0; k < n; ++k)
            {
                ulong v = kind switch
                {
                    0 => (ulong)rng.NextInt64() ^ ((ulong)rng.Next(2) << 63),  // full range
                    1 => (ulong)rng.Next(0, 16),                              // many duplicates
                    2 => (ulong)rng.NextInt64(0, 1L << 20),
                    3 => (ulong)rng.NextInt64(0, 1L << 40),
                    4 => rng.Next(4) switch
                    {
                        0 => 0,
                        1 => ulong.MaxValue,
                        2 => (ulong)rng.Next(0, 1 << 16),
                        _ => ulong.MaxValue - (ulong)rng.Next(0, 1 << 16),
                    },
                    // Clustered values with large gaps (sparse index blocks).
                    _ => (ulong)(k / 300) * (1UL << 24) + (ulong)rng.Next(0, 1000),
                };
                values.Add(v);
            }
            CodingTestUtil.Roundtrip(values, indexes[trial % indexes.Length]);
        }
    }

    // Seeds from the C++ fuzz test corpus are the tests below.
    [Fact]
    public void RoundtripEmpty()
    {
        foreach (var index in new[] { Options.Index.None, Options.Index.Ones, Options.Index.Zeros, Options.Index.All })
        {
            CodingTestUtil.Roundtrip([], index);
            CodingTestUtil.Roundtrip([0], index);
            CodingTestUtil.Roundtrip([ulong.MaxValue], index);
            CodingTestUtil.Roundtrip([0, ulong.MaxValue], index);
        }
    }

    [Fact]
    public void CutAtWord()
    {
        // N = 32, max_value = 65 => l = 1
        // The last bit is high(65) + 31 = 32 + 31 = 63,
        // which is the last bit of the word, and the one before it
        // is high(64) + 30 = 32 + 30 = 62.
        CodingTestUtil.Roundtrip([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
            16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 64, 65]);
    }

    [Fact]
    public void Sparse()
    {
        // Insert at least 2^16 values to make sparse indices.
        const uint N = Options.R;
        const int W = 4;
        var v = new List<ulong>((int)N + 2);
        // N (1 << W) values.
        for (int i = 0; i < N; ++i) v.Add(1 << W);
        // a (2 << W) value.
        v.Add(2 << W);
        // a (N << W) + prev value.
        v.Add(((ulong)N << W) + v[^1]);

        CodingTestUtil.Roundtrip(v);
    }

    // Disabled in C++ because it uses 10s of GB of memory and takes several
    // minutes to finish.
    [Fact(Skip = "DISABLED_ in C++: needs tens of GB of memory")]
    public void DISABLED_MaxEncoding1111111110000____00001()
    {
        const uint N = uint.MaxValue;
        const ulong M = uint.MaxValue;

        var enc = new Encoder2();

        for (ulong i = 1; i < N; ++i) Assert.True(enc.Append(0));
        Assert.True(enc.Append(M));

        byte[] mem = enc.Finalize();

        _ = Coding.GetInfo(mem);

        var dec = Decoder.Make(mem);

        for (uint i = 1; i < N; ++i) Assert.Equal(0UL, dec.IteratorAt(i - 1).Value);
        Assert.Equal(M, dec.IteratorAt(N - 1).Value);
    }

    [Fact(Skip = "DISABLED_ in C++: needs tens of GB of memory")]
    public void DISABLED_MaxEncoding00000000000111111111____1()
    {
        const uint N = uint.MaxValue;
        const ulong M = uint.MaxValue;

        var enc = new Encoder2();
        for (ulong i = 0; i < N; ++i) Assert.True(enc.Append(M));
        byte[] mem = enc.Finalize();

        _ = Coding.GetInfo(mem);

        var dec = Decoder.Make(mem);
        for (uint i = 0; i < N; ++i) Assert.Equal(M, dec.IteratorAt(i).Value);
    }

    // Not in C++: the serialized layout of a tiny encoding, derived by hand from
    // the format (options varints, high bits with sentinel, 7 bytes of slop).
    [Fact]
    public void GoldenLayout()
    {
        var enc = new Encoder2();
        Assert.True(enc.Append([1, 2, 3]));
        byte[] mem = enc.Finalize();
        // version=3 indexes=0 size=3 max=3 width=0 | high: bits 1,3,5 + sentinel 6 | slop.
        Assert.Equal(new byte[] { 3, 0, 3, 3, 0, 0x6A, 0, 0, 0, 0, 0, 0, 0 }, mem);
    }

    // Not in C++: decoders work zero-copy over a slice of a larger buffer (as
    // for a flatbuffer byte vector), including when the slice extends past the
    // encoding.
    [Fact]
    public void DecodesSliceOfLargerBuffer()
    {
        var values = new List<ulong>();
        for (ulong i = 0; i < 5000; ++i) values.Add(i * i * 7 + (i % 3));
        var enc = new Encoder2();
        Assert.True(enc.Append(values.ToArray()));
        byte[] encoded = enc.Finalize();

        var big = new byte[encoded.Length + 101];
        big.AsSpan().Fill(0xA5);
        encoded.CopyTo(big, 37);
        var exact = new ArraySegment<byte>(big, 37, encoded.Length);
        var dec = Decoder.Make(exact);
        Assert.Equal(encoded.Length, dec.RawBytes().Length);
        Assert.Equal(encoded.Length, (int)Coding.EncodedSize(exact));
        CodingTestUtil.TestIteration(exact, values);
        CodingTestUtil.CheckOneIndexOps(exact, values);
        CodingTestUtil.CheckZeroIndexOps(exact, values);

        var tail = new ArraySegment<byte>(big, 37, big.Length - 37);
        CodingTestUtil.TestIteration(tail, values);
        Assert.Equal(encoded.Length, Decoder.Make(tail).RawBytes().Length);
    }
}

public class ForwardDecoderTest
{
    // Not in C++ (only covered by benchmarks there): AdvanceToValue() agrees
    // with Decoder.LowerBound() for increasing query values.
    [Fact]
    public void AdvanceToValueMatchesLowerBound()
    {
        var rng = new Random(99);
        Options.Index[] indexes = [Options.Index.None, Options.Index.Ones, Options.Index.Zeros, Options.Index.All];
        for (int trial = 0; trial < 80; ++trial)
        {
            int n = rng.Next(1, 3000);
            long range = trial % 2 == 0 ? 1L << 30 : n * 3L;
            var values = new List<ulong>();
            for (int k = 0; k < n; ++k) values.Add((ulong)rng.NextInt64(0, range));
            if (trial % 5 == 0)
            {
                // Large gaps: sparse index blocks.
                for (int k = 0; k < n; ++k) values[k] = (ulong)(k / 400) * (1UL << 28) + values[k] % 500;
            }
            values.Sort();
            var enc = new Encoder2(indexes[trial % 4]);
            Assert.True(enc.Append(values.ToArray()));
            byte[] mem = enc.Finalize();
            var dec = Decoder.Make(mem);
            var fdec = ForwardDecoder.Make(mem);
            ulong q = values[0];
            while (true)
            {
                fdec.AdvanceToValue(q);
                uint expected = dec.LowerBound(q);
                if (expected >= dec.Size)
                {
                    Assert.True(fdec.Done);
                    break;
                }
                Assert.Equal(expected, fdec.Index);
                Assert.Equal(values[(int)expected], fdec.Value);
                ulong step = (ulong)rng.NextInt64(0, rng.Next(2) == 0 ? 4 : range / Math.Max(1, n / 8) + 1);
                q = fdec.Value + step;
            }
        }
    }
}

public class Finalize
{
    [Fact]
    public void Equivalent()
    {
        var e1 = new Encoder2();
        var e2 = new Encoder2();
        for (uint n = 0; n < 200; ++n)
        {
            Assert.True(e1.Append(n));
            Assert.True(e2.Append(n));
        }

        byte[] e1Encoded = e1.Finalize();
        byte[] e2Encoded = e2.FinalizeToStr();
        Assert.Equal(e1Encoded, e2Encoded);
    }
}
