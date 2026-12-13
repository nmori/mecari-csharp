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

// C# port of marisa-trie 0.3.1 include/marisa/query.h.

using System.Text;

namespace Mecari.Deps.Marisa;

public struct Query
{
    private ReadOnlyMemory<byte> _str;
    private int _id;

    public readonly byte this[int i] => _str.Span[i];

    public void SetStr(ReadOnlyMemory<byte> str) => _str = str;

    public void SetId(int id) => _id = id;

    /// <summary>The query bytes (C++ str()).</summary>
    public readonly ReadOnlySpan<byte> Span => _str.Span;

    public readonly ReadOnlyMemory<byte> Memory => _str;

    public readonly int Length => _str.Length;

    public readonly int Id => _id;

    public void Clear() => this = default;

    public void Swap(ref Query rhs) => (this, rhs) = (rhs, this);

    /// <summary>Decodes the query as UTF-8 (for diagnostics and tests).</summary>
    public override readonly string ToString() => Encoding.UTF8.GetString(_str.Span);
}
