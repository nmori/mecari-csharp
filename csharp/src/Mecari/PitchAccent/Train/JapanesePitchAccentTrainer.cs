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

// C# port of mecari/pitch_accent/train/japanese_pitch_accent_trainer.h/.cc.
//
// The C++ analyzer type `JapaneseAnalyzerWithLinearAccentScorerForTrain<
// JapaneseLatticeMecari>` is the interface
// `IJapaneseAnalyzerWithLinearAccentScorerForTrain` (implemented by the
// standalone accent analyzer and by `JapaneseAnalyzerLinearForTrain`, which
// derives from it in C++). Accent operations go through its
// `AccentScorerForTrain` component.
//
// Threading: C++ `thread::BoundedBundle` tasks are `Task`s; instances sharing
// a lattice builder (shard) share its allocator and are processed by a single
// task, exactly as in C++.

using Google.FlatBuffers;
using Mecari.Corpus;
using Mecari.Deps.Abseil;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using SubakoNlp.Evaluation;
using Fbs = global::mecari;
using NodeT = Mecari.JapaneseNodeMecari;
using SubNodeT = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.PitchAccent.Train;

// Builds lattices. Owns the allocator.
public sealed class PitchAccentTrainerLatticeBuilder
    : BaseTrainerLatticeBuilder<IJapaneseAnalyzerWithLinearAccentScorerForTrain, JapaneseLatticeMecari, NodeT>
{
    public PitchAccentTrainerLatticeBuilder(IJapaneseAnalyzerWithLinearAccentScorerForTrain analyzer)
        : base(analyzer, JapaneseLatticeMecari.CreateAllocator)
    {
    }

    // Builds a lattice for the pitch accent trainer.
    // The builder must outlive the lattice.
    public override void Build(AnnotatedSentence sentence, JapaneseLatticeMecari lattice,
                               TextDictionary unknownTokens)
    {
        base.Build(sentence, lattice, unknownTokens);
        IJapaneseAnalyzerWithLinearAccentScorerForTrain analyzer = Analyzer;

        lattice.AnnotationMismatchAllowed = false;
        lattice.AnnotationInsertedAllowed = true;
        analyzer.PrepareForFindBestPath(sentence, lattice, unknownTokens, diagnostics: null);
        lattice.ShrinkToFit();
    }
}

public sealed class AccentStructuredLearningInstance : InstanceInterface
{
    private readonly bool _isTest;
    private readonly IJapaneseAnalyzerWithLinearAccentScorerForTrain _analyzer;
    private readonly JapaneseLatticeMecari _lattice;
    private readonly int _shardId;
    private List<NodeT> _oracleNodes = [];
    private readonly Result _result = new();

    public AccentStructuredLearningInstance(bool isTest, IJapaneseAnalyzerWithLinearAccentScorerForTrain analyzer,
                                            JapaneseLatticeMecari lattice, int shardId = 0)
    {
        _isTest = isTest;
        _analyzer = analyzer;
        _lattice = lattice;
        _shardId = shardId;
    }

    public int ShardId => _shardId;

    private LinearAccentScorerForTrain Scorer => _analyzer.AccentScorerForTrain;

