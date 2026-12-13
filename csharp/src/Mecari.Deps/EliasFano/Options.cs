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

// C# port of gloop/util/coding/elias_fano/options.h/.cc.

using System.Numerics;
using Mecari.Deps.Abseil;

namespace Mecari.Deps.EliasFano;

/// <summary>
/// Parameters of an Elias-Fano encoding. Mutable like the C++ class: the
/// setters (<see cref="OverrideWidth"/>, <see cref="SetIndexes"/>,
/// <see cref="SetVersion"/>) modify this instance and return it.
/// </summary>
public sealed class Options
{
    // The min bit width for the numbers in the low bits array.
    public const byte MinWidth = 0;
    // The max bit width for the numbers in the low bits array.
    public const byte MaxWidth = 56;
    // # bits per D1 entry.
    public const uint D1 = 256;
    // # bits per D2 entry.
    public const uint D2 = 32;
    // dense/sparse cutoff.
    public const uint R = 1 << 16;
    // The minimum number of bits required to build any index (irrespective of
    // flags).
    // Note: Anything above a single word makes performance worse.
    public const uint MaxBitsNoIndex = 64;

    [Flags]
    public enum Index
    {
        None = 0,
        // If set, a skip table of ones will exist and IteratorAt() will be O(1).
        Ones = 0x1,
        // If set, a skip table of zeros will exist and UpperBound() will be O(1).
        Zeros = 0x2,
        All = 0x3,
    }

    public enum EncodingVersion
    {
        Version3 = 3,
    }

    private ulong _maxValue;
    private uint _size;
    private byte _version = 3;
    private byte _width;
    private byte _index;
    private uint _oneBits;
    private uint _zeroBits;

    /// <summary>
    /// size: the number of elements in an elias fano array.
    /// max_value: the max value in an elias fano array.
    /// By default both ONES and ZEROS indexes are built.
    /// </summary>
    public Options(uint size, ulong maxValue)
    {
        _maxValue = maxValue;
        _size = size;
        _width = OptimalLowBitWidth(size, maxValue);
        _oneBits = size;
        _zeroBits = unchecked((uint)(maxValue >> _width));
        _index = Bits > MaxBitsNoIndex ? (byte)(Index.Ones | Index.Zeros) : (byte)0;
        CheckInvariants(Width, MaxValue);  // Crash OK
    }

    private Options(Options other)
    {
        _maxValue = other._maxValue;
        _size = other._size;
        _version = other._version;
        _width = other._width;
        _index = other._index;
        _oneBits = other._oneBits;
        _zeroBits = other._zeroBits;
    }

    /// <summary>Returns a copy (C++ copies Options by value).</summary>
    public Options Clone() => new(this);

    /// <summary>Overrides the automatically computed width in options. Useful for testing.</summary>
    public Options OverrideWidth(byte width)
    {
        _width = width;
        _zeroBits = unchecked((uint)(_maxValue >> width));
        if (Bits <= MaxBitsNoIndex) _index = 0;
        return this;
    }

    /// <summary>C++ <c>indexes(size_t)</c>.</summary>
    public Options SetIndexes(int index)
    {
        if (Bits > MaxBitsNoIndex) _index = unchecked((byte)index);
        return this;
    }

    /// <summary>C++ <c>indexes(size_t)</c>.</summary>
    public Options SetIndexes(Index index) => SetIndexes((int)index);

    /// <summary>C++ <c>version(uint8_t)</c>.</summary>
    public Options SetVersion(byte version)
    {
        Status.Check(version >= 3);  // Crash OK
        Status.Check(version <= 3);  // Crash OK
        _version = version;
        return this;
    }

    // The version of the encoding.
    public byte Version => _version;
    // The number of elements in the encoding.
    public uint Size => _size;
    public ulong MaxValue => _maxValue;
    // The number of one bits that will be in the elias fano unary stream.
    public uint OneBits => _oneBits;
    // The number of zero bits that will be in the elias fano unary stream.
    public uint ZeroBits => _zeroBits;
    // The total number of bits in the elias fano unary stream.
    public ulong Bits => (ulong)OneBits + ZeroBits;
    // The width of the low bit array.
    public byte Width => _width;
    // The disjunction of all the indexes in this encoding (C++ index()).
    public int IndexBits => _index;
    // Returns true if all indexes in indexes are present.
    public bool HasIndex(Index index) => (_index & (int)index) == (int)index;
    // The number of dense entries for ones.
    public uint OneDenseSize => HasIndex(Index.Ones) ? (uint)ICeil(OneBits, D1) : 0;
    // The number of dense entries for zeros.
    public uint ZeroDenseSize => HasIndex(Index.Zeros) ? (uint)ICeil(ZeroBits, D1) : 0;

