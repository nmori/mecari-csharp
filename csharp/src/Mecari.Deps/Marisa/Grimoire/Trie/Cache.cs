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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/cache.h.

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Mecari.Deps.Marisa.Grimoire;

/// <summary>
/// Cache entry; serialized as 3 x uint32 (parent, child, link/weight union).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Cache
{
    // FLT_MIN, the default value of the weight member of the union.
    private const uint FltMinBits = 0x00800000;

    private uint _parent;
    private uint _child;
    private uint _union;  // union { uint32_t link; float weight; }

    public Cache()
    {
        _parent = 0;
        _child = 0;
        _union = FltMinBits;
    }

    public void SetParent(uint parent) => _parent = parent;

    public void SetChild(uint child) => _child = child;

    public void SetBase(byte value) => _union = (_union & ~0xFFU) | value;

    public void SetExtra(uint extra)
    {
        Debug.Assert(extra <= (uint.MaxValue >> 8));
        _union = (_union & 0xFFU) | (extra << 8);
    }

    public void SetWeight(float weight) => _union = BitConverter.SingleToUInt32Bits(weight);

    public readonly uint Parent => _parent;

    public readonly uint Child => _child;

    public readonly byte Base => (byte)(_union & 0xFFU);

    public readonly uint Extra => _union >> 8;

    public readonly byte Label => Base;

    public readonly int Link => (int)_union;

    public readonly float Weight => BitConverter.UInt32BitsToSingle(_union);
}