    private static void GetCandidateStates(in SubNodeT subnode, List<JapaneseAccentState> states)
    {
        states.Clear();
        if (subnode.AccentLabel == null) return;
        AccentLabel label = subnode.AccentLabel;
        int numFvs = label.FeatureVectorsSize;
        for (int i = 0; i < numFvs; ++i)
        {
            if (!label.IsAllowed(i)) continue;
            bool phraseStart = JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i);
            byte type = JapaneseAccentLabels.DecodeAccentDownPitch((byte)i);
            if (phraseStart || type > 0)
            {
                states.Add(new JapaneseAccentState(phraseStart, type, false));
            }
            else
            {
                states.Add(new JapaneseAccentState(false, 0, false));
                states.Add(new JapaneseAccentState(false, 0, true));
            }
        }
        // std::sort + std::unique + erase.
        states.Sort();
        int n = 0;
        for (int i = 0; i < states.Count; ++i)
        {
            if (n == 0 || states[n - 1] != states[i]) states[n++] = states[i];
        }
        states.RemoveRange(n, states.Count - n);
    }

    // The thread-safe part of initialization.
    public void ThreadSafeInit()
    {
        _oracleNodes = _analyzer.FindBestPath(_lattice);
        AllocateOracleAccentLabelFeatureVectors();
        PopulateFeatureVectors();

        if (Scorer.Config is not { } config || config.Version < 2)
        {
            return;
        }

        SubNodesRange<SubNodeT> subnodes = SubNodesIterators.MakeSubNodesRange<SubNodeT>(_oracleNodes);
        SubNodesIterator<SubNodeT> it = subnodes.Begin();
        SubNodesIterator<SubNodeT> end = subnodes.End();

        SubNodesIterator<SubNodeT> firstNull = end;
        SubNodesIterator<SubNodeT> lastNull = end;
        AccentViterbiTrellisBuilder.AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);
        if (it == end) return;
        SubNodesIterator<SubNodeT> prevIt = it;
        firstNull = lastNull = end;
        it.Increment();
        bool prevHadNulls =
            AccentViterbiTrellisBuilder.AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);

        var edgeFeatures = new List<byte[]>();
        BaseFeatureIndexer indexer = Scorer.Indexer!;
        void IndexFeatures()
        {
            foreach (byte[] feature in edgeFeatures)
            {
                indexer.Id(feature);
            }
        }

        var prevStates = new List<JapaneseAccentState>(8);
        var currStates = new List<JapaneseAccentState>(8);
        GetCandidateStates(prevIt.Current, prevStates);

        while (it != end)
        {
            GetCandidateStates(it.Current, currStates);
            if (!prevHadNulls)
            {
                // Adjacent labeled subnodes: index all valid candidate transitions.
                foreach (JapaneseAccentState pstate in prevStates)
                {
                    foreach (JapaneseAccentState cstate in currStates)
                    {
                        if (pstate.CanTransitionTo(cstate))
                        {
                            JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(prevIt, pstate, it, cstate,
                                                                               edgeFeatures);
                            IndexFeatures();
                        }
                    }
                }
            }
            else
            {
                // Null subnodes intervene: index transitions to/from null subnodes for
                // candidate states that have at least one valid transition.
                foreach (JapaneseAccentState pstate in prevStates)
                {
                    bool canTransition = false;
                    foreach (JapaneseAccentState cstate in currStates)
                    {
                        if (pstate.CanTransitionTo(cstate))
                        {
                            canTransition = true;
                            break;
                        }
                    }
                    if (canTransition)
                    {
                        JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(prevIt, pstate, firstNull,
                                                                           JapaneseAccentState.Null(), edgeFeatures);
                        IndexFeatures();
                    }
                }
                foreach (JapaneseAccentState cstate in currStates)
                {
                    bool canTransition = false;
                    foreach (JapaneseAccentState pstate in prevStates)
                    {
                        if (pstate.CanTransitionTo(cstate))
                        {
                            canTransition = true;
                            break;
                        }
                    }
                    if (canTransition)
                    {
                        JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(lastNull, JapaneseAccentState.Null(), it,
                                                                           cstate, edgeFeatures);
                        IndexFeatures();
                    }
                }
            }
            prevIt = it;
            (prevStates, currStates) = (currStates, prevStates);
            firstNull = lastNull = end;
            it.Increment();
            prevHadNulls =
                AccentViterbiTrellisBuilder.AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);
        }
    }

    public void AllocateOracleAccentLabelFeatureVectors() => Scorer.AllocateAll(_lattice, _oracleNodes);

    public void PopulateFeatureVectors() => Scorer.PopulateAccentLabelFeatures(_lattice, _oracleNodes);

    public void SortFeatureVectors() => Scorer.SortAccentFeatureVectorsForTrain(_oracleNodes);

    // Decode methods perform Viterbi search with `weights` and
    // Returns gradient, loss, and per-instance metric.
    public override Result Decode(DenseFloatFeatureVector weightVector)
    {
        if (_oracleNodes.Count == 0) return _result;

        // Populate loss and gradient with margin bonus.
        if (!_isTest)
        {
            Scorer.ConfigureForTrain();
            Scorer.PredictEachAccent(_lattice, _oracleNodes, diagnostics: null);
            Evaluate(_oracleNodes, _result.Cmatrix);
            _result.Loss = _result.Cmatrix.FalseNegative;
            if (_result.Loss > 0)
            {
                // compute gradients
                _result.Gradient.Clear();
                foreach (NodeT node in _oracleNodes)
                {
                    foreach (ref SubNodeT subnode in node.SubNodes)
                    {
                        AccentLabel? al = subnode.AccentLabel;
                        if (al != null && al.HasOracleAccent && al.HasPredictedAccent &&
                            al.OracleIndex != al.PredictedIndex)
                        {
                            foreach ((uint index, float value) in al.OracleFeatureVector())
                            {
                                _result.Gradient.Add(index, value);
                            }
                            foreach ((uint index, float value) in al.PredictedFeatureVector())
                            {
                                _result.Gradient.Add(index, -value);
                            }
                        }
                    }
                }

                if (Scorer.Config is { } config && config.Version >= 2)
                {
                    DecodeEdges();
                }
                _result.Gradient.Compress();
            }
            else
            {
                _result.Gradient.Clear();
            }
        }

        // Populate accuracy without margin bonus.
        Scorer.ConfigureForTest();
        Scorer.PredictEachAccent(_lattice, _oracleNodes, diagnostics: null);
        Evaluate(_oracleNodes, _result.Cmatrix);

        return _result;
    }

    private static JapaneseAccentState? GetAccentStateFromLabel(AccentLabel accentLabel, bool? wasAfterDownPitch,
                                                                bool considerOracle)
    {
        JapaneseAccentLabel? accent = considerOracle ? accentLabel.GetOracleAccent() : accentLabel.GetPredictedAccent();
        if (!accent.HasValue)
        {
            return null;
        }
        if (!accent.Value.PhraseStart && accent.Value.Type == 0 && !wasAfterDownPitch.HasValue)
        {
            return null;
        }
        return new JapaneseAccentState(accent.Value, wasAfterDownPitch ?? false);
    }

    private void DecodeEdges()
    {
        SubNodesRange<SubNodeT> subnodes = SubNodesIterators.MakeSubNodesRange<SubNodeT>(_oracleNodes);
        SubNodesIterator<SubNodeT> it = subnodes.Begin();
        SubNodesIterator<SubNodeT> end = subnodes.End();

        SubNodesIterator<SubNodeT> firstNull = end;
        SubNodesIterator<SubNodeT> lastNull = end;
        AccentViterbiTrellisBuilder.AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);
        if (it == end) return;
        SubNodesIterator<SubNodeT> prevIt = it;
        JapaneseAccentState? oraclePrev = GetAccentStateFromLabel(prevIt.Current.AccentLabel!,
                                                                  wasAfterDownPitch: false, considerOracle: true);
        JapaneseAccentState? predPrev = GetAccentStateFromLabel(prevIt.Current.AccentLabel!,
                                                                wasAfterDownPitch: false, considerOracle: false);
        firstNull = lastNull = end;
        it.Increment();
        bool prevHadNulls =
            AccentViterbiTrellisBuilder.AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);

        var oracleEdgeFeatures = new List<byte[]>();
        var predEdgeFeatures = new List<byte[]>();
        BaseFeatureIndexer indexer = Scorer.Indexer!;

        // Accumulates edge gradient: +1 for oracle features, -1 for predicted.
        void PushGradient(List<byte[]> features, float sign)
        {
            foreach (byte[] feature in features)
            {
                uint id = indexer.Id(feature);
                if (id != IndexedFloatFeature.InvalidIndex)
                {
                    _result.Gradient.Add(id, sign);
                }
            }
        }

        // Extracts oracle and predicted edge features for a given from/to pair and
        // pushes gradients if they differ.
        void ProcessEdge(SubNodesIterator<SubNodeT> fromIt, JapaneseAccentState? oracleFrom,
                         JapaneseAccentState? predFrom, SubNodesIterator<SubNodeT> toIt,
                         JapaneseAccentState? oracleTo, JapaneseAccentState? predTo)
        {
            if (!oracleFrom.HasValue || !predFrom.HasValue || !oracleTo.HasValue || !predTo.HasValue)
            {
                return;
            }
            if (oracleFrom.Value != predFrom.Value || oracleTo.Value != predTo.Value)
            {
                JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(fromIt, oracleFrom.Value, toIt, oracleTo.Value,
                                                                   oracleEdgeFeatures);
                JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(fromIt, predFrom.Value, toIt, predTo.Value,
                                                                   predEdgeFeatures);
                PushGradient(oracleEdgeFeatures, 1.0f);
                PushGradient(predEdgeFeatures, -1.0f);
            }
        }

        JapaneseAccentState kNullState = JapaneseAccentState.Null();
        while (it != end)
        {
            AccentLabel currLabel = it.Current.AccentLabel!;
            JapaneseAccentState? oracleCurr = GetAccentStateFromLabel(
                currLabel, oraclePrev.HasValue ? oraclePrev.Value.HasDownPitchInPhrase : null, considerOracle: true);
            JapaneseAccentState? predCurr = GetAccentStateFromLabel(
                currLabel, predPrev.HasValue ? predPrev.Value.HasDownPitchInPhrase : null, considerOracle: false);

            if (!prevHadNulls)
            {
                // Adjacent labeled subnodes: compute a→b gradient.
                ProcessEdge(prevIt, oraclePrev, predPrev, it, oracleCurr, predCurr);
            }
            else
            {
                // Null subnodes intervene: compute a→null[0] and null[-1]→b gradients.
                ProcessEdge(prevIt, oraclePrev, predPrev, firstNull, kNullState, kNullState);
                ProcessEdge(lastNull, kNullState, kNullState, it, oracleCurr, predCurr);
            }

            oraclePrev = oracleCurr;
            predPrev = predCurr;
            prevIt = it;
            firstNull = lastNull = end;
            it.Increment();
            prevHadNulls =
                AccentViterbiTrellisBuilder.AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);
        }
    }

    // Computes ConfusionMatrix from the `oracle` and `predicted` node
    // sequence.
    public static void Evaluate(IReadOnlyList<NodeT> oracle, ConfusionMatrix cmatrix)
    {
        int correct = 0;
        int wrong = 0;
        foreach (NodeT node in oracle)
        {
            foreach (ref SubNodeT subnode in node.SubNodes)
            {
                AccentLabel? al = subnode.AccentLabel;
                if (al == null || !al.HasOracleAccent || !al.HasPredictedAccent) continue;
                if (al.OracleIndex == al.PredictedIndex)
                {
                    ++correct;
                }
                else
                {
                    ++wrong;
                }
            }
        }
        cmatrix.Exact = 0;
        cmatrix.TruePositive = correct;
        cmatrix.FalseNegative = wrong;
        cmatrix.FalsePositive = 0;
        cmatrix.TrueNegative = 0;
        if (wrong == 0) cmatrix.Exact = 1;
    }
}

