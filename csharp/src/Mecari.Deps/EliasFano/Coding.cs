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

// C# port of gloop/util/coding/elias_fano/coding.h/.cc: shared layout code,
// Info, EncodedSize() and GetInfo(). The Encoder, Encoder2, Decoder and
// ForwardDecoder classes live in their own files.
//
// Efficient implementation of Elias-Fano encoded array, using succinct data
// structure to support fast select operations on a bitset.
//
// Provides an efficient way to store monotonic sequences of integers, while
// using very little amount of space and providing efficient forward and reverse
// lookups.
//
// Allows encoding up to 2^32-1 unsigned 64-bit values, in non-decreasing order.
//
// Supports 3 types of queries:
//   1) IteratorAt(i) - returns an iterator to the given index.
//   2) UpperBound(v) - for given value 'v' returns an iterator to the first
//                      value strictly greater than 'v'.
//   3) LowerBound(v) - for given value 'v' returns an iterator to the first
//                      value greater than or equal to 'v'.
//
// HOW IT WORKS:
//   For each entry, we define low bits (floor(log(M/N)) bits) and high bits
//   (the rest). For each entry, high bits are stored in a bitmap, in a
//   following manner: if i-th entry's high bits equal to H, store one in bitmap
//   on position i + H. There will be no collisions, as H is weakly monotonic
//   and i is strictly monotonic. This way, i-th one in the bitset will
//   correspond to the i-th entry. Low bits on the other hand, are stored
//   explicitly in a flat array.
//
//   Therefore, to Decode i-th value we read low bits directly, and recover the
//   high bits of i-th entry by finding the index of the i-th one in the bitset.
//   Computed position - i gives us the high bits value (as i + H = position).
//
//   To get the UpperBound V, we find high(V)-th zero (each zero means an
//   increase in high value by one) and count number of ones by that point. We
//   do the same for high(V)-1 and run binary search for found range.
//
// INDEX IMPLEMENTATION
//
// The dense index is a 2-level index. For each D1 1's it stores the position,
// followed by D1 / D2 deltas for each subsequent D2 1's. For our purposes,
// D1 = 256 and D2 = 32, so an entry in the dense index will look like this:
//
//   uint32 base | uint16 delta1 | uint16 delta2 | ... | uint16 delta8
//
// The base is encoded as pos - i * D1. This index cannot encode D1 positions
// that are further apart than R = 2^16 bits (from D1). When such positions are
// encountered, we use the sparse index, which stores all D1 positions (one
// uint32 each). When the sparse index is used the first delta of the dense
// entry is non-zero and its base holds the offset into the sparse array.
//
// See coding.h for the full description, memory analysis and benchmarks.
//
// SERIALIZED LAYOUT (little-endian, no padding for versions 2 and 3):
//   metadata (Options::Encode) | high bits | low bits | one dense entries
//   (20 bytes each) | zero dense entries | sparse entries (4 bytes each)
//   followed by slop so that 7 bytes are addressable after the low bits.
// Version 1 (decode only) is: metadata | one dense | zero dense | high | low |
// sparse, where the dense and sparse arrays are aligned to 4 bytes.

using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.CompilerServices;
using Mecari.Deps.Abseil;

namespace Mecari.Deps.EliasFano;

/// <summary>Byte offsets of the arrays of an encoding (relative to its start).</summary>
internal readonly record struct EfPointers(int Dense1, int Dense0, int High, int Low, int Sparse);

