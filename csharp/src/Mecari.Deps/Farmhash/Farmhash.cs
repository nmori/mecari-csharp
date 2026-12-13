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

// C# port of gloop/util/hash/farmhash.h (FarmHash 1.1): the portable,
// platform-independent variants used by Mecari and Subako NLP:
//   farmhash::farmhashmk::Hash32 / Hash32WithSeed  -> FarmhashMk
//   farmhash::farmhashna::Hash64 / Hash64WithSeed(s) / HashLen16 -> FarmhashNa
// These do not depend on CPU features (no SSE/NEON paths) and are not affected
// by FARMHASH_DEBUG (DebugTweak is only applied by the top-level dispatching
// farmhash::Hash32/Hash64 functions, which are not ported).

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Mecari.Deps.Farmhash;

/// <summary>Shared constants and portability helpers of farmhash.h.</summary>
internal static class FarmhashCommon
{
    // Some primes between 2^63 and 2^64 for various uses.
    public const ulong K0 = 0xc3a5c85c97cb3127UL;
    public const ulong K1 = 0xb492b66fbe98f273UL;
    public const ulong K2 = 0x9ae16a3b2f90404fUL;

    // Magic numbers for 32-bit hashing.  Copied from Murmur3.
    public const uint C1 = 0xcc9e2d51;
    public const uint C2 = 0x1b873593;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong Fetch64(ReadOnlySpan<byte> s, int p) =>
        BinaryPrimitives.ReadUInt64LittleEndian(s.Slice(p, 8));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Fetch32(ReadOnlySpan<byte> s, int p) =>
        BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(p, 4));

    // BasicRotate32/64: shift == 0 returns val; otherwise rotate right.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Rotate32(uint val, int shift) => BitOperations.RotateRight(val, shift);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong Rotate64(ulong val, int shift) => BitOperations.RotateRight(val, shift);

    // A 32-bit to 32-bit integer hash copied from Murmur3.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Fmix(uint h)
    {
        unchecked
        {
            h ^= h >> 16;
            h *= 0x85ebca6b;
            h ^= h >> 13;
            h *= 0xc2b2ae35;
            h ^= h >> 16;
            return h;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Mur(uint a, uint h)
    {
        unchecked
        {
            // Helper from Murmur3 for combining two 32-bit values.
            a *= C1;
            a = Rotate32(a, 17);
            a *= C2;
            h ^= a;
            h = Rotate32(h, 19);
            return h * 5 + 0xe6546b64;
        }
    }
}

/// <summary>Port of namespace farmhash::farmhashna.</summary>
public static class FarmhashNa
{
    private const ulong K0 = FarmhashCommon.K0;
    private const ulong K1 = FarmhashCommon.K1;
    private const ulong K2 = FarmhashCommon.K2;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong ShiftMix(ulong val) => val ^ (val >> 47);

    /// <summary>Murmur-inspired hashing of two 64-bit values.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong HashLen16(ulong u, ulong v, ulong mul = 0x9ddfea08eb382d69UL)
    {
        unchecked
        {
            // Murmur-inspired hashing.
            ulong a = (u ^ v) * mul;
            a ^= a >> 47;
            ulong b = (v ^ a) * mul;
            b ^= b >> 47;
            b *= mul;
            return b;
        }
    }

    private static ulong HashLen0to16(ReadOnlySpan<byte> s)
    {
        unchecked
        {
            ulong len = (ulong)s.Length;
            if (len >= 8)
            {
                ulong mul = K2 + len * 2;
                ulong a = FarmhashCommon.Fetch64(s, 0) + K2;
                ulong b = FarmhashCommon.Fetch64(s, s.Length - 8);
                ulong c = FarmhashCommon.Rotate64(b, 37) * mul + a;
                ulong d = (FarmhashCommon.Rotate64(a, 25) + b) * mul;
                return HashLen16(c, d, mul);
            }
            if (len >= 4)
            {
                ulong mul = K2 + len * 2;
                ulong a = FarmhashCommon.Fetch32(s, 0);
                return HashLen16(len + (a << 3), FarmhashCommon.Fetch32(s, s.Length - 4), mul);
            }
            if (len > 0)
            {
                byte a = s[0];
                byte b = s[s.Length >> 1];
                byte c = s[s.Length - 1];
                uint y = a + ((uint)b << 8);
                uint z = (uint)len + ((uint)c << 2);
                return ShiftMix(y * K2 ^ z * K0) * K2;
            }
            return K2;
        }
    }

    // This probably works well for 16-byte strings as well, but it may be
    // overkill in that case.
    private static ulong HashLen17to32(ReadOnlySpan<byte> s)
    {
        unchecked
        {
            int len = s.Length;
            ulong mul = K2 + (ulong)len * 2;
            ulong a = FarmhashCommon.Fetch64(s, 0) * K1;
            ulong b = FarmhashCommon.Fetch64(s, 8);
            ulong c = FarmhashCommon.Fetch64(s, len - 8) * mul;
            ulong d = FarmhashCommon.Fetch64(s, len - 16) * K2;
            return HashLen16(FarmhashCommon.Rotate64(a + b, 43) + FarmhashCommon.Rotate64(c, 30) + d,
                a + FarmhashCommon.Rotate64(b + K2, 18) + c, mul);
        }
    }

    // Return a 16-byte hash for 48 bytes.  Quick and dirty.
    // Callers do best to use "random-looking" values for a and b.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (ulong Low, ulong High) WeakHashLen32WithSeeds(
        ulong w, ulong x, ulong y, ulong z, ulong a, ulong b)
    {
        unchecked
        {
            a += w;
            b = FarmhashCommon.Rotate64(b + a + z, 21);
            ulong c = a;
            a += x;
            a += y;
            b += FarmhashCommon.Rotate64(a, 44);
            return (a + z, b + c);
        }
    }

    // Return a 16-byte hash for s[0] ... s[31], a, and b.  Quick and dirty.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (ulong Low, ulong High) WeakHashLen32WithSeeds(ReadOnlySpan<byte> s, int p, ulong a, ulong b) =>
        WeakHashLen32WithSeeds(FarmhashCommon.Fetch64(s, p), FarmhashCommon.Fetch64(s, p + 8),
            FarmhashCommon.Fetch64(s, p + 16), FarmhashCommon.Fetch64(s, p + 24), a, b);

    // Return an 8-byte hash for 33 to 64 bytes.
    private static ulong HashLen33to64(ReadOnlySpan<byte> s)
    {
        unchecked
        {
            int len = s.Length;
            ulong mul = K2 + (ulong)len * 2;
            ulong a = FarmhashCommon.Fetch64(s, 0) * K2;
            ulong b = FarmhashCommon.Fetch64(s, 8);
            ulong c = FarmhashCommon.Fetch64(s, len - 8) * mul;
            ulong d = FarmhashCommon.Fetch64(s, len - 16) * K2;
            ulong y = FarmhashCommon.Rotate64(a + b, 43) + FarmhashCommon.Rotate64(c, 30) + d;
            ulong z = HashLen16(y, a + FarmhashCommon.Rotate64(b + K2, 18) + c, mul);
            ulong e = FarmhashCommon.Fetch64(s, 16) * mul;
            ulong f = FarmhashCommon.Fetch64(s, 24);
            ulong g = (y + FarmhashCommon.Fetch64(s, len - 32)) * mul;
            ulong h = (z + FarmhashCommon.Fetch64(s, len - 24)) * mul;
            return HashLen16(FarmhashCommon.Rotate64(e + f, 43) + FarmhashCommon.Rotate64(g, 30) + h,
                e + FarmhashCommon.Rotate64(f + a, 18) + g, mul);
        }
    }

    /// <summary>farmhashna::Hash64(s, len).</summary>
    public static ulong Hash64(ReadOnlySpan<byte> s)
    {
        unchecked
        {
            const ulong seed = 81;
            int len = s.Length;
            if (len <= 32)
            {
                if (len <= 16)
                {
                    return HashLen0to16(s);
                }
                else
                {
                    return HashLen17to32(s);
                }
            }
            else if (len <= 64)
            {
                return HashLen33to64(s);
            }

            // For strings over 64 bytes we loop.  Internal state consists of
            // 56 bytes: v, w, x, y, and z.
            ulong x = seed;
            ulong y = seed * K1 + 113;
            ulong z = ShiftMix(y * K2 + 113) * K2;
            (ulong Low, ulong High) v = (0, 0);
            (ulong Low, ulong High) w = (0, 0);
            x = x * K2 + FarmhashCommon.Fetch64(s, 0);

            // Set end so that after the loop we have 1 to 64 bytes left to process.
            int p = 0;
            int end = ((len - 1) / 64) * 64;
            int last64 = end + ((len - 1) & 63) - 63;
            System.Diagnostics.Debug.Assert(len - 64 == last64);
            do
            {
                x = FarmhashCommon.Rotate64(x + y + v.Low + FarmhashCommon.Fetch64(s, p + 8), 37) * K1;
                y = FarmhashCommon.Rotate64(y + v.High + FarmhashCommon.Fetch64(s, p + 48), 42) * K1;
                x ^= w.High;
                y += v.Low + FarmhashCommon.Fetch64(s, p + 40);
                z = FarmhashCommon.Rotate64(z + w.Low, 33) * K1;
                v = WeakHashLen32WithSeeds(s, p, v.High * K1, x + w.Low);
                w = WeakHashLen32WithSeeds(s, p + 32, z + w.High, y + FarmhashCommon.Fetch64(s, p + 16));
                (z, x) = (x, z);
                p += 64;
            }
            while (p != end);
            ulong mul = K1 + ((z & 0xff) << 1);
            // Make s point to the last 64 bytes of input.
            p = last64;
            w.Low += (ulong)((len - 1) & 63);
            v.Low += w.Low;
            w.Low += v.Low;
            x = FarmhashCommon.Rotate64(x + y + v.Low + FarmhashCommon.Fetch64(s, p + 8), 37) * mul;
            y = FarmhashCommon.Rotate64(y + v.High + FarmhashCommon.Fetch64(s, p + 48), 42) * mul;
            x ^= w.High * 9;
            y += v.Low * 9 + FarmhashCommon.Fetch64(s, p + 40);
            z = FarmhashCommon.Rotate64(z + w.Low, 33) * mul;
            v = WeakHashLen32WithSeeds(s, p, v.High * mul, x + w.Low);
            w = WeakHashLen32WithSeeds(s, p + 32, z + w.High, y + FarmhashCommon.Fetch64(s, p + 16));
            (z, x) = (x, z);
            return HashLen16(HashLen16(v.Low, w.Low, mul) + ShiftMix(y) * K0 + z,
                HashLen16(v.High, w.High, mul) + x, mul);
        }
    }

    /// <summary>farmhashna::Hash64WithSeed(s, len, seed).</summary>
    public static ulong Hash64WithSeed(ReadOnlySpan<byte> s, ulong seed) => Hash64WithSeeds(s, K2, seed);

    /// <summary>farmhashna::Hash64WithSeeds(s, len, seed0, seed1).</summary>
    public static ulong Hash64WithSeeds(ReadOnlySpan<byte> s, ulong seed0, ulong seed1) =>
        HashLen16(unchecked(Hash64(s) - seed0), seed1);
}

