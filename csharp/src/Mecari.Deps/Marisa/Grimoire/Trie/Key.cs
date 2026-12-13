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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/key.h.
//
// C++ keys hold raw pointers into the keyset; C# keys hold the backing byte
// array and an index into it. `Ptr` is the index of the first byte of the
// key's memory region (C++ ptr()).

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Mecari.Deps.Marisa.Grimoire;

/// <summary>Key interface used by the sort algorithm.</summary>
internal interface ISortKey
{
    int Length { get; }

    byte this[int i] { get; }
}

/// <summary>Key interface used by LoudsTrie.build_*().</summary>
internal interface IBuildKey : ISortKey
{
    byte[] Array { get; }

    int Ptr { get; }

    float Weight { get; }

    int Terminal { get; }

    int Id { get; }

    void SetStr(byte[] array, int ptr, int length);

    void Substr(int pos, int length);

    void SetWeight(float weight);

    void SetTerminal(int terminal);

    void SetId(int id);
}

internal struct Key : IBuildKey
{
    private byte[]? _array;
    private int _ptr;
    private uint _length;
    private uint _union;  // union { float weight; uint32_t terminal = 0; }
    private uint _id;

    public readonly byte this[int i]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            Debug.Assert((uint)i < _length);
            return _array![_ptr + i];
        }
    }

    public void Substr(int pos, int length)
    {
        Debug.Assert(pos <= _length);
        Debug.Assert(length <= _length);
        Debug.Assert(pos <= (_length - length));
        _ptr += pos;
        _length = (uint)length;
    }

    public void SetStr(byte[] array, int ptr, int length)
    {
        _array = array;
        _ptr = ptr;
        _length = (uint)length;
    }

    public void SetWeight(float weight) => _union = BitConverter.SingleToUInt32Bits(weight);

    public void SetTerminal(int terminal) => _union = (uint)terminal;

    public void SetId(int id) => _id = (uint)id;

    public readonly byte[] Array => _array ?? System.Array.Empty<byte>();

    public readonly int Ptr => _ptr;

    public readonly int Length => (int)_length;

    public readonly float Weight => BitConverter.UInt32BitsToSingle(_union);

    public readonly int Terminal => (int)_union;

    public readonly int Id => (int)_id;

    public static bool operator ==(Key lhs, Key rhs)
    {
        if (lhs.Length != rhs.Length)
        {
            return false;
        }
        for (int i = 0; i < lhs.Length; ++i)
        {
            if (lhs[i] != rhs[i])
            {
                return false;
            }
        }
        return true;
    }

    public static bool operator !=(Key lhs, Key rhs) => !(lhs == rhs);

    public static bool operator <(Key lhs, Key rhs)
    {
        for (int i = 0; i < lhs.Length; ++i)
        {
            if (i == rhs.Length)
            {
                return false;
            }
            if (lhs[i] != rhs[i])
            {
                return lhs[i] < rhs[i];
            }
        }
        return lhs.Length < rhs.Length;
    }

    public static bool operator >(Key lhs, Key rhs) => rhs < lhs;

    public override readonly bool Equals(object? obj) => obj is Key other && this == other;

    public override readonly int GetHashCode() => Length;
}

internal struct ReverseKey : IBuildKey
{
    private byte[]? _array;
    private int _ptr;  // One past the last byte (C++ ptr_ = ptr + length).
    private uint _length;
    private uint _union;  // union { float weight; uint32_t terminal = 0; }
    private uint _id;

    public readonly byte this[int i]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            Debug.Assert((uint)i < _length);
            return _array![_ptr - i - 1];
        }
    }

    public void Substr(int pos, int length)
    {
        Debug.Assert(pos <= _length);
        Debug.Assert(length <= _length);
        Debug.Assert(pos <= (_length - length));
        _ptr -= pos;
        _length = (uint)length;
    }

    public void SetStr(byte[] array, int ptr, int length)
    {
        _array = array;
        _ptr = ptr + length;
        _length = (uint)length;
    }

    public void SetWeight(float weight) => _union = BitConverter.SingleToUInt32Bits(weight);

    public void SetTerminal(int terminal) => _union = (uint)terminal;

    public void SetId(int id) => _id = (uint)id;

    public readonly byte[] Array => _array ?? System.Array.Empty<byte>();

    public readonly int Ptr => _ptr - (int)_length;

    public readonly int Length => (int)_length;

    public readonly float Weight => BitConverter.UInt32BitsToSingle(_union);

    public readonly int Terminal => (int)_union;

    public readonly int Id => (int)_id;

    public static bool operator ==(ReverseKey lhs, ReverseKey rhs)
    {
        if (lhs.Length != rhs.Length)
        {
            return false;
        }
        for (int i = 0; i < lhs.Length; ++i)
        {
            if (lhs[i] != rhs[i])
            {
                return false;
            }
        }
        return true;
    }

    public static bool operator !=(ReverseKey lhs, ReverseKey rhs) => !(lhs == rhs);

    public static bool operator <(ReverseKey lhs, ReverseKey rhs)
    {
        for (int i = 0; i < lhs.Length; ++i)
        {
            if (i == rhs.Length)
            {
                return false;
            }
            if (lhs[i] != rhs[i])
            {
                return lhs[i] < rhs[i];
            }
        }
        return lhs.Length < rhs.Length;
    }

    public static bool operator >(ReverseKey lhs, ReverseKey rhs) => rhs < lhs;

    public override readonly bool Equals(object? obj) => obj is ReverseKey other && this == other;

    public override readonly int GetHashCode() => Length;
}
