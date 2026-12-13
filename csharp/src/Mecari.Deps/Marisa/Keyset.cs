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

// C# port of marisa-trie 0.3.1 include/marisa/keyset.h and lib/marisa/keyset.cc.

using System.Diagnostics;
using System.Text;

namespace Mecari.Deps.Marisa;

public sealed class Keyset
{
    public const int BaseBlockSize = 4096;
    public const int ExtraBlockSize = 1024;
    public const int KeyBlockSize = 256;

    private byte[]?[] _baseBlocks = Array.Empty<byte[]?>();
    private int _baseBlocksSize;
    private byte[]?[] _extraBlocks = Array.Empty<byte[]?>();
    private int _extraBlocksSize;
    private Key[][] _keyBlocks = Array.Empty<Key[]>();
    private int _keyBlocksSize;
    private byte[]? _block;  // Current base block (C++ ptr_ points into it).
    private int _ptr;
    private int _avail;
    private int _size;
    private long _totalLength;

    /// <summary>Appends a copy of the key; its id/weight union is copied too.</summary>
    public void PushBack(in Key key)
    {
        Debug.Assert(_size < int.MaxValue);

        (byte[] block, int offset) = Reserve(key.Length);
        key.Span.CopyTo(block.AsSpan(offset));

        ref Key newKey = ref _keyBlocks[_size / KeyBlockSize][_size % KeyBlockSize];
        newKey.SetStr(new ReadOnlyMemory<byte>(block, offset, key.Length));
        newKey.SetUnionBits(key.UnionBits);
        ++_size;
        _totalLength += newKey.Length;
    }

    /// <summary>Appends a copy of the key followed (in memory) by <paramref name="endMarker"/>.</summary>
    public void PushBack(in Key key, byte endMarker)
    {
        Debug.Assert(_size < int.MaxValue);

        if ((_size / KeyBlockSize) == _keyBlocksSize)
        {
            AppendKeyBlock();
        }

        (byte[] block, int offset) = Reserve(key.Length + 1);
        key.Span.CopyTo(block.AsSpan(offset));
        block[offset + key.Length] = endMarker;

        ref Key newKey = ref _keyBlocks[_size / KeyBlockSize][_size % KeyBlockSize];
        newKey.SetStr(new ReadOnlyMemory<byte>(block, offset, key.Length));
        newKey.SetUnionBits(key.UnionBits);
        ++_size;
        _totalLength += newKey.Length;
    }

    /// <summary>Appends the UTF-8 encoding of <paramref name="str"/>.</summary>
    public void PushBack(string str, float weight = 1.0F)
    {
        MarisaThrow.InvalidArgumentIf(str is null);
        PushBack(Encoding.UTF8.GetBytes(str!), weight);
    }

    /// <summary>Appends a copy of <paramref name="str"/> with the given weight.</summary>
    public void PushBack(ReadOnlySpan<byte> str, float weight = 1.0F)
    {
        Debug.Assert(_size < int.MaxValue);

        (byte[] block, int offset) = Reserve(str.Length);
        str.CopyTo(block.AsSpan(offset));

        ref Key key = ref _keyBlocks[_size / KeyBlockSize][_size % KeyBlockSize];
        key.SetStr(new ReadOnlyMemory<byte>(block, offset, str.Length));
        key.SetWeight(weight);
        ++_size;
        _totalLength += str.Length;
    }

    public ref Key this[int i]
    {
        get
        {
            if ((uint)i >= (uint)_size)
            {
                throw new ArgumentOutOfRangeException(nameof(i));
            }
            return ref _keyBlocks[i / KeyBlockSize][i % KeyBlockSize];
        }
    }

    public int NumKeys => _size;

    public bool Empty => _size == 0;

    public int Size => _size;

    public long TotalLength => _totalLength;

    public void Reset()
    {
        _baseBlocksSize = 0;
        _extraBlocksSize = 0;
        _block = null;
        _ptr = 0;
        _avail = 0;
        _size = 0;
        _totalLength = 0;
    }

    public void Clear()
    {
        var temp = new Keyset();
        Swap(temp);
    }

    public void Swap(Keyset rhs)
    {
        ArgumentNullException.ThrowIfNull(rhs);
        (_baseBlocks, rhs._baseBlocks) = (rhs._baseBlocks, _baseBlocks);
        (_baseBlocksSize, rhs._baseBlocksSize) = (rhs._baseBlocksSize, _baseBlocksSize);
        (_extraBlocks, rhs._extraBlocks) = (rhs._extraBlocks, _extraBlocks);
        (_extraBlocksSize, rhs._extraBlocksSize) = (rhs._extraBlocksSize, _extraBlocksSize);
        (_keyBlocks, rhs._keyBlocks) = (rhs._keyBlocks, _keyBlocks);
        (_keyBlocksSize, rhs._keyBlocksSize) = (rhs._keyBlocksSize, _keyBlocksSize);
        (_block, rhs._block) = (rhs._block, _block);
        (_ptr, rhs._ptr) = (rhs._ptr, _ptr);
        (_avail, rhs._avail) = (rhs._avail, _avail);
        (_size, rhs._size) = (rhs._size, _size);
        (_totalLength, rhs._totalLength) = (rhs._totalLength, _totalLength);
    }

    private (byte[] Block, int Offset) Reserve(int size)
    {
        if ((_size / KeyBlockSize) == _keyBlocksSize)
        {
            AppendKeyBlock();
        }

        if (size > ExtraBlockSize)
        {
            AppendExtraBlock(size);
            return (_extraBlocks[_extraBlocksSize - 1]!, 0);
        }
        if (size > _avail)
        {
            AppendBaseBlock();
        }
        _ptr += size;
        _avail -= size;
        return (_block!, _ptr - size);
    }

    private void AppendBaseBlock()
    {
        if (_baseBlocksSize == _baseBlocks.Length)
        {
            int newCapacity = (_baseBlocksSize != 0) ? (_baseBlocksSize * 2) : 1;
            Array.Resize(ref _baseBlocks, newCapacity);
        }
        _baseBlocks[_baseBlocksSize] ??= new byte[BaseBlockSize];
        _block = _baseBlocks[_baseBlocksSize++];
        _ptr = 0;
        _avail = BaseBlockSize;
    }

    private void AppendExtraBlock(int size)
    {
        if (_extraBlocksSize == _extraBlocks.Length)
        {
            int newCapacity = (_extraBlocksSize != 0) ? (_extraBlocksSize * 2) : 1;
            Array.Resize(ref _extraBlocks, newCapacity);
        }
        _extraBlocks[_extraBlocksSize++] = new byte[size];
    }

    private void AppendKeyBlock()
    {
        if (_keyBlocksSize == _keyBlocks.Length)
        {
            int newCapacity = (_keyBlocksSize != 0) ? (_keyBlocksSize * 2) : 1;
            Array.Resize(ref _keyBlocks, newCapacity);
        }
        _keyBlocks[_keyBlocksSize++] = new Key[KeyBlockSize];
    }
}