public sealed class PitchAccentTrainer
{
    public const string TrainTimerName = "train-accent";

    private TrainingCorpus _trainCorpus = new();
    private TrainingCorpus _testCorpus = new();

    private OnlineTrainer? _onlineTrainer = new();
    private ConcurrentFeatureCollector? _concurrentFeatureCollector;
    private MutableFeatureWeights? _mutableFeatureWeights;
    private JapaneseAccentFeatureExtractor _featureExtractor;
    private IJapaneseAnalyzerWithLinearAccentScorerForTrain? _analyzer;
    private readonly Fbs.JapaneseAccentFeatureExtractorData _initialModelData;
    private BaseParallelTrainerLatticeBuilder<PitchAccentTrainerLatticeBuilder, JapaneseLatticeMecari>?
        _latticeBuilder;

    public PitchAccentTrainer(JapaneseLatticePopulatorResources latticePopulatorResources,
                              JapaneseTrainerSpec trainerSpec,
                              Fbs.JapaneseAccentFeatureExtractorData initialModelData)
    {
        _initialModelData = initialModelData;
        _concurrentFeatureCollector = initialModelData.Indexer is null
            ? new ConcurrentFeatureCollector(TrainerCommon.TrainerHashFunction)
            : new ConcurrentFeatureCollector(initialModelData.Indexer);
        _featureExtractor = new JapaneseAccentFeatureExtractor(_concurrentFeatureCollector, initialModelData.Config,
                                                               latticePopulatorResources.SuffixWordVerbalizer);
    }

