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


// C# port of mecari/pitch_accent/japanese_analyzer_with_linear_accent_scorer_test.cc.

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

public class PredictEachAccentWithMarkovTest
{
    // Exposes the protected PredictEachAccentWithMarkov for testing.
    private sealed class TestableLinearAccentScorer(JapaneseLatticePopulatorResources resources,
                                                    JapaneseAccentFeatureExtractor extractor)
        : JapaneseAnalyzerWithLinearAccentScorer(resources, extractor)
    {
        public void CallPredictEachAccentWithMarkov(Lattice lattice, List<Node> nodes,
                                                    bool useOracleConstraints = true) =>
            PredictEachAccentWithMarkov(lattice, nodes, useOracleConstraints, applyMarginBonus: false,
                                        marginBonus: 0.0f);
    }

    // Allocates an AccentLabel with `2*(num_moras+1)` feature vectors, all
    // allowed (non-null sentinel).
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

    // Appends a subnode with the given accent label to the node.
    private static void AppendLabeledSubNode(Node node, AccentLabel label, string pron = "") =>
        node.SubNodes.Add() = new SubNode(Encoding.UTF8.GetBytes(pron), [], label);

    // Appends a subnode without an accent label (AccentLabel == null), as
    // would happen for silence / punctuation tokens.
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

    private static TestableLinearAccentScorer MakeScorer(BaseFeatureIndexer featureIndexer,
                                                         Fbs.JapaneseAccentFeatureExtractorConfig? config = null)
    {
        var extractor = new JapaneseAccentFeatureExtractor(featureIndexer, config, suffixWordVerbalizer: null);
        return new TestableLinearAccentScorer(new JapaneseLatticePopulatorResources(), extractor);
    }

