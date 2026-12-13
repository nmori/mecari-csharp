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

// C# port of mecari/japanese_analyzer_with_linear_node_scorer.h.
//
// C++ `template <typename LatticeT, typename FeatureExtractor =
// JapaneseFeatureExtractor>`: the feature extractor template parameter (for
// mocking in tests) is the `IJapaneseNodeFeatureExtractor` interface, which
// `JapaneseFeatureExtractor` implements.

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;

namespace Mecari;

/// <summary>
/// The operations <see cref="JapaneseAnalyzerWithLinearNodeScorer{TLattice, TNode, TSubNode}"/>
/// needs from its node feature extractor (C++ <c>FeatureExtractor</c> template
/// parameter). Implemented by <see cref="JapaneseFeatureExtractor"/>.
/// </summary>
public interface IJapaneseNodeFeatureExtractor
{
    uint Version { get; }

    BaseFeatureIndexer Indexer { get; }

    JapaneseFeatureExtractorGlobalAnalysis AnalyzeLattice<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, AnalyzerDiagnostics? diagnostics = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode;

    void PopulateFeatureVector<TNode, TSubNode>(
        JapaneseFeatureExtractorGlobalAnalysis analysis, BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
        TNode node)
        where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
        where TSubNode : struct, IJapaneseSubNode;
}

public class JapaneseAnalyzerWithLinearNodeScorer<TLattice, TNode, TSubNode>
    : BaseJapaneseAnalyzer<TLattice, TNode, TSubNode>
    where TLattice : BaseJapaneseLatticeMecari<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    // C++ `owned_japanese_feature_extractor_` / `japanese_feature_extractor_`
    // (ownership is irrelevant in C#).
    protected IJapaneseNodeFeatureExtractor _japaneseFeatureExtractor;

    public JapaneseAnalyzerWithLinearNodeScorer(JapaneseLatticePopulatorResources japaneseLatticePopulatorResources,
                                                IJapaneseNodeFeatureExtractor japaneseFeatureExtractor)
        : base(japaneseLatticePopulatorResources)
    {
        _japaneseFeatureExtractor = japaneseFeatureExtractor;
    }

    public JapaneseAnalyzerWithLinearNodeScorer(
        OwnedJapaneseLatticePopulatorResources ownedJapaneseLatticePopulatorResources,
        IJapaneseNodeFeatureExtractor japaneseFeatureExtractor)
        : base(ownedJapaneseLatticePopulatorResources)
    {
        _japaneseFeatureExtractor = japaneseFeatureExtractor;
    }

    public uint FeatureExtractorVersion => _japaneseFeatureExtractor.Version;

    /// <summary>The node feature extractor (not in C++; for tools and the trainer).</summary>
    public IJapaneseNodeFeatureExtractor FeatureExtractor => _japaneseFeatureExtractor;

    public override void PrepareForFindBestPath(ReadOnlyMemory<byte> sentence, TLattice lattice,
                                                AnalyzerDiagnostics? diagnostics)
    {
        PopulateNodes(sentence, lattice, diagnostics);
        PopulateFeatureVector(lattice);
        PopulateScore(lattice);
    }

    public override void PrepareForFindBestPath(AnnotatedSentence sentence, TLattice lattice,
                                                TextDictionary? unknownTokens, AnalyzerDiagnostics? diagnostics)
    {
        PopulateNodes(sentence, lattice, unknownTokens, diagnostics);
        PopulateFeatureVector(lattice, diagnostics);
        PopulateScore(lattice);
    }

    /// <summary>Populates score to each node in <paramref name="lattice"/>.</summary>
    public void PopulateScore(TLattice? lattice)
    {
        Status.RetCheck(lattice != null);
        Status.RetCheck(lattice.IsAvailable);

        lattice.BosNode.Score = 0.0f;
        lattice.EosNode.Score = 0.0f;
        lattice.BosNode.BacktraceScore = 0.0f;

        BaseFeatureIndexer featureIndexer = _japaneseFeatureExtractor.Indexer;
        foreach (TNode node in lattice.EachBeginNode())
        {
            if (!lattice.IsNodeAllowed(node) || node.FeatureVector.Count == 0)
            {
                node.Score = 0.0f;
                continue;
            }

            // Compute word/pron score.
            node.Score = featureIndexer.Dot(node.FeatureVector);

            // Record individual feature scores when in debug mode.
            if (lattice.IsDebug)
            {
                if (lattice.FindDebugFeatureVector(node) is { } dfvec)
                {
                    for (int i = 0; i < dfvec.Count; ++i)
                    {
                        DebugFeature df = dfvec[i];
                        df.Score = featureIndexer.Score(df.Index, df.Value);
                        dfvec[i] = df;
                    }
                }
            }
        }
    }

    /// <summary>Populates feature vector to each node in <paramref name="lattice"/>.</summary>
    public void PopulateFeatureVector(TLattice? lattice, AnalyzerDiagnostics? diagnostics = null)
    {
        Status.RetCheck(lattice != null);
        Status.RetCheck(lattice.IsAvailable);

        // Performance optimization: only populate features for ambiguous spans.
        HashSet<TNode> unreachableNodes = TextLatticeAlgorithms.UnreachableNodes(lattice);
        var ambiguousSpans = new AmbiguousSpansRange<TNode>(lattice, unreachableNodes);
        if (ambiguousSpans.Begin == ambiguousSpans.End) return;
        JapaneseFeatureExtractorGlobalAnalysis featureAnalysis =
            _japaneseFeatureExtractor.AnalyzeLattice(lattice, diagnostics);
        foreach ((int begin, int end) in ambiguousSpans)
        {
            foreach (TNode node in lattice.EachBeginNodeIn(begin, end))
            {
                if (!lattice.IsNodeAllowed(node)) continue;
                _japaneseFeatureExtractor.PopulateFeatureVector(featureAnalysis, lattice, node);
            }
        }
    }

    public override List<TNode> FindBestPath(TLattice lattice)
    {
        if (!lattice.AnnotationMismatchAllowed && !lattice.SentencePathConstraint.IsEmpty)
        {
            return PathConstraint.DecodeWithPathConstraintSearch<TNode, TSubNode, NodeScoreScorer>(lattice, default);
        }
        return TextLatticeViterbiDecoder<TNode>.Decode(lattice, default(NodeScoreScorer));
    }

    public override List<List<TNode>> NBest(TLattice lattice, int nbestSize) =>
        TextLatticeViterbiDecoder<TNode>.NBest(lattice, nbestSize, default(NodeScoreScorer));

    // C++ `[](const NodeT& lnode, const NodeT& rnode) { return rnode.score; }`.
    private readonly struct NodeScoreScorer : ITextLatticeScorer<TNode>
    {
        public float Score(TNode lnode, TNode rnode) => rnode.Score;
    }
}
