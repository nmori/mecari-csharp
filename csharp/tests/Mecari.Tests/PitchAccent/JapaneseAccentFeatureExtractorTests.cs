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

// C# port of mecari/pitch_accent/japanese_accent_feature_extractor_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;
using Fbs = global::mecari;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FE = Mecari.PitchAccent.JapaneseAccentFeatureExtractor;
using Node = Mecari.JapaneseNodeMecari;

namespace Mecari.Tests.PitchAccent;

internal static class AccentFeatureExtractorTesting
{
    public static Node NewNode(string surface = "") => new(Encoding.UTF8.GetBytes(surface));

    public static string[] Strings(ReadOnlyMemory<byte>[] values) =>
        [.. values.Select(v => Encoding.UTF8.GetString(v.Span))];

    public static string[] Strings(IEnumerable<byte[]> values) => [.. values.Select(Encoding.UTF8.GetString)];

    // gtest EXPECT_FLOAT_EQ: within 4 ULPs.
    public static void AssertFloatEq(float expected, float actual)
    {
        if (expected == actual) return;
        int a = BitConverter.SingleToInt32Bits(expected);
        int b = BitConverter.SingleToInt32Bits(actual);
        if (a < 0) a = int.MinValue - a;
        if (b < 0) b = int.MinValue - b;
        Assert.True(Math.Abs((long)a - b) <= 4, $"expected {expected:R}, actual {actual:R}");
    }
}

public class GetLeftSurfacesTest
{
    [Fact]
    public void BasicTest()
    {
        List<Node> nodes = [AccentFeatureExtractorTesting.NewNode("A"), AccentFeatureExtractorTesting.NewNode("B"),
                            AccentFeatureExtractorTesting.NewNode("C")];
        Assert.Equal(["", ""], AccentFeatureExtractorTesting.Strings(FE.GetLeftSurfaces(nodes, 0, 2)));
        Assert.Equal(["A", ""], AccentFeatureExtractorTesting.Strings(FE.GetLeftSurfaces(nodes, 1, 2)));
        Assert.Equal(["B", "A"], AccentFeatureExtractorTesting.Strings(FE.GetLeftSurfaces(nodes, 2, 2)));
    }
}

public class GetRightSurfacesTest
{
    [Fact]
    public void BasicTest()
    {
        List<Node> nodes = [AccentFeatureExtractorTesting.NewNode("A"), AccentFeatureExtractorTesting.NewNode("B"),
                            AccentFeatureExtractorTesting.NewNode("C")];
        Assert.Equal(["B", "C"], AccentFeatureExtractorTesting.Strings(FE.GetRightSurfaces(nodes, 0, 2)));
        Assert.Equal(["C", ""], AccentFeatureExtractorTesting.Strings(FE.GetRightSurfaces(nodes, 1, 2)));
        Assert.Equal(["", ""], AccentFeatureExtractorTesting.Strings(FE.GetRightSurfaces(nodes, 2, 2)));
    }
}

public class GetLeftPronsTest
{
    [Fact]
    public void BasicTest()
    {
        Node node0 = AccentFeatureExtractorTesting.NewNode();
        node0.SetProns("a", "b");
        Node node1 = AccentFeatureExtractorTesting.NewNode();
        node1.SetProns("c", "d", "e");
        Node node2 = AccentFeatureExtractorTesting.NewNode();
        node2.SetProns("f");
        List<Node> nodes = [node0, node1, node2];
        Assert.Equal(["sil", "sil"], AccentFeatureExtractorTesting.Strings(FE.GetLeftProns(nodes, 0, 0, 2)));
        Assert.Equal(["b", "a"], AccentFeatureExtractorTesting.Strings(FE.GetLeftProns(nodes, 1, 0, 2)));
        Assert.Equal(["c", "b"], AccentFeatureExtractorTesting.Strings(FE.GetLeftProns(nodes, 1, 1, 2)));
        Assert.Equal(["e", "d"], AccentFeatureExtractorTesting.Strings(FE.GetLeftProns(nodes, 2, 0, 2)));
        Assert.Equal(["e", "d", "c", "b"], AccentFeatureExtractorTesting.Strings(FE.GetLeftProns(nodes, 2, 0, 4)));
    }
}

public class GetRightPronsTest
{
    [Fact]
    public void BasicTest()
    {
        Node node0 = AccentFeatureExtractorTesting.NewNode();
        node0.SetProns("a", "b");
        Node node1 = AccentFeatureExtractorTesting.NewNode();
        node1.SetProns("c", "d", "e");
        Node node2 = AccentFeatureExtractorTesting.NewNode();
        node2.SetProns("f");
        List<Node> nodes = [node0, node1, node2];
        Assert.Equal(["b", "c"], AccentFeatureExtractorTesting.Strings(FE.GetRightProns(nodes, 0, 0, 2)));
        Assert.Equal(["c", "d"], AccentFeatureExtractorTesting.Strings(FE.GetRightProns(nodes, 0, 1, 2)));
        Assert.Equal(["d", "e"], AccentFeatureExtractorTesting.Strings(FE.GetRightProns(nodes, 1, 0, 2)));
        Assert.Equal(["f", "sil"], AccentFeatureExtractorTesting.Strings(FE.GetRightProns(nodes, 1, 2, 2)));
    }
}

