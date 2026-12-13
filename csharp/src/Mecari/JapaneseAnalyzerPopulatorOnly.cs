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


// C# port of mecari/japanese_analyzer_populator_only.h.
//
// C++ `JapaneseAnalyzerPopulatorOnly<LatticeT = JapaneseLatticePopulatorOnly>`;
// the C# class fixes the lattice type.

using Subako.Nlp.TextLattice;

namespace Mecari;

public class JapaneseAnalyzerPopulatorOnly
    : BaseJapaneseAnalyzer<JapaneseLatticePopulatorOnly, JapaneseNodePopulatorOnly, JapaneseSubNodePopulatorOnly>
{
    public JapaneseAnalyzerPopulatorOnly(OwnedJapaneseLatticePopulatorResources ownedJapaneseLatticePopulatorResources)
        : base(ownedJapaneseLatticePopulatorResources)
    {
    }

    public JapaneseAnalyzerPopulatorOnly(JapaneseLatticePopulatorResources japaneseLatticePopulatorResources)
        : base(japaneseLatticePopulatorResources)
    {
    }

    // Finds a path through the lattice or returns an empty list.
    // Prefers longer nodes.
    public override List<JapaneseNodePopulatorOnly> FindBestPath(JapaneseLatticePopulatorOnly lattice) =>
        TextLatticeViterbiDecoder<JapaneseNodePopulatorOnly>.Decode(lattice, default(MinusOneScorer));

    // C++ `[](const NodeT&, const NodeT&) { return -1; }`.
    private readonly struct MinusOneScorer : ITextLatticeScorer<JapaneseNodePopulatorOnly>
    {
        public float Score(JapaneseNodePopulatorOnly lnode, JapaneseNodePopulatorOnly rnode) => -1;
    }
}
