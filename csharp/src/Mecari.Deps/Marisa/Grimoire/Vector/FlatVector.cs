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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/vector/flat-vector.h
// (MARISA_WORD_SIZE == 64 code paths; the serialized format uses 64-bit units).

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class FlatVector
{
    private const int WordSize = 64;

    private Vector<ulong> _units = new();
    private int _valueSize;
    private uint _mask;
    private int _size;

    public void Build(Vector<uint> values)
    {
        var temp = new FlatVector();
        temp.BuildInternal(values);
        Swap(temp);
    }

    public void Map(Mapper mapper)
    {
        var temp = new FlatVector();
        temp.MapInternal(mapper);
        Swap(temp);
    }

    public void Read(Reader reader)
    {
        var temp = new FlatVector();
        temp.ReadInternal(reader);
        Swap(temp);
    }

    public void Write(Writer writer) => WriteInternal(writer);

    public uint this[int i]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            Debug.Assert((uint)i < (uint)_size);

            long pos = (long)i * _valueSize;
            int unitId = (int)(pos / WordSize);
            int unitOffset = (int)(pos % WordSize);

            if ((unitOffset + _valueSize) <= WordSize)
            {
                return (uint)(_units[unitId] >> unitOffset) & _mask;
            }
            else
            {
                return (uint)((_units[unitId] >> unitOffset) |
                              (_units[unitId + 1] << (WordSize - unitOffset))) & _mask;
            }
        }
    }

    public int ValueSize => _valueSize;

    public uint Mask => _mask;

    public bool Empty => _size == 0;

    public int Size => _size;

    public long TotalSize => _units.TotalSize;

    public long IoSize => _units.IoSize + (sizeof(uint) * 2) + sizeof(ulong);

    public void Clear()
    {
        var temp = new FlatVector();
        Swap(temp);
    }

    public void Swap(FlatVector rhs)
    {
        _units.Swap(rhs._units);
        (_valueSize, rhs._valueSize) = (rhs._valueSize, _valueSize);
        (_mask, rhs._mask) = (rhs._mask, _mask);
        (_size, rhs._size) = (rhs._size, _size);
    }

    private void BuildInternal(Vector<uint> values)
    {
        uint maxValue = 0;
        for (int i = 0; i < values.Size; ++i)
        {
            if (values[i] > maxValue)
            {
                maxValue = values[i];
            }
        }

        int valueSize = 0;
        while (maxValue != 0)
        {
            ++valueSize;
            maxValue >>= 1;
        }

        long numUnits = values.Empty ? 0 : (64 / WordSize);
        if (valueSize != 0)
        {
            numUnits = (((long)valueSize * values.Size) + (WordSize - 1)) / WordSize;
            numUnits += numUnits % (64 / WordSize);
        }

        _units.Resize(checked((int)numUnits));
        if (numUnits > 0)
        {
            _units.BackRef = 0;
        }

        _valueSize = valueSize;
        if (valueSize != 0)
        {
            _mask = uint.MaxValue >> (32 - valueSize);
        }
        _size = values.Size;

        for (int i = 0; i < values.Size; ++i)
        {
            Set(i, values[i]);
        }
    }

    private void MapInternal(Mapper mapper)
    {
        _units.Map(mapper);
        {
            uint tempValueSize = mapper.Map<uint>();
            MarisaThrow.RuntimeErrorIf(tempValueSize > 32);
            _valueSize = (int)tempValueSize;
        }
        {
            uint tempMask = mapper.Map<uint>();
            _mask = tempMask;
        }
        {
            ulong tempSize = mapper.Map<ulong>();
            MarisaThrow.RuntimeErrorIf(tempSize > int.MaxValue);
            _size = (int)tempSize;
        }
    }

    private void ReadInternal(Reader reader)
    {
        _units.Read(reader);
        {
            uint tempValueSize = reader.Read<uint>();
            MarisaThrow.RuntimeErrorIf(tempValueSize > 32);
            _valueSize = (int)tempValueSize;
        }
        {
            uint tempMask = reader.Read<uint>();
            _mask = tempMask;
        }
        {
            ulong tempSize = reader.Read<ulong>();
            MarisaThrow.RuntimeErrorIf(tempSize > int.MaxValue);
            _size = (int)tempSize;
        }
    }

    private void WriteInternal(Writer writer)
    {
        _units.Write(writer);
        writer.Write((uint)_valueSize);
        writer.Write(_mask);
        writer.Write((ulong)_size);
    }

    private void Set(int i, uint value)
    {
        Debug.Assert(i < _size);
        Debug.Assert(value <= _mask);

        long pos = (long)i * _valueSize;
        int unitId = (int)(pos / WordSize);
        int unitOffset = (int)(pos % WordSize);

        ref ulong unit = ref _units.At(unitId);
        unit &= ~((ulong)_mask << unitOffset);
        unit |= (ulong)(value & _mask) << unitOffset;
        if ((unitOffset + _valueSize) > WordSize)
        {
            ref ulong next = ref _units.At(unitId + 1);
            next &= ~((ulong)_mask >> (WordSize - unitOffset));
            next |= (ulong)(value & _mask) >> (WordSize - unitOffset);
        }
    }
}
