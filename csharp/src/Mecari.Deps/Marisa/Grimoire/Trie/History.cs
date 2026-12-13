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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/history.h.

namespace Mecari.Deps.Marisa.Grimoire;

internal struct History
{
    private uint _nodeId;
    private uint _loudsPos;
    private uint _keyPos;
    private uint _linkId;
    private uint _keyId;

    public History()
    {
        _nodeId = 0;
        _loudsPos = 0;
        _keyPos = 0;
        _linkId = MarisaConstants.InvalidLinkId;
        _keyId = MarisaConstants.InvalidKeyId;
    }

    public void SetNodeId(int nodeId) => _nodeId = (uint)nodeId;

    public void SetLoudsPos(int loudsPos) => _loudsPos = (uint)loudsPos;

    public void SetKeyPos(int keyPos) => _keyPos = (uint)keyPos;

    public void SetLinkId(uint linkId) => _linkId = linkId;

    public void SetKeyId(uint keyId) => _keyId = keyId;

    public readonly int NodeId => (int)_nodeId;

    public readonly int LoudsPos => (int)_loudsPos;

    public readonly int KeyPos => (int)_keyPos;

    public readonly uint LinkId => _linkId;

    public readonly uint KeyId => _keyId;
}
