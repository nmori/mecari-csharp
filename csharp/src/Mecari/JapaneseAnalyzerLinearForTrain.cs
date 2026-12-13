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


// C# port of mecari/japanese_analyzer_linear_for_train.h.
//
// C++ inherits both `_for_train` mixins; in C# it is the node scorer
// `_for_train` analyzer plus a `LinearAccentScorerForTrain` component (fixed
// to `JapaneseLatticeMecari`, the C++ default and only use). The
// `FeatureExtractor` template parameter is `IJapaneseNodeFeatureExtractor`.

using Fbs = global::mecari;
using Mecari.PitchAccent;
using Mecari.PitchAccent.Train;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari;

public class JapaneseAnalyzerLinearForTrain
    : JapaneseAnalyzerWithLinearNodeScorerForTrain<JapaneseLatticeMecari, JapaneseNodeMecari,
                                                   JapaneseSubNodeWithAccentLabel>,
      IJapaneseAnalyzerWithLinearAccentScorerForTrain
{
    public JapaneseAnalyzerLinearForTrain(JapaneseLatticePopulatorResources latticePopulatorResources,
                                          IJapaneseNodeFeatureExtractor featureExtractor,
                                          JapaneseAccentFeatureExtractor accentFeatureExtractor)
        : base(latticePopulatorResources, featureExtractor)
    {
        AccentScorer = new LinearAccentScorerForTrain(accentFeatureExtractor);
    }

    /// <summary>The accent prediction component (C++ accent scorer base class).</summary>
    public LinearAccentScorerForTrain AccentScorer { get; }

    /// <summary>Same as <see cref="AccentScorer"/> (for <see cref="IJapaneseAnalyzerWithLinearAccentScorerForTrain"/>).</summary>
    public LinearAccentScorerForTrain AccentScorerForTrain => AccentScorer;

    public override void PredictAccents(JapaneseLatticeMecari lattice, IReadOnlyList<JapaneseNodeMecari> nodes,
                                        AnalyzerDiagnostics? diagnostics) =>
        AccentScorer.PredictAccents(lattice, nodes, diagnostics);

    public void PopulateAccentLabelFeatures(JapaneseLatticeMecari? lattice, IReadOnlyList<JapaneseNodeMecari> nodes) =>
        AccentScorer.PopulateAccentLabelFeatures(lattice, nodes);

    public BaseFeatureIndexer? Indexer => AccentScorer.Indexer;

    public Fbs.JapaneseAccentFeatureExtractorConfig? Config => AccentScorer.Config;

    public JapaneseAccentFeatureExtractor AccentFeatureExtractor => AccentScorer.AccentFeatureExtractor;

    public void AllocateAll(JapaneseLatticeMecari lattice, IReadOnlyList<JapaneseNodeMecari> nodes) =>
        AccentScorer.AllocateAll(lattice, nodes);

    public void SortAccentFeatureVectorsForTrain(IReadOnlyList<JapaneseNodeMecari> nodes) =>
        AccentScorer.SortAccentFeatureVectorsForTrain(nodes);

    public void ConfigureForTrain() => AccentScorer.ConfigureForTrain();

    public void ConfigureForTest() => AccentScorer.ConfigureForTest();

    public float AccentMarginBonus
    {
        get => AccentScorer.AccentMarginBonus;
        set => AccentScorer.AccentMarginBonus = value;
    }

    public void SetAccentFeatureExtractor(JapaneseAccentFeatureExtractor featureExtractor) =>
        AccentScorer.SetAccentFeatureExtractor(featureExtractor);
}
