// Copyright (c) 2010-2025, Susumu Yata
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// - Redistributions of source code must retain the above copyright notice,
//   this list of conditions and the following disclaimer.
// - Redistributions in binary form must reproduce the above copyright notice,
//   this list of conditions and the following disclaimer in the documentation
//   and/or other materials provided with the distribution.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
// ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
// LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
// CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
// SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
// INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
// CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
// ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
//
// marisa-trie is dual licensed under BSD-2-Clause OR LGPL-2.1-or-later; this
// port is distributed under the BSD-2-Clause option.

// C# port of marisa-trie 0.3.1 tests/vector-test.cc.

using Mecari.Deps.Marisa.Grimoire;

namespace Mecari.Deps.Tests.Marisa;

public sealed class VectorTest : IDisposable
{
    private readonly Random _random = new(4321);
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"marisa-vector-test-{Guid.NewGuid():N}.dat");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    [Fact]
    public void TestPopcount()
    {
        Assert.Equal(0, PopCount.Count(0UL));
        Assert.Equal(64, PopCount.Count(~0UL));
        Assert.Equal(36, PopCount.Count(0xFF7F3F1F0F070301UL));
    }

    [Fact]
    public void TestRankIndex()
    {
        var rank = default(RankIndex);

        Assert.Equal(0, rank.Abs);
        Assert.Equal(0, rank.Rel1);
        Assert.Equal(0, rank.Rel2);
        Assert.Equal(0, rank.Rel3);
        Assert.Equal(0, rank.Rel4);
        Assert.Equal(0, rank.Rel5);
        Assert.Equal(0, rank.Rel6);
        Assert.Equal(0, rank.Rel7);

        rank.SetAbs(10000);
        rank.SetRel1(64);
        rank.SetRel2(128);
        rank.SetRel3(192);
        rank.SetRel4(256);
        rank.SetRel5(320);
        rank.SetRel6(384);
        rank.SetRel7(448);

        Assert.Equal(10000, rank.Abs);
        Assert.Equal(64, rank.Rel1);
        Assert.Equal(128, rank.Rel2);
        Assert.Equal(192, rank.Rel3);
        Assert.Equal(256, rank.Rel4);
        Assert.Equal(320, rank.Rel5);
        Assert.Equal(384, rank.Rel6);
        Assert.Equal(448, rank.Rel7);
    }

    [Fact]
    public void TestVector()
    {
        var values = new List<int>();
        for (int i = 0; i < 10000; ++i)
        {
            values.Add(_random.Next(int.MinValue, int.MaxValue));
        }

        var vec = new Vector<int>();

        // C++: SIZE_MAX / sizeof(int); .NET arrays are int-indexed.
        Assert.Equal(int.MaxValue / sizeof(int), Vector<int>.MaxSize);
        Assert.Equal(0, vec.Size);
        Assert.Equal(0, vec.Capacity);
        Assert.False(vec.Fixed);
        Assert.True(vec.Empty);
        Assert.Equal(0, vec.TotalSize);
        Assert.Equal(sizeof(ulong), vec.IoSize);

        for (int i = 0; i < values.Count; ++i)
        {
            vec.PushBack(values[i]);
            Assert.Equal(values[i], vec.At(i));
            Assert.Equal(values[i], vec[i]);
        }

        Assert.Equal(values.Count, vec.Size);
        Assert.True(vec.Capacity >= vec.Size);
        Assert.False(vec.Empty);
        Assert.Equal(sizeof(int) * values.Count, vec.TotalSize);
        Assert.Equal(sizeof(ulong) + (sizeof(int) * values.Count), vec.IoSize);

        Assert.Equal(values[0], vec.Front);
        Assert.Equal(values[^1], vec.Back);

        vec.Shrink();

        Assert.Equal(values.Count, vec.Size);
        Assert.Equal(vec.Size, vec.Capacity);
        for (int i = 0; i < values.Count; ++i)
        {
            Assert.Equal(values[i], vec.At(i));
            Assert.Equal(values[i], vec[i]);
        }

        {
            using var writer = new Writer();
            writer.Open(_path);
            vec.Write(writer);
        }
        vec.Clear();

        Assert.True(vec.Empty);
        Assert.Equal(0, vec.Capacity);

        {
            using var mapper = new Mapper();
            mapper.Open(_path);
            vec.Map(mapper);

            Assert.Equal(values.Count, vec.Size);
            Assert.Equal(0, vec.Capacity);
            Assert.True(vec.Fixed);
            Assert.False(vec.Empty);
            Assert.Equal(sizeof(int) * values.Count, vec.TotalSize);
            Assert.Equal(sizeof(ulong) + (sizeof(int) * values.Count), vec.IoSize);

            for (int i = 0; i < values.Count; ++i)
            {
                Assert.Equal(values[i], vec[i]);
            }

            vec.Clear();
        }

        {
            using var reader = new Reader();
            reader.Open(_path);
            vec.Read(reader);
        }

        Assert.Equal(values.Count, vec.Size);
        Assert.Equal(vec.Size, vec.Capacity);
        Assert.False(vec.Fixed);
        Assert.False(vec.Empty);
        Assert.Equal(sizeof(int) * values.Count, vec.TotalSize);
        Assert.Equal(sizeof(ulong) + (sizeof(int) * values.Count), vec.IoSize);

        for (int i = 0; i < values.Count; ++i)
        {
            Assert.Equal(values[i], vec.At(i));
            Assert.Equal(values[i], vec[i]);
        }

        vec.Clear();

        vec.PushBack(0);
        Assert.Equal(1, vec.Capacity);
        vec.PushBack(1);
        Assert.Equal(2, vec.Capacity);
        vec.PushBack(2);
        Assert.Equal(4, vec.Capacity);
        vec.Resize(5);
        Assert.Equal(8, vec.Capacity);
        vec.Resize(100);
        Assert.Equal(100, vec.Capacity);

        vec.Fix();
        Assert.True(vec.Fixed);
        Assert.Throws<InvalidOperationException>(() => vec.Fix());
    }

    [Fact]
    public void TestFlatVector()
    {
        var vec = new FlatVector();

        Assert.Equal(0, vec.ValueSize);
        Assert.Equal(0U, vec.Mask);
        Assert.Equal(0, vec.Size);
        Assert.True(vec.Empty);
        Assert.Equal(0, vec.TotalSize);
        Assert.Equal(sizeof(ulong) * 3, vec.IoSize);

        var values = new Vector<uint>();
        vec.Build(values);

        Assert.Equal(0, vec.ValueSize);
        Assert.Equal(0U, vec.Mask);
        Assert.Equal(0, vec.Size);
        Assert.True(vec.Empty);
        Assert.Equal(0, vec.TotalSize);
        Assert.Equal(sizeof(ulong) * 3, vec.IoSize);

        values.PushBack(0);
        vec.Build(values);

        Assert.Equal(0, vec.ValueSize);
        Assert.Equal(0U, vec.Mask);
        Assert.Equal(1, vec.Size);
        Assert.False(vec.Empty);
        Assert.Equal(8, vec.TotalSize);
        Assert.Equal(sizeof(ulong) * 4, vec.IoSize);
        Assert.Equal(0U, vec[0]);

        values.PushBack(255);
        vec.Build(values);

        Assert.Equal(8, vec.ValueSize);
        Assert.Equal(0xFFU, vec.Mask);
        Assert.Equal(2, vec.Size);
        Assert.Equal(0U, vec[0]);
        Assert.Equal(255U, vec[1]);

        values.PushBack(65536);
        vec.Build(values);

        Assert.Equal(17, vec.ValueSize);
        Assert.Equal(0x1FFFFU, vec.Mask);
        Assert.Equal(3, vec.Size);
        Assert.Equal(0U, vec[0]);
        Assert.Equal(255U, vec[1]);
        Assert.Equal(65536U, vec[2]);

        {
            using var writer = new Writer();
            writer.Open(_path);
            vec.Write(writer);
        }

        vec.Clear();

        Assert.Equal(0, vec.ValueSize);
        Assert.Equal(0U, vec.Mask);
        Assert.Equal(0, vec.Size);

        {
            using var mapper = new Mapper();
            mapper.Open(_path);
            vec.Map(mapper);

            Assert.Equal(17, vec.ValueSize);
            Assert.Equal(0x1FFFFU, vec.Mask);
            Assert.Equal(3, vec.Size);
            Assert.Equal(0U, vec[0]);
            Assert.Equal(255U, vec[1]);
            Assert.Equal(65536U, vec[2]);

            vec.Clear();
        }

        {
            using var reader = new Reader();
            reader.Open(_path);
            vec.Read(reader);
        }

        Assert.Equal(17, vec.ValueSize);
        Assert.Equal(0x1FFFFU, vec.Mask);
        Assert.Equal(3, vec.Size);
        Assert.Equal(0U, vec[0]);
        Assert.Equal(255U, vec[1]);
        Assert.Equal(65536U, vec[2]);

        values.Clear();
        for (int i = 0; i < 10000; ++i)
        {
            values.PushBack((uint)_random.NextInt64(0, 1L << 32));
        }
        vec.Build(values);

        Assert.Equal(values.Size, vec.Size);
        for (int i = 0; i < vec.Size; ++i)
        {
            Assert.Equal(values[i], vec[i]);
        }
    }

    private void CheckBitVectorOfSize(int size)
    {
        var bv = new BitVector();

        Assert.Equal(0, bv.Size);
        Assert.True(bv.Empty);
        Assert.Equal(0, bv.TotalSize);
        Assert.Equal(sizeof(ulong) * 5, bv.IoSize);

        var bits = new bool[size];
        var zeros = new List<int>();
        var ones = new List<int>();
        for (int i = 0; i < size; ++i)
        {
            bool bit = (_random.Next() % 2) == 0;
            bits[i] = bit;
            bv.PushBack(bit);
            (bit ? ones : zeros).Add(i);
            Assert.Equal(bits[i], bv[i]);
        }

        Assert.Equal(bits.Length, bv.Size);
        Assert.True((size == 0) || !bv.Empty);

        bv.Build(true, true);

        CheckBitVector(bv, bits, zeros, ones);

        var stream = new MemoryStream();
        {
            using var writer = new Writer();
            writer.Open(stream);
            bv.Write(writer);
        }

        bv.Clear();

        Assert.Equal(0, bv.Size);
        Assert.True(bv.Empty);
        Assert.Equal(0, bv.TotalSize);
        Assert.Equal(sizeof(ulong) * 5, bv.IoSize);

        stream.Position = 0;
        {
            using var reader = new Reader();
            reader.Open(stream);
            bv.Read(reader);
        }

        Assert.Equal(bits.Length, bv.Size);
        CheckBitVector(bv, bits, zeros, ones);

        // Additionally: mapping an unaligned copy of the serialized data.
        byte[] data = stream.ToArray();
        var unaligned = new byte[data.Length + 5];
        data.CopyTo(unaligned, 5);
        using var mapper = new Mapper();
        mapper.Open(unaligned.AsMemory(5));
        bv.Map(mapper);
        CheckBitVector(bv, bits, zeros, ones);
    }

    private static void CheckBitVector(BitVector bv, bool[] bits, List<int> zeros, List<int> ones)
    {
        int numZeros = 0, numOnes = 0;
        for (int i = 0; i < bits.Length; ++i)
        {
            Assert.Equal(bits[i], bv[i]);
            Assert.Equal(numZeros, bv.Rank0(i));
            Assert.Equal(numOnes, bv.Rank1(i));
            if (bv[i])
            {
                ++numOnes;
            }
            else
            {
                ++numZeros;
            }
        }
        for (int i = 0; i < zeros.Count; ++i)
        {
            Assert.Equal(zeros[i], bv.Select0(i));
        }
        for (int i = 0; i < ones.Count; ++i)
        {
            Assert.Equal(ones[i], bv.Select1(i));
        }
        Assert.Equal(numZeros, bv.NumZeros);
        Assert.Equal(numOnes, bv.NumOnes);
    }

    [Fact]
    public void TestBitVector()
    {
        CheckBitVectorOfSize(0);
        CheckBitVectorOfSize(1);
        CheckBitVectorOfSize(511);
        CheckBitVectorOfSize(512);
        CheckBitVectorOfSize(513);

        for (int i = 0; i < 100; ++i)
        {
            CheckBitVectorOfSize(_random.Next() % 4096);
        }
    }

    [Fact]
    public void TestBitVectorSparseAndDense()
    {
        // Long runs exercise the binary-search branches of select0/select1.
        foreach (double density in new[] { 0.001, 0.01, 0.5, 0.99, 0.999 })
        {
            var bv = new BitVector();
            const int Size = 200000;
            var bits = new bool[Size];
            var zeros = new List<int>();
            var ones = new List<int>();
            for (int i = 0; i < Size; ++i)
            {
                bool bit = _random.NextDouble() < density;
                bits[i] = bit;
                bv.PushBack(bit);
                (bit ? ones : zeros).Add(i);
            }
            bv.Build(true, true);
            CheckBitVector(bv, bits, zeros, ones);
        }
    }
}