/// <summary>Port of the absl Layout-based L1/L2 layouts of coding.cc.</summary>
internal readonly struct EfLayout
{
    // sizeof(internal::DenseEntry): Unaligned<uint32_t> base + 8 x Unaligned<uint16_t>.
    public const int DenseEntrySize = 4 + 2 * (int)(Options.D1 / Options.D2);
    // sizeof(internal::SparseEntry).
    public const int SparseEntrySize = 4;

    // Element counts of: metadata, high, low, one_dense, zero_dense, sparse
    // (in L2 order) and their byte offsets.
    public readonly bool IsL1;
    public readonly long MetaSize, HighSize, LowSize, Dense1Size, Dense0Size, SparseSize;
    public readonly long MetaOffset, HighOffset, LowOffset, Dense1Offset, Dense0Offset, SparseOffset;

    private EfLayout(bool isL1, long meta, long high, long low, long dense1, long dense0, long sparse)
    {
        IsL1 = isL1;
        MetaSize = meta;
        HighSize = high;
        LowSize = low;
        Dense1Size = dense1;
        Dense0Size = dense0;
        SparseSize = sparse;
        if (isL1)
        {
            // L1 = Layout<uint8_t, Aligned<DenseEntry, 4>, Aligned<DenseEntry, 4>,
            //             uint8_t, uint8_t, Aligned<SparseEntry, 4>>
            MetaOffset = 0;
            Dense1Offset = AlignUp(MetaOffset + meta, 4);
            Dense0Offset = AlignUp(Dense1Offset + dense1 * DenseEntrySize, 4);
            HighOffset = Dense0Offset + dense0 * DenseEntrySize;
            LowOffset = HighOffset + high;
            SparseOffset = AlignUp(LowOffset + low, 4);
        }
        else
        {
            // L2 = Layout<uint8_t, uint8_t, uint8_t, DenseEntry, DenseEntry,
            //             SparseEntry> (all with alignment 1).
            MetaOffset = 0;
            HighOffset = meta;
            LowOffset = HighOffset + high;
            Dense1Offset = LowOffset + low;
            Dense0Offset = Dense1Offset + dense1 * DenseEntrySize;
            SparseOffset = Dense0Offset + dense0 * DenseEntrySize;
        }
    }

    private static long AlignUp(long x, long a) => (x + a - 1) / a * a;

    public static EfLayout MakeL1(Options opts, long sparseSize)
    {
        return new EfLayout(true, Options.EncodingLength(opts), opts.HighBytes, opts.LowBytes,
            opts.OneDenseSize, opts.ZeroDenseSize, sparseSize);
    }

    public static EfLayout MakeL2(Options opts, long sparseSize)
    {
        // C++ DCHECKs version >= 2; GetInfo() also uses it for version 1 to
        // compute the max size, so no assertion here.
        return new EfLayout(false, Options.EncodingLength(opts), opts.HighBytes, opts.LowBytes,
            opts.OneDenseSize, opts.ZeroDenseSize, sparseSize);
    }

    public static EfLayout Make(Options opts, long sparseSize) =>
        opts.Version == 1 ? MakeL1(opts, sparseSize) : MakeL2(opts, sparseSize);

    public long AllocSize => SparseOffset + SparseSize * SparseEntrySize;

    // high and low array need 7 bytes of addressable memory past their end.
    // L1: low array comes after high so we need 7 bytes past low. If sparse
    // index is longer than 7 bytes we don't need padding. Otherwise add enough
    // to have 7 bytes.
    // L2: If the total amount of index space is more than 7 bytes we don't need
    // padding. Otherwise add enough to have 7 bytes.
    public long AllocSizeWithSlop => Math.Max(AllocSize, LowOffset + LowSize + 7);

    public EfPointers Pointers => new(checked((int)Dense1Offset), checked((int)Dense0Offset),
        checked((int)HighOffset), checked((int)LowOffset), checked((int)SparseOffset));
}