/// <summary>Port of namespace farmhash::farmhashmk.</summary>
public static class FarmhashMk
{
    private const uint C1 = FarmhashCommon.C1;
    private const uint C2 = FarmhashCommon.C2;

    private static uint Hash32Len13to24(ReadOnlySpan<byte> s, uint seed = 0)
    {
        unchecked
        {
            int len = s.Length;
            uint a = FarmhashCommon.Fetch32(s, -4 + (len >> 1));
            uint b = FarmhashCommon.Fetch32(s, 4);
            uint c = FarmhashCommon.Fetch32(s, len - 8);
            uint d = FarmhashCommon.Fetch32(s, len >> 1);
            uint e = FarmhashCommon.Fetch32(s, 0);
            uint f = FarmhashCommon.Fetch32(s, len - 4);
            uint h = d * C1 + (uint)len + seed;
            a = FarmhashCommon.Rotate32(a, 12) + f;
            h = FarmhashCommon.Mur(c, h) + a;
            a = FarmhashCommon.Rotate32(a, 3) + c;
            h = FarmhashCommon.Mur(e, h) + a;
            a = FarmhashCommon.Rotate32(a + f, 12) + d;
            h = FarmhashCommon.Mur(b ^ seed, h) + a;
            return FarmhashCommon.Fmix(h);
        }
    }

