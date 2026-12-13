// Copyright 2026 Google LLC.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

// C# port of mecari/japanese_node_populator_only.h.

using System.Runtime.CompilerServices;
using Mecari.PitchAccent;

namespace Mecari;

public struct JapaneseSubNodePopulatorOnly : IJapaneseSubNodeWithAccent
{
    private BaseJapaneseSubNode _base;
    private JapaneseSubNodeInlineOracleAccentData _accent;

    public JapaneseSubNodePopulatorOnly(ReadOnlyMemory<byte> pron)
    {
        _base = new BaseJapaneseSubNode(pron);
    }

    public JapaneseSubNodePopulatorOnly(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling)
    {
        _base = new BaseJapaneseSubNode(pron, spelling);
    }

    public JapaneseSubNodePopulatorOnly(ReadOnlyMemory<byte> pron, ReadOnlySpan<byte> lexAccents)
    {
        _base = new BaseJapaneseSubNode(pron, lexAccents);
    }

    public JapaneseSubNodePopulatorOnly(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling, ReadOnlySpan<byte> lexAccents)
    {
        _base = new BaseJapaneseSubNode(pron, spelling, lexAccents);
    }

    // BaseJapaneseSubNode:

    public ReadOnlyMemory<byte> Pron
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => _base.Pron;
        set => _base.Pron = value;
    }

    public ReadOnlyMemory<byte> Spelling
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => _base.Spelling;
        set => _base.Spelling = value;
    }

    public LexicalAccentTypes LexAccentType
    {
        readonly get => _base.LexAccentType;
        set => _base.LexAccentType = value;
    }

    public void SetLexAccentType(ReadOnlySpan<byte> lexAccentType) => _base.SetLexAccentType(lexAccentType);

    public void SetLexAccentType(ReadOnlySpan<uint> lexAccentType) => _base.SetLexAccentType(lexAccentType);

    // JapaneseSubNodeInlineOracleAccentData:

    public byte EncodedOracleAccent
    {
        readonly get => _accent.EncodedOracleAccent;
        set => _accent.EncodedOracleAccent = value;
    }

    public readonly JapaneseAccentLabel? OracleAccent => _accent.OracleAccent;

    public readonly JapaneseAccentLabel? PredictedAccent => _accent.PredictedAccent;

    public readonly JapaneseAccentLabel? Accent => _accent.Accent;

    public void SetOracleAccent(bool beginGroup, byte type) => _accent.SetOracleAccent(beginGroup, type);

    public override readonly string ToString() => _base.ToString();
}

public sealed class JapaneseNodePopulatorOnly : BaseJapaneseNode<JapaneseSubNodePopulatorOnly>
{
    public JapaneseNodePopulatorOnly()
    {
    }

    // Test-only.
    public JapaneseNodePopulatorOnly(ReadOnlyMemory<byte> surface, int begin = 0, int end = 0)
        : base(surface, begin, end)
    {
    }

    // Test-only.
    public JapaneseNodePopulatorOnly(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin, int end)
        : base(surface, surfaceUtf8Offset, begin, end)
    {
    }
}
