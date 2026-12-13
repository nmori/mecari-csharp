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

// C# port of mecari/trainer.h/.cc.
//
// * C++ `AnalyzerT` template parameters are fixed to `JapaneseAnalyzerLinearForTrain`
//   (its feature extractor is the `IJapaneseNodeFeatureExtractor` interface,
//   so tests can still use a mock extractor).
// * `absl::Status` returns throw `StatusException`; `CHECK_OK` failures also
//   throw.
// * C++ fibers (`thread::Bundle`, `BoundedBundle`, `Channel`) are `Task`s /
//   `Parallel.For`. As in C++, instances that share a lattice builder (shard)
//   share its allocator, so allocating phases run one task per shard.
// * Determinism: like C++, training is deterministic. Feature IDs from the
//   concurrent collector are assigned in sorted fingerprint order, the warm-up
//   is single-threaded, feature vectors are (stably) sorted before training,
//   the online trainer is sequential with the C++ mt19937_64 + absl
//   uniform_int shuffle, and the evaluation diffs are shuffled with the same
//   generator. Shard ids (which worker built a lattice) are not deterministic,
//   in C++ either; they only select the thread that processes an instance.

using System.Text;
using Google.FlatBuffers;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Mecari.Corpus;
using Mecari.Deps.Abseil;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.PitchAccent;
using Mecari.PitchAccent.Train;
using Mecari.PronConverter;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Subako.Nlp.Textproto;
using SubakoNlp.Evaluation;
using Fbs = global::mecari;
using AnalyzerT = Mecari.JapaneseAnalyzerLinearForTrain;
using NodeT = Mecari.JapaneseNodeMecari;

namespace Mecari;

public sealed class TrainerLatticeBuilder : BaseTrainerLatticeBuilder<AnalyzerT, JapaneseLatticeMecari, NodeT>
{
    private readonly bool _populateBestPathFeatures;

    public TrainerLatticeBuilder(AnalyzerT analyzer, bool populateBestPathFeatures = true)
        : base(analyzer, JapaneseLatticeMecari.CreateAllocator)
    {
        _populateBestPathFeatures = populateBestPathFeatures;
    }

    // Builds a lattice. The builder must outlive the lattice.
    //
    // `unknownTokens` stores the UNK tokens that are added to the lattice to
    // keep lattice consistent.
    public override void Build(AnnotatedSentence sentence, JapaneseLatticeMecari lattice,
                               TextDictionary unknownTokens)
    {
        base.Build(sentence, lattice, unknownTokens);
        AnalyzerT analyzer = Analyzer;
        analyzer.PopulateNodes(sentence, lattice, unknownTokens);

        lattice.ShrinkToFit();  // Reduces the total memory usage.
    }

    // C++ `ParallelTrainerLatticeBuilder<AnalyzerT>`.
    public static BaseParallelTrainerLatticeBuilder<TrainerLatticeBuilder, JapaneseLatticeMecari> Parallel(
        int numThreads, AnalyzerT analyzer, bool populateBestPathFeatures = true) =>
        new(numThreads, () => new TrainerLatticeBuilder(analyzer, populateBestPathFeatures));
}

// Data shared among all training instances.
public sealed class StructuredLearningInstanceSharedData
{
    public bool PopulateBestPathFeatures;
    public TrainerSharedTransientBuffer Transient = null!;
}

// One instance corresponds to one annotated sentence.
public sealed class StructuredLearningInstance : InstanceInterface
{
    private readonly bool _isTest;
    private AnalyzerT _analyzer;
    private readonly StructuredLearningInstanceSharedData _shared;
    private readonly JapaneseLatticeMecari _lattice;
    private readonly int _shardId;
    private readonly string _exampleSummary;
    private readonly Result _result = new();
    private List<NodeT> _oracleNodes = [];

    // only set if populate_best_path_features is true
#pragma warning disable IDE0052
    private readonly int _instanceIndex;
#pragma warning restore IDE0052

    public StructuredLearningInstance(bool isTest, AnalyzerT analyzer, AnnotatedSentence oracle,
                                      JapaneseLatticeMecari lattice, int shardId,
                                      StructuredLearningInstanceSharedData shared, int instanceIndex)
    {
        _isTest = isTest;
        _analyzer = analyzer;
        _shared = shared;
        _lattice = lattice;
        _shardId = shardId;
        _exampleSummary = oracle.Tokens.Count != 0 ? oracle.Tokens[0].Summary : "";
        _instanceIndex = instanceIndex;
    }

    // The thread-safe part of initialization.
    public void ThreadSafeInit()
    {
        if (_shared.PopulateBestPathFeatures) PopulateFeatureVectors();
        InitOraclePath();
        if (_shared.PopulateBestPathFeatures && !_isTest) InitMarginBonus();
        _lattice.ClearSettings();
    }

    // Decode methods perform Viterbi search with `weights` and
    // Returns gradient, loss, and per-instance metric.
    public override Result Decode(DenseFloatFeatureVector weightVector)
    {
        if (_oracleNodes.Count == 0) return _result;

        // Decode without the annotation constraint to obtain the predicted
        // nodes.
        _lattice.AnnotationMismatchAllowed = true;

        // Calculate loss and gradient with margin bonus.
        if (!_isTest)
        {
            _analyzer.PopulateScoreWithMarginBonus(_lattice);
            List<NodeT> predictedNodesWithBonus = _analyzer.FindBestPath(_lattice);
            Status.Check(predictedNodesWithBonus.Count != 0, "Predicted node unreachable");

            // The loss takes the recall and precision trade-off into account.
            // To ignore the effect of sentence length, we use the raw false positive
            // and false negative numbers.
            Evaluate(_oracleNodes, predictedNodesWithBonus, _result.Cmatrix, _shared.Transient);
            _result.Loss = _result.Cmatrix.FalsePositive + _result.Cmatrix.FalseNegative;

            if (_result.Loss > 0)
            {
                GetGradientVector(_oracleNodes, predictedNodesWithBonus, _result.Gradient);
            }
            else
            {
                _result.Gradient.Clear();
            }
        }

        // Calculate accuracy without margin bonus.
        _analyzer.PopulateScore(_lattice);
        List<NodeT> predictedNodes = _analyzer.FindBestPath(_lattice);
        Evaluate(_oracleNodes, predictedNodes, _result.Cmatrix, _shared.Transient);

        return _result;
    }

    // Populates predicted sentence at the end of training.
    //
    // This method is called in parallel across instances.
    // For thread-safety, the feature indexers must be frozen first.
    public void PopulatePredictedAndOracle(AnnotatedSentence predictedSentence, AnnotatedSentence oracleSentence)
    {
        // This shouldn't normally happen but is possible in dev mode where
        // the dictionary may not contain the data present in the corpus.
        if (_oracleNodes.Count == 0) return;

        // Obtain predicted best path.
        {
            // We assume that scores and feature vectors are already populated
            // for all nodes.

            _lattice.AnnotationInsertedAllowed = false;
            _lattice.AnnotationMismatchAllowed = true;

            List<NodeT> bestPath = _analyzer.FindBestPath(_lattice);
            if (bestPath.Count == 0)
            {
                Status.Check(false, "Predicted node unreachable:\n" + _exampleSummary + "\n" + _lattice.Text +
                                    "\n" + _lattice.DebugString());
            }
            JapaneseNodesToSentence.PopulateAnalyzerResult<JapaneseSubNodeWithAccentLabel>(
                _lattice.Text, bestPath, predictedSentence, useOracleAccent: false);
        }

        // Obtain the best path under oracle constraints.
        {
            // No need to call `PopulateScore` because the scores are already there
            // from the last round of decoding.
            JapaneseNodesToSentence.PopulateAnalyzerResult<JapaneseSubNodeWithAccentLabel>(
                _lattice.Text, _oracleNodes, oracleSentence, useOracleAccent: false);
            if (oracleSentence.Tokens.Count != 0) oracleSentence.Tokens[0].Summary = _exampleSummary;
        }
    }

