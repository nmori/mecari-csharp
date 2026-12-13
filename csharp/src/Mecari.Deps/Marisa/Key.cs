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

// C# port of marisa-trie 0.3.1 include/marisa/key.h.
//
// A key is a byte string (a view into memory owned elsewhere: a keyset block,
// the agent's query, or the agent's key buffer) plus an id or a weight.

using System.Text;

namespace Mecari.Deps.Marisa;

public struct Key
{
    private ReadOnlyMemory<byte> _str;
    private uint _union;  // union { uint32_t id = 0; float weight; }

    public readonly byte this[int i] => _str.Span[i];

    public void SetStr(ReadOnlyMemory<byte> str) => _str = str;

    /// <summary>Sets the key to the UTF-8 encoding of <paramref name="str"/> (allocates).</summary>
    public void SetStr(string str)
    {
        ArgumentNullException.ThrowIfNull(str);
        _str = Encoding.UTF8.GetBytes(str);
    }

    public void SetId(int id) => _union = (uint)id;

    public void SetWeight(float weight) => _union = BitConverter.SingleToUInt32Bits(weight);

    /// <summary>The key bytes (C++ str()).</summary>
    public readonly ReadOnlySpan<byte> Span => _str.Span;

    /// <summary>The key bytes as memory.</summary>
    public readonly ReadOnlyMemory<byte> Memory => _str;

    public readonly int Length => _str.Length;

    public readonly int Id => (int)_union;

    public readonly float Weight => BitConverter.UInt32BitsToSingle(_union);

    /// <summary>Raw bits of the id/weight union.</summary>
    internal readonly uint UnionBits => _union;

    internal void SetUnionBits(uint bits) => _union = bits;

    public void Clear() => this = default;

    public void Swap(ref Key rhs) => (this, rhs) = (rhs, this);

    /// <summary>Decodes the key as UTF-8 (for diagnostics and tests).</summary>
    public override readonly string ToString() => Encoding.UTF8.GetString(_str.Span);
}
