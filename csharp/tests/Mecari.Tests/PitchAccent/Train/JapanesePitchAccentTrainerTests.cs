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

// C# port of mecari/pitch_accent/train/japanese_pitch_accent_trainer_test.cc.
//
// The C++ tests call the analyzer's `PredictEachAccent`; in C# that is the
// public `PredictEachAccent` of its accent scorer component
// (`AccentScorerForTrain`).

using System.Text;
using Google.FlatBuffers;
using Mecari.PitchAccent;
using Mecari.PitchAccent.Train;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Fbs = global::mecari;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FE = Mecari.PitchAccent.JapaneseAccentFeatureExtractor;
using Lattice = Mecari.JapaneseLatticeMecari;
using Node = Mecari.JapaneseNodeMecari;
using SubNode = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.Tests.PitchAccent.Train;

public class JapanesePitchAccentTrainerTest
{
    private readonly MutableFeatureIndexer _indexer;
    private readonly JapaneseAccentFeatureExtractor _featureExtractor;
    private readonly JapaneseAnalyzerWithLinearAccentScorerForTrain _analyzer;

    public JapanesePitchAccentTrainerTest()
    {
        var fbb = new FlatBufferBuilder(64);
        fbb.Finish(Fbs.JapaneseAccentFeatureExtractorConfig.CreateJapaneseAccentFeatureExtractorConfig(
                       fbb, FE.LatestVersion).Value);
        Fbs.JapaneseAccentFeatureExtractorConfig config =
            Fbs.JapaneseAccentFeatureExtractorConfig.GetRootAsJapaneseAccentFeatureExtractorConfig(
                new ByteBuffer(fbb.SizedByteArray()));
        _indexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        _featureExtractor = new JapaneseAccentFeatureExtractor(_indexer, config, suffixWordVerbalizer: null);
        _analyzer = new JapaneseAnalyzerWithLinearAccentScorerForTrain(new JapaneseLatticePopulatorResources(),
                                                                       _featureExtractor);
    }

    private void PredictEachAccent(Lattice lattice, List<Node> nodes) =>
        _analyzer.AccentScorerForTrain.PredictEachAccent(lattice, nodes, diagnostics: null);

    // Gives a subnode a fresh AccentLabel with `numLabels` allowed
    // (sentinel-backed, empty) feature vector slots and sets the oracle accent
    // to `(oraclePhraseStart, oracleType)`.
    private static void GiveSubnodeAccentLabel(ref SubNode subnode, int numLabels, bool oraclePhraseStart = true,
                                               int oracleType = 0)
    {
        var al = new AccentLabel();
        List<ArraySegment<IndexedFloatFeature>> fvs = al.MutableFeatureVectors;
        fvs.Clear();
        for (int i = 0; i < numLabels; ++i) fvs.Add(AccentLabelSentinels.AllowedSentinelSpan());
        al.SetOracleAccent(oraclePhraseStart, oracleType);
        subnode.AccentLabel = al;
    }

    private static Node InsertNode(Lattice lattice, int begin, int end, params string[] prons)
    {
        Node node = lattice.Insert(begin, end);
        node.SetProns(prons);
        return node;
    }

    private static string EdgeFeature0(SubNodesIterator<SubNode> from, JapaneseAccentState fromState,
                                       SubNodesIterator<SubNode> to, JapaneseAccentState toState)
    {
        var ef = new List<byte[]>();
        FE.ExtractEdgeFeatures(from, fromState, to, toState, ef);
        return Encoding.UTF8.GetString(ef[0]);
    }

    private static SubNodesIterator<SubNode> Advance(SubNodesIterator<SubNode> it, int n)
    {
        for (int i = 0; i < n; ++i) it.Increment();
        return it;
    }