    public void SetAnalyzer(IJapaneseAnalyzerWithLinearAccentScorerForTrain analyzer) => _analyzer = analyzer;

    public void AddCorpus(bool isTest, TrainingCorpus corpus)
    {
        if (isTest)
        {
            if (_testCorpus.Sentences.Count == 0)
            {
                _testCorpus = corpus;
                return;
            }
            ProtoUtil.ExtractAndAppendElements(corpus.Sentences, _testCorpus.Sentences);
        }
        else
        {
            if (_trainCorpus.Sentences.Count == 0)
            {
                _trainCorpus = corpus;
                return;
            }
            ProtoUtil.ExtractAndAppendElements(corpus.Sentences, _trainCorpus.Sentences);
        }
    }

    public JapaneseAccentFeatureExtractor MutableFeatureExtractor => _featureExtractor;

    public int NumExamples => _trainCorpus.Sentences.Count + _testCorpus.Sentences.Count;

    private int NumShards() => Math.Max(1, _latticeBuilder?.Builders.Count ?? 1);

    // Runs each non-empty shard on its own task (C++ `BoundedBundle(num_shards)`).
    private static void RunShards(List<List<AccentStructuredLearningInstance>> shards,
                                  Action<AccentStructuredLearningInstance> fn)
    {
        var tasks = new List<Task>();
        foreach (List<AccentStructuredLearningInstance> instances in shards)
        {
            if (instances.Count == 0) continue;
            tasks.Add(Task.Run(() =>
            {
                foreach (AccentStructuredLearningInstance inst in instances) fn(inst);
            }));
        }
        WaitAllRethrow(tasks);
    }