    // Computes ConfusionMatrix from the `oracle` and `predicted` node
    // sequence.
    public static void Evaluate(IReadOnlyList<NodeT> oracle, IReadOnlyList<NodeT> predicted,
                                ConfusionMatrix cmatrix, TrainerSharedTransientBuffer transient)
    {
        Status.Check(oracle.Count != 0);
        Status.Check(predicted.Count != 0);

        int oracleSize = 0;
        int predictedSize = 0;
        int truePositiveSize = 0;
        HashSet<NodeT> inOracle = transient.NodesetBuffer();

        foreach (NodeT node in oracle)
        {
            if (node.HasAttribute(JapaneseNodeAttribute.PartialNode)) continue;
            ++oracleSize;
            inOracle.Add(node);
        }

        foreach (NodeT node in predicted)
        {
            if (node.HasAttribute(JapaneseNodeAttribute.PartialNode)) continue;
            ++predictedSize;
            if (inOracle.Contains(node)) ++truePositiveSize;
        }

        // cmatrix->Clear();
        cmatrix.Exact = 0;
        cmatrix.TrueNegative = 0;
        cmatrix.TruePositive = truePositiveSize;
        cmatrix.FalseNegative = oracleSize - truePositiveSize;
        cmatrix.FalsePositive = predictedSize - truePositiveSize;
        if (cmatrix.FalsePositive == 0 && cmatrix.FalseNegative == 0) cmatrix.Exact = 1;
    }

    private static void AddFeatures(NodeT node, float sign, SparseIndexedFloatFeatureVector grad)
    {
        foreach ((uint index, float value) in node.FeatureVector)
        {
            grad.Add(index, sign * value);
        }
    }

    // Computes the gradient vector from the `oracle` and `predicted` node
    // sequence.
    public static void GetGradientVector(IReadOnlyList<NodeT> oracle, IReadOnlyList<NodeT> predicted,
                                         SparseIndexedFloatFeatureVector grad)
    {
        Status.Check(oracle.Count != 0);
        Status.Check(predicted.Count != 0);

        grad.Clear();

        // Merge-walk both paths by position. Skip shared nodes (true positives)
        // entirely; only accumulate gradient for differing nodes.
        // Do not populate gradient from PARTIAL nodes.
        // (C++ `{index, -value}` / `{index, value}`: `sign * value` is exact.)
        int pI = 0;
        int oI = 0;
        while (pI < predicted.Count && oI < oracle.Count)
        {
            NodeT pNode = predicted[pI];
            NodeT oNode = oracle[oI];

            if (ReferenceEquals(pNode, oNode))
            {
                // Shared node: true positive, no gradient contribution.
                ++pI;
                ++oI;
            }
            else if (pNode.Begin < oNode.Begin)
            {
                if (!pNode.HasAttribute(JapaneseNodeAttribute.PartialNode)) AddFeatures(pNode, -1.0f, grad);
                ++pI;
            }
            else if (pNode.Begin > oNode.Begin)
            {
                if (!oNode.HasAttribute(JapaneseNodeAttribute.PartialNode)) AddFeatures(oNode, 1.0f, grad);
                ++oI;
            }
            else
            {
                // Same begin(), different node.
                if (!pNode.HasAttribute(JapaneseNodeAttribute.PartialNode)) AddFeatures(pNode, -1.0f, grad);
                if (!oNode.HasAttribute(JapaneseNodeAttribute.PartialNode)) AddFeatures(oNode, 1.0f, grad);
                ++pI;
                ++oI;
            }
        }
        while (pI < predicted.Count)
        {
            NodeT pNode = predicted[pI++];
            if (pNode.HasAttribute(JapaneseNodeAttribute.PartialNode)) continue;
            AddFeatures(pNode, -1.0f, grad);
        }
        while (oI < oracle.Count)
        {
            NodeT oNode = oracle[oI++];
            if (oNode.HasAttribute(JapaneseNodeAttribute.PartialNode)) continue;
            AddFeatures(oNode, 1.0f, grad);
        }

        grad.Compress();
    }

    public void SetAnalyzer(AnalyzerT analyzer) => _analyzer = analyzer;

    public List<NodeT> OracleNodes => _oracleNodes;

    public JapaneseLatticeMecari MutableLattice => _lattice;

    public int ShardId => _shardId;

    // Populates all the feature vectors. Thread-safe when sharded by builder.
    // Requires: Analyzer's feature indexer `id` method is thread-safe.
    public void PopulateFeatureVectors()
    {
        // Temporally disable partial parsing mode to obtain complete feature
        // vector.
        _lattice.AnnotationMismatchAllowed = true;
        _lattice.AnnotationInsertedAllowed = true;

        // Populate feature vectors for all the nodes that are used for training.
        // The feature vectors will not change until the end of the training.
        _analyzer.PopulateFeatureVectorsForTrain(_lattice);
    }

    // Sorts feature vectors by index for consistent training outcomes.
    public void SortFeatureVectors() => _analyzer.SortFeatureVectorsForTrain(_lattice);

    // Sets `oracle_nodes` to the best path under oracle constraints. Thread-safe.
    public void UpdateOraclePath()
    {
        // Obtain the oracle nodes.
        _lattice.AnnotationMismatchAllowed = false;
        _lattice.AnnotationInsertedAllowed = true;
        _oracleNodes = _analyzer.FindBestPath(_lattice);
    }

    private void InitOraclePath()
    {
        UpdateOraclePath();

        // TODO: oracle_nodes_ should not be empty. constraint_node causes
        // empty results.
        if (_oracleNodes.Count == 0)
        {
            Console.Error.WriteLine("WARNING: Oracle node unreachable:\n" + _exampleSummary + "\nLattice:\n" +
                                    _lattice.DebugString());
        }
    }

    // Adds margin bonus to all non-oracle nodes. Thread-safe.
    private void InitMarginBonus()
    {
        // Here we use a margin-based structured training to make the model more
        // robust. The idea is simple. Given all the nodes in the lattice, adds an
        // extra bonus to the node score when the node is NOT oracle. The trainer
        // needs to find the weights so that the score exceeds this bonus score.
        var best = new HashSet<NodeT>(_oracleNodes, ReferenceEqualityComparer.Instance);
        foreach (NodeT node in _lattice.EachBeginNode())
        {
            if (best.Contains(node))
            {
                node.RemoveAttribute(JapaneseNodeAttribute.MarginBonusNode);
            }
            else
            {
                node.AddAttribute(JapaneseNodeAttribute.MarginBonusNode);
            }
        }
    }
}