    [Fact]
    public void NullsBetweenLabeledSubnodes_NullSubnodesUntouched()
    {
        _analyzer.ConfigureForTest();

        var lattice = new Lattice();
        lattice.SetText("てすと");

        // Node 0: subnode[0] = no label (null), subnode[1] = labeled.
        Node node0 = InsertNode(lattice, 0, 3, "て", "す");
        GiveSubnodeAccentLabel(ref node0.SubNodes[1], numLabels: 4);

        // Node 1: subnode[0] = no label (null), subnode[1] = labeled.
        Node node1 = InsertNode(lattice, 0, 3, "と", "sil-s");
        GiveSubnodeAccentLabel(ref node1.SubNodes[1], numLabels: 4);

        List<Node> nodes = [node0, node1];
        PredictEachAccent(lattice, nodes);

        // Null subnodes (no accent_label) must remain untouched.
        Assert.Null(node0.SubNodes[0].AccentLabel);
        Assert.Null(node1.SubNodes[0].AccentLabel);

        // Labeled subnodes must receive a predicted accent.
        Assert.NotNull(node0.SubNodes[1].AccentLabel);
        Assert.True(node0.SubNodes[1].AccentLabel!.HasPredictedAccent);
        Assert.NotNull(node1.SubNodes[1].AccentLabel);
        Assert.True(node1.SubNodes[1].AccentLabel!.HasPredictedAccent);
    }

    // Verifies that when two labeled subnodes are directly adjacent (no null
    // subnodes between them), exactly the a→b edge feature is indexed.
    [Fact]
    public void AdjacentLabeledSubnodes_EdgeFeaturesIndexed()
    {
        _analyzer.ConfigureForTest();

        var lattice = new Lattice();
        lattice.SetText("あい");

        Node nodeA = InsertNode(lattice, 0, 1, "あ");
        GiveSubnodeAccentLabel(ref nodeA.SubNodes[0], numLabels: 4, oraclePhraseStart: true, oracleType: 0);
        Node nodeB = InsertNode(lattice, 0, 1, "い");
        GiveSubnodeAccentLabel(ref nodeB.SubNodes[0], numLabels: 4, oraclePhraseStart: false, oracleType: 0);

        List<Node> nodes = [nodeA, nodeB];
        PredictEachAccent(lattice, nodes);

        // Compute the expected a→b edge feature string directly.
        SubNodesRange<SubNode> subnodes = SubNodesIterators.MakeSubNodesRange(nodes);
        SubNodesIterator<SubNode> itA = subnodes.Begin();
        SubNodesIterator<SubNode> itB = Advance(subnodes.Begin(), 1);
        var stateA = new JapaneseAccentState(phraseStart: true, type: 0, isAfterDownPitch: false);
        var stateB = new JapaneseAccentState(phraseStart: false, type: 0, isAfterDownPitch: false);
        string expectedAbFeature = EdgeFeature0(itA, stateA, itB, stateB);

        // MutableFeatureIndexer.Id() inserts unseen features and grows Size, so
        // pre-existing features have IDs < sizeBefore and leave Size unchanged.
        int sizeBefore = _indexer.Size;
        Assert.True(_indexer.Id(Encoding.UTF8.GetBytes(expectedAbFeature)) < sizeBefore,
                    "Expected a→b edge feature to be indexed: " + expectedAbFeature);

        // Non-oracle valid candidate transitions must ALSO be indexed so that
        // the perceptron can penalize false-positive transitions.
        var stateBCand = new JapaneseAccentState(phraseStart: true, type: 0, isAfterDownPitch: false);
        string candidateAbFeature = EdgeFeature0(itA, stateA, itB, stateBCand);
        Assert.True(_indexer.Id(Encoding.UTF8.GetBytes(candidateAbFeature)) < sizeBefore,
                    "Expected non-oracle valid candidate edge feature to be indexed: " + candidateAbFeature);
        Assert.Equal(sizeBefore, _indexer.Size);
    }

