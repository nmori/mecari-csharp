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

// C# port of mecari/trainer_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.Tests.Testing;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using SubakoNlp.Evaluation;
using static Mecari.Tests.Testing.ParseTextProto;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;

namespace Mecari.Tests;

public class TrainerTest
{
    private static List<JapaneseNodeMecari> MakeTestNodes(JapaneseLatticeMecari lattice)
    {
        lattice.SetText("abc");

        var node = new List<JapaneseNodeMecari>
        {
            lattice.Insert(0, 1),
            lattice.Insert(0, 2),
            lattice.Insert(0, 2),
            lattice.Insert(1, 2),
            lattice.Insert(1, 3),
            lattice.Insert(2, 3),
        };

        for (int i = 0; i < node.Count; ++i)
        {
            ArraySegment<IndexedFloatFeature> feature = lattice.MutableAllocator().New<IndexedFloatFeature>(1);
            feature[0] = new IndexedFloatFeature((uint)i, 1.0f);
            node[i].FeatureVector = feature;
        }

        return node;
    }

    [Fact]
    public void GetGradientVectorTest()
    {
        var lattice = new JapaneseLatticeMecari();
        List<JapaneseNodeMecari> node = MakeTestNodes(lattice);

        var result = new SparseIndexedFloatFeatureVector();

        static void GetGradientVector(List<JapaneseNodeMecari> oracle, List<JapaneseNodeMecari> predicted,
                                      SparseIndexedFloatFeatureVector grad) =>
            StructuredLearningInstance.GetGradientVector(oracle, predicted, grad);

        GetGradientVector([node[0]], [node[0]], result);
        Assert.True(result.IsEmpty);

        GetGradientVector([node[0]], [node[1]], result);
        result.Sort();
        Assert.Equal("0:1 1:-1", result.ToString());

        GetGradientVector([node[0]], [node[0], node[1]], result);
        Assert.Equal("1:-1", result.ToString());

        GetGradientVector([node[0], node[2]], [node[0], node[1]], result);
        result.Sort();
        Assert.Equal("1:-1 2:1", result.ToString());

        GetGradientVector([node[0], node[1], node[2]], [node[3], node[4], node[5]], result);
        result.Sort();
        Assert.Equal("0:1 1:1 2:1 3:-1 4:-1 5:-1", result.ToString());

        node[0].AddAttribute(JapaneseNodeAttribute.PartialNode);
        node[1].AddAttribute(JapaneseNodeAttribute.PartialNode);

        GetGradientVector([node[0]], [node[0]], result);
        Assert.True(result.IsEmpty);

        GetGradientVector([node[0]], [node[1]], result);
        Assert.True(result.IsEmpty);

        GetGradientVector([node[0], node[2]], [node[1], node[2]], result);
        Assert.True(result.IsEmpty);

        GetGradientVector([node[0], node[2]], [node[1], node[3]], result);
        result.Sort();
        Assert.Equal("2:1 3:-1", result.ToString());
    }

    [Fact]
    public void EvaluateTest()
    {
        var lattice = new JapaneseLatticeMecari();
        List<JapaneseNodeMecari> node = MakeTestNodes(lattice);

        var result = new ConfusionMatrix();

        void CheckResult(int exact, int truePositive, int falseNegative, int falsePositive)
        {
            Assert.Equal(exact, result.Exact);
            Assert.Equal(truePositive, result.TruePositive);
            Assert.Equal(falseNegative, result.FalseNegative);
            Assert.Equal(falsePositive, result.FalsePositive);
            Assert.Equal(0, result.TrueNegative);
        }

        var transient = new TrainerSharedTransientBuffer();
        void Evaluate(List<JapaneseNodeMecari> oracle, List<JapaneseNodeMecari> predicted, ConfusionMatrix cmatrix) =>
            StructuredLearningInstance.Evaluate(oracle, predicted, cmatrix, transient);

        Evaluate([node[0]], [node[0]], result);
        CheckResult(1, 1, 0, 0);

        Evaluate([node[0]], [node[1]], result);
        CheckResult(0, 0, 1, 1);

        Evaluate([node[0]], [node[0], node[1]], result);
        CheckResult(0, 1, 0, 1);

        Evaluate([node[0], node[1]], [node[0]], result);
        CheckResult(0, 1, 1, 0);

        Evaluate([node[0], node[2]], [node[0], node[1]], result);
        CheckResult(0, 1, 1, 1);

        Evaluate([node[0], node[1], node[2]], [node[3], node[4], node[5]], result);
        CheckResult(0, 0, 3, 3);

        node[0].AddAttribute(JapaneseNodeAttribute.PartialNode);
        node[1].AddAttribute(JapaneseNodeAttribute.PartialNode);

        Evaluate([node[0]], [node[0]], result);
        CheckResult(1, 0, 0, 0);

        Evaluate([node[0]], [node[1]], result);
        CheckResult(1, 0, 0, 0);

        Evaluate([node[0]], [node[2]], result);
        CheckResult(0, 0, 0, 1);

        Evaluate([node[2]], [node[0]], result);
        CheckResult(0, 0, 1, 0);

        Evaluate([node[0], node[2]], [node[1], node[2]], result);
        CheckResult(1, 1, 0, 0);
    }

