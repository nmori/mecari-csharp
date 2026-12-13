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

// C# port of mecari/japanese_feature_extractor_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Marisa;
using Mecari.Semiotic;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using Fbs = global::mecari;

namespace Mecari.Tests;

public class JapaneseFeatureExtractorTest
{
    internal static VectorOffset BuildTrie(FlatBufferBuilder fbb, params string[] strings)
    {
        var trie = new Trie();
        var keyset = new Keyset();
        foreach (string str in strings) keyset.PushBack(str);
        trie.Build(keyset, NumTries.Min);
        using var output = new MemoryStream();
        trie.Write(output);
        // Marisa requires 8-byte alignment because it stores 64-bit
        // integers for vector lengths.
        return FlatbuffersBuild.CreateVectorFromVector(output.ToArray(), fbb, alignment: 8);
    }

    // C++ `flatbuffers::GetTemporaryPointer(CreateJapaneseFeatureExtractorConfig(...))`.
    internal static Fbs.JapaneseFeatureExtractorConfig MakeConfig(uint leftContextWidth, uint version,
                                                                  params string[] salientDashTokens)
    {
        var fbb = new FlatBufferBuilder(1024);
        VectorOffset trie = BuildTrie(fbb, salientDashTokens);
        fbb.Finish(Fbs.JapaneseFeatureExtractorConfig.CreateJapaneseFeatureExtractorConfig(
            fbb, leftContextWidth, trie, version).Value);
        return Fbs.JapaneseFeatureExtractorConfig.GetRootAsJapaneseFeatureExtractorConfig(fbb.DataBuffer);
    }

    private static string[] Keys(List<DebugFeature>? dfvec) =>
        dfvec is null ? [] : dfvec.Select(f => Encoding.UTF8.GetString(f.Key)).ToArray();

