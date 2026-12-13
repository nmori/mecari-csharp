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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/entry.h.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Mecari.Deps.Marisa.Grimoire;

/// <summary>
/// A TAIL entry: reads its memory region backwards (entry[0] is the last
/// byte).
/// </summary>
internal struct Entry : ISortKey
{
    private byte[]? _array;
    private int _ptr;  // Index of the last byte (C++ ptr_ = ptr + length - 1).
    private uint _length;
    private uint _id;

    public readonly byte this[int i]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            Debug.Assert((uint)i < _length);
            return _array![_ptr - i];
        }
    }

    public void SetStr(byte[] array, int ptr, int length)
    {
        _array = array;
        _ptr = ptr + length - 1;
        _length = (uint)length;
    }

    public void SetId(int id) => _id = (uint)id;

    public readonly byte[] Array => _array ?? System.Array.Empty<byte>();

    public readonly int Ptr => _ptr - (int)_length + 1;

    public readonly int Length => (int)_length;

    public readonly int Id => (int)_id;

    /// <summary>Entry::StringComparer: true if lhs should precede rhs.</summary>
    public static bool StringLess(in Entry lhs, in Entry rhs)
    {
        for (int i = 0; i < lhs.Length; ++i)
        {
            if (i == rhs.Length)
            {
                return true;
            }
            if (lhs[i] != rhs[i])
            {
                return lhs[i] > rhs[i];
            }
        }
        return lhs.Length > rhs.Length;
    }

    /// <summary>Entry::IDComparer as a Comparison.</summary>
    public static int CompareById(Entry lhs, Entry rhs) => lhs._id.CompareTo(rhs._id);
}