public sealed class Trainer
{
    // Performs training with the current data and returns
    // new trained model.
    public sealed class TrainResult
    {
        // Finished `JapaneseFeatureExtractorData` (null: not trained).
        public FlatBufferBuilder? NodeScorer;

        // Finished `JapaneseAccentFeatureExtractorData` (null: not trained).
        public FlatBufferBuilder? AccentScorer;
        public ModelMetadata ModelMetadata = new();
        public Metrics EvalMetrics = new();
        public Metrics TestEvalMetrics = new();
        public string EvalDiff = "";
        public string TestEvalDiff = "";
    }

    private const string TrainTimerName = "train";

    private readonly TrainerSpec _trainerSpec;
    private readonly Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData _initialModelData;
    private readonly OwnedJapaneseLatticePopulatorResources _latticePopulatorResources;

    // Pitch-accent only corpora.
    private TrainingCorpus? _accentOnlyTrainingData;
    private TrainingCorpus? _accentOnlyTestData;

    private List<AnnotatedSentence> _prunedSentences = [];

    private ConcurrentFeatureCollector? _concurrentFeatureCollector;
    private MutableFeatureWeights? _mutableFeatureWeights;
    private FeatureIndexer? _finalFeatureIndexer;

    private readonly JapaneseFeatureExtractor _featureExtractor;
    private OnlineTrainer? _onlineTrainer = new();
    private AnalyzerT _analyzer;
    private BaseParallelTrainerLatticeBuilder<TrainerLatticeBuilder, JapaneseLatticeMecari>? _latticeBuilder;
    private readonly TrainerSharedTransientBuffer _transientBuffer = new();

    private readonly JapaneseTrainerSpec _japaneseTrainerSpec;
    private readonly PitchAccentTrainer _japanesePitchAccentTrainer;

    // `initialModelData`'s buffer must stay alive (it does while referenced).
    public Trainer(TrainerSpec initialTrainerSpec,
                   Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData initialModelData)
    {
        _trainerSpec = initialTrainerSpec;
        _initialModelData = initialModelData;
        _latticePopulatorResources = OwnedJapaneseLatticePopulatorResources.Build(
            initialModelData.GetLatticePopulatorAsJapaneseLatticePopulatorData() ??
            throw Status.InvalidArgument("Missing lattice_populator"));
        JapaneseTrainerSpec? japaneseTrainerSpec = null;
        Status.Check(initialTrainerSpec.LanguageSpec != null &&
                     initialTrainerSpec.LanguageSpec.TryUnpack(out japaneseTrainerSpec));
        _japaneseTrainerSpec = japaneseTrainerSpec!;

        Fbs.JapaneseFeatureExtractorData jaFeData = initialModelData.GetNodeScorerAsJapaneseFeatureExtractorData() ??
                                                     throw Status.InvalidArgument("Missing node_scorer");
        _concurrentFeatureCollector = jaFeData.Indexer is null
            ? new ConcurrentFeatureCollector(TrainerCommon.TrainerHashFunction)
            : new ConcurrentFeatureCollector(jaFeData.Indexer);
        _featureExtractor = new JapaneseFeatureExtractor(
            _concurrentFeatureCollector, jaFeData.Config ?? throw Status.InvalidArgument("Missing config"));
        _featureExtractor.CollectOnly = true;

        _japanesePitchAccentTrainer = new PitchAccentTrainer(
            _latticePopulatorResources.AsResources(), _japaneseTrainerSpec,
            initialModelData.GetAccentScorerAsJapaneseAccentFeatureExtractorData() ??
            throw Status.InvalidArgument("Missing accent_scorer"));

        var analyzer = new AnalyzerT(_latticePopulatorResources.AsResources(), _featureExtractor,
                                     _japanesePitchAccentTrainer.MutableFeatureExtractor);
        _japanesePitchAccentTrainer.SetAnalyzer(analyzer);
        _analyzer = analyzer;
    }

    // Throws if the trainer is not usable (C++ `status()`).
    public void CheckStatus() => _analyzer.CheckStatus();

    // Adds annotated sentence to the trainer.
    // The trainer takes ownership of the lattice.
    // The lattice's allocator must outlive the lattice.
    public void Add(bool isTest, int index, AnnotatedSentence oracle, JapaneseLatticeMecari lattice, int shardId,
                    StructuredLearningInstanceSharedData sharedData)
    {
        var instance = new StructuredLearningInstance(isTest, _analyzer, oracle, lattice, shardId, sharedData, index);
        if (isTest)
        {
            _onlineTrainer!.SetTest(index, instance);
        }
        else
        {
            _onlineTrainer!.Set(index, instance);
        }
    }

    private void RepopulateFeatureVectors()
    {
        int numShards = Math.Max(1, _latticeBuilder?.Builders.Count ?? 1);
        var shards = new List<List<StructuredLearningInstance>>(numShards);
        for (int i = 0; i < numShards; ++i) shards.Add([]);

        foreach (InstanceInterface x in _onlineTrainer!.X)
        {
            var inst = (StructuredLearningInstance)x;
            shards[inst.ShardId % numShards].Add(inst);
        }
        foreach (InstanceInterface x in _onlineTrainer.XTest)
        {
            var inst = (StructuredLearningInstance)x;
            shards[inst.ShardId % numShards].Add(inst);
        }

        var tasks = new List<Task>();
        foreach (List<StructuredLearningInstance> instances in shards)
        {
            if (instances.Count == 0) continue;
            tasks.Add(Task.Run(() =>
            {
                foreach (StructuredLearningInstance inst in instances)
                {
                    inst.PopulateFeatureVectors();
                    inst.SortFeatureVectors();
                }
            }));
        }
        PitchAccentTrainer.WaitAllRethrow(tasks);
    }

    internal static PronType TrainerSpecProtoToPronType(JapaneseTrainerSpec.Types.PronType pronType) =>
        pronType switch
        {
            JapaneseTrainerSpec.Types.PronType.Prons => PronType.Prons,
            JapaneseTrainerSpec.Types.PronType.Readings => PronType.Readings,
            JapaneseTrainerSpec.Types.PronType.Tenji => PronType.Tenji,
            _ => PronType.Prons,
        };

    private static VectorOffset BuildNestedJapaneseLatticePopulatorDataFromTrainerSpec(
        FlatBufferBuilder dictionaryFbb, JapaneseTrainerSpec japaneseTrainerSpec, FlatBufferBuilder fbb) =>
        JapaneseLatticePopulatorDataBuilder.BuildNestedJapaneseLatticePopulatorDataFromFiles(
            dictionaryFbb, japaneseTrainerSpec.SuffixWordVerbalizerDataPath, japaneseTrainerSpec.MonetaryDataPath,
            japaneseTrainerSpec.TimeZoneDataPath, japaneseTrainerSpec.ForeignToKanaModelPath,
            PronTypes.PronTypeToJapaneseOutputType(TrainerSpecProtoToPronType(japaneseTrainerSpec.PronType)), fbb);

    // Compiles text dictionary into binary dictionary.
    private static FlatBufferBuilder CompileDictionary(TextDictionary textDictionary)
    {
        var dictionaryFbb = new FlatBufferBuilder(1024);
        var dictionaryStats = new CompileJapaneseLexiconStats();
        Offset<Fbs.HamlexJapaneseLexiconDataFb> dictDataOffset = JapaneseDictionaryBuilder.Build(
            textDictionary, dictionaryFbb, populateMecabContextInfo: false, dictionaryStats);
        Console.Error.WriteLine(TextprotoPrint.Utf8TextProto(dictionaryStats));
        dictionaryFbb.Finish(dictDataOffset.Value);
        return dictionaryFbb;
    }

