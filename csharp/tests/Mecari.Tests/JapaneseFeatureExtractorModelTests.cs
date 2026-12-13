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

// C#-only tests: JapaneseFeatureExtractor built from released models, the
// data manipulation helpers, and full feature-key listings.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Testing;
using Mecari.Lexicon;
using Mecari.Semiotic;
using Subako.Nlp.StructuredPerceptron;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using Fbs = global::mecari;
using Proto = Mecari.Fbsproto;

namespace Mecari.Tests;

public class JapaneseFeatureExtractorModelTest(ITestOutputHelper output)
{
    // Wraps a feature indexer and counts lookups / hits.
    private sealed class CountingFeatureIndexer(BaseFeatureIndexer inner) : BaseFeatureIndexer(inner.HashFn)
    {
        public int Lookups;
        public int Hits;

        public override StatusException? StatusError => inner.StatusError;

        public override uint IdFromFingerprint(uint fp)
        {
            uint id = inner.IdFromFingerprint(fp);
            ++Lookups;
            if (id != IndexedFloatFeature.InvalidIndex) ++Hits;
            return id;
        }

        public override int Size => inner.Size;

        public override float Dot(ReadOnlySpan<IndexedFloatFeature> fv) => inner.Dot(fv);

        public override float GetWeight(uint index) => inner.GetWeight(index);
    }

