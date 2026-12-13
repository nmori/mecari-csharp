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


// C# port of
// mecari/pitch_accent/train/japanese_analyzer_with_linear_accent_scorer_for_train.h.
//
// C++ `JapaneseAnalyzerWithLinearAccentScorerForTrain<LatticeT>` overrides the
// accent scorer mixin's virtual `PredictEachAccent`; in C# that is the
// `LinearAccentScorerForTrain` component, used by the analyzer below and by
// `JapaneseAnalyzerLinearForTrain`.

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;
using NodeT = Mecari.JapaneseNodeMecari;
using SubNodeT = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.PitchAccent.Train;

public class LinearAccentScorerForTrain : LinearAccentScorer
{
    private float _marginBonus = 0.25f;
    private bool _applyMarginBonus = true;

    public LinearAccentScorerForTrain(JapaneseAccentFeatureExtractor accentFeatureExtractor)
        : base(accentFeatureExtractor)
    {
    }

    // Pre-allocates all the accent labels and feature vectors.
    public void AllocateAll(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes)
    {
        var beginRequiredIterator = new JapaneseAccentPhraseBeginRuleIterator();
        foreach (NodeT node in nodes)
        {
            for (int i = 0; i < node.SubNodes.Count; ++i)
            {
                ref SubNodeT subnode = ref node.SubNodes[i];
                JapaneseAccentPhraseBeginRule beginRule = beginRequiredIterator.Advance(subnode.Pron.Span);
                if (!JapaneseAllowedAccentLabels.ShouldConsiderPitchAccent(subnode.Pron.Span)) continue;
                List<ReadOnlyMemory<byte>> moras = JapaneseMoras.SplitIntoMoras(subnode.Pron);
                if (moras.Count == 0) continue;
                JapaneseAccentFeatureExtractor.InitFeatureVectors(moras, beginRule, lattice, ref subnode);
            }
        }
    }

    // Sort feature vectors for better cache locality (for dot product).
    // (Stable sort: C++ `absl::c_sort` leaves the order of equal indices
    // unspecified.)
    public void SortAccentFeatureVectorsForTrain(IReadOnlyList<NodeT> nodes)
    {
        foreach (NodeT node in nodes)
        {
            foreach (ref SubNodeT subnode in node.SubNodes)
            {
                if (subnode.AccentLabel is { } al)
                {
                    foreach (ArraySegment<IndexedFloatFeature> fvec in al.MutableFeatureVectors)
                    {
                        if (fvec.Count != 0)
                        {
                            IndexedFloatFeature[] sorted = fvec.OrderBy(f => f.Index).ToArray();
                            sorted.CopyTo(fvec.AsSpan());
                        }
                    }
                }
            }
        }
    }

    // Differences from the base class version:
    // * Applies margin bonus if `apply_margin_bonus` is true.
    public override void PredictEachAccent(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes,
                                           AnalyzerDiagnostics? diagnostics) =>
        PredictEachAccentWithMarkov(lattice, nodes, useOracleConstraints: false, _applyMarginBonus, _marginBonus);

    public void ConfigureForTrain() => _applyMarginBonus = true;

    public void ConfigureForTest() => _applyMarginBonus = false;

    public float AccentMarginBonus
    {
        get => _marginBonus;
        set => _marginBonus = value;
    }
}

/// <summary>
/// What the pitch accent trainer needs from its analyzer (C++
/// <c>JapaneseAnalyzerWithLinearAccentScorerForTrain&lt;JapaneseLatticeMecari&gt;</c>,
/// which <c>JapaneseAnalyzerLinearForTrain</c> derives from in C++).
/// Implemented by <see cref="JapaneseAnalyzerWithLinearAccentScorerForTrain"/>
/// and <see cref="Mecari.JapaneseAnalyzerLinearForTrain"/>.
/// </summary>
public interface IJapaneseAnalyzerWithLinearAccentScorerForTrain
{
    LinearAccentScorerForTrain AccentScorerForTrain { get; }

    List<NodeT> FindBestPath(JapaneseLatticeMecari lattice);

    void PrepareForFindBestPath(AnnotatedSentence sentence, JapaneseLatticeMecari lattice,
                                TextDictionary? unknownTokens, AnalyzerDiagnostics? diagnostics);

    Mecari.CounterSuffix.SuffixWordVerbalizer SuffixWordVerbalizer { get; }
}

public class JapaneseAnalyzerWithLinearAccentScorerForTrain : JapaneseAnalyzerWithLinearAccentScorer,
                                                              IJapaneseAnalyzerWithLinearAccentScorerForTrain
{
    public JapaneseAnalyzerWithLinearAccentScorerForTrain(
        JapaneseLatticePopulatorResources japaneseLatticePopulatorResources,
        JapaneseAccentFeatureExtractor japaneseAccentFeatureExtractor)
        : base(japaneseLatticePopulatorResources, new LinearAccentScorerForTrain(japaneseAccentFeatureExtractor))
    {
    }

    public LinearAccentScorerForTrain AccentScorerForTrain => (LinearAccentScorerForTrain)AccentScorer;

    // Pre-allocates all the accent labels and feature vectors.
    public void AllocateAll(JapaneseLatticeMecari lattice, IReadOnlyList<NodeT> nodes) =>
        AccentScorerForTrain.AllocateAll(lattice, nodes);

    public void SortAccentFeatureVectorsForTrain(IReadOnlyList<NodeT> nodes) =>
        AccentScorerForTrain.SortAccentFeatureVectorsForTrain(nodes);

    public void ConfigureForTrain() => AccentScorerForTrain.ConfigureForTrain();

    public void ConfigureForTest() => AccentScorerForTrain.ConfigureForTest();

    public float AccentMarginBonus
    {
        get => AccentScorerForTrain.AccentMarginBonus;
        set => AccentScorerForTrain.AccentMarginBonus = value;
    }

    public void SetAccentFeatureExtractor(JapaneseAccentFeatureExtractor featureExtractor) =>
        AccentScorer.SetAccentFeatureExtractor(featureExtractor);
}
