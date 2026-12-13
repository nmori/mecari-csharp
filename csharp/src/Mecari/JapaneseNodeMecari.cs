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

// C# port of mecari/japanese_node_mecari.h.

using System.Runtime.CompilerServices;
using Mecari.PitchAccent;
using Subako.Nlp.Mallocator;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;

namespace Mecari;

/// <summary>
/// Linear node scorer data of a node (C++: the <c>score</c> and
/// <c>feature_vector</c> members detected by <c>if constexpr</c> in
/// lattice_viz.h). Implemented by <see cref="JapaneseNodeMecari"/> and
/// <see cref="JapaneseNodeMecariPronOnly"/>, whose public fields
/// <c>Score</c> / <c>FeatureVector</c> should be used directly on hot paths.
/// </summary>
public interface IJapaneseNodeLinearScore
{
    float Score { get; set; }

    // A default segment is C++'s empty span.
    ArraySegment<IndexedFloatFeature> FeatureVector { get; set; }
}

public struct JapaneseSubNodeWithAccentLabel : IJapaneseSubNodeWithAccent
{
    private BaseJapaneseSubNode _base;
    private JapaneseSubNodeAccentLabelData _accentLabelData;

    public JapaneseSubNodeWithAccentLabel(ReadOnlyMemory<byte> pron)
    {
        _base = new BaseJapaneseSubNode(pron);
    }

    public JapaneseSubNodeWithAccentLabel(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling)
    {
        _base = new BaseJapaneseSubNode(pron, spelling);
    }

    public JapaneseSubNodeWithAccentLabel(ReadOnlyMemory<byte> pron, ReadOnlySpan<byte> lexAccents)
    {
        _base = new BaseJapaneseSubNode(pron, lexAccents);
    }

    public JapaneseSubNodeWithAccentLabel(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling,
                                          ReadOnlySpan<byte> lexAccents)
    {
        _base = new BaseJapaneseSubNode(pron, spelling, lexAccents);
    }

    public JapaneseSubNodeWithAccentLabel(ReadOnlyMemory<byte> subnodePron, ReadOnlySpan<byte> subnodeLexAccents,
                                          AccentLabel? subnodeAccentLabel)
    {
        _base = new BaseJapaneseSubNode(subnodePron, subnodeLexAccents);
        _accentLabelData.AccentLabel = subnodeAccentLabel;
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

    // JapaneseSubNodeAccentLabelData:

    // Linear accent scorer data.
    public AccentLabel? AccentLabel
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => _accentLabelData.AccentLabel;
        set => _accentLabelData.AccentLabel = value;
    }

    public readonly SubNodeLinearAccentLabelDebug? Debug => _accentLabelData.Debug;

    public readonly SubNodeLinearAccentLabelDebug? MutableDebug => _accentLabelData.MutableDebug;

    public readonly SubNodeLinearAccentLabelDebug? AllocateDebug() => _accentLabelData.AllocateDebug();

    public readonly JapaneseAccentLabel? OracleAccent => _accentLabelData.OracleAccent;

    public readonly JapaneseAccentLabel? PredictedAccent => _accentLabelData.PredictedAccent;

    public readonly JapaneseAccentLabel? Accent => _accentLabelData.Accent;

    // `AccentLabel` must not be null.
    public readonly void SetOracleAccent(bool beginGroup, byte type) => _accentLabelData.SetOracleAccent(beginGroup, type);

    public void AllocateAccentLabel(MAllocatorOf<AccentLabel> allocator) => _accentLabelData.AllocateAccentLabel(allocator);

    public override readonly string ToString() => _base.ToString();
}

public sealed class JapaneseNodeMecari : BaseJapaneseNode<JapaneseSubNodeWithAccentLabel>, IJapaneseNodeLinearScore
{
    public JapaneseNodeMecari()
    {
    }

    // Test-only.
    public JapaneseNodeMecari(ReadOnlyMemory<byte> surface, int begin = 0, int end = 0)
        : base(surface, begin, end)
    {
    }

    // Test-only.
    public JapaneseNodeMecari(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin, int end)
        : base(surface, surfaceUtf8Offset, begin, end)
    {
    }

    // Linear node scorer data:
    public float Score;
    public ArraySegment<IndexedFloatFeature> FeatureVector;

    float IJapaneseNodeLinearScore.Score
    {
        get => Score;
        set => Score = value;
    }

    ArraySegment<IndexedFloatFeature> IJapaneseNodeLinearScore.FeatureVector
    {
        get => FeatureVector;
        set => FeatureVector = value;
    }

    public override void Clear()
    {
        base.Clear();
        Score = 0;
        FeatureVector = default;
    }
}