    private static T RootOf<T>(FlatBufferBuilder fbb, Func<ByteBuffer, T> getRoot)
    {
        ArraySegment<byte> bytes = FlatbuffersBuild.GetFinishedBytes(fbb);
        return getRoot(new ByteBuffer(bytes.Array!, bytes.Offset));
    }

    public TrainResult Train(TrainerSpec trainerSpec, int numLatticeBuilderThreads,
                             TextDictionary dictionaryEntriesToAddAfterPathTraining, TextDictionary textDictionary)
    {
        Status.RetCheck(_onlineTrainer!.Size > 0, $"({_onlineTrainer.Size} vs. 0)", "online_trainer_->size() > 0");

        // Use a mutable non-concurrent feature indexer for training.
        // The concurrent feature indexer does not support weight updates.
        {
            Console.Error.WriteLine("Building MutableFeatureWeights...");
            _mutableFeatureWeights = _concurrentFeatureCollector!.ToMutableFeatureWeights();
            _concurrentFeatureCollector = null;
            _featureExtractor.SetFeatureIndexer(_mutableFeatureWeights);
            _featureExtractor.CollectOnly = false;
            Console.Error.WriteLine("Populating feature vectors with actual IDs...");
            RepopulateFeatureVectors();
        }

        JapaneseTrainerSpec? japaneseTrainerSpecUnpacked = null;
        Status.RetCheck(trainerSpec.LanguageSpec != null &&
                        trainerSpec.LanguageSpec.TryUnpack(out japaneseTrainerSpecUnpacked));
        JapaneseTrainerSpec japaneseTrainerSpec = japaneseTrainerSpecUnpacked!;

        MaybePopulateDefaultTrainerSpec(japaneseTrainerSpec);

        _analyzer.MarginBonus = japaneseTrainerSpec.PathTrainerSpec.MarginBonus;

        var result = new TrainResult();
        ModelMetadata modelMetadata = result.ModelMetadata;
        modelMetadata.Metrics ??= new Metrics();

        if (!japaneseTrainerSpec.PathTrainerSpec.SkipTrain)
        {
            using var timer = new EvaluationTimer(modelMetadata.Metrics.Metrics_);
            timer.Start(TrainTimerName);

            float bestTestAccuracy;
            {
                OptimizerInterface optimizer = OptimizerFromParamsUtil.OptimizerFromParams(
                    japaneseTrainerSpec.PathTrainerSpec.OptimizerParams ?? new SubakoNlp.OptimizerParamsProto());
                bestTestAccuracy = _onlineTrainer.Train(optimizer, _mutableFeatureWeights.MutableWeightVector);
            }
            MetricUtil.AddMetric("test/trainer-best-accuracy", bestTestAccuracy, modelMetadata.Metrics);

            // Serialize feature extractor data.
            int nonZeroWeights;
            {
                var fbb = new FlatBufferBuilder(1024);
                result.NodeScorer = fbb;
                Offset<Fbs.JapaneseFeatureExtractorConfig> jaFeConfigOffset = JapaneseFeatureExtractorDataManip.Copy(
                    fbb, _initialModelData.GetNodeScorerAsJapaneseFeatureExtractorData()!.Value.Config);
                Offset<global::subako_nlp.FeatureIndexerData> fiDataOffset = _mutableFeatureWeights.Save(fbb);

                fbb.Finish(Fbs.JapaneseFeatureExtractorData.CreateJapaneseFeatureExtractorData(
                    fbb, jaFeConfigOffset, fiDataOffset).Value);

                // Use an immutable feature extractor from now on.
                _finalFeatureIndexer = FeatureIndexer.New(
                    RootOf(fbb, Fbs.JapaneseFeatureExtractorData.GetRootAsJapaneseFeatureExtractorData).Indexer);
                Console.Error.WriteLine(_finalFeatureIndexer.SizeDebugString());
                nonZeroWeights = _finalFeatureIndexer.Size;
                _featureExtractor.SetFeatureIndexer(_finalFeatureIndexer);
                _mutableFeatureWeights = null;
            }
            MetricUtil.AddMetric("train/non-zero-weights-thousands", nonZeroWeights / 1000, modelMetadata.Metrics);
        }
        else
        {
            Console.Error.WriteLine("Skipping best path prediction training because " +
                                    "PathTrainerSpec.skip_train is true");
        }

        if (dictionaryEntriesToAddAfterPathTraining.Entries.Count != 0)
        {
            // Rebuild the dictionary after path training.
            // During path training some entries might have been excluded to improve
            // generalization but these entries need to be present from here onwards
            // for evaluation and pitch accent model training.
            foreach (Token entry in dictionaryEntriesToAddAfterPathTraining.Entries)
            {
                textDictionary.Entries.Add(entry.Clone());
            }
            FlatBufferBuilder dictionaryFbb = CompileDictionary(textDictionary);
            HamlexJapaneseLexicon lexicon = HamlexJapaneseLexicon.From(dictionaryFbb.SizedByteArray());
            _latticePopulatorResources.SetDictionary(lexicon);

            var analyzer = new AnalyzerT(_latticePopulatorResources.AsResources(), _featureExtractor,
                                         _japanesePitchAccentTrainer.MutableFeatureExtractor)
            {
                MarginBonus = japaneseTrainerSpec.PathTrainerSpec.MarginBonus,
            };
            _japanesePitchAccentTrainer.SetAnalyzer(analyzer);
            _analyzer = analyzer;
        }

        if (!japaneseTrainerSpec.PathTrainerSpec.SkipTrain)
        {
            PopulatePredictedAndOracleCorpora(result, trainerSpec);
        }

        // We no longer need the node scorer training instances. Delete the trainer
        // to save RAM.
        _onlineTrainer = null;
        _latticeBuilder = null;

        var jaMetadataProto = new JapaneseModelMetadata();
        if (japaneseTrainerSpec.PitchAccentTrainerSpec.SkipTrain)
        {
            Console.Error.WriteLine("Skipping Japanese pitch accent prediction training because " +
                                    "JapaneseTrainerSpec.skip_accent_train is true");
        }
        else
        {
            AddPitchAccentExamplesFromCommonCorpora(isTest: false, trainerSpec);
            AddPitchAccentExamplesFromCommonCorpora(isTest: true, trainerSpec);
            AddPitchAccentOnlyExamples(isTest: false);
            AddPitchAccentOnlyExamples(isTest: true);
            if (_japanesePitchAccentTrainer.NumExamples == 0)
            {
                Console.Error.WriteLine("Skipping Japanese pitch accent prediction training because " +
                                        "there are no examples with pitch accents");
            }
            else
            {
                result.AccentScorer = _japanesePitchAccentTrainer.Train(japaneseTrainerSpec, numLatticeBuilderThreads,
                                                                        jaMetadataProto);
            }
        }

        modelMetadata.BuildClientInfo = Io.GetBuildInfo();
        TrainerSpec copiedTrainerSpec = trainerSpec.Clone();
        copiedTrainerSpec.LanguageSpec = Any.Pack(japaneseTrainerSpec);
        modelMetadata.TrainerSpec = copiedTrainerSpec;
        modelMetadata.LanguageMetadata = Any.Pack(jaMetadataProto);

        Console.Error.WriteLine(modelMetadata.BuildClientInfo);
        Console.Error.WriteLine(MetricUtil.MetricsToTSV(modelMetadata.Metrics));

        return result;
    }

