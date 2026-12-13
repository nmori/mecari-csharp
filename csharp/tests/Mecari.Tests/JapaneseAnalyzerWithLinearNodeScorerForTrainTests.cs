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


// C# port of mecari/japanese_analyzer_with_linear_node_scorer_for_train_test.cc.

using Analyzer = Mecari.JapaneseAnalyzerWithLinearNodeScorerForTrain<Mecari.JapaneseLatticeMecari,
                                                                     Mecari.JapaneseNodeMecari,
                                                                     Mecari.JapaneseSubNodeWithAccentLabel>;
using Lattice = Mecari.JapaneseLatticeMecari;
using Node = Mecari.JapaneseNodeMecari;

namespace Mecari.Tests;

public class JapaneseAnalyzerWithLinearNodeScorerForTrain
{
    [Fact]
    public void MaybeAddPartialAttributeTest()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");

        var node = new Node?[8];
        node[0] = lattice.Insert(0, 1);
        node[1] = lattice.Insert(1, 2);
        node[2] = lattice.Insert(2, 3);

        void Clear()
        {
            foreach (Node n in lattice.EachBeginNode()) n.RemoveAttribute(JapaneseNodeAttribute.PartialNode);
        }

        {
            Analyzer.MaybeAddPartialAttribute(lattice, Span.Build(0, 0, 3));
            Assert.False(node[0]!.HasAttribute(JapaneseNodeAttribute.PartialNode));
            Clear();
        }

        {
            node[3] = lattice.Insert(2, 3);
            Analyzer.MaybeAddPartialAttribute(lattice, Span.Build(0, 0, 3));
            Assert.False(node[0]!.HasAttribute(JapaneseNodeAttribute.PartialNode));
            Clear();
        }

        {
            node[3]!.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            Analyzer.MaybeAddPartialAttribute(lattice, Span.Build(0, 0, 3));
            Assert.False(node[0]!.HasAttribute(JapaneseNodeAttribute.PartialNode));
            Clear();
        }

        {
            node[0]!.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            node[1]!.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            node[2]!.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            node[4] = lattice.Insert(0, 3);
            Analyzer.MaybeAddPartialAttribute(lattice, Span.Build(0, 0, 3));
            Assert.False(node[0]!.HasAttribute(JapaneseNodeAttribute.PartialNode));
            Clear();
        }
    }
}
