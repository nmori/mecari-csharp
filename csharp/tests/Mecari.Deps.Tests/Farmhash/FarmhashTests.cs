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

// Port of the FarmHash 1.1 self-test (upstream google/farmhash
// src/farmhash.cc: farmhashmkTest and farmhashnaTest). gloop's farmhash.h has
// no tests for these variants.

using Mecari.Deps.Farmhash;

namespace Mecari.Deps.Tests.Farmhash;

public class FarmhashSelfTest
{
    private const ulong K0 = 0xc3a5c85c97cb3127UL;
    private const uint C1 = 0xcc9e2d51;
    private const int kDataSize = 1 << 20;
    private const int kTestSize = 300;

    private static readonly byte[] Data = Setup();

    // Initialize data to pseudorandom values.
    private static byte[] Setup()
    {
        var data = new byte[kDataSize];
        unchecked
        {
            ulong a = 9;
            ulong b = 777;
            for (int i = 0; i < kDataSize; i++)
            {
                a += b;
                b += a;
                a = (a ^ (a >> 41)) * K0;
                b = (b ^ (b >> 41)) * K0 + (ulong)i;
                data[i] = (byte)(b >> 37);
            }
        }
        return data;
    }

    private static uint CreateSeed(int offset, int salt)
    {
        unchecked
        {
            uint h = (uint)salt;
            h = h * C1;
            h ^= h >> 17;
            h = h * C1;
            h ^= h >> 17;
            h = h * C1;
            h ^= h >> 17;
            h += (uint)offset;
            h = h * C1;
            h ^= h >> 17;
            h = h * C1;
            h ^= h >> 17;
            h = h * C1;
            h ^= h >> 17;
            return h;
        }
    }

    // Enumerates the (offset, len) pairs of RunTest().
    private static IEnumerable<(int Offset, int Len)> TestCases()
    {
        int i = 0;
        for (; i < kTestSize - 1; i++) yield return (i * i, i);
        for (; i < kDataSize; i += i / 7) yield return (0, i);
        yield return (0, kDataSize);
    }

    [Fact]
    public void FarmhashMkTest()
    {
        int index = 0;
        uint[] expected = FarmhashTestVectors.MkExpected;
        foreach (var (offset, len) in TestCases())
        {
            ReadOnlySpan<byte> s = Data.AsSpan(offset, len);
            Assert.Equal(expected[index++], FarmhashMk.Hash32WithSeed(s, CreateSeed(offset, -1)));
            Assert.Equal(expected[index++], FarmhashMk.Hash32(s));
        }
        Assert.Equal(expected.Length, index);
    }

    [Fact]
    public void FarmhashNaTest()
    {
        int index = 0;
        uint[] expected = FarmhashTestVectors.NaExpected;
        void Check(ulong h)
        {
            Assert.Equal(expected[index++], (uint)(h >> 32));
            Assert.Equal(expected[index++], (uint)((h << 32) >> 32));
        }

        foreach (var (offset, len) in TestCases())
        {
            ReadOnlySpan<byte> s = Data.AsSpan(offset, len);
            uint seed = CreateSeed(offset, -1);
            uint seed0 = CreateSeed(offset, 0);
            uint seed1 = CreateSeed(offset, 1);
            Check(FarmhashNa.Hash64WithSeeds(s, seed0, seed1));
            Check(FarmhashNa.Hash64WithSeed(s, seed));
            Check(FarmhashNa.Hash64(s));
        }
        Assert.Equal(expected.Length, index);
    }

    [Fact]
    public void FarmhashNaHashLen16Test()
    {
        // HashLen16 is the building block of Hash64WithSeeds.
        ReadOnlySpan<byte> s = "hello world"u8;
        Assert.Equal(FarmhashNa.Hash64WithSeeds(s, 1, 2), FarmhashNa.HashLen16(FarmhashNa.Hash64(s) - 1, 2));
        Assert.Equal(0x9ae16a3b2f90404fUL, FarmhashNa.Hash64(ReadOnlySpan<byte>.Empty));
    }
}
