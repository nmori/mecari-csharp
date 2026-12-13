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

// Not in C++: bit-exact reimplementations of the standard / abseil random
// facilities used by the trainer so that training is reproducible and matches
// the C++ build:
//   * std::mt19937 and std::mt19937_64 (fully specified by the standard).
//   * absl::uniform_int_distribution<int> (abseil's Lemire-style algorithm).
//   * std::discrete_distribution<int> and std::generate_canonical<double, 53>
//     as implemented by libstdc++ (the output of these is
//     implementation-defined; libc++ differs).

namespace Subako.Nlp.StructuredPerceptron.Trainer;

/// <summary>std::mt19937.</summary>
public sealed class Mt19937
{
    public const uint DefaultSeed = 5489u;
    private const int N = 624;
    private const int M = 397;
    private readonly uint[] _mt = new uint[N];
    private int _index;

    public Mt19937(uint seed = DefaultSeed) => Seed(seed);

    public void Seed(uint seed)
    {
        _mt[0] = seed;
        for (int i = 1; i < N; ++i)
        {
            _mt[i] = unchecked(1812433253u * (_mt[i - 1] ^ (_mt[i - 1] >> 30)) + (uint)i);
        }
        _index = N;
    }

    public static uint Min => 0;

    public static uint Max => uint.MaxValue;

    public uint Next()
    {
        if (_index >= N) Twist();
        uint y = _mt[_index++];
        y ^= y >> 11;
        y ^= (y << 7) & 0x9d2c5680u;
        y ^= (y << 15) & 0xefc60000u;
        y ^= y >> 18;
        return y;
    }

    private void Twist()
    {
        for (int i = 0; i < N; ++i)
        {
            uint y = (_mt[i] & 0x80000000u) | (_mt[(i + 1) % N] & 0x7fffffffu);
            uint v = _mt[(i + M) % N] ^ (y >> 1);
            if ((y & 1) != 0) v ^= 0x9908b0dfu;
            _mt[i] = v;
        }
        _index = 0;
    }
}

/// <summary>std::mt19937_64.</summary>
public sealed class Mt19937_64
{
    public const ulong DefaultSeed = 5489UL;
    private const int N = 312;
    private const int M = 156;
    private readonly ulong[] _mt = new ulong[N];
    private int _index;

    public Mt19937_64(ulong seed = DefaultSeed) => Seed(seed);

    public void Seed(ulong seed)
    {
        _mt[0] = seed;
        for (int i = 1; i < N; ++i)
        {
            _mt[i] = unchecked(6364136223846793005UL * (_mt[i - 1] ^ (_mt[i - 1] >> 62)) + (ulong)i);
        }
        _index = N;
    }

    public ulong Next()
    {
        if (_index >= N) Twist();
        ulong y = _mt[_index++];
        y ^= (y >> 29) & 0x5555555555555555UL;
        y ^= (y << 17) & 0x71d67fffeda60000UL;
        y ^= (y << 37) & 0xfff7eee000000000UL;
        y ^= y >> 43;
        return y;
    }

    private void Twist()
    {
        const ulong upperMask = 0xffffffff80000000UL;
        const ulong lowerMask = 0x7fffffffUL;
        for (int i = 0; i < N; ++i)
        {
            ulong y = (_mt[i] & upperMask) | (_mt[(i + 1) % N] & lowerMask);
            ulong v = _mt[(i + M) % N] ^ (y >> 1);
            if ((y & 1) != 0) v ^= 0xb5026f5aa96619e9UL;
            _mt[i] = v;
        }
        _index = 0;
    }
}

public static class StdRandom
{
    /// <summary>
    /// absl::uniform_int_distribution&lt;int&gt;(lo, hi)(gen) with a
    /// std::mt19937_64 generator.
    /// </summary>
    public static int AbslUniformInt(int lo, int hi, Mt19937_64 gen)
    {
        uint range = unchecked((uint)hi - (uint)lo);
        return unchecked((int)((uint)lo + AbslGenerate(gen, range)));
    }

    private static uint AbslGenerate(Mt19937_64 g, uint r)
    {
        // FastUniformBits<uint32_t> over a 64-bit URBG: the low 32 bits.
        uint bits = unchecked((uint)g.Next());
        uint lim = unchecked(r + 1);
        if ((r & lim) == 0)
        {
            // If the interval's length is a power of two range, just take the low bits.
            return bits & r;
        }

        ulong product = (ulong)bits * lim;
        if (unchecked((uint)product) < lim)
        {
            uint threshold = unchecked(uint.MaxValue - lim + 1) % lim;
            while (unchecked((uint)product) < threshold)
            {
                bits = unchecked((uint)g.Next());
                product = (ulong)bits * lim;
            }
        }

        return (uint)(product >> 32);
    }

    /// <summary>libstdc++ std::generate_canonical&lt;double, 53&gt;(std::mt19937).</summary>
    public static double GenerateCanonical(Mt19937 urng)
    {
        const double r = 4294967296.0;  // max - min + 1
        // m = max(1, (53 + 32 - 1) / 32) = 2
        double sum = 0.0;
        double tmp = 1.0;
        for (int k = 2; k != 0; --k)
        {
            sum += (double)(urng.Next() - Mt19937.Min) * tmp;
            tmp *= r;
        }
        double ret = sum / tmp;
        if (ret >= 1.0) ret = Math.BitDecrement(1.0);
        return ret;
    }
}

/// <summary>libstdc++ std::discrete_distribution&lt;int&gt;.</summary>
public sealed class StdDiscreteDistribution
{
    private readonly double[] _cp;

    public StdDiscreteDistribution(ReadOnlySpan<float> weights)
    {
        if (weights.Length < 2)
        {
            _cp = [];
            return;
        }
        var prob = new double[weights.Length];
        for (int i = 0; i < prob.Length; ++i) prob[i] = weights[i];
        double sum = 0.0;
        foreach (double p in prob) sum += p;
        // Now normalize the probabilites.
        for (int i = 0; i < prob.Length; ++i) prob[i] = prob[i] / sum;
        // Accumulate partial sums.
        _cp = new double[prob.Length];
        double acc = 0.0;
        for (int i = 0; i < prob.Length; ++i)
        {
            acc = i == 0 ? prob[0] : acc + prob[i];
            _cp[i] = acc;
        }
        // Make sure the last cumulative probability is one.
        _cp[^1] = 1.0;
    }

    public int Sample(Mt19937 urng)
    {
        if (_cp.Length == 0) return 0;
        double p = StdRandom.GenerateCanonical(urng);
        // std::lower_bound
        int lo = 0, hi = _cp.Length;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (_cp[mid] < p) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }
}