public class JapaneseAccentFeatureExtractorTest
{
    [Fact]
    public void ExtractEdgeFeatures()
    {
        Node node0 = AccentFeatureExtractorTesting.NewNode("あ");
        node0.SetPron("あ", 1);

        Node node1 = AccentFeatureExtractorTesting.NewNode("い");
        node1.SetPron("い", 0);

        List<Node> nodes = [node0, node1];
        SubNodesRange<JapaneseSubNodeWithAccentLabel> subnodes = SubNodesIterators.MakeSubNodesRange(nodes);
        SubNodesIterator<JapaneseSubNodeWithAccentLabel> itFrom = subnodes.Begin();
        SubNodesIterator<JapaneseSubNodeWithAccentLabel> itTo = subnodes.Begin();
        itTo.Increment();

        var ef = new List<byte[]>();
        FE.ExtractEdgeFeatures(itFrom, new JapaneseAccentState(1), itTo, new JapaneseAccentState(0), ef);
        Assert.Equal(["1:0", "1/1:1/0", "1/1/1:1/0/0"], AccentFeatureExtractorTesting.Strings(ef));
    }

    [Fact]
    public void ScoreEdgeMatchesUncachedAcrossCachedAndUncachedRegimes()
    {
        static Node MakeNode(string pron, params byte[] lexAccents)
        {
            Node node = AccentFeatureExtractorTesting.NewNode(pron);
            node.SetPron(pron, lexAccents);
            return node;
        }

        // Cover mora counts within and beyond kMaxCachedLexMoras (5) and
        // kMaxCachedMoras (7).
        Node node1m = MakeNode("あ", 0, 1);
        Node node5m = MakeNode("あいうえお", 0, 5);
        Node node6m = MakeNode("あいうえおか", 1, 6);
        Node node8m = MakeNode("あいうえおかきく", 0, 8);

        Node[] subnodeOwners = [node1m, node5m, node6m, node8m];
        JapaneseAccentState[] states =
        [
            new JapaneseAccentState(phraseStart: false, type: 0),
            new JapaneseAccentState(phraseStart: true, type: 1),
            JapaneseAccentState.AfterDownPitch(),
            JapaneseAccentState.Null(),
        ];

        var mutableFi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var ef = new List<byte[]>();
        foreach (Node fromOwner in subnodeOwners)
        {
            foreach (JapaneseAccentState fromState in states)
            {
                foreach (Node toOwner in subnodeOwners)
                {
                    foreach (JapaneseAccentState toState in states)
                    {
                        FE.ExtractEdgeFeatures(fromOwner.SubNodes[0], fromState, toOwner.SubNodes[0], toState, ef);
                        foreach (byte[] feature in ef)
                        {
                            uint id = mutableFi.Id(feature);
                            mutableFi.MutableWeightVector[(int)id] = 1.0f + 0.125f * id;
                        }
                    }
                }
            }
        }

        var fbb = new FlatBufferBuilder(1024);
        var configOffset =
            Fbs.JapaneseAccentFeatureExtractorConfig.CreateJapaneseAccentFeatureExtractorConfig(fbb, FE.LatestVersion);
        var fiOffset = mutableFi.Save(fbb);
        fbb.Finish(Fbs.JapaneseAccentFeatureExtractorData.CreateJapaneseAccentFeatureExtractorData(
            fbb, configOffset, fiOffset).Value);
        var data = Fbs.JapaneseAccentFeatureExtractorData.GetRootAsJapaneseAccentFeatureExtractorData(
            new ByteBuffer(fbb.SizedByteArray()));

        // `uncachedFe` has no `EdgeWeightCache` (uses `ScoreFeature` fallback).
        // `cachedFe` initializes `EdgeWeightCache` from `data`.
        var uncachedFe = new FE(mutableFi, data.Config, suffixWordVerbalizer: null);
        var cachedFe = new FE(data, suffixWordVerbalizer: null);

        foreach (Node fromOwner in subnodeOwners)
        {
            ref JapaneseSubNodeWithAccentLabel fromSub = ref fromOwner.SubNodes[0];
            int fromMoras = JapaneseMoras.LengthInMora(fromSub.Pron.Span);
            foreach (JapaneseAccentState fromState in states)
            {
                foreach (Node toOwner in subnodeOwners)
                {
                    ref JapaneseSubNodeWithAccentLabel toSub = ref toOwner.SubNodes[0];
                    int toMoras = JapaneseMoras.LengthInMora(toSub.Pron.Span);
                    foreach (JapaneseAccentState toState in states)
                    {
                        FE.ExtractEdgeFeatures(fromSub, fromState, toSub, toState, ef);
                        float expectedScore = 0.0f;
                        foreach (byte[] feature in ef)
                        {
                            expectedScore += mutableFi.GetWeight(mutableFi.Id(feature));
                        }
                        Assert.True(expectedScore > 0.0f);

                        float uncachedScore =
                            uncachedFe.ScoreEdge(fromSub, fromMoras, fromState, toSub, toMoras, toState);
                        float cachedScore = cachedFe.ScoreEdge(fromSub, fromMoras, fromState, toSub, toMoras, toState);
                        AccentFeatureExtractorTesting.AssertFloatEq(expectedScore, uncachedScore);
                        AccentFeatureExtractorTesting.AssertFloatEq(expectedScore, cachedScore);
                    }
                }
            }
        }
    }
}
