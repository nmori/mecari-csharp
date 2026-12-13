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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/range.h.

namespace Mecari.Deps.Marisa.Grimoire;

internal struct Range
{
    private uint _begin;
    private uint _end;
    private uint _keyPos;

    public void SetBegin(int begin) => _begin = (uint)begin;

    public void SetEnd(int end) => _end = (uint)end;

    public void SetKeyPos(int keyPos) => _keyPos = (uint)keyPos;

    public readonly int Begin => (int)_begin;

    public readonly int End => (int)_end;

    public readonly int KeyPos => (int)_keyPos;

    public static Range Make(int begin, int end, int keyPos)
    {
        var range = default(Range);
        range.SetBegin(begin);
        range.SetEnd(end);
        range.SetKeyPos(keyPos);
        return range;
    }
}

internal struct WeightedRange
{
    private Range _range;
    private float _weight;

    public void SetRange(Range range) => _range = range;

    public void SetBegin(int begin) => _range.SetBegin(begin);

    public void SetEnd(int end) => _range.SetEnd(end);

    public void SetKeyPos(int keyPos) => _range.SetKeyPos(keyPos);

    public void SetWeight(float weight) => _weight = weight;

    public readonly Range Range => _range;

    public readonly int Begin => _range.Begin;

    public readonly int End => _range.End;

    public readonly int KeyPos => _range.KeyPos;

    public readonly float Weight => _weight;

    public static bool operator <(WeightedRange lhs, WeightedRange rhs) => lhs.Weight < rhs.Weight;

    public static bool operator >(WeightedRange lhs, WeightedRange rhs) => lhs.Weight > rhs.Weight;

    public static WeightedRange Make(int begin, int end, int keyPos, float weight)
    {
        var range = default(WeightedRange);
        range.SetBegin(begin);
        range.SetEnd(end);
        range.SetKeyPos(keyPos);
        range.SetWeight(weight);
        return range;
    }
}