    private static uint Hash32Len0to4(ReadOnlySpan<byte> s, uint seed = 0)
    {
        unchecked
        {
            uint b = seed;
            uint c = 9;
            for (int i = 0; i < s.Length; i++)
            {
                // `signed char v = s[i];` : bytes >= 0x80 are sign-extended.
                sbyte v = (sbyte)s[i];
                b = b * C1 + (uint)v;
                c ^= b;
            }
            return FarmhashCommon.Fmix(FarmhashCommon.Mur(b, FarmhashCommon.Mur((uint)s.Length, c)));
        }
    }

    private static uint Hash32Len5to12(ReadOnlySpan<byte> s, uint seed = 0)
    {
        unchecked
        {
            int len = s.Length;
            uint a = (uint)len, b = (uint)len * 5, c = 9, d = b + seed;
            a += FarmhashCommon.Fetch32(s, 0);
            b += FarmhashCommon.Fetch32(s, len - 4);
            c += FarmhashCommon.Fetch32(s, (len >> 1) & 4);
            return FarmhashCommon.Fmix(seed ^ FarmhashCommon.Mur(c, FarmhashCommon.Mur(b, FarmhashCommon.Mur(a, d))));
        }
    }

    /// <summary>farmhashmk::Hash32(s, len).</summary>
    public static uint Hash32(ReadOnlySpan<byte> s)
    {
        unchecked
        {
            int len = s.Length;
            if (len <= 24)
            {
                return len <= 12
                    ? (len <= 4 ? Hash32Len0to4(s) : Hash32Len5to12(s))
                    : Hash32Len13to24(s);
            }

            // len > 24
            uint h = (uint)len, g = C1 * (uint)len, f = g;
            uint a0 = FarmhashCommon.Rotate32(FarmhashCommon.Fetch32(s, len - 4) * C1, 17) * C2;
            uint a1 = FarmhashCommon.Rotate32(FarmhashCommon.Fetch32(s, len - 8) * C1, 17) * C2;
            uint a2 = FarmhashCommon.Rotate32(FarmhashCommon.Fetch32(s, len - 16) * C1, 17) * C2;
            uint a3 = FarmhashCommon.Rotate32(FarmhashCommon.Fetch32(s, len - 12) * C1, 17) * C2;
            uint a4 = FarmhashCommon.Rotate32(FarmhashCommon.Fetch32(s, len - 20) * C1, 17) * C2;
            h ^= a0;
            h = FarmhashCommon.Rotate32(h, 19);
            h = h * 5 + 0xe6546b64;
            h ^= a2;
            h = FarmhashCommon.Rotate32(h, 19);
            h = h * 5 + 0xe6546b64;
            g ^= a1;
            g = FarmhashCommon.Rotate32(g, 19);
            g = g * 5 + 0xe6546b64;
            g ^= a3;
            g = FarmhashCommon.Rotate32(g, 19);
            g = g * 5 + 0xe6546b64;
            f += a4;
            f = FarmhashCommon.Rotate32(f, 19) + 113;
            int iters = (len - 1) / 20;
            int p = 0;
            do
            {
                uint a = FarmhashCommon.Fetch32(s, p);
                uint b = FarmhashCommon.Fetch32(s, p + 4);
                uint c = FarmhashCommon.Fetch32(s, p + 8);
                uint d = FarmhashCommon.Fetch32(s, p + 12);
                uint e = FarmhashCommon.Fetch32(s, p + 16);
                h += a;
                g += b;
                f += c;
                h = FarmhashCommon.Mur(d, h) + e;
                g = FarmhashCommon.Mur(c, g) + a;
                f = FarmhashCommon.Mur(b + e * C1, f) + d;
                f += g;
                g += f;
                p += 20;
            }
            while (--iters != 0);
            g = FarmhashCommon.Rotate32(g, 11) * C1;
            g = FarmhashCommon.Rotate32(g, 17) * C1;
            f = FarmhashCommon.Rotate32(f, 11) * C1;
            f = FarmhashCommon.Rotate32(f, 17) * C1;
            h = FarmhashCommon.Rotate32(h + g, 19);
            h = h * 5 + 0xe6546b64;
            h = FarmhashCommon.Rotate32(h, 17) * C1;
            h = FarmhashCommon.Rotate32(h + f, 19);
            h = h * 5 + 0xe6546b64;
            h = FarmhashCommon.Rotate32(h, 17) * C1;
            return h;
        }
    }

    /// <summary>farmhashmk::Hash32WithSeed(s, len, seed).</summary>
    public static uint Hash32WithSeed(ReadOnlySpan<byte> s, uint seed)
    {
        unchecked
        {
            int len = s.Length;
            if (len <= 24)
            {
                if (len >= 13)
                    return Hash32Len13to24(s, seed * C1);
                else if (len >= 5)
                    return Hash32Len5to12(s, seed);
                else
                    return Hash32Len0to4(s, seed);
            }
            uint h = Hash32Len13to24(s[..24], seed ^ (uint)len);
            return FarmhashCommon.Mur(Hash32(s[24..]) + seed, h);
        }
    }
}