    internal static void WaitAllRethrow(List<Task> tasks)
    {
        try
        {
            Task.WaitAll(tasks);
        }
        catch (AggregateException e)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.Flatten().InnerExceptions[0]).Throw();
        }
    }

    private void RepopulateFeatureVectors()
    {
        int numShards = NumShards();
        var shards = new List<List<AccentStructuredLearningInstance>>(numShards);
        for (int i = 0; i < numShards; ++i) shards.Add([]);

        foreach (InstanceInterface x in _onlineTrainer!.X)
        {
            var inst = (AccentStructuredLearningInstance)x;
            shards[inst.ShardId % numShards].Add(inst);
        }
        foreach (InstanceInterface x in _onlineTrainer.XTest)
        {
            var inst = (AccentStructuredLearningInstance)x;
            shards[inst.ShardId % numShards].Add(inst);
        }

        RunShards(shards, inst =>
        {
            inst.PopulateFeatureVectors();
            inst.SortFeatureVectors();
        });
    }

    private void BuildLearningInstances(bool isTest)
    {
        TrainingCorpus corpus = isTest ? _testCorpus : _trainCorpus;
        Console.Error.WriteLine($"Building {TrainerCommon.ItoaWithCommas(corpus.Sentences.Count)} pitch accent " +
                                $"{(isTest ? "test" : "training")} learning instances...");

        int numSentences = corpus.Sentences.Count;
        if (isTest)
        {
            _onlineTrainer!.ResizeTest(numSentences);
        }
        else
        {
            _onlineTrainer!.Resize(numSentences);
        }

        var unknownTokens = new TextDictionary();
        _latticeBuilder!.Build(corpus, unknownTokens, (i, lattice, shardId) =>
        {
            var instance = new AccentStructuredLearningInstance(isTest, _analyzer!, lattice, shardId);
            if (isTest)
            {
                _onlineTrainer.SetTest(i, instance);
            }
            else
            {
                _onlineTrainer.Set(i, instance);
            }
        });
    }

    // Returns the finished `JapaneseAccentFeatureExtractorData` flatbuffer.
    public FlatBufferBuilder Train(JapaneseTrainerSpec trainerSpec, int numLatticeBuilderThreads,
                                   JapaneseModelMetadata metadataProto)
    {
        Status.RetCheck(_analyzer != null);
        _latticeBuilder = new BaseParallelTrainerLatticeBuilder<PitchAccentTrainerLatticeBuilder, JapaneseLatticeMecari>(
            numLatticeBuilderThreads, () => new PitchAccentTrainerLatticeBuilder(_analyzer!));
        _featureExtractor.CollectOnly = true;
        BuildLearningInstances(isTest: false);
        BuildLearningInstances(isTest: true);

        // Warm-up the feature IDs.
        // This improves cache locality of the resulting `MutableFeatureWeights`.
        IReadOnlyList<InstanceInterface> xs = _onlineTrainer!.X;
        int xSize = xs.Count;
        const int kWarmupSize = 25000;
        int warmupSize = Math.Min(xSize, kWarmupSize);
        int stepSize = 0;
        if (warmupSize > 0)
        {
            stepSize = xSize / warmupSize;
            warmupSize = xSize / stepSize;
        }
        if (warmupSize > 0)
        {
            Console.Error.WriteLine($"Single-threaded warm-up with {TrainerCommon.ItoaWithCommas(warmupSize)} sentences...");
            MutableFeatureIndexer fi = _concurrentFeatureCollector!.ToMutableFeatureIndexer();
            _featureExtractor.SetFeatureIndexer(fi);
            for (int i = 0; i < xSize; i += stepSize)
            {
                ((AccentStructuredLearningInstance)xs[i]).ThreadSafeInit();
            }
            _concurrentFeatureCollector = new ConcurrentFeatureCollector(fi);
            _featureExtractor.SetFeatureIndexer(_concurrentFeatureCollector);
        }
        {
            int numShards = NumShards();
            var shards = new List<List<AccentStructuredLearningInstance>>(numShards);
            for (int i = 0; i < numShards; ++i) shards.Add([]);
            for (int i = 0; i < xSize; ++i)
            {
                if (stepSize > 0 && (i % stepSize) == 0) continue;
                var inst = (AccentStructuredLearningInstance)xs[i];
                shards[inst.ShardId % numShards].Add(inst);
            }
            foreach (InstanceInterface x in _onlineTrainer.XTest)
            {
                var inst = (AccentStructuredLearningInstance)x;
                shards[inst.ShardId % numShards].Add(inst);
            }
            RunShards(shards, inst => inst.ThreadSafeInit());
        }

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

        Console.Error.WriteLine("Training pitch accent prediction...");
        PitchAccentTrainerSpec accentTrainerSpec = trainerSpec.PitchAccentTrainerSpec ?? new PitchAccentTrainerSpec();

        LinearAccentScorerForTrain scorer = _analyzer!.AccentScorerForTrain;
        scorer.AccentMarginBonus = accentTrainerSpec.MarginBonus;

        metadataProto.AccentMetrics ??= new Metrics();
        Google.Protobuf.Collections.RepeatedField<Metric> metrics = metadataProto.AccentMetrics.Metrics_;
        using var timer = new EvaluationTimer(metrics);
        timer.Start(TrainTimerName);

        float bestAccuracy;
        {
            OptimizerInterface optimizer = OptimizerFromParamsUtil.OptimizerFromParams(
                accentTrainerSpec.OptimizerParams ?? new SubakoNlp.OptimizerParamsProto());
            bestAccuracy = _onlineTrainer.Train(optimizer, _mutableFeatureWeights.MutableWeightVector);
        }

        // Serialize feature extractor data.
        var fbb = new FlatBufferBuilder(1024);
        Offset<Fbs.JapaneseAccentFeatureExtractorConfig> jaFeConfigOffset =
            JapaneseAccentFeatureExtractorDataManip.Copy(fbb, _initialModelData.Config);
        Offset<global::subako_nlp.FeatureIndexerData> fiDataOffset = _mutableFeatureWeights.Save(fbb);
        fbb.Finish(Fbs.JapaneseAccentFeatureExtractorData.CreateJapaneseAccentFeatureExtractorData(
            fbb, jaFeConfigOffset, fiDataOffset).Value);
        ArraySegment<byte> finished = FlatbuffersBuild.GetFinishedBytes(fbb);
        Fbs.JapaneseAccentFeatureExtractorData finishedData =
            Fbs.JapaneseAccentFeatureExtractorData.GetRootAsJapaneseAccentFeatureExtractorData(
                new ByteBuffer(finished.Array!, finished.Offset));
        // (C++ logs this before finishing the buffer.)
        Console.Error.WriteLine("Accent " + FeatureIndexer.New(finishedData.Indexer).SizeDebugString());

        // Use an immutable feature extractor from now on.
        // No need to repopulate the features, because they are re-populated on
        // every `analyzer_->PredictAccents` call.
        _featureExtractor = new JapaneseAccentFeatureExtractor(finishedData, _analyzer.SuffixWordVerbalizer);
        _featureExtractor.CheckStatus();
        scorer.SetAccentFeatureExtractor(_featureExtractor);
        _mutableFeatureWeights = null;

        MetricUtil.AddMetric("test-accent/trainer-best-accuracy", bestAccuracy, metrics);
        MetricUtil.AddMetric("train-accent/non-zero-weights-thousands",
                             _featureExtractor.Indexer!.Size / 1000, metrics);

        // Predicted corpus should be generated in test mode.
        scorer.ConfigureForTest();

        _onlineTrainer = null;
        _latticeBuilder = null;
        _trainCorpus = new TrainingCorpus();
        _testCorpus = new TrainingCorpus();

        return fbb;
    }
}

