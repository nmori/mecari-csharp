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


// C# port of mecari/japanese_analyzer_with_linear_node_scorer_for_train.h.

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari;

// For training linear node scorer
public class JapaneseAnalyzerWithLinearNodeScorerForTrain<TLattice, TNode, TSubNode>
    : JapaneseAnalyzerWithLinearNodeScorer<TLattice, TNode, TSubNode>
    where TLattice : BaseJapaneseLatticeMecari<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    private float _marginBonus = 0.25f;

    public JapaneseAnalyzerWithLinearNodeScorerForTrain(
        JapaneseLatticePopulatorResources japaneseLatticePopulatorResources,
        IJapaneseNodeFeatureExtractor japaneseFeatureExtractor)
        : base(japaneseLatticePopulatorResources, japaneseFeatureExtractor)
    {
    }

    public void PopulateScoreWithMarginBonus(TLattice lattice)
    {
        // Same as `PopulateScore` but skips `PARTIAL_NODE` and debug feature vector
        // population.
        lattice.BosNode.Score = 0.0f;
        lattice.EosNode.Score = 0.0f;
        lattice.BosNode.BacktraceScore = 0.0f;
        BaseFeatureIndexer featureIndexer = _japaneseFeatureExtractor.Indexer;
        foreach (TNode node in lattice.EachBeginNode())
        {
            if (!lattice.IsNodeAllowed(node) || node.HasAttribute(JapaneseNodeAttribute.PartialNode))
            {
                node.Score = 0.0f;
                continue;
            }
            node.Score = featureIndexer.Dot(node.FeatureVector);
        }

        if (_marginBonus == 0.0f) return;

        // Adding bonus to non-oracle node.
        foreach (TNode node in lattice.EachBeginNode())
        {
            if (node.HasAttribute(JapaneseNodeAttribute.MarginBonusNode))
            {
                node.Score += _marginBonus * (float)(uint)(node.End - node.Begin);
            }
        }
    }

    // Same as `PopulateFeatureVector` but does not populate feature vectors for
    // `PARTIAL` nodes.
    public void PopulateFeatureVectorsForTrain(TLattice lattice)
    {
        JapaneseFeatureExtractorGlobalAnalysis featureAnalysis = _japaneseFeatureExtractor.AnalyzeLattice(lattice);
        foreach (TNode node in lattice.EachBeginNode())
        {
            if (!lattice.IsNodeAllowed(node) || node.HasAttribute(JapaneseNodeAttribute.PartialNode)) continue;
            _japaneseFeatureExtractor.PopulateFeatureVector(featureAnalysis, lattice, node);
        }
    }

    // Sort feature vectors for better cache locality (for dot product).
    // (Stable sort: C++ `absl::c_sort` leaves the order of equal indices
    // unspecified.)
    public void SortFeatureVectorsForTrain(TLattice lattice)
    {
        foreach (TNode node in lattice.EachBeginNode())
        {
            if (!lattice.IsNodeAllowed(node) || node.HasAttribute(JapaneseNodeAttribute.PartialNode)) continue;
            if (node.FeatureVector.Count != 0)
            {
                StableSortByIndex(node.FeatureVector);
            }
        }
    }

    internal static void StableSortByIndex(ArraySegment<IndexedFloatFeature> fvec)
    {
        IndexedFloatFeature[] sorted = fvec.OrderBy(f => f.Index).ToArray();
        sorted.CopyTo(fvec.AsSpan());
    }

    public float MarginBonus
    {
        get => _marginBonus;
        set => _marginBonus = value;
    }

    public void SetFeatureExtractor(IJapaneseNodeFeatureExtractor featureExtractor) =>
        _japaneseFeatureExtractor = featureExtractor;

    // Adds PARTIAL_NODE annotation to the nodes in `span`.
    // if multiple oracle paths exist in this span.
    // Visible for testing.
    public static void MaybeAddPartialAttribute(TLattice lattice, Span span)
    {
        int size = span.SizeWs;
        Status.RetCheck(size > 0, $"{size} vs. 0", "size > 0");

        // cands[i] store the number of possible paths to reach `i`.
        var cands = new uint[size + 1];
        cands[0] = 1;

        // Uses DP to fill cands.
        for (int i = (int)span.BeginWs; i < span.End; ++i)
        {
            foreach (TNode rnode in lattice.BeginNodes(i))
            {
                // We assume LITERAL nodes came either from annotation or from matching
                // a wildcard in a COMPOUND and do not count it towards candidates.
                // This means 山 in {吉田123山:よしだ*やま} won't be marked as partial.
                if (rnode.End > span.End || rnode.HasAttribute(JapaneseNodeAttribute.InvalidNode) ||
                    rnode.HasAttribute(JapaneseNodeAttribute.LiteralNode))
                {
                    continue;
                }
                cands[rnode.End - (int)span.BeginWs] += cands[i - (int)span.BeginWs];
            }
        }

        // There is only one path to reach `end_pos`.
        if (cands[size] <= 1) return;

        for (int i = (int)span.BeginWs; i < span.End; ++i)
        {
            foreach (TNode rnode in lattice.BeginNodes(i))
            {
                if (rnode.End > span.End || cands[rnode.End - (int)span.BeginWs] <= 1 ||
                    rnode.HasAttribute(JapaneseNodeAttribute.InvalidNode))
                {
                    continue;
                }
                rnode.AddAttribute(JapaneseNodeAttribute.PartialNode);
            }
        }
    }

    /// <summary>
    /// C++ override of <c>PopulateNodes(JapaneseAnnotationPopulator)</c>:
    /// <c>annotation_populator.Populate(/*copy_text=*/true)</c>, then
    /// <c>MarkPartialNodes(lattice, annotation_populator.token_spans())</c>.
    /// </summary>
    protected override void PopulateNodesWithAnnotation(JapaneseLatticePopulator<TNode, TSubNode> latticePopulator,
                                                        AnnotatedSentence annotation, TLattice lattice,
                                                        TextDictionary? unknownTokens,
                                                        AnalyzerDiagnostics? diagnostics)
    {
        var annotationPopulator =
            JapaneseAnnotationPopulator.Create(latticePopulator, annotation, lattice, unknownTokens, diagnostics);
        annotationPopulator.Populate(copyText: true);
        MarkPartialNodes(lattice, annotationPopulator.TokenSpans);
    }

    // If the span [span.begin_ws, span.end] are still ambiguous
    // due to the partial annotation, sets PARTIAL_NODE attribute in order
    // to stop populating gradient from these ambiguous nodes.
    protected static void MarkPartialNodes(TLattice lattice, IReadOnlyList<Span> tokenSpans)
    {
        foreach (Span span in tokenSpans) MaybeAddPartialAttribute(lattice, span);
    }
}