    // Returns the finished model flatbuffer (MJLL or MJL0, depending on
    // `JapaneseTrainerSpec.output_model_type`).
    public FlatBufferBuilder BuildModelData(TrainResult trainResult, TextDictionary textDictionary)
    {
        var fbb = new FlatBufferBuilder(1024);
        FlatBufferBuilder dictionaryFbb = CompileDictionary(textDictionary);
        VectorOffset latticePopulatorOffset =
            BuildNestedJapaneseLatticePopulatorDataFromTrainerSpec(dictionaryFbb, _japaneseTrainerSpec, fbb);

        // (The C++ arguments are evaluated left to right by Clang; the byte
        // layout of the output depends on this order.)
        VectorOffset NodeScorerVector() =>
            trainResult.NodeScorer is { } nodeScorer
                ? FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(nodeScorer, fbb)
                : FlatbuffersBuild.CreateVectorFromVector(_initialModelData.GetNodeScorerBytes() ?? default, fbb);
        VectorOffset AccentScorerVector() =>
            trainResult.AccentScorer is { } accentScorer
                ? FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(accentScorer, fbb)
                : FlatbuffersBuild.CreateVectorFromVector(_initialModelData.GetAccentScorerBytes() ?? default, fbb);

        switch (_japaneseTrainerSpec.OutputModelType)
        {
            case JapaneseTrainerSpec.Types.OutputModelType.OutputLinear:
            {
                VectorOffset nodeScorer = NodeScorerVector();
                VectorOffset accentScorer = AccentScorerVector();
                Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                    .FinishJapaneseAnalyzerWithLinearNodeAndAccentScorerDataBuffer(
                        fbb, Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                                 .CreateJapaneseAnalyzerWithLinearNodeAndAccentScorerData(
                                     fbb, latticePopulatorOffset, nodeScorer, accentScorer));
                break;
            }
            case JapaneseTrainerSpec.Types.OutputModelType.OutputLinearPronOnly:
            {
                VectorOffset nodeScorer = NodeScorerVector();
                Fbs.JapaneseAnalyzerWithLinearNodeScorerData.FinishJapaneseAnalyzerWithLinearNodeScorerDataBuffer(
                    fbb, Fbs.JapaneseAnalyzerWithLinearNodeScorerData.CreateJapaneseAnalyzerWithLinearNodeScorerData(
                             fbb, latticePopulatorOffset, nodeScorer));
                break;
            }
            default:
                throw Status.InvalidArgument("Invalid output model type");
        }
        return fbb;
    }

    private void ProcessInstanceForEvaluation(InstanceInterface instance, int sentenceIndex,
                                              AnnotatedSentence oracleSentence,
                                              AllMetricAggregator metricAggregator, string[] outDiffEntries)
    {
        var inst = (StructuredLearningInstance)instance;
        var predictedSentence = new AnnotatedSentence();
        var oracleConstrainedSentence = new AnnotatedSentence();

        // Update the analyzer because it may have been updated via
        // `dictionary_entries_to_add_after_path_training`.
        inst.SetAnalyzer(_analyzer);

        inst.PopulatePredictedAndOracle(predictedSentence, oracleConstrainedSentence);
        if (inst.OracleNodes.Count == 0) return;

        metricAggregator.Add(oracleSentence, predictedSentence);
        bool ignoreSentenceAccents = !SentenceHasAccentsUtil.SentenceHasAccents(oracleSentence);
        string? diff = null;
        try
        {
            diff = Evaluator.Diff(oracleConstrainedSentence, predictedSentence, ignoreSentenceAccents);
        }
        catch (StatusException)
        {
        }
        if (!string.IsNullOrEmpty(diff))
        {
            var diffEntry = new StringBuilder();
            diffEntry.Append("@ Sentence ").Append(sentenceIndex + 1).Append(':');
            string summary = oracleSentence.Tokens[0].Summary;
            if (summary.Length != 0) diffEntry.Append(' ').Append(summary);
            diffEntry.Append('\n').Append(diff).Append('\n');
            outDiffEntries[sentenceIndex] = diffEntry.ToString();
        }
        inst.MutableLattice.Clear();
    }