    // C++ local `MockFeatureExtractor` whose concrete PopulateFeatureVector
    // maps the node surface to a feature id.
    private sealed class SurfaceMockFeatureExtractor(BaseFeatureIndexer featureIndexer) : IJapaneseNodeFeatureExtractor
    {
        private static readonly Dictionary<string, uint> Map = new()
        {
            ["あ"] = 0, ["あい"] = 1, ["い"] = 2, ["いう"] = 3, ["う"] = 4, ["あいう"] = 5,
        };

        private int _populateFeatureVectorCalls;

        public bool UseConcretePopulateFeatureVector { get; set; }

        public int PopulateFeatureVectorCalls => _populateFeatureVectorCalls;

        public uint Version => 0;

        public BaseFeatureIndexer Indexer => featureIndexer;

        public JapaneseFeatureExtractorGlobalAnalysis AnalyzeLattice<TNode, TSubNode>(
            BaseJapaneseLattice<TNode, TSubNode> lattice, AnalyzerDiagnostics? diagnostics = null)
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNode =>
            new() { SalientDashTokens = null!, NearestLetters = null! };

        public void PopulateFeatureVector<TNode, TSubNode>(JapaneseFeatureExtractorGlobalAnalysis analysis,
                                                           BaseJapaneseLatticeMecari<TNode, TSubNode> lattice,
                                                           TNode node)
            where TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore
            where TSubNode : struct, IJapaneseSubNode
        {
            Interlocked.Increment(ref _populateFeatureVectorCalls);
            if (!UseConcretePopulateFeatureVector) return;
            ArraySegment<IndexedFloatFeature> feature = lattice.MutableAllocator().New<IndexedFloatFeature>(1);
            feature[0] = new IndexedFloatFeature(Map[Encoding.UTF8.GetString(node.Surface.Span)], 1.0f);
            node.FeatureVector = feature;
        }
    }

    private static HamlexJapaneseLexicon BuildLexicon(params (string Surface, string Pron)[] entries)
    {
        var builder = new JapaneseDictionaryBuilder();
        foreach ((string surface, string pron) in entries) builder.Add(surface, pron);
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> dicDataOffset = builder.Build(fbb);
        fbb.Finish(dicDataOffset.Value);
        return HamlexJapaneseLexicon.From(fbb.SizedByteArray());
    }

