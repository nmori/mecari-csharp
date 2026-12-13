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

// C# port of gloop/util/coding/elias_fano/nthbit_test.cc.

using System.Numerics;
using Mecari.Deps.EliasFano;

namespace Mecari.Deps.Tests.EliasFano;

public class Nthbit
{
    [Fact]
    public void Simple()
    {
        for (int i = 0; i != 64; ++i)
        {
            Assert.Equal((ulong)i, NthbitUtil.Nthbit(1UL << i, 0));
        }
        for (int i = 0; i != 32; ++i)
        {
            Assert.Equal((ulong)(i + 32), NthbitUtil.Nthbit(0xFFFFFFFF00000000, (ulong)i));
        }
        for (int i = 0; i != 32; ++i)
        {
            Assert.Equal((ulong)(i * 2), NthbitUtil.Nthbit(0x5555555555555555, (ulong)i));
        }
        for (int i = 0; i != 32; ++i)
        {
            Assert.Equal((ulong)(i * 2 + 1), NthbitUtil.Nthbit(0xAAAAAAAAAAAAAAAA, (ulong)i));
        }
    }

    // Pins the two implementations to each other across the whole input space,
    // so that a change to either one cannot silently make them disagree.
    [Fact]
    public void AgreesWithNthbitSlow()
    {
        var rng = new Random(12345);
        for (int trial = 0; trial != 20000; ++trial)
        {
            ulong x = (ulong)rng.NextInt64() ^ ((ulong)rng.Next() << 63);
            if (x == 0) continue;
            ulong n = (ulong)rng.Next(0, BitOperations.PopCount(x));
            Assert.Equal(NthbitUtil.Nthbit(x, n), NthbitUtil.NthbitSlow(x, n));
        }
    }
}

// Nthbit() dispatches to the pdep path on any CPU that has a usable one, so on
// those machines the case above never reaches NthbitSlow. Exercise the fallback
// directly so it is covered everywhere.
public class NthbitSlow
{
    [Fact]
    public void Simple()
    {
        for (int i = 0; i != 64; ++i)
        {
            Assert.Equal((ulong)i, NthbitUtil.NthbitSlow(1UL << i, 0));
        }
        for (int i = 0; i != 32; ++i)
        {
            Assert.Equal((ulong)(i + 32), NthbitUtil.NthbitSlow(0xFFFFFFFF00000000, (ulong)i));
        }
        for (int i = 0; i != 32; ++i)
        {
            Assert.Equal((ulong)(i * 2), NthbitUtil.NthbitSlow(0x5555555555555555, (ulong)i));
        }
        for (int i = 0; i != 32; ++i)
        {
            Assert.Equal((ulong)(i * 2 + 1), NthbitUtil.NthbitSlow(0xAAAAAAAAAAAAAAAA, (ulong)i));
        }
    }
}
