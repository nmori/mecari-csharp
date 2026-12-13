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

// C# port of the analyzer part of
// mecari/pitch_accent/japanese_analyzer_with_linear_accent_scorer.h (the
// trellis part is in AccentViterbiTrellis.cs).
//
// C++ `JapaneseAnalyzerWithLinearAccentScorer<LatticeT>` is a mixin over a
// virtual `BaseJapaneseAnalyzer` base, combined with the node scorer in
// `JapaneseAnalyzerLinear`. C# has single inheritance, so the accent logic is
// the component `LinearAccentScorer` (C++ virtual `PredictEachAccent` is
// virtual there), used by `JapaneseAnalyzerWithLinearAccentScorer` (below) and
// `JapaneseAnalyzerLinear`. The lattice type is fixed to
// `JapaneseLatticeMecari` (the only lattice with accent labels, and the one
// `JapaneseAccentFeatureExtractor` takes).

using Fbs = global::mecari;
using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;
using NodeT = Mecari.JapaneseNodeMecari;
using SubNodeT = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.PitchAccent;

/// <summary>
/// The pitch accent prediction of C++ <c>JapaneseAnalyzerWithLinearAccentScorer</c>.
/// Immutable after construction except for <see cref="SetAccentFeatureExtractor"/>
/// (training); thread-safe for concurrent predictions on different lattices.
/// </summary>
public class LinearAccentScorer
{
    // C++ `owned_accent_feature_extractor_` / `accent_feature_extractor_`.
    protected JapaneseAccentFeatureExtractor _accentFeatureExtractor;

    public LinearAccentScorer(JapaneseAccentFeatureExtractor accentFeatureExtractor)
    {
        _accentFeatureExtractor = accentFeatureExtractor;
    }

    /// <summary>Populates pitch accents for the given nodes.</summary>
    public void PredictAccents(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                               AnalyzerDiagnostics? diagnostics)
    {
        PopulateAccentLabelFeatures(lattice, nodes);
        PredictEachAccent(lattice, nodes, diagnostics);
    }

    /// <summary>
    /// Populate accent label features for each of the given nodes.
    /// Visible for training.
    /// </summary>
    public void PopulateAccentLabelFeatures(JapaneseLatticeMecari? lattice, IReadOnlyList<NodeT> nodes)
    {
        Status.RetCheck(lattice != null && lattice.IsAvailable);
        _accentFeatureExtractor.PopulateAccentLabelFeatures(lattice, nodes);
    }

    public BaseFeatureIndexer? Indexer => _accentFeatureExtractor.Indexer;

    public Fbs.JapaneseAccentFeatureExtractorConfig? Config => _accentFeatureExtractor.Config;

    public JapaneseAccentFeatureExtractor AccentFeatureExtractor => _accentFeatureExtractor;

    public virtual void PredictEachAccent(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                                          AnalyzerDiagnostics? diagnostics) =>
        PredictEachAccentWithMarkov(lattice, nodes, useOracleConstraints: true, applyMarginBonus: false, 0.0f);

