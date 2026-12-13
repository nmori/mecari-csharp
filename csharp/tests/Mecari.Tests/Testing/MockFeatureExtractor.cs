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


// C# port of mecari/testing/mock_feature_extractor.h.
//
// gMock `MOCK_METHOD(PopulateFeatureVector)` + `WillRepeatedly(Invoke(
// PopulateFeatureVectorConcrete))` is a call counter plus an optional
// behavior delegate.

using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Testing;

namespace Mecari.Tests.Testing;

public sealed class MockFeatureExtractor : IJapaneseNodeFeatureExtractor
{
    private readonly BaseFeatureIndexer _featureIndexer;
    private int _populateFeatureVectorCalls;

    public MockFeatureExtractor() => _featureIndexer = new NullFeatureIndexer();

    public MockFeatureExtractor(BaseFeatureIndexer featureIndexer) => _featureIndexer = featureIndexer;

    /// <summary>When true, <c>PopulateFeatureVector</c> invokes <see cref="PopulateFeatureVectorConcrete{TNode, TSubNode}"/>.</summary>
    public bool UseConcretePopulateFeatureVector { get; set; }

    /// <summary>Number of <c>PopulateFeatureVector</c> calls (gMock <c>Times(n)</c>).</summary>
    public int PopulateFeatureVectorCalls => _populateFeatureVectorCalls;

    public uint Version => 0;

    public BaseFeatureIndexer Indexer => _featureIndexer;

    public JapaneseFeatureExtractorGlobalAnalysis AnalyzeLattice<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, AnalyzerDiagnostics? diagnostics = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        new() { SalientDashTokens = null!, NearestLetters = null! };

    public void PopulateFeatureVector<TNode, TSubNode>(JapaneseFeatureExtractorGlobalAnalysis analysis,
                                                       BaseJapaneseLatticeMecari<TNode, TSubNode> lattice, TNode node)
        where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
        where TSubNode : struct, IJapaneseSubNode
    {
        Interlocked.Increment(ref _populateFeatureVectorCalls);
        if (UseConcretePopulateFeatureVector) PopulateFeatureVectorConcrete(analysis, lattice, node);
    }

    public void PopulateFeatureVectorConcrete<TNode, TSubNode>(JapaneseFeatureExtractorGlobalAnalysis analysis,
                                                               BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
                                                               TNode node)
        where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
        where TSubNode : struct, IJapaneseSubNode
    {
        ArraySegment<IndexedFloatFeature> feature = lattice.MutableAllocator().New<IndexedFloatFeature>(1);
        uint id = (uint)(node.End - node.Begin - 1);
        feature[0] = new IndexedFloatFeature(id, 1.0f);
        node.FeatureVector = feature;
    }
}

public sealed class NullAccentFeatureExtractor : JapaneseAccentFeatureExtractor
{
    public NullAccentFeatureExtractor()
        : base(new NullFeatureIndexer(), config: null, suffixWordVerbalizer: null)
    {
    }

    public override Mecari.Deps.Abseil.StatusException? StatusError => null;

    public override void PopulateAccentLabelFeatures(JapaneseLatticeMecari lattice,
                                                     IReadOnlyList<JapaneseNodeMecari> nodes)
    {
    }
}
