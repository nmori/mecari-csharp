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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/vector/bit-vector.h/.cc
// (MARISA_WORD_SIZE == 64 code paths; the serialized format uses 64-bit units).

using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class BitVector
{
    private const int WordSize = 64;

    private Vector<ulong> _units = new();
    private int _size;
    private int _num1s;
    private Vector<RankIndex> _ranks = new();
    private Vector<uint> _select0s = new();
    private Vector<uint> _select1s = new();

    public void Build(bool enablesSelect0, bool enablesSelect1)
    {
        var temp = new BitVector();
        temp.BuildIndex(this, enablesSelect0, enablesSelect1);
        _units.Shrink();
        temp._units.Swap(_units);
        Swap(temp);
    }

    public void Map(Mapper mapper)
    {
        var temp = new BitVector();
        temp.MapInternal(mapper);
        Swap(temp);
    }

    public void Read(Reader reader)
    {
        var temp = new BitVector();
        temp.ReadInternal(reader);
        Swap(temp);
    }

    public void Write(Writer writer) => WriteInternal(writer);

    public void DisableSelect0() => _select0s.Clear();

    public void DisableSelect1() => _select1s.Clear();

    public void PushBack(bool bit)
    {
        MarisaThrow.LengthErrorIf(_size == int.MaxValue);
        if (_size == (WordSize * _units.Size))
        {
            _units.Resize(_units.Size + (64 / WordSize), 0);
        }
        if (bit)
        {
            _units.At(_size / WordSize) |= 1UL << (_size % WordSize);
            ++_num1s;
        }
        ++_size;
    }

    public bool this[int i]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            Debug.Assert((uint)i < (uint)_size);
            return (_units[i / WordSize] & (1UL << (i % WordSize))) != 0;
        }
    }

    public int Rank0(int i)
    {
        Debug.Assert(!_ranks.Empty);
        Debug.Assert(i <= _size);
        return i - Rank1(i);
    }

    public int Rank1(int i)
    {
        Debug.Assert(!_ranks.Empty);
        Debug.Assert(i <= _size);

        RankIndex rank = _ranks[i / 512];
        int offset = rank.Abs;
        switch ((i / 64) % 8)
        {
            case 1:
                offset += rank.Rel1;
                break;
            case 2:
                offset += rank.Rel2;
                break;
            case 3:
                offset += rank.Rel3;
                break;
            case 4:
                offset += rank.Rel4;
                break;
            case 5:
                offset += rank.Rel5;
                break;
            case 6:
                offset += rank.Rel6;
                break;
            case 7:
                offset += rank.Rel7;
                break;
        }
        offset += PopCount.Count(_units[i / 64] & ((1UL << (i % 64)) - 1));
        return offset;
    }

    public int Select0(int i)
    {
        Debug.Assert(!_select0s.Empty);
        Debug.Assert(i < NumZeros);

        int selectId = i / 512;
        Debug.Assert((selectId + 1) < _select0s.Size);
        if ((i % 512) == 0)
        {
            return (int)_select0s[selectId];
        }
        int begin = (int)(_select0s[selectId] / 512);
        int end = (int)((_select0s[selectId + 1] + 511) / 512);
        if (begin + 10 >= end)
        {
            while (i >= ((begin + 1) * 512) - _ranks[begin + 1].Abs)
            {
                ++begin;
            }
        }
        else
        {
            while (begin + 1 < end)
            {
                int middle = (begin + end) / 2;
                if (i < (middle * 512) - _ranks[middle].Abs)
                {
                    end = middle;
                }
                else
                {
                    begin = middle;
                }
            }
        }
        int rankId = begin;
        i -= (rankId * 512) - _ranks[rankId].Abs;

        RankIndex rank = _ranks[rankId];
        int unitId = rankId * 8;
        if (i < (256 - rank.Rel4))
        {
            if (i < (128 - rank.Rel2))
            {
                if (i >= (64 - rank.Rel1))
                {
                    unitId += 1;
                    i -= 64 - rank.Rel1;
                }
            }
            else if (i < (192 - rank.Rel3))
            {
                unitId += 2;
                i -= 128 - rank.Rel2;
            }
            else
            {
                unitId += 3;
                i -= 192 - rank.Rel3;
            }
        }
        else if (i < (384 - rank.Rel6))
        {
            if (i < (320 - rank.Rel5))
            {
                unitId += 4;
                i -= 256 - rank.Rel4;
            }
            else
            {
                unitId += 5;
                i -= 320 - rank.Rel5;
            }
        }
        else if (i < (448 - rank.Rel7))
        {
            unitId += 6;
            i -= 384 - rank.Rel6;
        }
        else
        {
            unitId += 7;
            i -= 448 - rank.Rel7;
        }

        return SelectBit(i, unitId * 64, ~_units[unitId]);
    }

    public int Select1(int i)
    {
        Debug.Assert(!_select1s.Empty);
        Debug.Assert(i < NumOnes);

        int selectId = i / 512;
        Debug.Assert((selectId + 1) < _select1s.Size);
        if ((i % 512) == 0)
        {
            return (int)_select1s[selectId];
        }
        int begin = (int)(_select1s[selectId] / 512);
        int end = (int)((_select1s[selectId + 1] + 511) / 512);
        if (begin + 10 >= end)
        {
            while (i >= _ranks[begin + 1].Abs)
            {
                ++begin;
            }
        }
        else
        {
            while (begin + 1 < end)
            {
                int middle = (begin + end) / 2;
                if (i < _ranks[middle].Abs)
                {
                    end = middle;
                }
                else
                {
                    begin = middle;
                }
            }
        }
        int rankId = begin;
        i -= _ranks[rankId].Abs;

        RankIndex rank = _ranks[rankId];
        int unitId = rankId * 8;
        if (i < rank.Rel4)
        {
            if (i < rank.Rel2)
            {
                if (i >= rank.Rel1)
                {
                    unitId += 1;
                    i -= rank.Rel1;
                }
            }
            else if (i < rank.Rel3)
            {
                unitId += 2;
                i -= rank.Rel2;
            }
            else
            {
                unitId += 3;
                i -= rank.Rel3;
            }
        }
        else if (i < rank.Rel6)
        {
            if (i < rank.Rel5)
            {
                unitId += 4;
                i -= rank.Rel4;
            }
            else
            {
                unitId += 5;
                i -= rank.Rel5;
            }
        }
        else if (i < rank.Rel7)
        {
            unitId += 6;
            i -= rank.Rel6;
        }
        else
        {
            unitId += 7;
            i -= rank.Rel7;
        }

        return SelectBit(i, unitId * 64, _units[unitId]);
    }

    public int NumZeros => _size - _num1s;

    public int NumOnes => _num1s;

    public bool Empty => _size == 0;

    public int Size => _size;

    public long TotalSize =>
        _units.TotalSize + _ranks.TotalSize + _select0s.TotalSize + _select1s.TotalSize;

    public long IoSize =>
        _units.IoSize + (sizeof(uint) * 2) + _ranks.IoSize + _select0s.IoSize + _select1s.IoSize;

    public void Clear()
    {
        var temp = new BitVector();
        Swap(temp);
    }

    public void Swap(BitVector rhs)
    {
        _units.Swap(rhs._units);
        (_size, rhs._size) = (rhs._size, _size);
        (_num1s, rhs._num1s) = (rhs._num1s, _num1s);
        _ranks.Swap(rhs._ranks);
        _select0s.Swap(rhs._select0s);
        _select1s.Swap(rhs._select1s);
    }

    // SELECT_TABLE[i][b] is the position of the i-th set bit in the byte b, or
    // 7 if b has at most i set bits. Generated to match the C++ table.
    private static readonly byte[] SelectTable = CreateSelectTable();

    private const ulong Mask01 = 0x0101010101010101UL;

    private static byte[] CreateSelectTable()
    {
        var table = new byte[8 * 256];
        for (int i = 0; i < 8; ++i)
        {
            for (int b = 0; b < 256; ++b)
            {
                int pos = 7;
                int count = 0;
                for (int bit = 0; bit < 8; ++bit)
                {
                    if ((b & (1 << bit)) != 0)
                    {
                        if (count == i)
                        {
                            pos = bit;
                            break;
                        }
                        ++count;
                    }
                }
                table[(i * 256) + b] = (byte)pos;
            }
        }
        return table;
    }

    // Pre-computed lookup table trick from Gog, Simon and Matthias Petri.
    // "Optimized succinct data structures for massive data."  Software:
    // Practice and Experience 44 (2014): 1287 - 1314.
    // PREFIX_SUM_OVERFLOW[i] = (0x7F - i) * MASK_01.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int SelectBit(int i, int bitId, ulong unit)
    {
        const ulong Mask0F = 0x0F0F0F0F0F0F0F0FUL;
        const ulong Mask33 = 0x3333333333333333UL;
        const ulong Mask55 = 0x5555555555555555UL;
        const ulong Mask80 = 0x8080808080808080UL;

        ulong counts = unit - ((unit >> 1) & Mask55);
        counts = (counts & Mask33) + ((counts >> 2) & Mask33);
        counts = (counts + (counts >> 4)) & Mask0F;
        counts *= Mask01;

        ulong x = (counts + ((0x7FUL - (ulong)i) * Mask01)) & Mask80;
        // We masked with `MASK_80`, so the first bit set is the high bit in the
        // byte, therefore `num_trailing_zeros == 8 * byte_nr + 7` and the byte
        // number is the number of trailing zeros divided by 8.  We just shift off
        // the low 7 bits, so `CTZ` gives us the `skip` value we want for the
        // number of bits of `counts` to shift.
        int skip = BitOperations.TrailingZeroCount(x >> 7);

        bitId += skip;
        unit >>= skip;
        i -= (int)(((counts << 8) >> skip) & 0xFF);

        return bitId + SelectTable[(i * 256) + (int)(unit & 0xFF)];
    }

    private void BuildIndex(BitVector bv, bool enablesSelect0, bool enablesSelect1)
    {
        int numBits = bv.Size;
        _ranks.Resize((numBits / 512) + (((numBits % 512) != 0) ? 1 : 0) + 1);

        int numZeros = 0;  // Only updated if enablesSelect0 is true.
        int numOnes = 0;

        int numUnits = bv._units.Size;
        for (int unitId = 0; unitId < numUnits; ++unitId)
        {
            int bitId = unitId * WordSize;

            if ((bitId % 64) == 0)
            {
                int rankId = bitId / 512;
                ref RankIndex r = ref _ranks.At(rankId);
                switch ((bitId / 64) % 8)
                {
                    case 0:
                        r.SetAbs(numOnes);
                        break;
                    case 1:
                        r.SetRel1(numOnes - r.Abs);
                        break;
                    case 2:
                        r.SetRel2(numOnes - r.Abs);
                        break;
                    case 3:
                        r.SetRel3(numOnes - r.Abs);
                        break;
                    case 4:
                        r.SetRel4(numOnes - r.Abs);
                        break;
                    case 5:
                        r.SetRel5(numOnes - r.Abs);
                        break;
                    case 6:
                        r.SetRel6(numOnes - r.Abs);
                        break;
                    case 7:
                        r.SetRel7(numOnes - r.Abs);
                        break;
                }
            }

            ulong unit = bv._units[unitId];
            // PushBack resizes with 0, so the high bits of the last unit are 0 and
            // do not affect the 1s count.
            int unitNumOnes = PopCount.Count(unit);

            if (enablesSelect0)
            {
                // num_0s is somewhat move involved to compute, so only do it if we
                // need it.  The last word has zeros in the high bits, so that needs
                // to be accounted for when computing the unit_num_0s from
                // unit_num_1s.
                int bitsRemaining = numBits - bitId;
                int unitNumZeros = Math.Min(bitsRemaining, WordSize) - unitNumOnes;

                int zeroBitId = (-numZeros) & 511;
                if (unitNumZeros > zeroBitId)
                {
                    _select0s.PushBack((uint)SelectBit(zeroBitId, bitId, ~unit));
                }

                numZeros += unitNumZeros;
            }

            if (enablesSelect1)
            {
                int oneBitId = (-numOnes) & 511;
                if (unitNumOnes > oneBitId)
                {
                    _select1s.PushBack((uint)SelectBit(oneBitId, bitId, unit));
                }
            }

            numOnes += unitNumOnes;
        }

        if ((numBits % 512) != 0)
        {
            int rankId = (numBits - 1) / 512;
            ref RankIndex r = ref _ranks.At(rankId);
            int c = ((numBits - 1) / 64) % 8;
            // Emulates the fall-through switch of the C++ code.
            if (c <= 0)
            {
                r.SetRel1(numOnes - r.Abs);
            }
            if (c <= 1)
            {
                r.SetRel2(numOnes - r.Abs);
            }
            if (c <= 2)
            {
                r.SetRel3(numOnes - r.Abs);
            }
            if (c <= 3)
            {
                r.SetRel4(numOnes - r.Abs);
            }
            if (c <= 4)
            {
                r.SetRel5(numOnes - r.Abs);
            }
            if (c <= 5)
            {
                r.SetRel6(numOnes - r.Abs);
            }
            if (c <= 6)
            {
                r.SetRel7(numOnes - r.Abs);
            }
        }

        _size = numBits;
        _num1s = bv.NumOnes;

        _ranks.BackRef.SetAbs(numOnes);
        if (enablesSelect0)
        {
            _select0s.PushBack((uint)numBits);
            _select0s.Shrink();
        }
        if (enablesSelect1)
        {
            _select1s.PushBack((uint)numBits);
            _select1s.Shrink();
        }
    }

    private void MapInternal(Mapper mapper)
    {
        _units.Map(mapper);
        {
            uint tempSize = mapper.Map<uint>();
            MarisaThrow.RuntimeErrorIf(tempSize > int.MaxValue);
            _size = (int)tempSize;
        }
        {
            uint tempNum1s = mapper.Map<uint>();
            MarisaThrow.RuntimeErrorIf(tempNum1s > (uint)_size);
            _num1s = (int)tempNum1s;
        }
        _ranks.Map(mapper);
        _select0s.Map(mapper);
        _select1s.Map(mapper);
    }

    private void ReadInternal(Reader reader)
    {
        _units.Read(reader);
        {
            uint tempSize = reader.Read<uint>();
            MarisaThrow.RuntimeErrorIf(tempSize > int.MaxValue);
            _size = (int)tempSize;
        }
        {
            uint tempNum1s = reader.Read<uint>();
            MarisaThrow.RuntimeErrorIf(tempNum1s > (uint)_size);
            _num1s = (int)tempNum1s;
        }
        _ranks.Read(reader);
        _select0s.Read(reader);
        _select1s.Read(reader);
    }

    private void WriteInternal(Writer writer)
    {
        _units.Write(writer);
        writer.Write((uint)_size);
        writer.Write((uint)_num1s);
        _ranks.Write(writer);
        _select0s.Write(writer);
        _select1s.Write(writer);
    }
}