    public void PredictEachAccentWithMarkov(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                                            bool useOracleConstraints, bool applyMarginBonus, float marginBonus)
    {
        AccentViterbiTrellis trellis = AccentViterbiTrellisBuilder.BuildAccentViterbiTrellis(
            nodes, _accentFeatureExtractor, forViz: false, useOracleConstraints, applyMarginBonus, marginBonus);
        if (trellis.ColumnsSize == 0) return;

        if (trellis.BestFinalStateIndex != -1)
        {
            int currIdx = trellis.BestFinalStateIndex;
            ReverseSubNodesRange<SubNodeT> reverseSubnodes = SubNodesIterators.MakeReverseSubNodesRange(nodes);
            ReverseSubNodesIterator<SubNodeT> reverseIt = reverseSubnodes.Begin();
            ReverseSubNodesIterator<SubNodeT> reverseEnd = reverseSubnodes.End();
            AccentViterbiTrellisBuilder.SkipSubnodesWithoutAccentLabel(ref reverseIt, reverseEnd);
            for (int subnodeIdx = trellis.ColumnsSize - 1; subnodeIdx >= 0; --subnodeIdx)
            {
                AccentViterbiState viterbiState = trellis.States[trellis.Columns[subnodeIdx].Offset + currIdx];
                ref SubNodeT subnode = ref reverseIt.Current;
                subnode.AccentLabel!.SetPredictedAccent(viterbiState.State.PhraseStart, viterbiState.State.Type);
                subnode.AccentLabel.Score = viterbiState.Score;
                if (lattice.IsDebug)
                {
                    subnode.AccentLabel.PopulateDebugFeatureScores(_accentFeatureExtractor.Indexer!);
                }
                currIdx = viterbiState.BestPrevStateIndex;
                reverseIt.Increment();
                AccentViterbiTrellisBuilder.SkipSubnodesWithoutAccentLabel(ref reverseIt, reverseEnd);
            }
        }
    }

    /// <summary>C++ <c>set_accent_feature_extractor</c> of the <c>_for_train</c> analyzer.</summary>
    public void SetAccentFeatureExtractor(JapaneseAccentFeatureExtractor featureExtractor) =>
        _accentFeatureExtractor = featureExtractor;
}

/// <summary>
/// C++ <c>JapaneseAnalyzerWithLinearAccentScorer&lt;JapaneseLatticeMecari&gt;</c>
/// used on its own: dictionary/populator analysis (no node scores) plus linear
/// pitch accent prediction.
/// </summary>
public class JapaneseAnalyzerWithLinearAccentScorer
    : BaseJapaneseAnalyzer<JapaneseLatticeMecari, NodeT, SubNodeT>
{
    public JapaneseAnalyzerWithLinearAccentScorer(JapaneseLatticePopulatorResources japaneseLatticePopulatorResources,
                                                  JapaneseAccentFeatureExtractor japaneseAccentFeatureExtractor)
        : this(japaneseLatticePopulatorResources, new LinearAccentScorer(japaneseAccentFeatureExtractor))
    {
    }

    public JapaneseAnalyzerWithLinearAccentScorer(JapaneseLatticePopulatorResources japaneseLatticePopulatorResources,
                                                  LinearAccentScorer accentScorer)
        : base(japaneseLatticePopulatorResources)
    {
        AccentScorer = accentScorer;
    }

    /// <summary>The accent prediction component.</summary>
    public LinearAccentScorer AccentScorer { get; }

    /// <summary>Populates pitch accents for the given nodes.</summary>
    public override void PredictAccents(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                                        AnalyzerDiagnostics? diagnostics) =>
        AccentScorer.PredictAccents(lattice, nodes, diagnostics);

    /// <summary>Visible for training.</summary>
    public void PopulateAccentLabelFeatures(JapaneseLatticeMecari? lattice, IReadOnlyList<NodeT> nodes) =>
        AccentScorer.PopulateAccentLabelFeatures(lattice, nodes);

    public BaseFeatureIndexer? Indexer => AccentScorer.Indexer;

    public Fbs.JapaneseAccentFeatureExtractorConfig? Config => AccentScorer.Config;

    public JapaneseAccentFeatureExtractor AccentFeatureExtractor => AccentScorer.AccentFeatureExtractor;

    protected void PredictEachAccent(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                                     AnalyzerDiagnostics? diagnostics) =>
        AccentScorer.PredictEachAccent(lattice, nodes, diagnostics);

    protected void PredictEachAccentWithMarkov(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                                               bool useOracleConstraints, bool applyMarginBonus,
                                               float marginBonus) =>
        AccentScorer.PredictEachAccentWithMarkov(lattice, nodes, useOracleConstraints, applyMarginBonus,
                                                 marginBonus);
}
