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

// C# port of mecari/pitch_accent/accent_trellis_viz_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;
using Fbs = global::mecari;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using Lattice = Mecari.JapaneseLatticeMecari;
using Node = Mecari.JapaneseNodeMecari;
using SubNode = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.Tests.PitchAccent;

public class AccentTrellisToVizJsonTest
{
    private static void SetupAccentLabel(AccentLabel label, int numMoras, Lattice lattice)
    {
        List<ArraySegment<IndexedFloatFeature>> fvs = label.MutableFeatureVectors;
        fvs.Clear();
        for (int i = 0; i < 2 * (numMoras + 1); ++i) fvs.Add(AccentLabelSentinels.AllowedSentinelSpan());
        if (lattice.IsDebug)
        {
            SubNodeLinearAccentLabelDebug debug = label.AllocateDebug();
            debug.DebugFeatureVectors.Clear();
            for (int i = 0; i < 2 * (numMoras + 1); ++i) debug.DebugFeatureVectors.Add([]);
        }
    }

    private static void AppendUnlabeledSubNode(Node node, string pron = "") =>
        node.SubNodes.Add() = new SubNode(Encoding.UTF8.GetBytes(pron), [], subnodeAccentLabel: null);

    private static Fbs.JapaneseAccentFeatureExtractorConfig MakeFeatureExtractorConfig(
        uint version = JapaneseAccentFeatureExtractor.LatestVersion)
    {
        var fbb = new FlatBufferBuilder(64);
        fbb.Finish(Fbs.JapaneseAccentFeatureExtractorConfig.CreateJapaneseAccentFeatureExtractorConfig(fbb, version)
                       .Value);
        return Fbs.JapaneseAccentFeatureExtractorConfig.GetRootAsJapaneseAccentFeatureExtractorConfig(
            new ByteBuffer(fbb.SizedByteArray()));
    }

    private static Node NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));

    [Fact]
    public void ReturnsEmptyWhenNoLabeledSubnodes()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var extractor = new JapaneseAccentFeatureExtractor(featureIndexer, config: null, suffixWordVerbalizer: null);

        Node node0 = NewNode("、");
        AppendUnlabeledSubNode(node0, "pau");
        List<Node> nodes = [node0];

        Assert.Equal("", AccentTrellisViz.AccentTrellisToVizJson(nodes, extractor));
    }

    [Fact]
    public void RendersColumnsNodesEdgesTooltipsAndSelectedPath()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        uint edgeId = featureIndexer.Id("^1:0"u8);
        featureIndexer.MutableWeightVector[(int)edgeId] = 2.5f;
        uint emId = featureIndexer.Id("AL:^1:S:東京"u8);
        featureIndexer.MutableWeightVector[(int)emId] = 3.0f;

        Fbs.JapaneseAccentFeatureExtractorConfig config = MakeFeatureExtractorConfig(version: 2);
        var extractor = new JapaneseAccentFeatureExtractor(featureIndexer, config, suffixWordVerbalizer: null);

        var lattice = new Lattice(debug: true);
        lattice.SetText("東京、都");

        AccentLabel label0 = new(), label1 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);

        // Set emission feature for ^1 (index 3) on label0.
        IndexedFloatFeature[] f0 = [new IndexedFloatFeature(emId, 1.0f)];
        label0.SetFeatureVector(3, f0);
        label0.MutableDebug!.DebugFeatureVectors[3].Add(
            new DebugFeature { Key = "AL:^1:S:東京"u8.ToArray(), Value = 1.0f, Index = emId, Score = 0.0f });

        Node node0 = NewNode("東京"), nodePau = NewNode("、"), node1 = NewNode("都");
        node0.SubNodes.Add() = new SubNode("ア"u8.ToArray(), [0], label0);
        AppendUnlabeledSubNode(nodePau, "pau");
        node1.SubNodes.Add() = new SubNode("イ"u8.ToArray(), [1], label1);

        List<Node> nodes = [node0, nodePau, node1];

        string json = AccentTrellisViz.AccentTrellisToVizJson(nodes, extractor);
        Assert.NotEmpty(json);

        // Column headers for the two labeled subnodes ("東京_0" = 4 code points,
        // "都_1" = 3 code points), skipping the unlabeled pause node.
        Assert.Contains("\"text\":\"東京_0都_1\"", json);
        Assert.Contains("\"begin\":0,\"end\":4", json);
        Assert.Contains("\"begin\":4,\"end\":7", json);

        // Candidate node labels and emission feature tooltip.
        Assert.Contains("^ア! (^1)\\n3.00", json);
        Assert.Contains("3.00\\tAL:^1:S:東京\\t1\\t", json);
        Assert.Contains("\"cssClasses\":[\"selected\"]", json);

        // Edge transition labels and tooltips.
        Assert.Contains("edge transition [state", json);
    }

    [Fact]
    public void RespectsOracleAccentConstraintsAndMarksOtherStatesDisallowed()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        // Give ^1 (index 3) a higher emission score on label0 than ^0 (index 1).
        uint emId = featureIndexer.Id("AL:^1:S:東京"u8);
        featureIndexer.MutableWeightVector[(int)emId] = 10.0f;

        Fbs.JapaneseAccentFeatureExtractorConfig config = MakeFeatureExtractorConfig(version: 2);
        var extractor = new JapaneseAccentFeatureExtractor(featureIndexer, config, suffixWordVerbalizer: null);

        var lattice = new Lattice(debug: true);
        lattice.SetText("東京都");

        AccentLabel label0 = new(), label1 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);

        IndexedFloatFeature[] f0 = [new IndexedFloatFeature(emId, 1.0f)];
        label0.SetFeatureVector(3, f0);

        // Constrain label0 to ^0 (begin_group=true, type=0) via markup.
        label0.SetOracleAccent(beginGroup: true, type: 0);

        Node node0 = NewNode("東京"), node1 = NewNode("都");
        node0.SubNodes.Add() = new SubNode("ア"u8.ToArray(), [], label0);
        node1.SubNodes.Add() = new SubNode("イ"u8.ToArray(), [], label1);

        List<Node> nodes = [node0, node1];
        string json = AccentTrellisViz.AccentTrellisToVizJson(nodes, extractor);

        // ^0 in column 0 is selected despite ^1 having a higher emission score
        // (10.0), and ^1 is marked disallowed.
        Assert.Contains(
            "\"label\":\"^ア (^0)\\n0.00\",\"tooltip\":\"ア [state 1 (^0)]" +
            "\\nemission: 0.00\\ncumulative: 0.00\\noracle: ^0\"," +
            "\"cssClasses\":[\"selected\"]",
            json);
        Assert.Contains(
            "\"label\":\"^ア! (^1)\\n10.00\",\"tooltip\":\"ア [state 3 (^1)]" +
            "\\nemission: 10.00\\ncumulative: 10.00\\noracle: ^0\"," +
            "\"cssClasses\":[\"disallowed\"]",
            json);
    }
}