    // The max number of sparse entries.
    public long MaxSparseSize
    {
        get
        {
            // These bounds are computed based on the constructing an unary stream
            // that results in the maximum number of sparse indexes. Define a block
            // as a series of D1 entries of a sparse index. Then compute two
            // bounds:
            // - the max total blocks if we have both indexes
            // - the max blocks per index
            // If we have both indexes the latter bound will be larger than the
            // first, so we take the minimum of the two.
            //
            // (See options.cc for the proof of the bound bits() / (R - D1).)
            long maxTotalBlocks = (long)(Bits / (R - D1));

            // When only a zero index is present the max number of zero sparse
            // blocks will result from a construction where all zero sparse blocks
            // are next to each other. This is bound by the number of ones, and
            // generalizes to:
            //
            //   #ones / (R - D1)
            //
            // Similarly for a single one index.
            long maxPerIndexBlocks =
                (HasIndex(Index.Ones) ? (long)(ZeroBits / (R - D1)) : 0) +
                (HasIndex(Index.Zeros) ? (long)(OneBits / (R - D1)) : 0);
            return Math.Min(maxTotalBlocks, maxPerIndexBlocks) * D1;
        }
    }

    // The number of bytes for high bits, excluding padding.
    public long HighBytes => (long)ICeil(Bits + 1 /* sentinel */, 8);
    // The number of bytes for low bits, excluding padding.
    public long LowBytes => (long)ICeil((ulong)Size * Width, 8);

    public string DebugString() =>
        $"V={_version} N={_size} M={_maxValue} #ones={_oneBits} #zeros={_zeroBits} width={_width} indexes={_index:x}";

    public override string ToString() => DebugString();

    // Encoding format:
    // varint32: version
    // varint32: indexes
    // varint32: size
    // varint64: max_value
    // varint32: width

    /// <summary>The bytes needed to encode the options.</summary>
    public static int EncodingLength(Options opts) =>
        Varint.Length32(opts.Version) + Varint.Length32((uint)opts.IndexBits) + Varint.Length32(opts.Size) +
        Varint.Length64(opts.MaxValue) + Varint.Length32(opts.Width);

    /// <summary>
    /// Encodes <paramref name="opts"/> and returns the number of encoded bytes.
    /// REQUIRES: <paramref name="span"/> has length greater than or equal to
    /// <c>EncodingLength(opts)</c>.
    /// </summary>
    public static int Encode(Options opts, Span<byte> span)
    {
        Status.Check(span.Length >= EncodingLength(opts));  // Crash OK
        int p = 0;
        p += Varint.Encode32(span[p..], opts.Version);
        p += Varint.Encode32(span[p..], (uint)opts.IndexBits);
        p += Varint.Encode32(span[p..], opts.Size);
        p += Varint.Encode64(span[p..], opts.MaxValue);
        p += Varint.Encode32(span[p..], opts.Width);
        return p;
    }

    /// <summary>
    /// Decodes <paramref name="span"/> and returns the options. Throws
    /// <see cref="StatusException"/> on malformed input.
    /// REQUIRES: span was encoded with <see cref="Encode"/>.
    /// </summary>
    public static Options Decode(ReadOnlySpan<byte> span)
    {
        int p = 0;
        Status.RetCheck(Varint.TryParse32(span, ref p, out uint version), null, "dec.get_varint32(&version)");
        Status.RetCheck(version >= 1 && version <= 3, $"Unsupported version: {version}", "version >= 1 && version <= 3");
        Status.RetCheck(Varint.TryParse32(span, ref p, out uint indexes), null, "dec.get_varint32(&indexes)");
        Status.RetCheck(Varint.TryParse32(span, ref p, out uint size), null, "dec.get_varint32(&size)");
        Status.RetCheck(Varint.TryParse64(span, ref p, out ulong maxValue), null, "dec.get_varint64(&max_value)");
        Status.RetCheck(Varint.TryParse32(span, ref p, out uint width), null, "dec.get_varint32(&width)");
        Status.RetCheck(width <= MaxWidth, null, "width <= MaxWidth");
        CheckInvariants(OptimalLowBitWidth(size, maxValue), maxValue);
        var opts = new Options(size, maxValue);
        opts.OverrideWidth((byte)width).SetIndexes(unchecked((int)indexes));
        opts._version = (byte)version;
        CheckInvariants(opts.Width, opts.MaxValue);
        return opts;
    }

    // Returns ceil(q / d).
    private static ulong ICeil(ulong q, ulong d) => q / d + (q % d > 0 ? 1UL : 0UL);

    private static void CheckInvariants(byte width, ulong maxValue)
    {
        Status.RetCheck(width <= MaxWidth, null, "width <= MaxWidth");
        Status.RetCheck((maxValue >> width) <= uint.MaxValue, null, "max_value >> width <= std::numeric_limits<uint32_t>::max()");
    }

    private static byte OptimalLowBitWidth(uint size, ulong maxValue)
    {
        if (size == 0 || size > maxValue) return MinWidth;
        byte lg2 = (byte)(64 - BitOperations.LeadingZeroCount(maxValue / size) - 1);
        // If we are going to have more than kuint32max zeros, up the width.
        lg2 += (byte)((maxValue >> lg2) > uint.MaxValue ? 1 : 0);
        return Math.Clamp(lg2, MinWidth, MaxWidth);
    }
}
