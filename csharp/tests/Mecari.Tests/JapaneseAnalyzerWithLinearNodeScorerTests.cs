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


// C# port of mecari/japanese_analyzer_with_linear_node_scorer_test.cc.

using Mecari.Deps.Abseil;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.Tests.Testing;
using Google.FlatBuffers;
using Subako.Nlp.StructuredPerceptron;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;

namespace Mecari.Tests;

public class JapaneseAnalyzerWithLinearNodeScorerTest
{
    [Fact]
    public void PopulateScoreTest()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        Assert.Equal(0u, featureIndexer.Id("a"u8));
        Assert.Equal(1u, featureIndexer.Id("b"u8));
        Assert.Equal(2u, featureIndexer.Id("c"u8));

        DenseFloatFeatureVector w = featureIndexer.MutableWeightVector;
        Assert.Equal(3, w.Count);
        w[0] = 1.0f;
        w[1] = 2.0f;
        w[2] = 3.0f;

        var builder = new JapaneseDictionaryBuilder();
        builder.Add("a", "あ");
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> dicDataOffset = builder.Build(fbb);
        fbb.Finish(dicDataOffset.Value);

        HamlexJapaneseLexicon lexicon = HamlexJapaneseLexicon.From(fbb.SizedByteArray());
        var mockFe = new MockFeatureExtractor(featureIndexer);
        var analyzer =
            new JapaneseAnalyzerWithLinearNodeScorer<JapaneseLatticeMecari, JapaneseNodeMecari,
                                                     JapaneseSubNodeWithAccentLabel>(
                new JapaneseLatticePopulatorResources(lexicon, null, null, null, null, PronType.Prons), mockFe);

        var lattice = new JapaneseLatticeMecari();

        Assert.Throws<StatusException>(() => analyzer.PopulateFeatureVector(null));
        Assert.Throws<StatusException>(() => analyzer.PopulateScore(null));
        Assert.Throws<StatusException>(() => analyzer.PopulateFeatureVector(lattice));
        Assert.Throws<StatusException>(() => analyzer.PopulateScore(lattice));

        lattice.SetText("abcd");
        lattice.Insert(0, 1);
        lattice.Insert(1, 2);
        lattice.Insert(2, 3);
        lattice.Insert(0, 2);
        lattice.Insert(1, 3);
        lattice.Insert(0, 3);
        lattice.Insert(3, 4);  // Unambiguous span.

        mockFe.UseConcretePopulateFeatureVector = true;

        analyzer.PopulateFeatureVector(lattice);
        analyzer.PopulateScore(lattice);
        Assert.Equal(6, mockFe.PopulateFeatureVectorCalls);

        Assert.Equal(0.0f, lattice.BosNode.Score);
        Assert.Equal(0.0f, lattice.EosNode.Score);

        foreach (JapaneseNodeMecari node in lattice.EachBeginNodeIn(0, 3))
        {
            float expected = node.End - node.Begin;
            Assert.True(Math.Abs(expected - node.Score) <= 0.0001, $"{expected} vs {node.Score}");
        }

        // This node is unambiguous, so its score should be 0.
        Assert.Equal(0, lattice.BeginNodes(3)[0].Score);
    }
}