    [Fact]
    public void InstanceTest()
    {
        HamlexJapaneseLexicon lexicon = BuildLexicon(
            ("あ", "あ"), ("あい", "あべ"), ("い", "べ"), ("いう", "べし"), ("う", "し"), ("あいう", "あべし"));

        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        DenseFloatFeatureVector w = fi.MutableWeightVector;
        w.Resize(6, -0.01f);
        w[5] = 1.0f;  // "あいう"

        var mockFe = new SurfaceMockFeatureExtractor(fi) { UseConcretePopulateFeatureVector = true };

        var analyzer = new JapaneseAnalyzerLinearForTrain(
            new JapaneseLatticePopulatorResources(lexicon, null, null, null, null, PronType.Prons), mockFe,
            new NullAccentFeatureExtractor());

        AnnotatedSentence oracle = ParseTextProtoOrDie<AnnotatedSentence>("""
             tokens { surface: "あ" pron_parts { pron: "あ" } }
             tokens { surface: "い" pron_parts { pron: "べ" } }
             tokens { surface: "う" pron_parts { pron: "し" } }
            """);

        var transient = new TrainerSharedTransientBuffer();
        var sharedData = new StructuredLearningInstanceSharedData
        {
            PopulateBestPathFeatures = true, Transient = transient,
        };

        var lattice = new JapaneseLatticeMecari();
        var unknownTokens = new TextDictionary();
        var latticeBuilder = new TrainerLatticeBuilder(analyzer);
        latticeBuilder.Build(oracle, lattice, unknownTokens);

        var inst = new StructuredLearningInstance(isTest: false, analyzer, oracle, lattice, shardId: 0, sharedData,
                                                  instanceIndex: 0);
        inst.ThreadSafeInit();
        InstanceInterface.Result result = inst.Decode(fi.MutableWeightVector);
        result.Gradient.Sort();

        Assert.Equal("0:1 2:1 4:1 5:-1", result.Gradient.ToString());
        Assert.Equal(4.0f, result.Loss);
        Assert.Equal(0, result.Cmatrix.Exact);
        Assert.Equal(0, result.Cmatrix.TruePositive);
        Assert.Equal(3, result.Cmatrix.FalseNegative);
        Assert.Equal(1, result.Cmatrix.FalsePositive);
        Assert.Equal(0, result.Cmatrix.TrueNegative);
        Assert.Equal(6, mockFe.PopulateFeatureVectorCalls);
    }

    [Fact]
    public void LatticeBuilderSkipAllocateFeatureVectorsTest()
    {
        HamlexJapaneseLexicon lexicon = BuildLexicon(("あ", "あ"));
        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var mockFe = new SurfaceMockFeatureExtractor(fi);
        var analyzer = new JapaneseAnalyzerLinearForTrain(
            new JapaneseLatticePopulatorResources(lexicon, null, null, null, null, PronType.Prons), mockFe,
            new NullAccentFeatureExtractor());

        AnnotatedSentence oracle = ParseTextProtoOrDie<AnnotatedSentence>("""
             tokens { surface: "あ" pron_parts { pron: "あ" } }
            """);

        var lattice = new JapaneseLatticeMecari();
        var unknownTokens = new TextDictionary();
        var latticeBuilder = new TrainerLatticeBuilder(analyzer, populateBestPathFeatures: true);
        latticeBuilder.Build(oracle, lattice, unknownTokens);
        foreach (JapaneseNodeMecari node in lattice.EachBeginNode())
        {
            Assert.Equal(0, node.FeatureVector.Count);
        }
    }

    [Fact]
    public void ParallelLatticeBuilderAssignsShardIdTest()
    {
        HamlexJapaneseLexicon lexicon = BuildLexicon(("あ", "あ"));
        var fi = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
        var mockFe = new SurfaceMockFeatureExtractor(fi);
        var analyzer = new JapaneseAnalyzerLinearForTrain(
            new JapaneseLatticePopulatorResources(lexicon, null, null, null, null, PronType.Prons), mockFe,
            new NullAccentFeatureExtractor());

        var corpus = new TrainingCorpus();
        corpus.Sentences.Add(ParseTextProtoOrDie<AnnotatedSentence>("""
             tokens { surface: "あ" pron_parts { pron: "あ" } }
            """));
        corpus.Sentences.Add(ParseTextProtoOrDie<AnnotatedSentence>("""
             tokens { surface: "あ" pron_parts { pron: "あ" } }
            """));

        var unknownTokens = new TextDictionary();
        var parallelBuilder = TrainerLatticeBuilder.Parallel(2, analyzer);
        int calls = 0;
        parallelBuilder.Build(corpus, unknownTokens, (i, lattice, shardId) =>
        {
            Assert.True(shardId < 2);
            Interlocked.Increment(ref calls);
        });
        Assert.Equal(2, calls);
    }
}