    // Verifies that when null subnodes (e.g. a pause) sit between labeled
    // subnodes a and b:
    //   * The direct a→b edge feature is NOT indexed.
    //   * The a→null[0] and null[-1]→b edge features ARE indexed.
    [Fact]
    public void NullsBetweenLabeledSubnodes_AToNullAndNullToBEdgeFeaturesIndexed()
    {
        _analyzer.ConfigureForTest();

        var lattice = new Lattice();
        lattice.SetText("あsilい");

        Node nodeA = InsertNode(lattice, 0, 1, "あ");
        GiveSubnodeAccentLabel(ref nodeA.SubNodes[0], numLabels: 4, oraclePhraseStart: true, oracleType: 0);
        // nodeSil: null subnode — no accent label (simulates a pause).
        Node nodeSil = InsertNode(lattice, 0, 1, "sil");
        Node nodeB = InsertNode(lattice, 0, 1, "い");
        GiveSubnodeAccentLabel(ref nodeB.SubNodes[0], numLabels: 4, oraclePhraseStart: true, oracleType: 0);

        List<Node> nodes = [nodeA, nodeSil, nodeB];
        PredictEachAccent(lattice, nodes);

        SubNodesRange<SubNode> subnodes = SubNodesIterators.MakeSubNodesRange(nodes);
        SubNodesIterator<SubNode> itA = subnodes.Begin();
        SubNodesIterator<SubNode> itSil = Advance(subnodes.Begin(), 1);
        SubNodesIterator<SubNode> itB = Advance(subnodes.Begin(), 2);

        var stateA = new JapaneseAccentState(phraseStart: true, type: 0, isAfterDownPitch: false);
        var stateB = new JapaneseAccentState(phraseStart: true, type: 0, isAfterDownPitch: false);

        string expectedANullFeature = EdgeFeature0(itA, stateA, itSil, JapaneseAccentState.Null());
        string expectedNullBFeature = EdgeFeature0(itSil, JapaneseAccentState.Null(), itB, stateB);
        string directAbFeature = EdgeFeature0(itA, stateA, itB, stateB);

        int sizeBefore = _indexer.Size;
        Assert.True(_indexer.Id(Encoding.UTF8.GetBytes(expectedANullFeature)) < sizeBefore,
                    "Expected a→null edge feature to be indexed: " + expectedANullFeature);
        Assert.True(_indexer.Id(Encoding.UTF8.GetBytes(expectedNullBFeature)) < sizeBefore,
                    "Expected null→b edge feature to be indexed: " + expectedNullBFeature);
        Assert.Equal(sizeBefore, _indexer.Size);

        // The direct a→b feature must NOT have been indexed prior to this lookup.
        Assert.Equal((uint)sizeBefore, _indexer.Id(Encoding.UTF8.GetBytes(directAbFeature)));
    }

    [Fact]
    public void ManyMatchingTransitionsTerminates()
    {
        _analyzer.ConfigureForTrain();

        var lattice = new Lattice();
        lattice.SetText("ながいぶん");

        var nodes = new List<Node>();
        foreach (string pron in new[] { "な", "が", "い", "ぶ", "ん" })
        {
            Node node = InsertNode(lattice, 0, 5, pron);
            // Oracle = (phrase_start=true, type=0) for all.
            GiveSubnodeAccentLabel(ref node.SubNodes[0], numLabels: 4, oraclePhraseStart: true, oracleType: 0);
            nodes.Add(node);
        }

        // Must terminate.
        PredictEachAccent(lattice, nodes);

        foreach (Node node in nodes)
        {
            Assert.NotNull(node.SubNodes[0].AccentLabel);
            Assert.True(node.SubNodes[0].AccentLabel!.HasPredictedAccent,
                        "Each subnode must have a predicted accent");
        }
    }

    [Fact]
    public void AllSubnodesLabelled_AllGetPredictions()
    {
        _analyzer.ConfigureForTest();

        var lattice = new Lattice();
        lattice.SetText("あいう");

        var nodes = new List<Node>();
        foreach (string pron in new[] { "あ", "い", "う" })
        {
            Node node = InsertNode(lattice, 0, 3, pron);
            GiveSubnodeAccentLabel(ref node.SubNodes[0], numLabels: 4);
            nodes.Add(node);
        }

        PredictEachAccent(lattice, nodes);

        foreach (Node node in nodes)
        {
            Assert.NotNull(node.SubNodes[0].AccentLabel);
            Assert.True(node.SubNodes[0].AccentLabel!.HasPredictedAccent);
        }
    }

    private static Node InsertWithOracle(Lattice lattice, int begin, int end, string pron, bool beginGroup,
                                         byte type)
    {
        Node node = InsertNode(lattice, begin, end, pron);
        node.SubNodes[0].AllocateAccentLabel(lattice.MutableAllocator().Of<AccentLabel>());
        node.SubNodes[0].SetOracleAccent(beginGroup, type);
        return node;
    }

