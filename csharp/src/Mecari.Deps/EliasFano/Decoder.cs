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

// C# port of elias_fano::Decoder (gloop/util/coding/elias_fano/coding.h/.cc).

using System.Collections;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Mecari.Deps.Abseil;

namespace Mecari.Deps.EliasFano;

/// <summary>
/// Random access Elias-Fano decoder. Works zero-copy over the given memory,
/// which must stay alive (and unmodified) as long as the decoder is used.
/// Immutable and thread-safe.
/// </summary>
public sealed class Decoder : IEnumerable<ulong>
{
    /// <summary>
    /// Forward iterator (C++ Decoder::iterator). Iterators compare equal when
    /// they point to the same index.
    /// </summary>
    public struct Iterator : IEquatable<Iterator>
    {
        private readonly Decoder _decoder;
        private uint _index;  // index into low bit array (aka rank)
        private ulong _pos;   // bit index into high bit array

        internal Iterator(Decoder decoder, uint i, ulong pos)
        {
            _decoder = decoder;
            _index = i;
            _pos = pos;
        }

        /// <summary>
        /// Returns the index of the element this iterator points to. When the
        /// iterator is the end iterator the index is the size of the array.
        /// </summary>
        public readonly uint Index => _index;

        /// <summary>C++ operator*: the value this iterator points to.</summary>
        public readonly ulong Value
        {
            get
            {
                ulong hi = _pos - _index;
                byte width = _decoder._opts.Width;
                if (width == 0) return hi;
                return (hi << width) | _decoder.Decode56(_decoder._data.Span, _index);
            }
        }

        /// <summary>C++ operator++ (prefix).</summary>
        public void Increment()
        {
            // TODO: Read word from unary stream and store it in the iterator.
            // Then clear the LSB on every increment (w &= w - 1). If the word
            // becomes zero, read the next one, etc. To keep track of pos we can
            // count trailing zeros.
            ++_index;
            _pos = _decoder.FindNextSetBit(_decoder._data.Span, _pos + 1);
        }

        public static Iterator operator ++(Iterator it)
        {
            it.Increment();
            return it;
        }

        public readonly bool Equals(Iterator other) => _index == other._index;

        public override readonly bool Equals(object? obj) => obj is Iterator other && Equals(other);

        public override readonly int GetHashCode() => (int)_index;

        public static bool operator ==(Iterator a, Iterator b) => a.Equals(b);

        public static bool operator !=(Iterator a, Iterator b) => !a.Equals(b);
    }

    private readonly ReadOnlyMemory<byte> _data;
    private readonly Options _opts;
    private readonly int _dense1;
    private readonly int _dense0;
    private readonly int _high;
    private readonly int _low;
    private readonly int _sparse;

    private Decoder(ReadOnlyMemory<byte> data, Options opts)
    {
        _data = data;
        _opts = opts;
        var p = EfLayout.Make(opts, opts.MaxSparseSize).Pointers;
        _dense1 = p.Dense1;
        _dense0 = p.Dense0;
        _high = p.High;
        _low = p.Low;
        _sparse = p.Sparse;
    }

    /// <summary>
    /// The memory block should contain data encoded with Encoder. The decoder
    /// keeps a reference to it (no copy); it may be a slice of a larger buffer
    /// and may extend past the end of the encoding. Throws
    /// <see cref="StatusException"/> on invalid data.
    /// </summary>
    public static Decoder Make(ReadOnlyMemory<byte> data)
    {
        var opts = Options.Decode(data.Span);
        if (opts.Version <= 1 && !Coding.IsProperlyAligned(data.Span))
            throw Status.InvalidArgument("span is not properly aligned");
        return new Decoder(data, opts);
    }


    /// <summary>Returns an iterator to the element at position i.</summary>
    public Iterator IteratorAt(uint i)
    {
        Debug.Assert(i < _opts.Size);
        return new Iterator(this, i, Select(_data.Span, 1, i, false).Pos);
    }

    /// <summary>Returns the index of the first element with value &gt; v.</summary>
    public uint UpperBound(ulong v)
    {
        if (_opts.MaxValue <= v) return _opts.Size;
        ReadOnlySpan<byte> s = _data.Span;
        byte width = _opts.Width;
        if (width == 0) return HighUpperBound(s, (uint)v);
        uint hi = (uint)(v >> width);
        uint start, limit;
        if (hi % Options.D1 != 0)
        {
            // We hit the same index position, so we can fetch both values
            // together.
            (start, limit) = HighUpperBoundRange(s, hi);
        }
        else
        {
            start = (hi == 0) ? 0 : HighUpperBound(s, hi - 1);
            limit = HighUpperBound(s, hi);
        }
        ulong lo = LowBits(v, width);
        // Note: branchless binary search. There is no guarantee std::upper_bound
        // is the same and performance is crucial.
        uint len = limit - start;
        if (len == 0) return start;
        while (len > 1)
        {
            uint half = len / 2;
            uint mid = start + half;
            start = lo < Decode56(s, mid) ? start : mid;
            len -= half;
        }
        return start + (lo >= Decode56(s, start) ? 1u : 0u);
    }

