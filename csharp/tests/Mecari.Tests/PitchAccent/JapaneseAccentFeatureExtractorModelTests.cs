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

// Not in C++: the accent feature extractor built from the released *_pitch
// models (schema chain mecari/japanese_model_linear.fbs `accent_scorer` →
// japanese_accent_feature_extractor.fbs). The model weights are indexed by
// fingerprints of the C++ feature keys, so a port that formats keys
// differently finds (almost) no features and predicts no sensible accents.

using System.Text;
using Google.FlatBuffers;
using Mecari.CounterSuffix;
using Mecari.Deps.Testing;
using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;
using Fbs = global::mecari;
using JapaneseLatticePopulatorData = global::mecari.JapaneseLatticePopulatorData;
using Node = Mecari.JapaneseNodeMecari;
using SubNode = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.Tests.PitchAccent;

public class JapaneseAccentFeatureExtractorModelTest
{
    private sealed record Model(byte[] Bytes, JapaneseAccentFeatureExtractor Extractor);

    private static Model LoadModel(string modelName)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] model = Xz.XzDecompress(File.ReadAllBytes(path));
        Assert.Equal("MJLL", Encoding.ASCII.GetString(model, 4, 4));
        var root = Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
            .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(new ByteBuffer(model));

        ArraySegment<byte> populatorBytes = root.GetLatticePopulatorBytes()!.Value;
        JapaneseLatticePopulatorData populator = JapaneseLatticePopulatorData.GetRootAsJapaneseLatticePopulatorData(
            new ByteBuffer(populatorBytes.Array!, populatorBytes.Offset));
        var suffixWordVerbalizer =
            new SuffixWordVerbalizer(populator.GetSuffixWordVerbalizerAsSuffixWordVerbalizerData());
        suffixWordVerbalizer.CheckStatus();

        ArraySegment<byte> accentBytes = root.GetAccentScorerBytes()!.Value;
        var data = Fbs.JapaneseAccentFeatureExtractorData.GetRootAsJapaneseAccentFeatureExtractorData(
            new ByteBuffer(accentBytes.Array!, accentBytes.Offset));
        var extractor = new JapaneseAccentFeatureExtractor(data, suffixWordVerbalizer);
        extractor.CheckStatus();
        return new Model(model, extractor);
    }

    // C++ `PredictEachAccentWithMarkov` (japanese_analyzer_with_linear_accent_scorer.h),
    // returning the predicted labels of the labeled subnodes in order.
    private static List<string> Decode(List<Node> nodes, JapaneseAccentFeatureExtractor extractor)
    {
        AccentViterbiTrellis trellis = AccentViterbiTrellisBuilder.BuildAccentViterbiTrellis(nodes, extractor);
        var result = new List<string>();
        Assert.True(trellis.BestFinalStateIndex >= 0);
        int currIdx = trellis.BestFinalStateIndex;
        for (int c = trellis.ColumnsSize - 1; c >= 0; --c)
        {
            AccentViterbiState s = trellis.States[trellis.Columns[c].Offset + currIdx];
            result.Insert(0, s.State.FormatDescription());
            currIdx = s.BestPrevStateIndex;
        }
        return result;
    }

    [Theory]
    [InlineData("mecari_readings_pitch.bin.xz", "とうきょう")]
    [InlineData("mecari_prons_pitch.bin.xz", "とーきょー")]
    public void PopulatesFeaturesFoundInModel(string modelName, string tokyoPron)
    {
        Model model = LoadModel(modelName);
        JapaneseAccentFeatureExtractor extractor = model.Extractor;
        Assert.Equal(JapaneseAccentFeatureExtractor.LatestVersion, extractor.Config!.Value.Version);
        BaseFeatureIndexer indexer = extractor.Indexer!;

        // 東京に雨が降りますか？
        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("東京に雨が降りますか？");
        (int Begin, int End, string Pron, byte[] Lex)[] path =
        [
            (0, 2, tokyoPron, [0]),
            (2, 3, "に", []),
            (3, 4, "あめ", [1]),
            (4, 5, "が", []),
            (5, 7, "ふり", [2]),
            (7, 9, "ます", [1]),
            (9, 10, "か", []),
            (10, 11, "sil", []),
        ];
        var nodes = new List<Node>();
        foreach ((int begin, int end, string pron, byte[] lex) in path)
        {
            Node node = lattice.Insert(begin, end);
            node.SetPron(pron, lex);
            nodes.Add(node);
        }

        extractor.PopulateAccentLabelFeatures(lattice, nodes);

        // Every labeled sub-node gets features found in the model, and the
        // feature vectors match the debug keys.
        int numFound = 0;
        int numLabeled = 0;
        foreach (Node node in nodes)
        {
            ref SubNode subnode = ref node.SubNodes[0];
            if (subnode.Pron.Span.SequenceEqual("sil"u8))
            {
                Assert.Null(subnode.AccentLabel);
                continue;
            }
            ++numLabeled;
            AccentLabel label = subnode.AccentLabel!;
            int numMoras = JapaneseMoras.LengthInMora(subnode.Pron.Span);
            Assert.Equal(2 * (numMoras + 1), label.FeatureVectorsSize);
            for (int i = 0; i < label.FeatureVectorsSize; ++i)
            {
                if (!label.IsAllowed(i)) continue;
                ArraySegment<IndexedFloatFeature> fv = label.FeatureVector(i);
                List<DebugFeature> dfvec = label.DebugFeatureVectors[i];
                Assert.Equal(fv.Count, dfvec.Count);
                for (int k = 0; k < fv.Count; ++k)
                {
                    Assert.Equal(indexer.Id(dfvec[k].Key), fv[k].Index);
                    Assert.Equal(1.0f, fv[k].Value);
                }
                numFound += fv.Count;
            }
            Assert.True(label.DebugFeatureVectors.Sum(v => v.Count) >= 5, Encoding.UTF8.GetString(subnode.Pron.Span));
        }
        Assert.Equal(7, numLabeled);
        Assert.True(numFound > 300, $"numFound={numFound}");

        // The first sub-node must begin an accent phrase.
        Assert.False(nodes[0].SubNodes[0].AccentLabel!.IsAllowed(0));
        Assert.True(nodes[0].SubNodes[0].AccentLabel!.IsAllowed(1));

        // Composite context keys (spelling/pron n-grams joined with "_", "sil"
        // padding) are found: their exact byte format matches C++.
        Assert.Contains(nodes[0].SubNodes[0].AccentLabel!.DebugFeatureVectors[1],
                        df => Encoding.UTF8.GetString(df.Key) ==
                              $"AL:^0:SL2:sil_PL2:sil_SL1:sil_PL1:sil_S:東京_P:{tokyoPron}_SR1:に_PR1:に");
        // Random keys are (almost) never found.
        int numBogusFound = 0;
        for (int i = 0; i < 1000; ++i)
        {
            if (indexer.Id(Encoding.UTF8.GetBytes($"AL:^0:BOGUS{i}")) != IndexedFloatFeature.InvalidIndex)
            {
                ++numBogusFound;
            }
        }
        Assert.True(numBogusFound < 20, $"numBogusFound={numBogusFound}");

        // Question features (the sentence ends with "か？").
        Assert.Contains(nodes[1].SubNodes[0].AccentLabel!.DebugFeatureVectors[1],
                        df => Encoding.UTF8.GetString(df.Key) == "AL:^0:Q(か)-6_W:に_P:に");
        Assert.Contains(nodes[1].SubNodes[0].AccentLabel!.DebugFeatureVectors[0],
                        df => Encoding.UTF8.GetString(df.Key) == "AL:0:Q1_W:に_P:に");

        // Edge transition features are in the model as well.
        var ef = new List<byte[]>();
        var found = new List<string>();
        for (int f = 0; f < 6; ++f)
        {
            for (int t = 0; t < 6; ++t)
            {
                JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(
                    nodes[2].SubNodes[0], new JapaneseAccentState((byte)f), nodes[3].SubNodes[0],
                    new JapaneseAccentState((byte)t), ef);
                foreach (byte[] e in ef)
                {
                    if (indexer.Id(e) != IndexedFloatFeature.InvalidIndex) found.Add(Encoding.UTF8.GetString(e));
                }
            }
        }
        // あめ (2 moras) -> が (1 mora): state and mora/state transition keys.
        Assert.Contains("1:0", found);
        Assert.Contains("2/1:1/1", found);
        Assert.Contains("2/5:1/3", found);

        // Decoding with the model weights gives the standard Tokyo accents for
        // 東京(0) に 雨(1) が.
        List<string> predicted = Decode(nodes, extractor);
        Assert.Equal(7, predicted.Count);
        Assert.Equal("^0", predicted[0]);
        Assert.Equal("0", predicted[1]);
        Assert.Equal("^1", predicted[2]);
        Assert.Equal("after", predicted[3]);

        // The trellis visualization renders with the model.
        string json = AccentTrellisViz.AccentTrellisToVizJson(nodes, extractor);
        Assert.Contains("\"selected\"", json);
        Assert.Contains("edge transition [state", json);
    }

    [Theory]
    [InlineData("mecari_readings_pitch.bin.xz")]
    [InlineData("mecari_prons_pitch.bin.xz")]
    public void CachedEdgeScoresMatchUncached(string modelName)
    {
        Model model = LoadModel(modelName);
        JapaneseAccentFeatureExtractor cached = model.Extractor;
        var uncached = new JapaneseAccentFeatureExtractor(cached.Indexer, cached.Config, suffixWordVerbalizer: null);

        Node[] owners =
        [
            NewNodeWithPron("あ", 0, 1), NewNodeWithPron("あめ", 1), NewNodeWithPron("とうきょう", 0),
            NewNodeWithPron("あいうえおかきく", 0, 3), NewNodeWithPron("に"),
        ];
        var states = new List<JapaneseAccentState>
        {
            JapaneseAccentState.AfterDownPitch(), JapaneseAccentState.Null(),
        };
        for (int id = 0; id < 12; ++id) states.Add(new JapaneseAccentState((byte)id));

        int nonZero = 0;
        foreach (Node from in owners)
        {
            ref SubNode f = ref from.SubNodes[0];
            int fm = JapaneseMoras.LengthInMora(f.Pron.Span);
            foreach (Node to in owners)
            {
                ref SubNode t = ref to.SubNodes[0];
                int tm = JapaneseMoras.LengthInMora(t.Pron.Span);
                foreach (JapaneseAccentState fs in states)
                {
                    foreach (JapaneseAccentState ts in states)
                    {
                        float c = cached.ScoreEdge(f, fm, fs, t, tm, ts);
                        float u = uncached.ScoreEdge(f, fm, fs, t, tm, ts);
                        AccentFeatureExtractorTesting.AssertFloatEq(u, c);
                        if (c != 0.0f) ++nonZero;
                    }
                }
            }
        }
        Assert.True(nonZero > 100, $"nonZero={nonZero}");
    }

    private static Node NewNodeWithPron(string pron, params byte[] lex)
    {
        var node = new Node(Encoding.UTF8.GetBytes(pron));
        node.SetPron(pron, lex);
        return node;
    }
}
