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


// C# port of mecari/japanese_analyzer_linear.h.
//
// C++ `JapaneseAnalyzerLinear<LatticeT = JapaneseLatticeMecari>` inherits both
// `JapaneseAnalyzerWithLinearNodeScorer` and
// `JapaneseAnalyzerWithLinearAccentScorer`; in C# it is the node scorer
// analyzer plus a `LinearAccentScorer` component (see BaseJapaneseAnalyzer.cs).
// Only `JapaneseLatticeMecari` is supported (as in every C++ use).

using Fbs = global::mecari;
using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari;

public class JapaneseAnalyzerLinear
    : JapaneseAnalyzerWithLinearNodeScorer<JapaneseLatticeMecari, JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>
{
    private readonly OwnedJapaneseAnalyzerLinearResources _ownedResources;

    public JapaneseAnalyzerLinear(OwnedJapaneseAnalyzerLinearResources ownedResources)
        : base(ownedResources.LatticePopulatorResources, ownedResources.FeatureExtractor)
    {
        _ownedResources = ownedResources;
        AccentScorer = new LinearAccentScorer(ownedResources.AccentFeatureExtractor);
    }

    /// <summary>The accent prediction component (C++ accent scorer base class).</summary>
    public LinearAccentScorer AccentScorer { get; }

    /// <summary>Optional backing buffer (public to simplify demo code).</summary>
    public byte[]? OwnedBuffer => _ownedResources.DataBuf;

    /// <summary>Populates pitch accents for the given nodes.</summary>
    public override void PredictAccents(JapaneseLatticeMecari lattice, IReadOnlyList<JapaneseNodeMecari> nodes,
                                        AnalyzerDiagnostics? diagnostics) =>
        AccentScorer.PredictAccents(lattice, nodes, diagnostics);

    /// <summary>Visible for training.</summary>
    public void PopulateAccentLabelFeatures(JapaneseLatticeMecari? lattice, IReadOnlyList<JapaneseNodeMecari> nodes) =>
        AccentScorer.PopulateAccentLabelFeatures(lattice, nodes);

    public BaseFeatureIndexer? Indexer => AccentScorer.Indexer;

    public Fbs.JapaneseAccentFeatureExtractorConfig? Config => AccentScorer.Config;

    public JapaneseAccentFeatureExtractor AccentFeatureExtractor => AccentScorer.AccentFeatureExtractor;
}
