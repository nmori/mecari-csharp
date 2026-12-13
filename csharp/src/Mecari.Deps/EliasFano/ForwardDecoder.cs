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

// C# port of elias_fano::ForwardDecoder (gloop/util/coding/elias_fano/coding.h/.cc).

using System.Diagnostics;
using System.Numerics;
using Mecari.Deps.Abseil;

namespace Mecari.Deps.EliasFano;

/// <summary>
/// Stateful decoder optimized for forward access to the sequence. Allows for
/// advancing to both increasing values (AdvanceToValue) and indices
/// (AdvanceToIndex). In addition, Reset() is provided that repositions the
/// decoder at the beginning of the sequence.
/// </summary>
/// <remarks>
/// Provides three methods to access the state of the decoder.
/// 1) Index - returns the index of current value,
/// 2) Value - returns the currently pointed value,
/// 3) Done - returns true if the decoder reached the end of data.
///
/// Provides three methods to advance the state.
/// 1) AdvanceToIndex(i) - advances to index i (i in subsequent calls must be
///                        in an increasing order).
/// 2) AdvanceToValue(v) - advances to the first value greater or equal to v
///                        (v in subsequent call must be in an increasing order)
/// 3) Next() - advances to the next value. Performs about twice as fast as its
///             logical equivalent: AdvanceToIndex(Index + 1).
///
/// If AdvanceToIndex and AdvanceToValue calls are mixed:
/// a) v in AdvanceToValue must be >= Value if AdvanceToIndex was called last.
/// b) i in AdvanceToIndex must be >= Index if AdvanceToValue was called last.
///
/// Not thread-safe (it is stateful). Works zero-copy over the given memory.
/// </remarks>
public sealed class ForwardDecoder
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly Options _opts;
    private readonly ulong _lowMask;
    private readonly int _dense1;
    private readonly int _dense0;
    private readonly int _high;
    private readonly int _low;
    private readonly int _sparse;

    // State:
    // Valid state consists of pos_ and index_ pointing to the same one, and
    // block_ that has zeroes on all positions that correspond to pos < pos_, and
    // one on the position that corresponds to pos_.
    //
    // Note: block_ does not have to be aligned to 64 bits, therefore the
    // position of the first bit of the block (given valid state) is:
    // first_bit_of_block = pos_ - countr_zero(block_);
    private ulong _block;  // Block from the unary stream, with set bit pointed by pos_.
    private uint _index;   // Index of the currently pointed one.
    private ulong _pos;    // Position in the unary stream of the currently pointed one.

    private ForwardDecoder(ReadOnlyMemory<byte> data, Options opts)
    {
        _data = data;
        _opts = opts;
        _lowMask = (1UL << _opts.Width) - 1;
        var p = EfLayout.Make(opts, opts.MaxSparseSize).Pointers;
        _dense1 = p.Dense1;
        _dense0 = p.Dense0;
        _high = p.High;
        _low = p.Low;
        _sparse = p.Sparse;
        Reset();
    }

    /// <summary>
    /// The memory block should contain data encoded with Encoder. Throws
    /// <see cref="StatusException"/> on invalid data.
    /// </summary>
    public static ForwardDecoder Make(ReadOnlyMemory<byte> data)
    {
        var opts = Options.Decode(data.Span);
        if (opts.Version <= 1 && !Coding.IsProperlyAligned(data.Span))
            throw Status.InvalidArgument("span is not properly aligned");
        return new ForwardDecoder(data, opts);
    }


    /// <summary>Returns the current index.</summary>
    public uint Index => _index;

    /// <summary>Returns true if reached the end of data.</summary>
    public bool Done => Index >= _opts.Size;

    /// <summary>Returns the current value. REQUIRES: Done == false.</summary>
    public ulong Value => (_pos - Index) << _opts.Width | Decode56(_data.Span, _index);

    /// <summary>Repositions the decoder to the first element.</summary>
    public void Reset()
    {
        _index = 0;
        _pos = 0;
        _block = EfMemory.Load64(_data.Span, _high);
        ScanForNextOne(_data.Span, 0);
    }

    /// <summary>Positions the decoder to the next index. REQUIRES: Done == false.</summary>
    public void Next() => Next(_data.Span);

    private void Next(ReadOnlySpan<byte> s)
    {
        Debug.Assert(_block != 0);
        ++_index;
        _pos -= PosInBlock();
        _block &= _block - 1;
        ScanForNextOne(s, _pos / 8);
    }

    /// <summary>
    /// Positions the decoder to the specified index.
    /// REQUIRES: Index &lt;= i &lt; Size.
    /// </summary>
    public void AdvanceToIndex(uint i)
    {
        Debug.Assert(i >= Index);
        Debug.Assert(i < _opts.Size);
        _pos = SelectOne(_data.Span, i);
        _index = i;
    }

    /// <summary>
    /// Positions the decoder to the first element with value &gt;= v.
    /// REQUIRES: Value &lt;= v.
    /// </summary>
    public void AdvanceToValue(ulong v)
    {
        if (_opts.MaxValue < v)
        {
            _index = _opts.Size;
            return;
        }
        ReadOnlySpan<byte> s = _data.Span;
        // There are 3 possible options here:
        // Note: (pos_ - index_) is number of zeros before current one bit at pos_.
        // 1. hi < pos_ - index_
        //    In that case, current one position already has more zeroes before
        //    it, than the index of zero we're looking for -- it means we point to
        //    the right number.
        // 2. hi == pos_ - index_
        //    We point to the right block of one bits - we start searching from
        //    the current one bit and scan the low bits array until we reach low
        //    bits value greater or equal to low bits of v, or until we reach the
        //    end of the ones block (therefore increasing number of preceding
        //    zeroes => increasing high bits value).
        // 3. hi > pos_ - index_
        //    We skip until we reach the one with at least hi zeros preceding it
        //    and then apply 1 or 2.
        uint hi = (uint)(v >> _opts.Width);
        if (hi > _pos - _index)
        {
            // Note: hi != 0 is verified above.
            _index = (uint)(SelectZero(s, hi - 1) - (hi - 1));
        }
        ulong lo = v & _lowMask;
        for (; hi == _pos - _index; Next(s))
            if (lo <= Decode56(s, _index)) break;
    }

    /// <summary>Returns the size of the Elias-Fano array.</summary>
    public uint Size => _opts.Size;

    /// <summary>Returns the options used to encode the Elias-Fano array.</summary>
    public Options Options => _opts;

    /// <summary>The bytes of the encoding (a slice of the memory given to Make).</summary>
    public ReadOnlyMemory<byte> RawBytes() =>
        _data[..checked((int)Coding.EncodedSize(_opts, Coding.NumSparseEntries(_data.Span, _opts, _dense1, _dense0)))];

    // Decodes up to 56 bit wide value from the low bits array.
    // TODO Consider keeping low bits block in the state as well. In that
    // case we could use Next56 equivalent of Decode56.
    private ulong Decode56(ReadOnlySpan<byte> s, uint i)
    {
        if (_opts.Width == 0) return 0;
        ulong pos = (ulong)i * _opts.Width;
        ulong word = EfMemory.Load64(s, _low + (int)(pos / 8));
        return (word >> (int)(pos % 8)) & _lowMask;
    }

    // TODO These heuristics can most likely be improved by taking zero/one
    // ratio under consideration.
    // TODO Consider manually prefetching high_ array.
    private bool ShouldScanForOne(uint rankDistance)
    {
        if (!_opts.HasIndex(Options.Index.Ones)) return true;
        return rankDistance < 128;
    }

    private bool ShouldScanForZero(uint rankDistance)
    {
        if (!_opts.HasIndex(Options.Index.Zeros)) return true;
        return rankDistance < 128;
    }

    private uint PosInBlock() => (uint)BitOperations.TrailingZeroCount(_block);

    // REQUIRES: State must be valid.
    // State changes: Updates block_ and pos_ to the position of rank'th bit.
    //                If distance == 1 also updates the index_.
    private ulong SelectOne(ReadOnlySpan<byte> s, uint rank)
    {
        Debug.Assert(rank >= _index);
        uint distance = rank - _index;
        // TODO Test how many bits is it worth to iterate like that.
        // TODO Consider writing a multiple-Next method that would save us
        // a few calls to ctz.
        if (distance == 1)
        {
            Next(s);
            return _pos;
        }
        return ShouldScanForOne(distance)
            ? BroadWordSearch(s, true, distance, PosInBlock())
            : SelectWithIndex(s, true, rank, _dense1);
    }

    // REQUIRES: State must be valid.
    // State changes: Updates block_ and pos_ to the position of the one right
    // after the rank'th zero.
    private ulong SelectZero(ReadOnlySpan<byte> s, uint rank)
    {
        uint currentZeroes = (uint)(_pos - _index);
        Debug.Assert(rank >= currentZeroes);
        uint distance = rank - currentZeroes;

        return ShouldScanForZero(distance)
            ? BroadWordSearch(s, false, distance, PosInBlock())
            : SelectWithIndex(s, false, rank, _dense0);
    }

    // Returns the index of the rank'th bit from the index.
    //   a) returns value directly from sparse index or
    //   b) performs broadword search starting from hinted rank.
    //
    // State changes: Updates block_ and pos_ to the position of:
    //   a) the found bit, if One == true
    //   b) the next one after rank'th zero, if One == false
    private ulong SelectWithIndex(ReadOnlySpan<byte> s, bool one, uint rank, int dense)
    {
        uint d1I = rank / Options.D1;
        uint offset = rank % Options.D1;
        int entry = dense + (int)d1I * EfLayout.DenseEntrySize;
        ulong @base = EfMemory.DenseBase(s, entry);
        // If the first delta is zero then the position is in the dense index.
        // Otherwise it is in the sparse.
        if (EfMemory.DenseDelta(s, entry, 0) == 0)
        {
            @base += (ulong)d1I * Options.D1;
            uint d2I = offset / Options.D2;
            _pos = @base + EfMemory.DenseDelta(s, entry, (int)d2I);
            ReloadBlock(s, _pos);
            return BroadWordSearch(s, one, rank % Options.D2, (uint)(_pos % 8));
        }
        else
        {
            ulong pos;
            if (_opts.Version <= 2)
            {
                pos = EfMemory.Sparse(s, _sparse, (long)(@base + offset));
            }
            else
            {
                pos = (ulong)EfMemory.Sparse(s, _sparse, (long)(@base + offset)) + rank;
                Debug.Assert(d1I * Options.D1 + offset == rank);
            }
            ReloadBlock(s, pos);
            if (one)
            {
                _pos = pos;
            }
            else
            {
                ScanForNextOne(s, pos / 8);
            }
            return pos;
        }
    }

    // Returns the index of rank-th bit. pos_in_block is the bit position in the
    // block to start the search.
    //
    // State changes: Updates block_ and pos_ to the position of:
    //   a) the found bit, if One == true
    //   b) the next one after rank'th zero, if One == false
    // REQUIRES: pos_ must be positioned to the bit we start the search and
    // pos_in_block must be its position in the block_. block_ must be already
    // masked and have at least pos_in_block leading zeroes.
    private ulong BroadWordSearch(ReadOnlySpan<byte> s, bool one, uint rank, uint posInBlock)
    {
        ulong i = (_pos - posInBlock) / 8;
        if (!one)
        {
            rank += posInBlock;
            _block = ~_block;
        }
        uint cnt = (uint)BitOperations.PopCount(_block);
        while (cnt <= rank)
        {
            i += 8;
            rank -= cnt;
            _block = one ? EfMemory.Load64(s, _high + (int)i) : ~EfMemory.Load64(s, _high + (int)i);
            cnt = (uint)BitOperations.PopCount(_block);
        }
        posInBlock = (uint)NthbitUtil.Nthbit(_block, rank);
        if (!one) _block = ~_block;
        _block = (_block >> (int)posInBlock) << (int)posInBlock;
        if (!one) ScanForNextOne(s, i);
        return i * 8 + posInBlock;
    }

    // State changes: Updates block_ to the position of pos and masks all bits
    // before this position.
    // Note: block_ after this method might equal 0 and therefore be invalid.
    private void ReloadBlock(ReadOnlySpan<byte> s, ulong pos)
    {
        _block = EfMemory.Load64(s, _high + (int)(pos / 8));
        int posInBlock = (int)(pos % 8);
        _block = (_block >> posInBlock) << posInBlock;
    }

    // Finds the first one in the block_ or following bytes.
    // block_it - index of the byte that starts the current block_.
    //
    // REQUIRES: block_ must be set (and masked on initial bits if necessary).
    // State changes: Updates block_ and pos_ to the position of found bit.
    private void ScanForNextOne(ReadOnlySpan<byte> s, ulong blockIt)
    {
        while (_block == 0)
        {
            blockIt += 8;
            _block = EfMemory.Load64(s, _high + (int)blockIt);
        }
        // We can use ctz here instead of tzcnt since we know word != 0.
        _pos = blockIt * 8 + PosInBlock();
    }
}