    private static Node NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));

    // Tests that PredictEachAccentWithMarkov correctly assigns predicted accents
    // to labeled subnodes when the last subnode of the last node has no
    // accent_label (i.e., is a silence/punctuation subnode).
    //
    // Regression test for the Viterbi backtrace in PredictEachAccentWithMarkov:
    // the reverse iterator used during backtrace must skip subnodes without
    // accent_label. If it mis-steps, it would either crash (by calling
    // SetPredictedAccent on a null AccentLabel) or assign accents to the wrong
    // subnode.
    [Fact]
    public void TrailingUnlabeledSubnodeIsSkipped()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        TestableLinearAccentScorer scorer = MakeScorer(featureIndexer);

        var lattice = new Lattice();
        lattice.SetText("AB");

        // node0: one labeled subnode (1 mora)
        // node1: one labeled subnode (1 mora) followed by one unlabeled subnode
        AccentLabel label0 = new(), label1 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);

        Node node0 = NewNode("A"), node1 = NewNode("B");
        AppendLabeledSubNode(node0, label0);
        AppendLabeledSubNode(node1, label1);
        AppendUnlabeledSubNode(node1);  // trailing silence: must not be touched

        List<Node> nodes = [node0, node1];

        // This must not crash (which would happen if the backtrace walked into the
        // unlabeled subnode and called SetPredictedAccent() on null).
        scorer.CallPredictEachAccentWithMarkov(lattice, nodes);

        // Both labeled subnodes must have a predicted accent assigned.
        Assert.True(label0.HasPredictedAccent);
        Assert.True(label1.HasPredictedAccent);

        // The unlabeled subnode must remain untouched.
        Assert.Null(node1.SubNodes[1].AccentLabel);
    }

    // Tests that backtrace works correctly when the first subnode of a middle
    // node lacks an accent_label (e.g., a leading silence before a content word).
    // The trellis is built only over labeled subnodes; the reverse iterator during
    // backtrace must skip the same unlabeled subnodes.
    [Fact]
    public void LeadingUnlabeledSubnodeInMiddleNodeIsSkipped()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        TestableLinearAccentScorer scorer = MakeScorer(featureIndexer);

        var lattice = new Lattice();
        lattice.SetText("ABC");

        // node0: labeled subnode
        // node1: unlabeled subnode, then labeled subnode
        // node2: labeled subnode
        AccentLabel label0 = new(), label1 = new(), label2 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);
        SetupAccentLabel(label2, numMoras: 1, lattice);

        Node node0 = NewNode("A"), node1 = NewNode("B"), node2 = NewNode("C");
        AppendLabeledSubNode(node0, label0);
        AppendUnlabeledSubNode(node1);  // leading silence in a middle node
        AppendLabeledSubNode(node1, label1);
        AppendLabeledSubNode(node2, label2);

        List<Node> nodes = [node0, node1, node2];

        scorer.CallPredictEachAccentWithMarkov(lattice, nodes);

        // All three labeled subnodes must have a predicted accent assigned.
        Assert.True(label0.HasPredictedAccent);
        Assert.True(label1.HasPredictedAccent);
        Assert.True(label2.HasPredictedAccent);

        // The unlabeled subnode must remain untouched.
        Assert.Null(node1.SubNodes[0].AccentLabel);
    }

    // Tests that in debug mode (lattice.IsDebug == true), emission debug
    // feature scores are populated on subnodes.
    [Fact]
    public void DebugFeatureScoresPopulatedInDebug()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        uint featId = featureIndexer.Id("AL:^0:S:A"u8);
        featureIndexer.MutableWeightVector[(int)featId] = 2.5f;

        Fbs.JapaneseAccentFeatureExtractorConfig config = MakeFeatureExtractorConfig(version: 2);
        TestableLinearAccentScorer scorer = MakeScorer(featureIndexer, config);

        var lattice = new Lattice(debug: true);
        lattice.SetText("A");

        AccentLabel label0 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SubNodeLinearAccentLabelDebug debug = label0.AllocateDebug();
        while (debug.DebugFeatureVectors.Count < label0.FeatureVectorsSize) debug.DebugFeatureVectors.Add([]);
        debug.DebugFeatureVectors[1].Add(new DebugFeature
        {
            Key = "AL:^0:S:A"u8.ToArray(), Value = 1.0f, Index = featId, Score = 0.0f,
        });

        Node node0 = NewNode("A");
        AppendLabeledSubNode(node0, label0, "ア");

        List<Node> nodes = [node0];

        scorer.CallPredictEachAccentWithMarkov(lattice, nodes);

        Assert.Single(label0.DebugFeatureVectors[1]);
        Assert.Equal(2.5f, label0.DebugFeatureVectors[1][0].Score);
    }

    // Tests that for old models prior to version 2 (e.g. version 1 or null
    // config), edge feature calculation is skipped during Viterbi search.
    [Fact]
    public void EdgeFeaturesSkippedForOldModelVersion()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        uint edgeId = featureIndexer.Id(":state:^0:0"u8);
        featureIndexer.MutableWeightVector[(int)edgeId] = 2.5f;

        Fbs.JapaneseAccentFeatureExtractorConfig config = MakeFeatureExtractorConfig(version: 1);
        TestableLinearAccentScorer scorer = MakeScorer(featureIndexer, config);

        var lattice = new Lattice(debug: true);
        lattice.SetText("AB");

        AccentLabel label0 = new(), label1 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);

        Node node0 = NewNode("A"), node1 = NewNode("B");
        AppendLabeledSubNode(node0, label0, "ア");
        AppendLabeledSubNode(node1, label1, "イ");

        List<Node> nodes = [node0, node1];

        scorer.CallPredictEachAccentWithMarkov(lattice, nodes);

        Assert.True(label0.HasPredictedAccent);
        Assert.True(label1.HasPredictedAccent);
        // Edge weight (2.5f) is ignored in model version 1, so cumulative score is 0.
        Assert.Equal(0.0f, label1.Score);
    }

    [Fact]
    public void RespectsOracleAccentConstraints()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        // Give ^1 (state 3) a higher emission score on node0, and >1 (state 2,
        // only reachable from ^0, state 1) a high emission score on node1.
        uint em0Id = featureIndexer.Id("AL:^1:S:A"u8);
        featureIndexer.MutableWeightVector[(int)em0Id] = 5.0f;
        uint edgeAfterId = featureIndexer.Id(Encoding.UTF8.GetBytes("3:" + JapaneseAccentState.AfterDownPitch().Id));
        featureIndexer.MutableWeightVector[(int)edgeAfterId] = 2.0f;

        Fbs.JapaneseAccentFeatureExtractorConfig config = MakeFeatureExtractorConfig(version: 2);
        TestableLinearAccentScorer scorer = MakeScorer(featureIndexer, config);

        var lattice = new Lattice();
        lattice.SetText("AB");

        AccentLabel label0 = new(), label1 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);

        IndexedFloatFeature[] f0 = [new IndexedFloatFeature(em0Id, 1.0f)];
        label0.SetFeatureVector(3, f0);

        // Constrain node0 to ^0 (begin_group=true, type=0) and node1 to >1
        // (begin_group=false, type=1).
        label0.SetOracleAccent(beginGroup: true, type: 0);
        label1.SetOracleAccent(beginGroup: false, type: 1);

        Node node0 = NewNode("A"), node1 = NewNode("B");
        AppendLabeledSubNode(node0, label0, "ア");
        AppendLabeledSubNode(node1, label1, "イ");

        List<Node> nodes = [node0, node1];
        scorer.CallPredictEachAccentWithMarkov(lattice, nodes);

        Assert.True(label0.PredictedBeginGroup);
        Assert.Equal(0, label0.PredictedType);
        Assert.False(label1.PredictedBeginGroup);
        Assert.Equal(1, label1.PredictedType);
        Assert.Equal(new JapaneseAccentLabel(PhraseStart: true, Type: 0), node0.SubNodes[0].Accent);
        Assert.Equal(new JapaneseAccentLabel(PhraseStart: false, Type: 1), node1.SubNodes[0].Accent);
    }

    [Fact]
    public void RecoversFromInvalidOracleSequenceAndUpdatesAccent()
    {
        var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        // Prefer ^1 (state 3) on node1 when recovering from unreachable >1 after ^1.
        uint edgeToStart1Id = featureIndexer.Id("3:3"u8);
        featureIndexer.MutableWeightVector[(int)edgeToStart1Id] = 4.0f;

        Fbs.JapaneseAccentFeatureExtractorConfig config = MakeFeatureExtractorConfig(version: 2);
        TestableLinearAccentScorer scorer = MakeScorer(featureIndexer, config);

        var lattice = new Lattice();
        lattice.SetText("AB");

        AccentLabel label0 = new(), label1 = new();
        SetupAccentLabel(label0, numMoras: 1, lattice);
        SetupAccentLabel(label1, numMoras: 1, lattice);

        // Set an invalid oracle sequence: ^1 followed by >1 (cannot have a second
        // down-pitch in the same accent phrase).
        label0.SetOracleAccent(beginGroup: true, type: 1);
        label1.SetOracleAccent(beginGroup: false, type: 1);

        Node node0 = NewNode("A"), node1 = NewNode("B");
        AppendLabeledSubNode(node0, label0, "ア");
        AppendLabeledSubNode(node1, label1, "イ");

        List<Node> nodes = [node0, node1];
        scorer.CallPredictEachAccentWithMarkov(lattice, nodes);

        Assert.Equal(new JapaneseAccentLabel(PhraseStart: true, Type: 1), node0.SubNodes[0].Accent);
        // >1 is unreachable from ^1, so PredictEachAccentWithMarkov recovers to ^1,
        // and Accent reflects the valid predicted accent.
        Assert.Equal(new JapaneseAccentLabel(PhraseStart: true, Type: 1), node1.SubNodes[0].Accent);
    }
}
