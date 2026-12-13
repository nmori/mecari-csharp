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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/vector/rank-index.h.

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Mecari.Deps.Marisa.Grimoire;

/// <summary>Rank index entry; serialized as 3 x uint32 (12 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RankIndex
{
    private uint _abs;
    private uint _relLo;
    private uint _relHi;

    public void SetAbs(int value)
    {
        Debug.Assert((uint)value <= uint.MaxValue);
        _abs = (uint)value;
    }

    public void SetRel1(int value)
    {
        Debug.Assert(value <= 64);
        _relLo = (_relLo & ~0x7FU) | ((uint)value & 0x7FU);
    }

    public void SetRel2(int value)
    {
        Debug.Assert(value <= 128);
        _relLo = (_relLo & ~(0xFFU << 7)) | (((uint)value & 0xFFU) << 7);
    }

    public void SetRel3(int value)
    {
        Debug.Assert(value <= 192);
        _relLo = (_relLo & ~(0xFFU << 15)) | (((uint)value & 0xFFU) << 15);
    }

    public void SetRel4(int value)
    {
        Debug.Assert(value <= 256);
        _relLo = (_relLo & ~(0x1FFU << 23)) | (((uint)value & 0x1FFU) << 23);
    }

    public void SetRel5(int value)
    {
        Debug.Assert(value <= 320);
        _relHi = (_relHi & ~0x1FFU) | ((uint)value & 0x1FFU);
    }

    public void SetRel6(int value)
    {
        Debug.Assert(value <= 384);
        _relHi = (_relHi & ~(0x1FFU << 9)) | (((uint)value & 0x1FFU) << 9);
    }

    public void SetRel7(int value)
    {
        Debug.Assert(value <= 448);
        _relHi = (_relHi & ~(0x1FFU << 18)) | (((uint)value & 0x1FFU) << 18);
    }

    public readonly int Abs => (int)_abs;

    public readonly int Rel1 => (int)(_relLo & 0x7FU);

    public readonly int Rel2 => (int)((_relLo >> 7) & 0xFFU);

    public readonly int Rel3 => (int)((_relLo >> 15) & 0xFFU);

    public readonly int Rel4 => (int)((_relLo >> 23) & 0x1FFU);

    public readonly int Rel5 => (int)(_relHi & 0x1FFU);

    public readonly int Rel6 => (int)((_relHi >> 9) & 0x1FFU);

    public readonly int Rel7 => (int)((_relHi >> 18) & 0x1FFU);
}