/// <summary>Little-endian unaligned memory access helpers.</summary>
internal static class EfMemory
{
    /// <summary>
    /// LittleEndian::Load64. Valid encodings always have 8 addressable bytes
    /// (the encoding has slop); near the end of a truncated buffer the missing
    /// bytes read as zero instead of reading out of bounds.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong Load64(ReadOnlySpan<byte> s, int offset)
    {
        if ((uint)offset + 8 <= (uint)s.Length)
        {
            return BinaryPrimitives.ReadUInt64LittleEndian(s.Slice(offset, 8));
        }
        return Load64Slow(s, offset);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ulong Load64Slow(ReadOnlySpan<byte> s, int offset)
    {
        ulong r = 0;
        for (int i = 0; i < 8; i++)
        {
            int p = offset + i;
            if (p >= 0 && p < s.Length) r |= (ulong)s[p] << (8 * i);
        }
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store64(Span<byte> s, int offset, ulong v) =>
        BinaryPrimitives.WriteUInt64LittleEndian(s.Slice(offset, 8), v);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Load32(ReadOnlySpan<byte> s, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(offset, 4));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Load16(ReadOnlySpan<byte> s, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(offset, 2));

    // internal::DenseEntry accessors. `entry` is the byte offset of the entry.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint DenseBase(ReadOnlySpan<byte> s, int entry) => Load32(s, entry);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort DenseDelta(ReadOnlySpan<byte> s, int entry, int i) => Load16(s, entry + 4 + 2 * i);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Sparse(ReadOnlySpan<byte> s, int sparse, long i) =>
        Load32(s, checked(sparse + (int)i * EfLayout.SparseEntrySize));
}

/// <summary>Information about an encoding (C++ elias_fano::Info).</summary>
public sealed class Info
{
    public Options Opts { get; set; } = new(0, 0);
    public long MaxBytes { get; set; }
    public long ActualBytes { get; set; }
    public long MetaBytes { get; set; }
    public long HighBytes { get; set; }
    public long LowBytes { get; set; }
    public long DenseIndexBytes { get; set; }
    public long SparseIndexBytes { get; set; }

    public string DebugString()
    {
        string Percent(long s) => (100.0 * s / ActualBytes).ToString("F1", CultureInfo.InvariantCulture);
        return $"{Opts.DebugString()} [bytes:{ActualBytes} (meta:{MetaBytes}({Percent(MetaBytes)}%) " +
            $"dense:{DenseIndexBytes}({Percent(DenseIndexBytes)}%) sparse:{SparseIndexBytes}({Percent(SparseIndexBytes)}%) " +
            $"high:{HighBytes}({Percent(HighBytes)}%) low:{LowBytes}({Percent(LowBytes)}%) " +
            $"max:{MaxBytes}({Percent(MaxBytes)}%))]";
    }

    public override string ToString() => DebugString();
}

/// <summary>Free functions of coding.h.</summary>
public static class Coding
{
    /// <summary>
    /// Returns the encoded bytes of the first elias fano array in the span. If
    /// the span is not an encoded elias-fano array it returns 0.
    /// </summary>
    public static long EncodedSize(ReadOnlySpan<byte> span)
    {
        try
        {
            return GetInfo(span).ActualBytes;
        }
        catch (StatusException)
        {
            return 0;
        }
        catch (ArgumentOutOfRangeException)
        {
            return 0;
        }
    }

    /// <summary>Returns info about the first elias fano array in the span.</summary>
    public static Info GetInfo(ReadOnlySpan<byte> span)
    {
        var res = new Info();
        res.Opts = Options.Decode(span);
        res.MaxBytes = Encoder.MaxEncodingBytes(res.Opts);
        switch (res.Opts.Version)
        {
            case 1:
            case 2:
            case 3:
            {
                var pointers = EfLayout.Make(res.Opts, res.Opts.MaxSparseSize).Pointers;
                long numSparseEntries = NumSparseEntries(span, res.Opts, pointers.Dense1, pointers.Dense0);
                var layout = EfLayout.Make(res.Opts, numSparseEntries);
                res.ActualBytes = layout.AllocSizeWithSlop;
                res.MetaBytes = layout.MetaSize;
                res.HighBytes = layout.HighSize;
                res.LowBytes = layout.LowSize;
                res.DenseIndexBytes = (layout.Dense1Size + layout.Dense0Size) * EfLayout.DenseEntrySize;
                res.SparseIndexBytes = layout.SparseSize * EfLayout.SparseEntrySize;
                break;
            }
            default:
                throw Status.Unimplemented($"Version {res.Opts.Version} does not support GetInfo() yet");
        }
        return res;
    }

    // Find the number of sparse entries of the elias-fano encoding. Each sparse
    // block of Options::D1 is fully loaded, so we find the highest base and add
    // Options::D1.
    internal static long NumSparseEntries(ReadOnlySpan<byte> s, Options opts, int dense1, int dense0)
    {
        static long NumSparse(ReadOnlySpan<byte> s, int dense, long numDense)
        {
            // Because of the way we build indexes the last sparse entry will be
            // found as the last entry in either zeros or ones indexes. To speed
            // things up we scan the indexes backwards and bail out on first hit.
            while (numDense-- > 0)
            {
                int entry = checked(dense + (int)numDense * EfLayout.DenseEntrySize);
                if (EfMemory.DenseDelta(s, entry, 0) != 0)
                {
                    return (long)EfMemory.DenseBase(s, entry) + Options.D1;
                }
            }
            return 0;
        }
        return Math.Max(NumSparse(s, dense1, opts.OneDenseSize), NumSparse(s, dense0, opts.ZeroDenseSize));
    }

    internal static long EncodedSize(Options opts, long numSparse) =>
        EfLayout.Make(opts, numSparse).AllocSizeWithSlop;

    internal static unsafe bool IsProperlyAligned(ReadOnlySpan<byte> span)
    {
        if (span.IsEmpty) return true;
        long align = Math.Min(1L << (64 - System.Numerics.BitOperations.LeadingZeroCount((ulong)span.Length) - 1), 8L);
        fixed (byte* p = span)
        {
            return (long)(nuint)p % align == 0;
        }
    }

    internal static long MinEncodingBytes(Options opts) => EfLayout.MakeL2(opts, 0).AllocSizeWithSlop;

    internal static long MaxEncodingBytes(Options opts) => EfLayout.MakeL2(opts, opts.MaxSparseSize).AllocSizeWithSlop;

    internal static Options GetOptions(uint size, ulong maxVal, Options.Index index, Options.EncodingVersion version) =>
        new Options(size, maxVal).SetVersion((byte)version).SetIndexes(index);
}