    // Loads a released linear model (MJL0 / MJLL) and returns its node scorer
    // data and lexicon; skips if the model is absent.
    private static Fbs.JapaneseFeatureExtractorData LoadNodeScorer(string modelName, out HamlexJapaneseLexicon lexicon)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] model = Xz.XzDecompress(File.ReadAllBytes(path));
        string identifier = Encoding.ASCII.GetString(model, 4, 4);
        Assert.SkipUnless(identifier is "MJL0" or "MJLL", $"not a linear model: {identifier}");
        // MJL0 and MJLL have the lattice populator and the node scorer as their
        // first two fields.
        var root = Fbs.JapaneseAnalyzerWithLinearNodeScorerData.GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(
            new ByteBuffer(model));
        ArraySegment<byte> nodeScorer = root.GetNodeScorerBytes()!.Value;
        lexicon = Lexicon.HamlexJapaneseLexiconModelTest.LoadModelLexicon(modelName);
        return Fbs.JapaneseFeatureExtractorData.GetRootAsJapaneseFeatureExtractorData(
            new ByteBuffer(nodeScorer.Array!, nodeScorer.Offset));
    }

    // Inserts single code point unknown nodes and all lexicon matches.
    private static void PopulateFromLexicon(JapaneseLatticeMecari lattice, HamlexJapaneseLexicon lexicon)
    {
        var agent = new HamlexJapaneseLexicon.Agent();
        for (int i = 0; i < lattice.Size; ++i)
        {
            JapaneseNodeMecari unk = lattice.Insert(i, i + 1);
            unk.AddAttribute(JapaneseNodeAttribute.UnkNode);
            unk.SetPron(lattice.Slice(i, i + 1).ToArray());
            foreach (HamlexJapaneseLexicon.SpellingEntries match in lexicon.PrefixSearch(lattice.Text.Utf8Slice(i), agent))
            {
                int end = lattice.Utf8ToCodePointIndex(lattice.Text.CodePointToUtf8Index(i) + match.Spelling.Length);
                foreach (HamlexJapaneseLexicon.Entry entry in match.Entries)
                {
                    JapaneseNodeMecari node = lattice.Insert(i, end);
                    node.TagsMask = entry.Tags;
                    foreach (JapanesePronunciationListData.PronunciationPart part in entry.Pronunciation)
                        node.AddPron(part.Pron, part.Accents);
                }
            }
        }
    }

    [Theory]
    [InlineData("mecari_readings.bin.xz")]
    [InlineData("mecari_readings_pitch.bin.xz")]
    [InlineData("mecari_prons.bin.xz")]
    [InlineData("mecari_prons_pitch.bin.xz")]
    [InlineData("mecari_tenji.bin.xz")]
    public void ExtractsKnownFeatures(string modelName)
    {
        Fbs.JapaneseFeatureExtractorData data = LoadNodeScorer(modelName, out HamlexJapaneseLexicon lexicon);
        var fe = new JapaneseFeatureExtractor(data);
        fe.CheckStatus();
        output.WriteLine($"{modelName}: version={fe.Version} hash={fe.Indexer.HashFn} size={fe.Indexer.Size}");

        // Keys that every trained model knows.
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, fe.Indexer.Id("SQL"u8));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, fe.Indexer.Id("LL"u8));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, fe.Indexer.Id("WL:1"u8));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, fe.Indexer.Id("W:東京"u8));
        Assert.Equal(IndexedFloatFeature.InvalidIndex, fe.Indexer.Id("NO_SUCH_FEATURE:東京"u8));

        var counting = new CountingFeatureIndexer(fe.Indexer);
        var cfe = new JapaneseFeatureExtractor(counting, data.Config!.Value);

        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("東京都に3人で住んでいます。電話は03-1234-5678です。");
        PopulateFromLexicon(lattice, lexicon);
        // A semiotic node.
        int three = lattice.Utf8ToCodePointIndex(lattice.Text.Str.Span.IndexOf("3"u8));
        JapaneseNodeMecari integer = lattice.Insert(three, three + 1);
        integer.SemioticType = JapaneseSemioticType.INTEGER;
        integer.SetPron("さん", 0);

        JapaneseFeatureExtractorGlobalAnalysis analysis = cfe.AnalyzeLattice(lattice);
        int numNodes = 0;
        foreach (JapaneseNodeMecari node in lattice.EachBeginNode())
        {
            cfe.PopulateFeatureVector(analysis, lattice, node);
            ++numNodes;
            Assert.True(node.FeatureVector.Count > 0);
            List<DebugFeature> dfvec = lattice.DebugFeatureVector(node)!;
            Assert.Equal(node.FeatureVector.Count, dfvec.Count);
            for (int i = 0; i < dfvec.Count; ++i)
            {
                Assert.Equal(dfvec[i].Index, node.FeatureVector[i].Index);
                Assert.Equal(dfvec[i].Index, fe.Indexer.Id(dfvec[i].Key));
            }
            node.Score = fe.Indexer.Dot(node.FeatureVector);
            Assert.True(float.IsFinite(node.Score));
        }
        double hitRate = (double)counting.Hits / counting.Lookups;
        output.WriteLine($"nodes={numNodes} lookups={counting.Lookups} hits={counting.Hits} rate={hitRate:F3}");
        // Random keys hit with probability ~size/2^32; a substantial hit rate
        // shows that keys and hashes match the ones C++ trained with.
        Assert.True(hitRate > 0.2, $"hit rate {hitRate}");

        // Same results without debug mode, and the feature vectors come from the
        // lattice allocator.
        var lattice2 = new JapaneseLatticeMecari();
        lattice2.SetText(lattice.Utf8Text.ToArray());
        PopulateFromLexicon(lattice2, lexicon);
        JapaneseNodeMecari integer2 = lattice2.Insert(three, three + 1);
        integer2.SemioticType = JapaneseSemioticType.INTEGER;
        integer2.SetPron("さん", 0);
        JapaneseFeatureExtractorGlobalAnalysis analysis2 = fe.AnalyzeLattice(lattice2);
        var nodes1 = lattice.EachBeginNode().ToList();
        var nodes2 = lattice2.EachBeginNode().ToList();
        Assert.Equal(nodes1.Count, nodes2.Count);
        for (int i = 0; i < nodes2.Count; ++i)
        {
            fe.PopulateFeatureVector(analysis2, lattice2, nodes2[i]);
            Assert.Equal(nodes1[i].FeatureVector.ToArray(), nodes2[i].FeatureVector.ToArray());
            Assert.Null(lattice2.DebugFeatureVector(nodes2[i]));
        }

        // Per-node extraction does not allocate managed memory (besides the
        // lattice allocator's chunks): repopulate once warm.
        long before = GC.GetAllocatedBytesForCurrentThread();
        foreach (JapaneseNodeMecari node in nodes2) fe.PopulateFeatureVector(analysis2, lattice2, node);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"allocated {allocated} bytes for {nodes2.Count} nodes");
        // At most one new lattice allocator chunk (8192 features).
        Assert.True(allocated < 70_000, $"allocated {allocated} bytes");
    }

    [Fact]
    public void DataManipFromProtoAndCopy()
    {
        string textproto = File.ReadAllText(RepoPaths.Resolve("mecari/japanese_feature_extractor_config.textproto"));
        var proto = Subako.Nlp.Textproto.TextprotoParse.ParseProtoTextFormat<Proto.JapaneseFeatureExtractorConfig>(
            textproto);
        Assert.Equal(3u, proto.Version);

        var fbb = new FlatBufferBuilder(1024);
        fbb.Finish(JapaneseFeatureExtractorDataManip.FromProto(fbb, proto).Value);
        var config = Fbs.JapaneseFeatureExtractorConfig.GetRootAsJapaneseFeatureExtractorConfig(fbb.DataBuffer);
        Assert.Equal(2u, config.LeftContextWidth);
        Assert.Equal(3u, config.Version);

        var fbb2 = new FlatBufferBuilder(1024);
        fbb2.Finish(JapaneseFeatureExtractorDataManip.Copy(fbb2, config).Value);
        var copy = Fbs.JapaneseFeatureExtractorConfig.GetRootAsJapaneseFeatureExtractorConfig(fbb2.DataBuffer);
        Assert.Equal(config.LeftContextWidth, copy.LeftContextWidth);
        Assert.Equal(config.Version, copy.Version);
        Assert.Equal(config.GetSalientDashTokensTrieArray(), copy.GetSalientDashTokensTrieArray());

        // The trie holds the salient dash tokens.
        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var fe = new JapaneseFeatureExtractor(fi, copy);
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("〒123-4567 電話");
        JapaneseFeatureExtractorGlobalAnalysis analysis = fe.AnalyzeLattice(lattice);
        Assert.Equal(["〒", "電話"], analysis.SalientDashTokens.Substrings.Select(s => Encoding.UTF8.GetString(s.Str)));
    }

    // Full key lists (version 3), checked by hand against the C++ code.
    [Fact]
    public void FeatureKeysVersion3()
    {
        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var fe = new JapaneseFeatureExtractor(fi, JapaneseFeatureExtractorTest.MakeConfig(2, 3, "電話"));
        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("東京に3人");
        JapaneseNodeMecari tokyo = lattice.Insert(0, 2);
        tokyo.SetPron("とうきょう", 0);
        lattice.Insert(0, 1).SetPron("ひがし", 0, 2);
        lattice.Insert(1, 2).SetPron("きょう", 1);
        JapaneseNodeMecari ni = lattice.Insert(2, 3);
        ni.SetPron("に");
        JapaneseNodeMecari three = lattice.Insert(3, 4);
        three.SemioticType = JapaneseSemioticType.INTEGER;
        three.SetPron("さん", 0);
        JapaneseNodeMecari nin = lattice.Insert(4, 5);
        nin.SetPron("にん");
        JapaneseFeatureExtractorGlobalAnalysis analysis = fe.AnalyzeLattice(lattice);
        foreach (JapaneseNodeMecari node in lattice.EachBeginNode()) fe.PopulateFeatureVector(analysis, lattice, node);

        // A node ending at 1 has no ESS/ECS features.
        JapaneseNodeMecari higashi = lattice.BeginNodes(0).ToArray().Single(n => n.End == 1);
        Assert.DoesNotContain(lattice.DebugFeatureVector(higashi)!, f => f.Key.AsSpan().StartsWith("ESS"u8));
        Assert.Contains(lattice.DebugFeatureVector(higashi)!, f => f.Key.AsSpan().StartsWith("W+1:"u8));

        string[] Keys(JapaneseNodeMecari node) =>
            lattice.DebugFeatureVector(node)!.Select(f => Encoding.UTF8.GetString(f.Key)).ToArray();

        // No BSS/BCS features: the node begins before `left_context_width`
        // (C++ unsigned comparison, see JapaneseFeatureExtractor).
        Assert.Equal(
            [
                "W:東京",
                "C:CC",
                "WL:2",
                "SQL",
                "LL",
                "R:とうきょう",
                "WR:東京/とうきょう",
                "SQRL",
                "LRL",
                "ESS-2_1:東",
                "ECS-2_1:C",
                "ESS-2_2:東京",
                "ECS-2_2:CC",
                "ESS-2_3:東京に",
                "ECS-2_3:CCF",
                "ESS-1_1:京",
                "ECS-1_1:C",
                "ESS-1_2:京に",
                "ECS-1_2:CF",
                "ESS-1_3:京に3",
                "ECS-1_3:CFS",
                "ESS0_1:に",
                "ECS0_1:F",
                "ESS0_2:に3",
                "ECS0_2:FS",
                "W+1:東京+とうきょう/に",
                "C+1:東京+とうきょう/F",
                "W2+1:東京+とうきょう/に/3",
                "W3+1:東京+とうきょう/に/3/人",
                "RIGHT_LETTER_CATEGORY:F/東京/とうきょう",
            ],
            Keys(tokyo));
        Assert.Equal(
            [
                "W:に",
                "C:F",
                "WL:1",
                "SQL",
                "LL",
                "R:に",
                "WR:に/に",
                "SQRL",
                "LRL",
                "BSS-2_1:東",
                "BCS-2_1:C",
                "BSS-2_2:東京",
                "BCS-2_2:CC",
                "BSS-2_3:東京に",
                "BCS-2_3:CCF",
                "BSS-1_1:京",
                "BCS-1_1:C",
                "BSS-1_2:京に",
                "BCS-1_2:CF",
                "BSS-1_3:京に3",
                "BCS-1_3:CFS",
                "BSS0_1:に",
                "BCS0_1:F",
                "BSS0_2:に3",
                "BCS0_2:FS",
                "ESS-2_1:京",
                "ECS-2_1:C",
                "ESS-2_2:京に",
                "ECS-2_2:CF",
                "ESS-2_3:京に3",
                "ECS-2_3:CFS",
                "ESS-1_1:に",
                "ECS-1_1:F",
                "ESS-1_2:に3",
                "ECS-1_2:FS",
                "ESS0_1:3",
                "ECS0_1:S",
                "W-1:に+に/東京",
                "C-1:に+に/CC",
                "W+1:に+に/3",
                "C+1:に+に/S",
                "W2+1:に+に/3/人",
                "W2+0:に+に/東京/3",
                "に/に:RS_MIN:INTEGER_OR_DIGIT",
                "に/に:RS_MAX:INTEGER_OR_DIGIT",
                "に/に:RS_MIN+1:人",
                "に/に:RS_MAX+1:人",
                "LEFT_LETTER_CATEGORY:C/に/に",
                "RIGHT_LETTER:人/に/に",
                "RIGHT_LETTER_CATEGORY:C/に/に",
            ],
            Keys(ni));
        Assert.Equal(
            [
                "W:3",
                "C:S",
                "WL:1",
                "SQL",
                "LL",
                "R:さん",
                "WR:3/さん",
                "SQRL",
                "LRL",
                "BSS-2_1:京",
                "BCS-2_1:C",
                "BSS-2_2:京に",
                "BCS-2_2:CF",
                "BSS-2_3:京に3",
                "BCS-2_3:CFS",
                "BSS-1_1:に",
                "BCS-1_1:F",
                "BSS-1_2:に3",
                "BCS-1_2:FS",
                "BSS0_1:3",
                "BCS0_1:S",
                "ESS-2_1:に",
                "ECS-2_1:F",
                "ESS-2_2:に3",
                "ECS-2_2:FS",
                "ESS-1_1:3",
                "ECS-1_1:S",
                "W-1:INTEGER_OR_DIGIT/に",
                "C-1:INTEGER_OR_DIGIT/F",
                "W+1:INTEGER_OR_DIGIT/人",
                "C+1:INTEGER_OR_DIGIT/C",
                "W2-1:INTEGER_OR_DIGIT/東京/に",
                "W2+0:INTEGER_OR_DIGIT/に/人",
                "W-1:3+INTEGER_OR_DIGIT/に",
                "C-1:3+INTEGER_OR_DIGIT/F",
                "W+1:3+INTEGER_OR_DIGIT/人",
                "C+1:3+INTEGER_OR_DIGIT/C",
                "W2-1:3+INTEGER_OR_DIGIT/東京/に",
                "W2+0:3+INTEGER_OR_DIGIT/に/人",
                "S:INTEGER_OR_DIGIT",
                "LEFT_LETTER:に/INTEGER_OR_DIGIT",
                "LEFT_LETTER_CATEGORY:F/INTEGER_OR_DIGIT",
                "RIGHT_LETTER:人/INTEGER_OR_DIGIT",
                "RIGHT_LETTER_CATEGORY:C/INTEGER_OR_DIGIT",
            ],
            Keys(three));
        Assert.Equal(
            [
                "W:人",
                "C:C",
                "WL:1",
                "SQL",
                "LL",
                "R:にん",
                "WR:人/にん",
                "SQRL",
                "LRL",
                "BSS-2_1:に",
                "BCS-2_1:F",
                "BSS-2_2:に3",
                "BCS-2_2:FS",
                "BSS-1_1:3",
                "BCS-1_1:S",
                "ESS-2_1:3",
                "ECS-2_1:S",
                "W-1:人+にん/3",
                "C-1:人+にん/S",
                "W2-1:人+にん/に/3",
                "人/にん:LS_MIN:INTEGER_OR_DIGIT",
                "人/にん:LS_MAX:INTEGER_OR_DIGIT",
                "人/にん:LS_MIN-1:に",
                "人/にん:LS_MAX-1:に",
                "LEFT_LETTER:に/人/にん",
                "LEFT_LETTER_CATEGORY:F/人/にん",
            ],
            Keys(nin));

        // Values.
        List<DebugFeature> tokyoFeatures = lattice.DebugFeatureVector(tokyo)!;
        Assert.Equal(MathF.Sqrt(2), tokyoFeatures.First(f => f.Key.AsSpan().SequenceEqual("SQL"u8)).Value);
        Assert.Equal(1.0f, tokyoFeatures.First(f => f.Key.AsSpan().SequenceEqual("LL"u8)).Value);
        Assert.Equal((float)Math.Sqrt(15 / 3.0), tokyoFeatures.First(f => f.Key.AsSpan().SequenceEqual("SQRL"u8)).Value);
        Assert.Equal(2.5f, tokyoFeatures.First(f => f.Key.AsSpan().SequenceEqual("LRL"u8)).Value);
        Assert.Equal(0.1f, tokyoFeatures.First(f => f.Key.AsSpan().SequenceEqual("ESS-2_1:東"u8)).Value);
        Assert.Equal(0.5f, tokyoFeatures.First(f => f.Key.AsSpan().SequenceEqual("W+1:東京+とうきょう/に"u8)).Value);
        for (int i = 0; i < tokyoFeatures.Count; ++i)
        {
            Assert.Equal(tokyoFeatures[i].Index, tokyo.FeatureVector[i].Index);
            Assert.Equal(tokyoFeatures[i].Value, tokyo.FeatureVector[i].Value);
        }
    }

    // Version < 3 key formats, checked by hand against the C++ code.
    [Fact]
    public void FeatureKeysVersion1()
    {
        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var fe = new JapaneseFeatureExtractor(fi, JapaneseFeatureExtractorTest.MakeConfig(2, 1, "電話"));
        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("にと東京へ");
        lattice.Insert(0, 1).SetPron("に");
        lattice.Insert(1, 2).SetPron("と");
        JapaneseNodeMecari tokyo = lattice.Insert(2, 4);
        tokyo.SetPron("とうきょう", 0, 3);
        JapaneseNodeMecari unk = lattice.Insert(2, 4);
        unk.SetPron("ひがしきょう", 0);
        unk.AddAttribute(JapaneseNodeAttribute.UnkNode);
        lattice.Insert(4, 5).SetPron("え");
        JapaneseFeatureExtractorGlobalAnalysis analysis = fe.AnalyzeLattice(lattice);
        foreach (JapaneseNodeMecari node in lattice.EachBeginNode()) fe.PopulateFeatureVector(analysis, lattice, node);

        string[] keys = lattice.DebugFeatureVector(tokyo)!.Select(f => Encoding.UTF8.GetString(f.Key)).ToArray();
        Assert.Equal(
            ["W:東京", "CCC", "WL:2", "SQL", "LL", "R:とうきょう", "WR:東京/とうきょう", "SQRL", "LRL",
             "WA:東京/0", "WRA:東京/とうきょう/0", "RA:とうきょう/0", "A:0"],
            keys[..13]);
        Assert.Equal(
            ["W-1:と/東京", "C-1:F/東京", "W+1:へ/東京", "C+1:F/東京", "W2-1:に/と/東京", "W2+0:と/へ/東京",
             "R-1:と/とうきょう", "CR-1:F/とうきょう", "R+1:へ/とうきょう", "CR+1:F/とうきょう",
             "R2-1:に/と/とうきょう", "R2+0:と/へ/とうきょう", "LEFT_LETTER_CATEGORY:F/東京/とうきょう",
             "RIGHT_LETTER_CATEGORY:F/東京/とうきょう"],
            keys.SkipWhile(k => !k.StartsWith("W-1:", StringComparison.Ordinal)).ToArray());
        Assert.Contains("BSS-2_1:に", keys);

        // No accent features for unknown nodes.
        Assert.DoesNotContain(lattice.DebugFeatureVector(unk)!, f => f.Key.AsSpan().StartsWith("WA:"u8));
    }
}