    [Fact]
    public void DecodeEdgesSkipsUnannotatedSubnodes()
    {
        var lattice = new Lattice();
        lattice.SetText("あいうえおうか");

        // node0 ("あ", code points 0..1): oracle = ^0 (state 1).
        InsertWithOracle(lattice, 0, 1, "あ", beginGroup: true, type: 0);
        // node1 ("い", code points 1..2): oracle = >1 (state 2).
        InsertWithOracle(lattice, 1, 2, "い", beginGroup: false, type: 1);
        // node2 ("う", code points 2..3): unannotated (no oracle accent).
        InsertNode(lattice, 2, 3, "う");
        // node3 ("え", code points 3..4): oracle = >0 (state depends on whether
        // a down-pitch occurred earlier in the phrase, which is unknown after
        // node2).
        InsertWithOracle(lattice, 3, 4, "え", beginGroup: false, type: 0);
        // node4 ("おう", code points 4..6): oracle = ^2 (state 5; starts a new
        // phrase, resetting down-pitch tracking to known).
        InsertWithOracle(lattice, 4, 6, "おう", beginGroup: true, type: 2);
        // node5 ("か", code points 6..7): oracle = >0 after ^2 (AfterDownPitch).
        InsertWithOracle(lattice, 6, 7, "か", beginGroup: false, type: 0);

        var instance = new AccentStructuredLearningInstance(isTest: false, _analyzer, lattice, shardId: 0);
        instance.ThreadSafeInit();
        _indexer.MutableWeightVector.Resize(_indexer.Size, 0.0f);

        InstanceInterface.Result result = instance.Decode(_indexer.MutableWeightVector);
        Assert.True(result.Loss > 0.0f);

        // Edge features for oracle transitions node0(^0, sid=1) -> node1(>1,
        // sid=2) and node4(^2, sid=5) -> node5(>0 after down-pitch) must have
        // positive (+1) gradient entries, while edges touching node2 or node3
        // are skipped.
        uint oracleEdge01Id = _indexer.Id("1:2"u8);
        uint oracleEdge45Id = _indexer.Id(Encoding.UTF8.GetBytes("5:" + JapaneseAccentState.AfterDownPitch().Id));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, oracleEdge01Id);
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, oracleEdge45Id);
        bool foundOracleEdge01 = false;
        bool foundOracleEdge45 = false;
        foreach (IndexedFloatFeature feat in result.Gradient)
        {
            if (feat.Index == oracleEdge01Id)
            {
                AccentFeatureExtractorTesting.AssertFloatEq(1.0f, feat.Value);
                foundOracleEdge01 = true;
            }
            if (feat.Index == oracleEdge45Id)
            {
                AccentFeatureExtractorTesting.AssertFloatEq(1.0f, feat.Value);
                foundOracleEdge45 = true;
            }
        }
        Assert.True(foundOracleEdge01);
        Assert.True(foundOracleEdge45);
    }

    [Fact]
    public void MultiShardInstanceRepopulateTest()
    {
        var lattice1 = new Lattice();
        lattice1.SetText("あ");
        InsertWithOracle(lattice1, 0, 1, "あ", beginGroup: true, type: 0);

        var lattice2 = new Lattice();
        lattice2.SetText("い");
        InsertWithOracle(lattice2, 0, 1, "い", beginGroup: true, type: 0);

        var inst1 = new AccentStructuredLearningInstance(isTest: false, _analyzer, lattice1, shardId: 0);
        var inst2 = new AccentStructuredLearningInstance(isTest: false, _analyzer, lattice2, shardId: 1);

        Assert.Equal(0, inst1.ShardId);
        Assert.Equal(1, inst2.ShardId);

        inst1.ThreadSafeInit();
        inst2.ThreadSafeInit();

        inst1.PopulateFeatureVectors();
        inst1.SortFeatureVectors();
        inst2.PopulateFeatureVectors();
        inst2.SortFeatureVectors();

        _indexer.MutableWeightVector.Resize(_indexer.Size, 0.0f);
        float loss1 = DecodeLoss(inst1);
        float loss2 = DecodeLoss(inst2);
        Assert.True(loss1 >= 0.0f);
        Assert.True(loss2 >= 0.0f);

        float DecodeLoss(AccentStructuredLearningInstance inst) => inst.Decode(_indexer.MutableWeightVector).Loss;
    }
}