    private void ProcessCorpusForEvaluation(IReadOnlyList<InstanceInterface> instances, TrainingCorpus oracleCorpus,
                                            string prefix, out Metrics outMetrics, out string outDiff)
    {
        outMetrics = new Metrics();
        outDiff = "";
        int numSentences = instances.Count;
        if (numSentences == 0) return;
        Status.RetCheck(oracleCorpus.Sentences.Count == numSentences,
                        $"({oracleCorpus.Sentences.Count} vs. {numSentences})",
                        "oracle_corpus.sentences_size() == num_sentences");

        var sentenceMetrics = new AllMetricAggregator[numSentences];
        for (int i = 0; i < numSentences; ++i) sentenceMetrics[i] = new AllMetricAggregator(ignoreAccents: true);
        var corpusDiffs = new string[numSentences];
        for (int i = 0; i < numSentences; ++i) corpusDiffs[i] = "";

        System.Threading.Tasks.Parallel.For(
            0, numSentences,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, numSentences) },
            i => ProcessInstanceForEvaluation(instances[i], i, oracleCorpus.Sentences[i], sentenceMetrics[i],
                                              corpusDiffs));

        var allMetrics = new AllMetricAggregator(ignoreAccents: true);
        foreach (AllMetricAggregator sm in sentenceMetrics) allMetrics.Merge(sm);
        outMetrics = allMetrics.Save(prefix);

        var order = new List<int>(numSentences);
        for (int i = 0; i < numSentences; ++i) order.Add(i);
        var randGen = new Mt19937_64(Mt19937_64.DefaultSeed);
        Shuffle(order, randGen);

        var diffBuilder = new StringBuilder();
        for (int i = 0; i < numSentences; ++i)
        {
            if (corpusDiffs[order[i]].Length != 0)
            {
                diffBuilder.Append(corpusDiffs[order[i]]);
            }
        }
        if (diffBuilder.Length != 0) diffBuilder.Length -= 1;
        outDiff = diffBuilder.ToString();
    }

    private static void Shuffle(List<int> v, Mt19937_64 rnd)
    {
        int size = v.Count;
        for (int i = 1; i < size; ++i)
        {
            int j = StdRandom.AbslUniformInt(0, i, rnd);
            (v[i], v[j]) = (v[j], v[i]);
        }
    }

    // Populates predicted and oracle train/test corpora.
    // `Train` must be called first.
    public void PopulatePredictedAndOracleCorpora(TrainResult result, TrainerSpec trainerSpec)
    {
        if ((_japaneseTrainerSpec.PathTrainerSpec?.SkipTrain ?? false) ||
            (_japaneseTrainerSpec.PitchAccentTrainerSpec?.SkipTrain ?? false))
        {
            return;
        }
        Console.Error.WriteLine("Generating predicted train and test corpora for the path model");

        var trainingCorpus = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(string.Join(",", trainerSpec.TrainingData), trainingCorpus);
        foreach (AnnotatedSentence sentence in _prunedSentences)
        {
            trainingCorpus.Sentences.Add(sentence.Clone());
        }

        var testCorpus = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(string.Join(",", trainerSpec.TestData), testCorpus);

        ProcessCorpusForEvaluation(_onlineTrainer!.X, trainingCorpus, "train", out result.EvalMetrics,
                                   out result.EvalDiff);
        ProcessCorpusForEvaluation(_onlineTrainer.XTest, testCorpus, "test", out result.TestEvalMetrics,
                                   out result.TestEvalDiff);
    }

    public void Resize(int numSentences) => _onlineTrainer!.Resize(numSentences);

    public void ResizeTest(int numSentences) => _onlineTrainer!.ResizeTest(numSentences);

    // Return the size of training data.
    public int Size => _onlineTrainer!.Size;

    // Return the size of test data.
    public int TestSize => _onlineTrainer!.TestSize;

    public AnalyzerT Analyzer => _analyzer;

    public bool PopulateBestPathFeatures => !(_japaneseTrainerSpec.PathTrainerSpec?.SkipTrain ?? false);

    public StructuredLearningInstanceSharedData MakeSharedData() =>
        new() { PopulateBestPathFeatures = PopulateBestPathFeatures, Transient = _transientBuffer };

    public StructuredLearningInstanceSharedData MakeSharedTestData() =>
        new() { PopulateBestPathFeatures = PopulateBestPathFeatures, Transient = _transientBuffer };

    public void SetAccentOnlyTrainingData(TrainingCorpus corpus) => _accentOnlyTrainingData = corpus;

    public void SetAccentOnlyTestData(TrainingCorpus corpus) => _accentOnlyTestData = corpus;

    public void SetPrunedSentences(IEnumerable<AnnotatedSentence> sentences) => _prunedSentences = [.. sentences];

    // As proto3 has no default value support, here feeds default values.
    public static void MaybePopulateDefaultTrainerSpec(JapaneseTrainerSpec japaneseTrainerSpec)
    {
        // Default values.
        const float kDefaultMarginBonus = 0.25f;

        japaneseTrainerSpec.PathTrainerSpec ??= new PathTrainerSpec();
        japaneseTrainerSpec.PitchAccentTrainerSpec ??= new PitchAccentTrainerSpec();

        if (japaneseTrainerSpec.PathTrainerSpec.MarginBonus == 0.0f)
        {
            japaneseTrainerSpec.PathTrainerSpec.MarginBonus = kDefaultMarginBonus;
        }

        if (japaneseTrainerSpec.PitchAccentTrainerSpec.MarginBonus == 0.0f)
        {
            japaneseTrainerSpec.PitchAccentTrainerSpec.MarginBonus = kDefaultMarginBonus;
        }
    }

    private static void PrintMostFrequentUnknownTokens(TextDictionary unknownTokens, int numToPrint)
    {
        if (unknownTokens.Entries.Count == 0) return;
        // (C++ `flat_hash_map` + `std::sort`: ties are in first-seen order here.)
        var unknownTokenCountsMap = new Dictionary<ByteString, (int Order, int Count)>();
        foreach (Token entry in unknownTokens.Entries)
        {
            ByteString key = entry.ToByteString();
            unknownTokenCountsMap[key] = unknownTokenCountsMap.TryGetValue(key, out var v)
                ? (v.Order, v.Count + 1)
                : (unknownTokenCountsMap.Count, 1);
        }

        List<(ByteString Serialized, int Count)> unknownTokensCounts =
            [.. unknownTokenCountsMap.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Value.Order)
                                     .Select(kv => (kv.Key, kv.Value.Count))];

        var top = unknownTokensCounts.Take(numToPrint).ToList();
        Console.Error.WriteLine($"Top {top.Count} of {unknownTokens.Entries.Count} unknown tokens with counts from " +
                                $"{top[0].Count} to {top[^1].Count}");
        foreach ((ByteString serialized, int count) in top)
        {
            Token token = Token.Parser.ParseFrom(serialized);
            string ltsv = CorpusToLtsv.ToLtsv(token, CorpusToLtsv.LtsvCorpusSentenceFlags);
            Console.Error.WriteLine(ltsv + "\tcount:" + count);
        }
    }

    public void InitLatticeBuilder(int numLatticeBuilderThreads) =>
        _latticeBuilder = TrainerLatticeBuilder.Parallel(numLatticeBuilderThreads, _analyzer,
                                                         PopulateBestPathFeatures);

    // Prepares a dataset for training, in parallel.
    public void PrepareDataset(TrainingCorpus corpus, bool isTest, TextDictionary unknownTokens,
                               StructuredLearningInstanceSharedData sharedData, int warmupSize = 0)
    {
        Console.Error.WriteLine($"Populating {TrainerCommon.ItoaWithCommas(corpus.Sentences.Count)} lattices");
        int numSentences = corpus.Sentences.Count;
        if (isTest)
        {
            ResizeTest(numSentences);
        }
        else
        {
            Resize(numSentences);
        }
        _latticeBuilder!.Build(corpus, unknownTokens, (i, lattice, shardId) =>
        {
            AnnotatedSentence oracle = corpus.Sentences[i];
            try
            {
                Add(isTest, i, oracle, lattice, shardId, sharedData);
            }
            catch (StatusException e)
            {
                throw new StatusException(e.Code, e.Message + "; \n" + CorpusToLtsv.ToLtsv(oracle));
            }
        });
        Console.Error.WriteLine($"{TrainerCommon.ItoaWithCommas(unknownTokens.Entries.Count)} virtual tokens added.");

        IReadOnlyList<InstanceInterface> instances = isTest ? _onlineTrainer!.XTest : _onlineTrainer!.X;

        Console.Error.WriteLine("Initializing learning instances...");
        {
            // Warm-up the feature IDs.
            // This improves cache locality of the resulting `MutableFeatureWeights`.
            warmupSize = Math.Min(numSentences, warmupSize);
            int stepSize = 0;
            if (warmupSize > 0)
            {
                stepSize = numSentences / warmupSize;
                warmupSize = numSentences / stepSize;
            }
            if (warmupSize > 0)
            {
                Console.Error.WriteLine(
                    $"Single-threaded warm-up with {TrainerCommon.ItoaWithCommas(warmupSize)} sentences...");
                MutableFeatureIndexer fi = _concurrentFeatureCollector!.ToMutableFeatureIndexer();
                _featureExtractor.SetFeatureIndexer(fi);
                for (int i = 0; i < numSentences; i += stepSize)
                {
                    ((StructuredLearningInstance)instances[i]).ThreadSafeInit();
                }
                _concurrentFeatureCollector = new ConcurrentFeatureCollector(fi);
                _featureExtractor.SetFeatureIndexer(_concurrentFeatureCollector);
            }

            // (Collect-only feature population does not allocate from the shared
            // lattice allocators, so instances are initialized independently.)
            System.Threading.Tasks.Parallel.For(
                0, numSentences, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
                {
                    if (stepSize > 0 && (i % stepSize) == 0) return;
                    ((StructuredLearningInstance)instances[i]).ThreadSafeInit();
                });
        }
    }

    private void AddPitchAccentExamplesFromCommonCorpora(bool isTest, TrainerSpec trainerSpec)
    {
        Console.Error.WriteLine($"Re-segmenting pitch accent {(isTest ? "test" : "training")} " +
                                "examples from common corpora...");
        var corpus = new TrainingCorpus();
        IEnumerable<string> dataPaths = isTest ? trainerSpec.TestData : trainerSpec.TrainingData;
        Io.LoadTrainingCorpusFromFile(string.Join(",", dataPaths), corpus);
        if (!isTest)
        {
            foreach (AnnotatedSentence sentence in _prunedSentences)
            {
                corpus.Sentences.Add(sentence.Clone());
            }
        }

        var examples = new TrainingCorpus();
        var failedExamples = new TrainingCorpus();
        PitchAccentExamples.GetAndResegmentPitchAccentExamples<JapaneseLatticeMecari, NodeT,
                                                               JapaneseSubNodeWithAccentLabel>(
            _analyzer, corpus, examples, failedExamples);
        Console.Error.WriteLine($"Re-segmented {TrainerCommon.ItoaWithCommas(examples.Sentences.Count)} pitch accent " +
                                $"{(isTest ? "test" : "training")} examples from common corpora");
        if (failedExamples.Sentences.Count != 0)
        {
            string ltsv = CorpusToLtsv.ToLtsv(failedExamples, CorpusToLtsv.LtsvCorpusSentenceFlags);
            Console.Error.WriteLine("WARNING: " + ltsv);
        }
        _japanesePitchAccentTrainer.AddCorpus(isTest, examples);
    }

    private void AddPitchAccentOnlyExamples(bool isTest)
    {
        Console.Error.WriteLine($"Re-segmenting pitch accent {(isTest ? "test" : "training")} " +
                                "examples from pitch-accent only corpora...");
        TrainingCorpus? corpus = isTest ? _accentOnlyTestData : _accentOnlyTrainingData;
        if (corpus == null)
        {
            PitchAccentTrainerSpec? pitchAccentTrainerSpec = _japaneseTrainerSpec.PitchAccentTrainerSpec;
            IReadOnlyList<string> paths = (isTest
                                               ? pitchAccentTrainerSpec?.AccentOnlyTestData
                                               : pitchAccentTrainerSpec?.AccentOnlyTrainingData) ??
                                          (IReadOnlyList<string>)[];
            if (paths.Count == 0)
            {
                return;
            }
            corpus = new TrainingCorpus();
            Io.LoadTrainingCorpusFromFile(string.Join(",", paths), corpus);
        }

        var examples = new TrainingCorpus();
        var failedExamples = new TrainingCorpus();
        PitchAccentExamples.GetAndResegmentPitchAccentExamples<JapaneseLatticeMecari, NodeT,
                                                               JapaneseSubNodeWithAccentLabel>(
            _analyzer, corpus, examples, failedExamples);
        Console.Error.WriteLine($"Re-segmented {TrainerCommon.ItoaWithCommas(examples.Sentences.Count)} pitch accent " +
                                $"{(isTest ? "test" : "training")} examples from pitch-accent only corpora");
        if (failedExamples.Sentences.Count != 0)
        {
            string ltsv = CorpusToLtsv.ToLtsv(failedExamples, CorpusToLtsv.LtsvCorpusSentenceFlags);
            Console.Error.WriteLine("WARNING: " + ltsv);
        }
        _japanesePitchAccentTrainer.AddCorpus(isTest, examples);
    }

    // Performs training with `trainerSpec`.
    // trainer_spec.(training_data|dictionary_data|model_prefix) are used.
    public static void RunTrainPipeline(TrainerSpec trainerSpec, int numLatticeBuilderThreads = 8)
    {
        Status.RetCheck(trainerSpec.TrainingData.Count > 0, null, "trainer_spec.training_data_size() > 0");
        Status.RetCheck(trainerSpec.TestData.Count > 0, null, "trainer_spec.test_data_size() > 0");
        Status.RetCheck(trainerSpec.DictionaryData.Count > 0, null, "trainer_spec.dictionary_data_size() > 0");
        Status.RetCheck(trainerSpec.ModelPrefix.Length != 0, null, "!trainer_spec.model_prefix().empty()");
        string modelPrefix = Filesystem.ExpandUserHome(trainerSpec.ModelPrefix);

        if (trainerSpec.LanguageSpec == null ||
            !trainerSpec.LanguageSpec.TryUnpack(out JapaneseTrainerSpec japaneseTrainerSpecUnpacked))
        {
            throw Status.InvalidArgument("Failed to parse language_spec as JapaneseTrainerSpec");
        }
        JapaneseTrainerSpec japaneseTrainerSpec = japaneseTrainerSpecUnpacked;

        PronType pronType = TrainerSpecProtoToPronType(japaneseTrainerSpec.PronType);
        OwnedPronAlignerData? pronAlignerData = null;
        if (pronType == PronType.Tenji && japaneseTrainerSpec.PronAlignerDataPath.Length != 0)
        {
            pronAlignerData =
                PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(japaneseTrainerSpec.PronAlignerDataPath);
        }

        // Loads text dictionary.
        TextDictionary textDictionary = Io.LoadTextDictionaryFromFile(
            string.Join(",", trainerSpec.DictionaryData), pronType, pronAlignerData?.Data);

        // Loads training corpus.
        var trainingCorpus = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(string.Join(",", trainerSpec.TrainingData), trainingCorpus);

        // Loads test corpus (held-out set used for selecting the best checkpoint).
        var testCorpus = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(string.Join(",", trainerSpec.TestData), testCorpus);

        // Registers all OOVs to the current dictionary just in case.
        // TODO: Temporarily disabled as they add many noises.
        //  ABSL_RETURN_IF_ERROR(
        //      io::PopulateTokenFromCorpus(training_corpus, &text_dictionary));

        if (!trainerSpec.LanguageSpec.Is(JapaneseTrainerSpec.Descriptor))
        {
            throw Status.InvalidArgument("Invalid language_spec: expected JapaneseTrainerSpec");
        }
        if (japaneseTrainerSpec.SuffixWordVerbalizerDataPath.Length == 0)
        {
            throw Status.InvalidArgument("Missing JapaneseTrainerSpec.suffix_word_verbalizer_data_path");
        }
        if (japaneseTrainerSpec.MonetaryDataPath.Length == 0)
        {
            throw Status.InvalidArgument("Missing JapaneseTrainerSpec.monetary_data_path");
        }
        if (japaneseTrainerSpec.TimeZoneDataPath.Length == 0)
        {
            throw Status.InvalidArgument("Missing JapaneseTrainerSpec.time_zone_data_path");
        }

        // Parse and copy the path feature extractor config.
        var jaFeatureExtractorFbb = new FlatBufferBuilder(1024);
        {
            Offset<Fbs.JapaneseFeatureExtractorConfig> jaFeConfig = JapaneseFeatureExtractorDataManip.FromProto(
                jaFeatureExtractorFbb,
                japaneseTrainerSpec.PathTrainerSpec?.JapaneseFeatureExtractorConfig ??
                new Fbsproto.JapaneseFeatureExtractorConfig());
            Fbs.JapaneseFeatureExtractorData.StartJapaneseFeatureExtractorData(jaFeatureExtractorFbb);
            Fbs.JapaneseFeatureExtractorData.AddConfig(jaFeatureExtractorFbb, jaFeConfig);
            jaFeatureExtractorFbb.Finish(
                Fbs.JapaneseFeatureExtractorData.EndJapaneseFeatureExtractorData(jaFeatureExtractorFbb).Value);
        }

        // Parse and copy the accent feature extractor config.
        var jaAccentFeatureExtractorFbb = new FlatBufferBuilder(1024);
        {
            Offset<Fbs.JapaneseAccentFeatureExtractorConfig> jaAccentFeConfig =
                JapaneseAccentFeatureExtractorDataManip.FromProto(
                    jaAccentFeatureExtractorFbb,
                    japaneseTrainerSpec.PitchAccentTrainerSpec?.JapaneseAccentFeatureExtractorConfig ??
                    new Fbsproto.JapaneseAccentFeatureExtractorConfig());
            Fbs.JapaneseAccentFeatureExtractorData.StartJapaneseAccentFeatureExtractorData(
                jaAccentFeatureExtractorFbb);
            Fbs.JapaneseAccentFeatureExtractorData.AddConfig(jaAccentFeatureExtractorFbb, jaAccentFeConfig);
            jaAccentFeatureExtractorFbb.Finish(Fbs.JapaneseAccentFeatureExtractorData
                                                   .EndJapaneseAccentFeatureExtractorData(jaAccentFeatureExtractorFbb)
                                                   .Value);
        }

        // Japanese-specific dictionary pruning pipeline
        if (!japaneseTrainerSpec.PopulateLexicalAccents)
        {
            // Clear all lexical accents.
            foreach (Token entry in textDictionary.Entries)
            {
                foreach (Token.Types.PronPart pronPart in entry.PronParts)
                {
                    pronPart.LexAccentType.Clear();
                }
            }
        }

        int numSentencesBeforePrune = trainingCorpus.Sentences.Count;
        var lseqDictionary = new TextDictionary();
        if (TrainerSpecProtoToPronType(japaneseTrainerSpec.PronType) == PronType.Tenji)
        {
            // For Tenji, all entries that contain letters that are not Kanji or
            // Kana are removed from the dictionary.
            JapaneseDictionaryPrune.DictionaryPruneForTenji(textDictionary, trainingCorpus, testCorpus);
        }
        else
        {
            // Unambiguous LSEQ entries are removed from the dictionary and added as
            // training examples to improve transliteration disambiguation quality.
            //
            // They're then readded to the dictionary after training to reduce latency.
            lseqDictionary = JapaneseDictionaryPrune.DictionaryPrune(textDictionary, trainingCorpus);
        }

        FlatBufferBuilder dictionaryFbb = CompileDictionary(textDictionary);

        var initialFbb = new FlatBufferBuilder(1024);
        VectorOffset jaLatticePopulatorOffset =
            BuildNestedJapaneseLatticePopulatorDataFromTrainerSpec(dictionaryFbb, japaneseTrainerSpec, initialFbb);

        VectorOffset initialNodeScorer =
            FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(jaFeatureExtractorFbb, initialFbb);
        VectorOffset initialAccentScorer =
            FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(jaAccentFeatureExtractorFbb, initialFbb);
        Offset<Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData> initialModelOffset =
            Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .CreateJapaneseAnalyzerWithLinearNodeAndAccentScorerData(initialFbb, jaLatticePopulatorOffset,
                                                                         initialNodeScorer, initialAccentScorer);
        Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
            .FinishJapaneseAnalyzerWithLinearNodeAndAccentScorerDataBuffer(initialFbb, initialModelOffset);
        Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData initialModelData = RootOf(
            initialFbb, Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                            .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData);

        var trainer = new Trainer(trainerSpec, initialModelData);
        trainer.CheckStatus();
        if (trainingCorpus.Sentences.Count > numSentencesBeforePrune)
        {
            trainer.SetPrunedSentences(trainingCorpus.Sentences.Skip(numSentencesBeforePrune));
        }

        // Adds training data to the trainer class.
        StructuredLearningInstanceSharedData sharedDataTrain = trainer.MakeSharedData();

        trainer.InitLatticeBuilder(numLatticeBuilderThreads);

        var unknownTokensTrain = new TextDictionary();
        trainer.PrepareDataset(trainingCorpus, isTest: false, unknownTokensTrain, sharedDataTrain,
                               warmupSize: 100000);
        PrintMostFrequentUnknownTokens(unknownTokensTrain, 50);

        Console.Error.WriteLine("Loading test corpus");
        StructuredLearningInstanceSharedData sharedDataTest = trainer.MakeSharedTestData();
        var unknownTokensTest = new TextDictionary();
        trainer.PrepareDataset(testCorpus, isTest: true, unknownTokensTest, sharedDataTest);
        PrintMostFrequentUnknownTokens(unknownTokensTest, 20);

        Console.Error.WriteLine("Freeing input corpora arena to release memory before path training...");
        trainingCorpus = null;
        testCorpus = null;

        TrainResult trainResult = trainer.Train(trainerSpec, numLatticeBuilderThreads, lseqDictionary, textDictionary);
        ModelMetadata modelMetadata = trainResult.ModelMetadata;
        Status.Check(modelMetadata.LanguageMetadata.TryUnpack(out JapaneseModelMetadata jaModelMetadata));
        modelMetadata.Metrics ??= new Metrics();
        jaModelMetadata.AccentMetrics ??= new Metrics();

        // Clear CPU and wall time metrics before saving.
        MetricUtil.RemoveMetrics(EvaluationTimer.MetricsNames(TrainTimerName), modelMetadata.Metrics);
        MetricUtil.RemoveMetrics(EvaluationTimer.MetricsNames(PitchAccentTrainer.TrainTimerName),
                                 jaModelMetadata.AccentMetrics);

        Filesystem.SetContents(modelPrefix + ".diff", trainResult.EvalDiff);
        Filesystem.SetContents(modelPrefix + "_test.diff", trainResult.TestEvalDiff);

        Console.Error.WriteLine("Saving model files...");

        FlatBufferBuilder modelFbb = trainer.BuildModelData(trainResult, textDictionary);
        Filesystem.SetContents(modelPrefix + ".model", FlatbuffersBuild.GetFinishedBytes(modelFbb));
        Io.SaveTextDictionaryAsLtsv(modelPrefix + "_train.unknown_tokens", unknownTokensTrain);
        Io.SaveTextDictionaryAsLtsv(modelPrefix + "_test.unknown_tokens", unknownTokensTest);

        Filesystem.SetContents(modelPrefix + ".metrics",
                               MetricUtil.MetricsToTSV(MetricUtil.MetricsCat([
                                   modelMetadata.Metrics, jaModelMetadata.AccentMetrics, trainResult.EvalMetrics,
                                   trainResult.TestEvalMetrics,
                               ])));
        modelMetadata.Metrics = null;
        jaModelMetadata.AccentMetrics = null;
        modelMetadata.LanguageMetadata = Any.Pack(jaModelMetadata);
        Filesystem.SetContents(modelPrefix + "_metadata.textproto", TextprotoPrint.Utf8TextProto(modelMetadata),
                               isBinary: true);

        Console.Error.WriteLine("Done!");
    }
}
