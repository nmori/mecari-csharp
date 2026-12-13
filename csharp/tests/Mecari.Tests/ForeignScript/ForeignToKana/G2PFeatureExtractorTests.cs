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

// C# port of mecari/foreign_script/foreign_to_kana/g2p_feature_extractor_test.cc.

using System.Text;
using Mecari.ForeignScript.ForeignToKana;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

public sealed class G2PFeatureExtractorTest
{
    private static MutableFeatureIndexer NewIndexer() =>
        new(global::subako_nlp.FeatureIndexerHashFunction.FARMHASH32);

    private static List<ReadOnlyMemory<byte>> Clusters(params string[] clusters) =>
        [.. clusters.Select(c => (ReadOnlyMemory<byte>)Encoding.UTF8.GetBytes(c))];

    private static G2PLattice BuildSimpleLattice(string[] clusters, string romaji)
    {
        var lattice = new G2PLattice();
        lattice.SetText(Encoding.UTF8.GetBytes(string.Concat(clusters)), copyText: true);
        // Single node covering the entire surface.
        G2PNode node = lattice.Insert(0, lattice.Text.Size);
        node.SetRomaji(romaji);
        return lattice;
    }

    [Fact]
    public void PopulatesFeaturesForSingleNode()
    {
        MutableFeatureIndexer fi = NewIndexer();
        var extractor = new G2PFeatureExtractor();

        string[] clusters = ["w", "o", "r", "l", "d"];
        G2PLattice lattice = BuildSimpleLattice(clusters, "wa-rudo");
        lattice.AllocateFeatureVectors();
        extractor.PopulateFeatures(Clusters(clusters), fi, lattice);

        // The single node should have a non-empty feature vector.
        int numNodes = 0;
        foreach (G2PNode node in lattice.EachBeginNode())
        {
            ++numNodes;
            Assert.False(node.FeatureVector!.IsEmpty);
        }
        Assert.Equal(1, numNodes);
    }

    [Fact]
    public void ContainsGraphemeMoraFeature()
    {
        MutableFeatureIndexer fi = NewIndexer();
        var extractor = new G2PFeatureExtractor();

        string[] clusters = ["w"];
        G2PLattice lattice = BuildSimpleLattice(clusters, "wa");
        lattice.AllocateFeatureVectors();
        extractor.PopulateFeatures(Clusters(clusters), fi, lattice);

        // Features are hashed so we can't check names directly, but we can verify
        // that the same feature string maps to the same index on repeated calls.
        uint id1 = fi.Id("G(0,0)=[w|wa]"u8);
        bool found = false;
        foreach (G2PNode node in lattice.EachBeginNode())
        {
            foreach (IndexedFloatFeature f in node.FeatureVector!)
            {
                if (f.Index == id1)
                {
                    found = true;
                    break;
                }
            }
        }
        Assert.True(found, "Expected G(0,0) feature to be present");
    }

    [Fact]
    public void TestPositionalGraphemeAndPhonologicalClassFeatures()
    {
        MutableFeatureIndexer fi = NewIndexer();
        var extractor = new G2PFeatureExtractor();

        string[] clusters = ["c", "n", "n", "n", "e", "w", "s"];
        var lattice = new G2PLattice();
        lattice.SetText(Encoding.UTF8.GetBytes(string.Concat(clusters)), copyText: true);

        // Insert a node for the third "n" (from index 2 to 3) with romaji "enu".
        G2PNode node = lattice.Insert(2, 3);
        node.SetRomaji("enu");

        lattice.AllocateFeatureVectors(debug: true);
        extractor.PopulateFeatures(Clusters(clusters), fi, lattice, debug: true, includeAllInDebug: true);

        var features = new Dictionary<string, string>();
        foreach (DebugFeature f in node.DebugFeatureVector!)
        {
            string key = Encoding.UTF8.GetString(f.Key);
            int eq = key.IndexOf('=');
            if (eq < 0) continue;
            features[key[..eq]] = key[(eq + 1)..];
        }

        string Get(string name) => features.GetValueOrDefault(name, "");

        Assert.Equal("[n|enu]", Get("G(0,0)"));
        Assert.Equal("[n|enu]n", Get("G(0,1)"));
        Assert.Equal("[n|enu]C", Get("C(0,1)"));
        Assert.Equal("n[n|enu]ne", Get("G(-1,2)"));
        Assert.Equal("C[n|enu]CV", Get("C(-1,2)"));
        Assert.Equal("cn[n|enu]n", Get("G(-2,1)"));
        Assert.Equal("cn[n|enu]", Get("^G(-2,0)"));
        Assert.Equal("CC[n|enu]C", Get("^C(-2,1)"));
        Assert.Equal("CC[n|enu]CV", Get("C(-2,2)"));
        Assert.Equal("[n|enu]news", Get("G(0,4)$"));
        Assert.Equal("[n|enu]CVCC", Get("C(0,4)$"));
        Assert.Equal("C/n|enu", Get("C(-2)"));
        Assert.Equal("e/n|enu", Get("G(2)"));
    }

    [Fact]
    public void EmptyClusterListProducesNoFeatures()
    {
        MutableFeatureIndexer fi = NewIndexer();
        var extractor = new G2PFeatureExtractor();

        var lattice = new G2PLattice();
        lattice.SetText("");
        // No nodes — PopulateFeatures should be a no-op.
        extractor.PopulateFeatures(Clusters(), fi, lattice);
        // No assertion needed — just verify no crash.
    }
}