    /// <summary>Returns the index of the first element with value &gt;= v.</summary>
    public uint LowerBound(ulong v)
    {
        if (_opts.MaxValue < v) return _opts.Size;
        ReadOnlySpan<byte> s = _data.Span;
        byte width = _opts.Width;
        uint hi = (uint)(v >> width);
        uint start, limit;
        if (hi % Options.D1 != 0)
        {
            // We hit the same index position, so we can fetch both values
            // together.
            (start, limit) = HighUpperBoundRange(s, hi);
        }
        else
        {
            start = (hi == 0) ? 0 : HighUpperBound(s, hi - 1);
            limit = HighUpperBound(s, hi);
        }
        ulong lo = LowBits(v, width);
        // Note: branchless binary search. There is no guarantee std::lower_bound
        // is the same and performance is crucial.
        uint len = limit - start;
        if (len == 0) return start;
        while (len > 1)
        {
            uint half = len / 2;
            uint mid = start + half;
            start = lo <= Decode56(s, mid) ? start : mid;
            len -= half;
        }
        return start + (lo > Decode56(s, start) ? 1u : 0u);
    }

    /// <summary>Returns true if v is in the array.</summary>
    public bool Exists(ulong v)
    {
        if (_opts.MaxValue < v) return false;
        ReadOnlySpan<byte> s = _data.Span;
        byte width = _opts.Width;
        uint hi = (uint)(v >> width);
        uint start, limit;
        if (hi % Options.D1 != 0)
        {
            // We hit the same index position, so we can fetch both values
            // together.
            (start, limit) = HighUpperBoundRange(s, hi);
        }
        else
        {
            start = (hi == 0) ? 0 : HighUpperBound(s, hi - 1);
            limit = HighUpperBound(s, hi);
        }
        ulong lo = LowBits(v, width);
        // Note: branchless binary search. There is no guarantee
        // std::binary_search is the same and performance is crucial.
        uint len = limit - start;
        if (len == 0) return false;
        while (len > 1)
        {
            uint half = len / 2;
            uint mid = start + half;
            start = lo < Decode56(s, mid) ? start : mid;
            len -= half;
        }
        return lo == Decode56(s, start);
    }

    public Iterator Begin() => new(this, 0, FindNextSetBit(_data.Span, 0));

    public Iterator End() => new(this, _opts.Size, _opts.Bits);

    /// <summary>Returns the size of the Elias-Fano array.</summary>
    public uint Size => _opts.Size;

    public Options Options => _opts;

    /// <summary>The bytes of the encoding (a slice of the memory given to Make).</summary>
    public ReadOnlyMemory<byte> RawBytes() =>
        _data[..checked((int)Coding.EncodedSize(_opts, Coding.NumSparseEntries(_data.Span, _opts, _dense1, _dense0)))];