    [Fact]
    public void BasicTest()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("aあいう愛012");

        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);

        Fbs.JapaneseFeatureExtractorConfig feConfig = MakeConfig(2, 1, "町");

        var fe = new JapaneseFeatureExtractor(fi, feConfig);
        fe.CheckStatus();

        JapaneseFeatureExtractorGlobalAnalysis globalAnalysis = fe.AnalyzeLattice(lattice);
        for (int b = 0; b < lattice.Size - 1; ++b)
        {
            for (int e = b + 1; e < lattice.Size; ++e)
            {
                JapaneseNodeMecari node = lattice.Insert(b, e);
                fe.PopulateFeatureVector(globalAnalysis, lattice, node);
            }
        }

        DenseFloatFeatureVector wvec = fi.MutableWeightVector;
        for (int i = 0; i < wvec.Count; ++i) wvec[i] = 1.0f;

        var fiFbb = new FlatBufferBuilder(1024);
        fi.Save(fiFbb);
    }

    [Fact]
    public void CollectOnlyTest()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("aあいう愛012");

        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);

        Fbs.JapaneseFeatureExtractorConfig feConfig = MakeConfig(2, 1, "町");

        var fe = new JapaneseFeatureExtractor(fi, feConfig);
        fe.CheckStatus();
        fe.CollectOnly = true;

        JapaneseFeatureExtractorGlobalAnalysis globalAnalysis = fe.AnalyzeLattice(lattice);
        var nodes = new List<JapaneseNodeMecari>();
        for (int b = 0; b < lattice.Size - 1; ++b)
        {
            for (int e = b + 1; e < lattice.Size; ++e)
            {
                JapaneseNodeMecari node = lattice.Insert(b, e);
                fe.PopulateFeatureVector(globalAnalysis, lattice, node);
                Assert.Equal(0, node.FeatureVector.Count);
                nodes.Add(node);
            }
        }

        // Feature indexer collected features despite feature_vector not being
        // allocated.
        Assert.True(fi.Size > 0);

        // Now disable collect_only and populate feature vectors.
        fe.CollectOnly = false;
        foreach (JapaneseNodeMecari node in nodes)
        {
            fe.PopulateFeatureVector(globalAnalysis, lattice, node);
            Assert.NotEqual(0, node.FeatureVector.Count);
        }
    }

    [Fact]
    public void DashFeatures()
    {
        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("a市丁目市4-5ファクスb");

        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);

        Fbs.JapaneseFeatureExtractorConfig feConfig = MakeConfig(2, 1, "市", "丁目", "ファクス");

        var fe = new JapaneseFeatureExtractor(fi, feConfig);
        fe.CheckStatus();

        for (int b = 0; b < lattice.Size - 1; ++b)
            for (int e = b + 1; e < lattice.Size; ++e) lattice.Insert(b, e);

        JapaneseNodeMecari dashNode = lattice.BeginNodes(6)[0];

        JapaneseFeatureExtractorGlobalAnalysis globalAnalysis = fe.AnalyzeLattice(lattice);
        var buf = new JapaneseFeatureExtractor.TransientBuffer();
        buf.Dfvec = lattice.MutableDebugFeatureVector(dashNode);
        fe.PopulateDashFeatures(globalAnalysis, lattice, dashNode, buf);

        Assert.Equal(
            ["SALIENT:>=-32:市:-/", "SALIENT:>=-32:丁目:-/", "SALIENT:<=16:ファクス:-/"],
            Keys(lattice.DebugFeatureVector(dashNode)));
    }

    [Fact]
    public void ContextLetterFeatures()
    {
        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);

        Fbs.JapaneseFeatureExtractorConfig feConfig = MakeConfig(2, 1, "市");

        var fe = new JapaneseFeatureExtractor(fi, feConfig);
        fe.CheckStatus();

        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("-a市4-5フb=");
        for (int b = 0; b < lattice.Size - 1; ++b)
            for (int e = b + 1; e < lattice.Size; ++e) lattice.Insert(b, e);

        JapaneseFeatureExtractorGlobalAnalysis globalAnalysis = fe.AnalyzeLattice(lattice);
        CodePointDistances nearestLetters = globalAnalysis.NearestLetters;
        var buf = new JapaneseFeatureExtractor.TransientBuffer();

        {
            JapaneseNodeMecari node = lattice.BeginNodes(1)[0];  // a
            buf.Dfvec = lattice.MutableDebugFeatureVector(node);
            buf.Dfvec.Clear();
            fe.PopulateContextLetterFeatures(nearestLetters, lattice, node, buf);

            Assert.Equal(["RIGHT_LETTER_CATEGORY:C/a/"], Keys(lattice.DebugFeatureVector(node)));
        }

        {
            JapaneseNodeMecari node = lattice.BeginNodes(3)[0];  // 4
            node.SemioticType = JapaneseSemioticType.INTEGER;
            buf.Dfvec = lattice.MutableDebugFeatureVector(node);
            buf.Dfvec.Clear();
            fe.PopulateContextLetterFeatures(nearestLetters, lattice, node, buf);

            Assert.Equal(
                ["LEFT_LETTER:市/INTEGER_OR_DIGIT", "LEFT_LETTER_CATEGORY:C/INTEGER_OR_DIGIT",
                 "RIGHT_LETTER:フ/INTEGER_OR_DIGIT", "RIGHT_LETTER_CATEGORY:G/INTEGER_OR_DIGIT"],
                Keys(lattice.DebugFeatureVector(node)));
        }

        {
            JapaneseNodeMecari node = lattice.BeginNodes(4)[0];  // -
            buf.Dfvec = lattice.MutableDebugFeatureVector(node);
            buf.Dfvec.Clear();
            fe.PopulateContextLetterFeatures(nearestLetters, lattice, node, buf);

            Assert.Equal(
                ["LEFT_LETTER:市/-/", "LEFT_LETTER_CATEGORY:C/-/", "RIGHT_LETTER:フ/-/", "RIGHT_LETTER_CATEGORY:G/-/"],
                Keys(lattice.DebugFeatureVector(node)));
        }

        {
            JapaneseNodeMecari node = lattice.BeginNodes(5)[0];  // 5
            buf.Dfvec = lattice.MutableDebugFeatureVector(node);
            buf.Dfvec.Clear();
            fe.PopulateContextLetterFeatures(nearestLetters, lattice, node, buf);

            // Not a symbol or punctuation, no semiotic type set, immediately followed
            // by a letter, therefore RIGHT_LETTER is not populated.
            Assert.Equal(
                ["LEFT_LETTER:市/5/", "LEFT_LETTER_CATEGORY:C/5/", "RIGHT_LETTER_CATEGORY:G/5/"],
                Keys(lattice.DebugFeatureVector(node)));
        }
    }
}