public static class PitchAccentExamples
{
    public static List<AnnotatedSentence> GetPitchAccentExamples(TrainingCorpus corpus) =>
        GetPitchAccentExamples(corpus.Sentences);

    public static List<AnnotatedSentence> GetPitchAccentExamples(IEnumerable<AnnotatedSentence> examples)
    {
        var accentExamples = new List<AnnotatedSentence>();
        foreach (AnnotatedSentence example in examples)
        {
            if (!SentenceHasAccentsUtil.SentenceHasAccents(example)) continue;
            accentExamples.Add(example);
        }
        return accentExamples;
    }

    // Re-segments the examples in parallel; the outputs keep the input order.
    public static void ResegmentPitchAccentExamples<TLattice, TNode, TSubNode>(
        BaseAnalyzer<TLattice, TNode> analyzer, IReadOnlyList<AnnotatedSentence> accentExamples,
        TrainingCorpus outputCorpus, TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>, new()
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        int numInputs = accentExamples.Count;
        var outputs = new (TrainingCorpus? Value, StatusException? Error)[numInputs];
        var failedOutputs = new TrainingCorpus[numInputs];
        Console.Error.WriteLine($"Re-segmenting {TrainerCommon.ItoaWithCommas(numInputs)} pitch accent examples...");
        Parallel.For(0, numInputs, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var output = new TrainingCorpus();
            var failedOutput = new TrainingCorpus();
            try
            {
                ResegmentSentenceUtil.ResegmentSentence<TLattice, TNode, TSubNode>(
                    analyzer, accentExamples[i], summaryPrefix: "", fallbackWithoutAccents: false, output,
                    failedOutput);
                outputs[i] = (output, null);
                failedOutputs[i] = failedOutput;
            }
            catch (StatusException e)
            {
                outputs[i] = (null, e);
                failedOutputs[i] = new TrainingCorpus();
            }
        });
        ConcatenateCorporaUtil.ConcatenateCorpora(outputs, outputCorpus);
        ConcatenateCorporaUtil.ConcatenateCorpora(failedOutputs, failedOutputCorpus);
    }

    public static void GetAndResegmentPitchAccentExamples<TLattice, TNode, TSubNode>(
        BaseAnalyzer<TLattice, TNode> analyzer, TrainingCorpus inputCorpus, TrainingCorpus outputCorpus,
        TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>, new()
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent =>
        ResegmentPitchAccentExamples<TLattice, TNode, TSubNode>(analyzer, GetPitchAccentExamples(inputCorpus),
                                                                 outputCorpus, failedOutputCorpus);
}