    public IEnumerator<ulong> GetEnumerator()
    {
        for (Iterator it = Begin(), e = End(); it != e; it.Increment())
        {
            yield return it.Value;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong LowBits(ulong x, int width) =>
        width == 0 ? 0 : (x & (~0UL >> (64 - width)));

    // Searches the high bits array for the first set bit, starting at position
    // pos.
    //
    // REQUIRES: pos <= #bits.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ulong FindNextSetBit(ReadOnlySpan<byte> s, ulong pos)
    {
        uint i = (uint)(pos / 8);
        ulong x = EfMemory.Load64(s, _high + (int)i) >> (int)(pos % 8);
        if (x != 0) return pos + (ulong)BitOperations.TrailingZeroCount(x);
        return FindNextSetBitSlow(s, i, true);
    }

    // Starts the search from position `i + 8` in the high bits.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private ulong FindNextSetBitSlow(ReadOnlySpan<byte> s, uint i, bool one)
    {
        ulong x;
        do
        {
            i += 8;
            x = one ? EfMemory.Load64(s, _high + (int)i) : ~EfMemory.Load64(s, _high + (int)i);
        }
        while (x == 0);
        return (ulong)i * 8 + (ulong)BitOperations.TrailingZeroCount(x);
    }

    // Decodes up to 56 bit wide value from the low bits array.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ulong Decode56(ReadOnlySpan<byte> s, uint i)
    {
        byte width = _opts.Width;
        if (width == 0) return 0;
        ulong pos = (ulong)i * width;
        ulong word = EfMemory.Load64(s, _low + (int)(pos / 8));
        return LowBits(word >> (int)(pos % 8), width);
    }

    private uint HighUpperBound(ReadOnlySpan<byte> s, uint hi)
    {
        if (hi >= _opts.ZeroBits) return _opts.Size;
        ulong pos = Select(s, 0, hi, false).Pos;
        return (uint)(pos - hi);
    }

    private (uint, uint) HighUpperBoundRange(ReadOnlySpan<byte> s, uint hi)
    {
        Debug.Assert(hi % Options.D1 != 0, "Can't find two consecutive positions at the end of the index");
        if (hi >= _opts.ZeroBits)
        {
            return (HighUpperBound(s, hi - 1), _opts.Size);
        }
        else
        {
            var (bitPos, nextBitPos) = Select(s, 0, hi - 1, true);
            return ((uint)(bitPos - hi + 1), (uint)(nextBitPos - hi));
        }
    }

    // Test access (testing::CodecAccess::SelectOne/SelectZero).
    internal ulong SelectForTesting(uint one, uint rank) => Select(_data.Span, one, rank, false).Pos;

    // Returns `[pos, npos]` the indexes of the rank-th and rank+1'th bits.
    // `npos` is valid iff next is `true`.
    // Searches ones if `one` is non-zero, zeros otherwise.
    //
    // REQUIRES: if `next` is true, the rank+1'th bit needs to be in the
    // same D1 index range.
    internal (ulong Pos, ulong NextPos) Select(ReadOnlySpan<byte> s, uint one, uint rank, bool next, ulong hintPos = 0)
    {
        if (!_opts.HasIndex(one != 0 ? Options.Index.Ones : Options.Index.Zeros))
        {
            return BroadWordSearch(s, one, rank, next, hintPos);
        }
        int dense = one != 0 ? _dense1 : _dense0;
        Debug.Assert(!next || rank % Options.D1 != Options.D1 - 1,
            "Can't find two consecutive positions at the end of the index");
        uint d1I = rank / Options.D1;
        int entry = dense + (int)d1I * EfLayout.DenseEntrySize;
        ulong @base = EfMemory.DenseBase(s, entry);
        // If the first delta is zero then the position is in the dense index.
        // Otherwise it is in the sparse.
        if (EfMemory.DenseDelta(s, entry, 0) == 0)
        {
            @base += (ulong)d1I * Options.D1;
            uint d2I = (rank % Options.D1) / Options.D2;
            return BroadWordSearch(s, one, rank % Options.D2, next,
                @base + EfMemory.DenseDelta(s, entry, (int)d2I));
        }
        else
        {
            Debug.Assert(@base <= uint.MaxValue);
            return SelectSparse(s, (uint)@base, rank, next, hintPos);
        }
    }

    // Returns `[pos, npos]` the indexes of the rank-th and rank+1'th bits.
    // `npos` is valid iff next is `true`.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (ulong, ulong) SelectSparse(ReadOnlySpan<byte> s, uint @base, uint rank, bool next, ulong hintPos)
    {
        _ = hintPos;
        uint offset = rank % Options.D1;
        uint sI = @base + offset;
        if (_opts.Version <= 2)
        {
            return (EfMemory.Sparse(s, _sparse, sI),
                next ? EfMemory.Sparse(s, _sparse, sI + 1) : 0UL);
        }
        else
        {
            return ((ulong)EfMemory.Sparse(s, _sparse, sI) + rank,
                next ? (ulong)EfMemory.Sparse(s, _sparse, sI + 1) + rank + 1 : 0UL);
        }
    }

    // Returns `[pos, npos]` the indexes of the rank-th and rank+1'th bits.
    // `npos` is valid iff next is `true`.
    // Searches ones if `one` is non-zero, zeros otherwise.
    private (ulong, ulong) BroadWordSearch(ReadOnlySpan<byte> s, uint one, uint rank, bool next, ulong hintPos)
    {
        uint i = (uint)(hintPos / 8);
        // Negate the word if we are counting zeros.
        ulong x = one != 0 ? EfMemory.Load64(s, _high + (int)i) : ~EfMemory.Load64(s, _high + (int)i);
        x >>= (int)(hintPos % 8);
        uint cnt = (uint)BitOperations.PopCount(x);
        if (cnt > rank)
        {
            ulong pos = hintPos + NthbitUtil.Nthbit(x, rank);
            if (!next) return (pos, 0);
            ++rank;
            if (cnt > rank) return (pos, hintPos + NthbitUtil.Nthbit(x, rank));
            return (pos, FindNextSetBitSlow(s, i, one != 0));
        }
        do
        {
            i += 8;
            rank -= cnt;
            x = one != 0 ? EfMemory.Load64(s, _high + (int)i) : ~EfMemory.Load64(s, _high + (int)i);
            cnt = (uint)BitOperations.PopCount(x);
        }
        while (cnt <= rank);
        {
            ulong pos = (ulong)i * 8 + NthbitUtil.Nthbit(x, rank);
            if (!next) return (pos, 0);
            ++rank;
            if (cnt > rank) return (pos, (ulong)i * 8 + NthbitUtil.Nthbit(x, rank));
            return (pos, FindNextSetBitSlow(s, i, one != 0));
        }
    }
}
