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

// C# port of mecari/foreign_script/foreign_to_kana/tools/train_and_eval.h/.cc.
//
// Deviation: mecari::FuzzyPronEq (mecari/fuzzy_pron) is reached through
// TrainingOptions.FuzzyPronEq (default: JapaneseFuzzyPronMatch.FuzzyPronEq);
// when set to null, "fuzzy" accuracies use exact matching.

using System.Globalization;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Mecari.ForeignScript.ForeignToKana.Vocabulary;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Unicode;
using Fbs = global::mecari.foreign_to_kana;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;
using FeatureWeightsFloats = global::subako_nlp.FeatureWeightsFloats;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public readonly record struct Example(string Surface, string Romaji);

public readonly record struct EvalError(string Surface, string ExpectedRomaji, string PredictedRomaji);

public sealed class TrainingResult
{
    public Offset<Fbs.ForeignToKanaModelData> Model;
    public string Metrics = "";
    public List<EvalError> TrainErrors = [];
    public List<EvalError> TestErrors = [];
}

public sealed record TrainingOptions
{
    public float Arow { get; init; } = 3.6f;
    public float Fobos { get; init; } = 0.04f;
    public float MarginBonus { get; init; } = 0.25f;

    // The ratio of the number of weights to keep in the pruned model.
    public float PruneKeepRatio { get; init; } = 0.75f;
    public QuantizationType Quantization { get; init; } = QuantizationType.FIXED8;

    // Not in C++: mecari::FuzzyPronEq, injectable. Defaults to the real one; null
    // evaluations fall back to exact matching.
    public Func<string, string, bool>? FuzzyPronEq { get; init; } = Mecari.FuzzyPron.JapaneseFuzzyPronMatch.FuzzyPronEq;
}

public readonly record struct TokenAlignmentWithProbability(string Graphemes, string Romaji, double Probability);

public sealed class AlignmentWithEmissions
{
    public List<TokenAlignmentWithProbability> Tokens { get; } = [];
    public string Graphemes { get; set; } = "";
    public string Romaji { get; set; } = "";
}

public static class TrainAndEval
{
    private static void Log(string message) => Console.Error.WriteLine(message);

    private sealed class SharedG2PInstanceData
    {
        public uint VocabularySize;
        public float MarginBonus;
        public uint[] GraphemeEdgeFeatureIds = [];
    }

    private sealed class G2PInstance : InstanceInterface
    {
        private readonly G2PTrainLattice _lattice;
        private readonly string _targetRomaji;
        private readonly byte[] _targetRomajiBytes;
        private readonly List<ReadOnlyMemory<byte>> _graphemeClusters;
        private readonly bool _isTraining;
        private readonly SharedG2PInstanceData _sharedData;

        public G2PInstance(G2PTrainLattice lattice, string targetRomaji, List<ReadOnlyMemory<byte>> graphemeClusters,
                           bool isTraining, SharedG2PInstanceData sharedData)
        {
            _lattice = lattice;
            _targetRomaji = targetRomaji;
            _targetRomajiBytes = Encoding.UTF8.GetBytes(targetRomaji);
            _graphemeClusters = graphemeClusters;
            _isTraining = isTraining;
            _sharedData = sharedData;
        }

        public G2PTrainLattice Lattice => _lattice;

        public string TargetRomaji => _targetRomaji;

        private string Utf8Text => Encoding.UTF8.GetString(_lattice.Utf8Text.Span);

        public override Result Decode(DenseFloatFeatureVector weightVector)
        {
            foreach (G2PTrainNode node in _lattice.EachBeginNode())
            {
                node.Score = node.FeatureVector! * weightVector;
            }

            var edgeScorer = new EdgeScorer<G2PTrainNode>(
                _sharedData.GraphemeEdgeFeatureIds, weightVector, _sharedData.VocabularySize);

            _lattice.UseDisallowedFlag = true;
            byte[] targetRomaji = _targetRomajiBytes;
            bool PathConstraint(ReadOnlySpan<G2PTrainNode> path)
            {
                ReadOnlySpan<byte> remaining = targetRomaji;
                foreach (G2PTrainNode node in path)
                {
                    if (!remaining.StartsWith(node.Romaji)) return false;
                    remaining = remaining[node.RomajiLen..];
                }
                return remaining.IsEmpty;
            }

            // We use a lot more `max_tries` here than at inference time because the
            // features weights aren't optimized yet, so we need to try harder to find
            // a valid oracle path.
            List<G2PTrainNode> oraclePath = TextLatticeViterbiDecoder<G2PTrainNode>.DecodeWithPathConstraint(
                _lattice, edgeScorer, PathConstraint, maxTries: 500);
            _lattice.UseDisallowedFlag = false;

            // Add margin bonus to disallowed nodes.
            if (_isTraining)
            {
                float marginBonus = _sharedData.MarginBonus;
                foreach (G2PTrainNode node in _lattice.EachBeginNode())
                {
                    if (node.Disallowed)
                    {
                        node.Score += marginBonus * (node.End - node.Begin);
                    }
                }
            }

            List<G2PTrainNode> predicted = TextLatticeViterbiDecoder<G2PTrainNode>.Decode(_lattice, edgeScorer);

            var result = new Result();
            if (oraclePath.Count == 0)
            {
                Log($"WARNING: {(_isTraining ? "[TRAIN]" : "[TEST]")} Oracle path empty for {Utf8Text} → {_targetRomaji}");
                result.Loss = 1.0f;
                return result;
            }

            if (predicted.Count == 0)
            {
                Log($"WARNING: {(_isTraining ? "[TRAIN]" : "[TEST]")} Predicted path empty for {Utf8Text} → {_targetRomaji}");
                result.Loss = oraclePath.Count;
                return result;
            }

            var diffs = new Dictionary<SparseIndexedFloatFeatureVector, int>(ReferenceEqualityComparer.Instance);
            void AddDiff(SparseIndexedFloatFeatureVector? fv, int d)
            {
                diffs[fv!] = diffs.GetValueOrDefault(fv!) + d;
            }
            float loss = 0;
            int truePositiveSize = 0;

            // Node features
            int pI = 0;
            int oI = 0;
            while (pI < predicted.Count && oI < oraclePath.Count)
            {
                G2PTrainNode pNode = predicted[pI];
                G2PTrainNode oNode = oraclePath[oI];

                if (ReferenceEquals(pNode, oNode))
                {
                    ++truePositiveSize;
                    ++pI;
                    ++oI;
                }
                else if (pNode.Begin < oNode.Begin)
                {
                    AddDiff(pNode.FeatureVector, -1);
                    ++loss;
                    ++pI;
                }
                else if (pNode.Begin > oNode.Begin)
                {
                    AddDiff(oNode.FeatureVector, 1);
                    ++loss;
                    ++oI;
                }
                else
                {
                    // Same start, different node
                    AddDiff(pNode.FeatureVector, -1);
                    AddDiff(oNode.FeatureVector, 1);
                    loss += 2;
                    ++pI;
                    ++oI;
                }
            }
            while (pI < predicted.Count)
            {
                AddDiff(predicted[pI].FeatureVector, -1);
                ++loss;
                ++pI;
            }
            while (oI < oraclePath.Count)
            {
                AddDiff(oraclePath[oI].FeatureVector, 1);
                ++loss;
                ++oI;
            }

            // Edge features
            var edgeDiffs = new Dictionary<uint, int>();
            uint[] graphemeEdgeFeatureIds = _sharedData.GraphemeEdgeFeatureIds;
            uint numGraphemes = _sharedData.VocabularySize + 1;
            void AddEdgeFeature(G2PNode lnode, G2PNode rnode, int sign)
            {
                // Grapheme edge
                uint gIdx = graphemeEdgeFeatureIds[lnode.GraphemeTrieId * numGraphemes + rnode.GraphemeTrieId];
                if (gIdx != IndexedFloatFeature.InvalidIndex)
                {
                    edgeDiffs[gIdx] = edgeDiffs.GetValueOrDefault(gIdx) + sign;
                }
            }

            int ei = 0;
            int ej = 0;
            while (ei + 1 < predicted.Count && ej + 1 < oraclePath.Count)
            {
                G2PNode pLnode = predicted[ei];
                G2PNode pRnode = predicted[ei + 1];
                G2PNode oLnode = oraclePath[ej];
                G2PNode oRnode = oraclePath[ej + 1];

                if (ReferenceEquals(pLnode, oLnode) && ReferenceEquals(pRnode, oRnode))
                {
                    // Shared edge
                    ++ei;
                    ++ej;
                }
                else if (pLnode.Begin < oLnode.Begin)
                {
                    AddEdgeFeature(pLnode, pRnode, -1);
                    ++ei;
                }
                else if (pLnode.Begin > oLnode.Begin)
                {
                    AddEdgeFeature(oLnode, oRnode, 1);
                    ++ej;
                }
                else
                {
                    // Same start for lnode, but different edge
                    AddEdgeFeature(pLnode, pRnode, -1);
                    AddEdgeFeature(oLnode, oRnode, 1);
                    ++ei;
                    ++ej;
                }
            }
            while (ei + 1 < predicted.Count)
            {
                AddEdgeFeature(predicted[ei], predicted[ei + 1], -1);
                ++ei;
            }
            while (ej + 1 < oraclePath.Count)
            {
                AddEdgeFeature(oraclePath[ej], oraclePath[ej + 1], 1);
                ++ej;
            }

            if (loss > 0 || edgeDiffs.Count != 0)
            {
                InstanceUtil.FeatureVectorDiffsToSparseGradient(diffs, result.Gradient);

                // Append edge features
                foreach ((uint idx, int g) in edgeDiffs)
                {
                    if (g != 0)
                    {
                        result.Gradient.Add(idx, g);
                    }
                }
                result.Gradient.Compress();
            }
            result.Cmatrix.TruePositive = truePositiveSize;
            result.Cmatrix.FalseNegative = oraclePath.Count - truePositiveSize;
            result.Cmatrix.FalsePositive = predicted.Count - truePositiveSize;
            byte[] predictedRomaji = G2PLatticeUtil.GetRomajiFromPath(predicted);
            result.Cmatrix.Exact = predictedRomaji.AsSpan().SequenceEqual(_targetRomajiBytes) ? 1 : 0;
            result.Loss = result.Cmatrix.FalsePositive + result.Cmatrix.FalseNegative;
            return result;
        }

        public override void Init()
        {
            int pronLen = _targetRomajiBytes.Length;
            int numCodePoints = _lattice.Size;

            const int maxCodePoints = 63;
            const int maxPronLen = 127;

            Status.Check(numCodePoints <= maxCodePoints, $"Too many code points: {numCodePoints}");
            Status.Check(pronLen <= maxPronLen, $"Target reading too long: {pronLen}");

            ReadOnlySpan<byte> target = _targetRomajiBytes;
            var forwardValid = new bool[maxCodePoints + 1, maxPronLen + 1];
            forwardValid[0, 0] = true;

            for (int i = 0; i < numCodePoints; ++i)
            {
                for (int k = 0; k <= pronLen; ++k)
                {
                    if (!forwardValid[i, k]) continue;
                    foreach (G2PTrainNode node in _lattice.BeginNodes(i))
                    {
                        if (target[k..].StartsWith(node.Romaji))
                        {
                            int nextK = k + node.RomajiLen;
                            if (nextK <= pronLen)
                            {
                                forwardValid[node.End, nextK] = true;
                            }
                        }
                    }
                }
            }

            var backwardValid = new bool[maxCodePoints + 1, maxPronLen + 1];
            if (forwardValid[numCodePoints, pronLen])
            {
                backwardValid[numCodePoints, pronLen] = true;
            }

            for (int j = numCodePoints; j > 0; --j)
            {
                for (int k = 0; k <= pronLen; ++k)
                {
                    if (!backwardValid[j, k]) continue;
                    foreach (G2PTrainNode node in _lattice.EndNodes(j))
                    {
                        if (k >= node.RomajiLen &&
                            target.Slice(k - node.RomajiLen, node.RomajiLen).SequenceEqual(node.Romaji))
                        {
                            backwardValid[node.Begin, k - node.RomajiLen] = true;
                        }
                    }
                }
            }

            foreach (G2PTrainNode node in _lattice.EachBeginNode())
            {
                if (node.Begin < 0 || node.End > numCodePoints) continue;
                bool isValid = false;
                for (int k = 0; k <= pronLen; ++k)
                {
                    // The bounds check on k + RomajiLen does not change the result: the
                    // substring comparison fails whenever k + RomajiLen > pronLen.
                    if (forwardValid[node.Begin, k] && k + node.RomajiLen <= maxPronLen &&
                        backwardValid[node.End, k + node.RomajiLen] &&
                        SubstrEquals(target, k, node.RomajiLen, node.Romaji))
                    {
                        isValid = true;
                        if (_targetRomaji == "ba-ressun")
                        {
                            Log($"Marked allowed node: {Encoding.UTF8.GetString(node.Romaji)} " +
                                $"[{node.Begin}, {node.End}) k={k}");
                        }
                        break;
                    }
                }
                node.Disallowed = !isValid;
            }
        }

        // absl::string_view(s).substr(pos, n) == other.
        private static bool SubstrEquals(ReadOnlySpan<byte> s, int pos, int n, ReadOnlySpan<byte> other) =>
            s.Slice(pos, Math.Min(n, s.Length - pos)).SequenceEqual(other);

        public void RepopulateFeatures(G2PFeatureExtractor featureExtractor, BaseFeatureIndexer featureIndexer)
        {
            _lattice.AllocateFeatureVectors();
            featureExtractor.PopulateFeatures(_graphemeClusters, featureIndexer, _lattice, debug: false);
        }

        public void Score(BaseFeatureIndexer featureIndexer)
        {
            foreach (G2PTrainNode node in _lattice.EachBeginNode())
            {
                node.Score = featureIndexer.Dot(node.FeatureVector!);
            }
        }
    }

    private sealed class InstanceBuilder(G2PVocabulary vocabulary, G2PFeatureExtractor featureExtractor,
                                         BaseFeatureIndexer featureIndexer, SharedG2PInstanceData sharedData)
    {
        public G2PInstance Build(string surface, string romaji, bool isTraining)
        {
            byte[] surfaceBytes = Encoding.UTF8.GetBytes(surface);
            List<ReadOnlyMemory<byte>> graphemeClusters = GraphemeClusters.SplitGraphemeClusters(surfaceBytes);
            int n = graphemeClusters.Count;
            if (n == 0) throw Status.InvalidArgument("Empty surface");

            var lattice = new G2PTrainLattice();
            LatticePopulator.PopulateLattice(lattice, surfaceBytes, graphemeClusters, vocabulary);
            lattice.AllocateFeatureVectors();
            featureExtractor.PopulateFeatures(graphemeClusters, featureIndexer, lattice);

            byte[] romajiBytes = Encoding.UTF8.GetBytes(romaji);
            int pronLen = romajiBytes.Length;
            int numCodePoints = lattice.Size;

            const int maxCodePoints = 64;
            const int maxPronLen = 128;

            if (numCodePoints > maxCodePoints || pronLen > maxPronLen)
            {
                throw Status.InvalidArgument($"Instance too long: code points={numCodePoints}, pron={pronLen}");
            }

            var forwardValid = new bool[maxCodePoints + 1, maxPronLen + 1];
            forwardValid[0, 0] = true;

            for (int i = 0; i < numCodePoints; ++i)
            {
                for (int k = 0; k <= pronLen; ++k)
                {
                    if (!forwardValid[i, k]) continue;
                    foreach (G2PTrainNode node in lattice.BeginNodes(i))
                    {
                        if (romajiBytes.AsSpan(k).StartsWith(node.Romaji))
                        {
                            int nextK = k + node.RomajiLen;
                            if (nextK <= pronLen)
                            {
                                forwardValid[node.End, nextK] = true;
                            }
                        }
                    }
                }
            }

            if (!forwardValid[numCodePoints, pronLen])
            {
                byte[]? hiragana = RomajiToKana.TryRomajiToHiragana(romajiBytes);
                Log($"WARNING: Not reachable: surface={surface} romaji={romaji} (" +
                    (hiragana != null ? Encoding.UTF8.GetString(hiragana) : "cannot convert to hiragana") + ")");
                if (isTraining)
                {
                    Log("WARNING: Lattice: \n" + lattice.DebugString());
                }
                throw Status.NotFound($"Target reading '{romaji}' not reachable in lattice");
            }

            return new G2PInstance(lattice, romaji, graphemeClusters, isTraining, sharedData);
        }
    }

    private static void RescoreInstances(OnlineTrainer trainer, G2PFeatureExtractor featureExtractor,
                                         BaseFeatureIndexer fi)
    {
        Log("Rescoring instances...");
        var instances = new List<G2PInstance>(trainer.Size + trainer.TestSize);
        foreach (InstanceInterface inst in trainer.X)
        {
            if (inst != null) instances.Add((G2PInstance)inst);
        }
        foreach (InstanceInterface inst in trainer.XTest)
        {
            if (inst != null) instances.Add((G2PInstance)inst);
        }
        Parallel.ForEach(instances, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            instance =>
            {
                instance.RepopulateFeatures(featureExtractor, fi);
                instance.Score(fi);
            });
    }

    private static DirectEdgeScorer<G2PTrainNode> BuildDirectEdgeScorer(BaseFeatureIndexer featureIndexer,
                                                                        uint numGraphemes)
    {
        G2PLatticeUtil.PrecomputeGraphemeEdgeFeatureIds(featureIndexer, numGraphemes, out uint[] graphemeEdgeIds);

        var graphemeEdgeWeights = new float[graphemeEdgeIds.Length];
        for (int i = 0; i < graphemeEdgeIds.Length; ++i)
        {
            uint id = graphemeEdgeIds[i];
            graphemeEdgeWeights[i] = id != IndexedFloatFeature.InvalidIndex ? featureIndexer.GetWeight(id) : 0.0f;
        }
        return new DirectEdgeScorer<G2PTrainNode>(graphemeEdgeWeights, numGraphemes);
    }

    private static readonly TextLatticeConstrainedSearchTransition<G2PTrainNode, RomajiPrefix> Transition =
        G2PLatticeUtil.G2PPathConstraintTransition;

    private static readonly Func<RomajiPrefix, bool> Satisfied = G2PLatticeUtil.G2PPathConstraintSatisfied;

    private static double Evaluate(IReadOnlyList<InstanceInterface> instances,
                                   DirectEdgeScorer<G2PTrainNode> edgeScorer, bool useConstraint, bool fuzzyMatch,
                                   List<EvalError>? errors, TrainingOptions options)
    {
        if (instances.Count == 0) return 0.0;
        int correct = 0;
        int total = 0;

        EvalError?[]? errorsLocal = errors != null ? new EvalError?[instances.Count] : null;
        Parallel.For(0, instances.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            i =>
            {
                var instance = (G2PInstance)instances[i];
                G2PTrainLattice lattice = instance.Lattice;
                lattice.UseDisallowedFlag = false;
                string surface = Encoding.UTF8.GetString(lattice.Utf8Text.Span);
                string expectedRomaji = instance.TargetRomaji;

                List<G2PTrainNode> path;
                if (useConstraint)
                {
                    path = TextLatticeViterbiDecoder<G2PTrainNode>.DecodeWithConstrainedSearch(
                        lattice, edgeScorer, new RomajiPrefix(), Transition, Satisfied);
                    List<G2PTrainNode> path2 = TextLatticeViterbiDecoder<G2PTrainNode>.Decode(lattice, edgeScorer);
                    string romaji1 = Encoding.UTF8.GetString(G2PLatticeUtil.GetRomajiFromPath(path));
                    string romaji2 = Encoding.UTF8.GetString(G2PLatticeUtil.GetRomajiFromPath(path2));
                    if (romaji1 != romaji2)
                    {
                        Log($"Constraint diff: {surface} expected: {expectedRomaji} unconstrained: {romaji2} " +
                            $"constrained:{romaji1}");
                    }
                }
                else
                {
                    path = TextLatticeViterbiDecoder<G2PTrainNode>.Decode(lattice, edgeScorer);
                }
                if (path.Count == 0)
                {
                    if (errorsLocal != null)
                    {
                        errorsLocal[i] = new EvalError(surface, expectedRomaji, "<empty>");
                    }
                }
                else
                {
                    string predicted = Encoding.UTF8.GetString(G2PLatticeUtil.GetRomajiFromPath(path));
                    bool isCorrect = predicted == expectedRomaji ||
                                     (fuzzyMatch && options.FuzzyPronEq != null &&
                                      options.FuzzyPronEq(predicted, expectedRomaji));
                    if (isCorrect)
                    {
                        Interlocked.Increment(ref correct);
                    }
                    else if (errorsLocal != null)
                    {
                        errorsLocal[i] = new EvalError(surface, expectedRomaji, predicted);
                    }
                }
                Interlocked.Increment(ref total);
            });

        if (errors != null)
        {
            foreach (EvalError? error in errorsLocal!)
            {
                if (error.HasValue) errors.Add(error.Value);
            }
        }

        return total > 0 ? (double)correct / total : 0.0;
    }

    private static Offset<FeatureIndexerData> PruneWeights(float keepRatio, FeatureIndexerData data,
                                                           FlatBufferBuilder fbb)
    {
        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        ArraySegment<byte> keys = data.GetKeysBytes() ?? default;
        ForwardDecoder keysDecoder = ForwardDecoder.Make(keys.AsMemory());
        FeatureWeightsFloats weightsFloats = data.WeightsAsFeatureWeightsFloats();
        PruneWeightsUtil.PruneWeights(
            1.0f - keepRatio, FbVector.AsSpan<float>(weightsFloats.GetWeightsBytes(), weightsFloats.WeightsLength),
            keyFn: () => (uint)keysDecoder.Value, nextKeyFn: () => keysDecoder.Next(), outKeys, outWeights);

        // Build `FeatureIndexerData` flatbuffer. (C++ builds the keys and the
        // weights as arguments of the same call; the left-to-right order used
        // here is the one clang uses.)
        VectorOffset keysOffset = FeatureIndexerBuild.BuildFeatureKeysData(outKeys, fbb);
        Offset<FeatureWeightsFloats> weightsOffset = FeatureWeightsFloats.CreateFeatureWeightsFloats(
            fbb, FeatureWeightsFloats.CreateWeightsVector(fbb, [.. outWeights]));
        return FeatureIndexerData.CreateFeatureIndexerData(
            fbb, keysOffset, FeatureWeightsData.FeatureWeightsFloats, weightsOffset.Value, data.HashFn);
    }

    private static FeatureIndexerData GetFeatureIndexerData(byte[] buffer) =>
        FeatureIndexerData.GetRootAsFeatureIndexerData(new ByteBuffer(buffer));

    public static AlignmentWithEmissions ParseAlignmentWithProbabilities(string alignmentStr)
    {
        var result = new AlignmentWithEmissions();
        var graphemes = new StringBuilder();
        var romaji = new StringBuilder();
        foreach (string token in alignmentStr.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] tokenParts = token.Split('|');
            int it = 0;
            string g = tokenParts[it++];
            if (g.Length == 0)
            {
                throw Status.InvalidArgument($"Invalid alignment (empty graphemes): {alignmentStr}");
            }
            if (it == tokenParts.Length)
            {
                throw Status.InvalidArgument($"Invalid alignment (missing romaji): {alignmentStr}");
            }
            string r = tokenParts[it++];
            if (r.Length == 0)
            {
                throw Status.InvalidArgument($"Invalid alignment (empty romaji): {alignmentStr}");
            }
            if (it == tokenParts.Length)
            {
                throw Status.InvalidArgument($"Invalid alignment (missing probability): {alignmentStr}");
            }
            if (!SimpleAtod(tokenParts[it++], out double prob))
            {
                throw Status.InvalidArgument($"Invalid alignment (invalid probability): {alignmentStr}");
            }
            if (it != tokenParts.Length)
            {
                throw Status.InvalidArgument($"Invalid alignment (extra fields): {alignmentStr}");
            }
            result.Tokens.Add(new TokenAlignmentWithProbability(g, r, prob));
            graphemes.Append(g);
            romaji.Append(r);
        }
        result.Graphemes = graphemes.ToString();
        result.Romaji = romaji.ToString();
        return result;
    }

    // absl::SimpleAtod: strtod on the input with ASCII whitespace stripped.
    internal static bool SimpleAtod(string s, out double value)
    {
        string trimmed = EMAligner.StripAsciiWhitespace(s);
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }
        string unsigned = trimmed.Length > 0 && trimmed[0] is '+' or '-' ? trimmed[1..] : trimmed;
        bool negative = trimmed.StartsWith('-');
        if (unsigned.Equals("inf", StringComparison.OrdinalIgnoreCase) ||
            unsigned.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            value = negative ? double.NegativeInfinity : double.PositiveInfinity;
            return true;
        }
        if (unsigned.Equals("nan", StringComparison.OrdinalIgnoreCase))
        {
            value = double.NaN;
            return true;
        }
        value = 0;
        return false;
    }

    public static Dictionary<string, HashSet<(string Romaji, float Probability)>> BuildVocabulary(
        IReadOnlyList<AlignmentWithEmissions> alignments, float threshold)
    {
        var vocab = new Dictionary<string, HashSet<(string Romaji, float Probability)>>(StringComparer.Ordinal);

        foreach (AlignmentWithEmissions alignment in alignments)
        {
            foreach (TokenAlignmentWithProbability token in alignment.Tokens)
            {
                if (token.Probability >= threshold)
                {
                    if (!vocab.TryGetValue(token.Graphemes, out HashSet<(string Romaji, float Probability)>? set))
                    {
                        set = [];
                        vocab[token.Graphemes] = set;
                    }
                    set.Add((token.Romaji, (float)token.Probability));
                }
            }
        }

        return vocab;
    }

    // Builds the instances of `pairs` in parallel. Instances that fail to build
    // are skipped (null) and counted in `skipped`.
    private static G2PInstance?[] BuildInstances(IReadOnlyList<Example> pairs, bool isTraining,
                                                 InstanceBuilder builder, out int skipped)
    {
        var instances = new G2PInstance?[pairs.Count];
        int skippedCount = 0;
        Parallel.For(0, pairs.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            i =>
            {
                try
                {
                    instances[i] = builder.Build(pairs[i].Surface, pairs[i].Romaji, isTraining);
                }
                catch (StatusException)
                {
                    Interlocked.Increment(ref skippedCount);
                }
            });
        skipped = skippedCount;
        return instances;
    }

    public static TrainingResult RunTrainingAndEval(
        FlatBufferBuilder fbb, IReadOnlyDictionary<string, HashSet<(string Romaji, float Probability)>> vocab,
        IReadOnlyList<Example> trainPairs, IReadOnlyList<Example> testPairs, TrainingOptions? options = null)
    {
        options ??= new TrainingOptions();
        Log($"Vocabulary size: {vocab.Count}");

        var vocabFbb = new FlatBufferBuilder(1024);
        Offset<Fbs.G2PVocabularyFb> g2pVocabOffset = G2PVocabularyBuilder.BuildG2PVocabularyFb(vocabFbb, vocab);
        vocabFbb.Finish(g2pVocabOffset.Value);

        byte[] vocabBuffer = vocabFbb.SizedByteArray();
        var vocabFb = Fbs.G2PVocabularyFb.GetRootAsG2PVocabularyFb(new ByteBuffer(vocabBuffer));
        G2PVocabulary vocabulary = G2PVocabulary.From(vocabFb);
        var featureExtractor = new G2PFeatureExtractor();
        uint numGraphemes = vocabulary.NumSpellings;

        var initialFi = new MutableFeatureIndexer(FeatureIndexerHashFunction.FARMHASH32);

        G2PLatticeUtil.PrecomputeGraphemeEdgeFeatureIds(initialFi, numGraphemes, out uint[] graphemeEdgeIds);

        var collector = new ConcurrentFeatureCollector(initialFi);

        Log("Building training instances...");
        var trainer = new OnlineTrainer();

        var sharedData = new SharedG2PInstanceData
        {
            VocabularySize = numGraphemes,
            MarginBonus = options.MarginBonus,
            GraphemeEdgeFeatureIds = graphemeEdgeIds,
        };

        var builder = new InstanceBuilder(vocabulary, featureExtractor, collector, sharedData);
        G2PInstance?[] instances = BuildInstances(trainPairs, isTraining: true, builder, out int skipped);
        G2PInstance?[] testInstances = BuildInstances(testPairs, isTraining: false, builder, out int testSkipped);

        Log("Converting feature collector to mutable feature indexer...");
        MutableFeatureIndexer mutableFi = collector.ToMutableFeatureIndexer();

        // Repopulate feature vectors with the final feature indexer.
        Log("Repopulating features...");
        var allInstances = new List<G2PInstance>(instances.Length + testInstances.Length);
        int numTrainInstances = 0;
        int numTestInstances = 0;
        foreach (G2PInstance? instance in instances)
        {
            if (instance == null) continue;
            ++numTrainInstances;
            allInstances.Add(instance);
        }
        foreach (G2PInstance? instance in testInstances)
        {
            if (instance == null) continue;
            ++numTestInstances;
            allInstances.Add(instance);
        }
        // We can safely repopulate the features in parallel because we've already
        // collected all the feature fingerprints, so `mutableFi` won't be changed.
        Parallel.ForEach(allInstances, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            instance => instance.RepopulateFeatures(featureExtractor, mutableFi));

        G2PLatticeUtil.PrecomputeGraphemeEdgeFeatureIds(mutableFi, numGraphemes, out uint[] graphemeEdgeFeatureIds);
        sharedData.GraphemeEdgeFeatureIds = graphemeEdgeFeatureIds;

        trainer.Reserve(numTrainInstances);
        foreach (G2PInstance? instance in instances)
        {
            if (instance != null) trainer.Add(instance);
        }
        trainer.ReserveTest(numTestInstances);
        foreach (G2PInstance? instance in testInstances)
        {
            if (instance != null) trainer.AddTest(instance);
        }

        Log($"Train instances: {trainer.Size}  skipped: {skipped}");
        Log($"Test instances: {trainer.TestSize}  skipped: {testSkipped}");
        Log($"Margin bonus: {FormatUtil.SixDigits(options.MarginBonus)}");

        ArowFobosOptimizer optimizer =
            ArowFobosOptimizer.Build(new ArowFobosOptimizerParams(options.Arow, options.Fobos));

        trainer.Train(optimizer, mutableFi.MutableWeightVector);

        Log("Converting weights to the final format...");
        var fiFbb = new FlatBufferBuilder(1024);
        Offset<FeatureIndexerData> fiOffset = mutableFi.Save(fiFbb);
        fiFbb.Finish(fiOffset.Value);
        byte[] fiBuffer = fiFbb.SizedByteArray();
        FeatureIndexer fi = FeatureIndexer.New(GetFeatureIndexerData(fiBuffer));

        var result = new TrainingResult();
        Log("Evaluating full-word accuracy...");
        RescoreInstances(trainer, featureExtractor, fi);

        DirectEdgeScorer<G2PTrainNode> edgeScorer = BuildDirectEdgeScorer(fi, numGraphemes);
        double trainAccUnconstrained =
            Evaluate(trainer.X, edgeScorer, useConstraint: false, fuzzyMatch: false, null, options);
        double trainAccConstrained =
            Evaluate(trainer.X, edgeScorer, useConstraint: true, fuzzyMatch: false, null, options);
        double trainAccConstrainedFuzzy =
            Evaluate(trainer.X, edgeScorer, useConstraint: true, fuzzyMatch: true, null, options);
        double testAccUnconstrained =
            Evaluate(trainer.XTest, edgeScorer, useConstraint: false, fuzzyMatch: false, null, options);
        double testAccConstrained =
            Evaluate(trainer.XTest, edgeScorer, useConstraint: true, fuzzyMatch: false, null, options);
        double testAccConstrainedFuzzy =
            Evaluate(trainer.XTest, edgeScorer, useConstraint: true, fuzzyMatch: true, null, options);

        FlatBufferBuilder fiPrunedFbb;
        byte[] fiPrunedBuffer;
        if (options.PruneKeepRatio == 1.0f)
        {
            fiPrunedFbb = fiFbb;
            fiPrunedBuffer = fiBuffer;
        }
        else
        {
            Log($"Pruning weights with keep ratio {FormatUtil.SixDigits(options.PruneKeepRatio)}");
            fiPrunedFbb = new FlatBufferBuilder(1024);
            Offset<FeatureIndexerData> fiPrunedOffset =
                PruneWeights(options.PruneKeepRatio, GetFeatureIndexerData(fiBuffer), fiPrunedFbb);
            fiPrunedFbb.Finish(fiPrunedOffset.Value);
            fiPrunedBuffer = fiPrunedFbb.SizedByteArray();
        }
        FeatureIndexer fiPruned = FeatureIndexer.New(GetFeatureIndexerData(fiPrunedBuffer));

        Log("Evaluating pruned weights...");
        RescoreInstances(trainer, featureExtractor, fiPruned);
        DirectEdgeScorer<G2PTrainNode> edgeScorerPruned = BuildDirectEdgeScorer(fiPruned, numGraphemes);
        double trainAccuracyConstrainedFuzzyPruned =
            Evaluate(trainer.X, edgeScorerPruned, useConstraint: true, fuzzyMatch: true, null, options);
        double testAccuracyConstrainedFuzzyPruned =
            Evaluate(trainer.XTest, edgeScorerPruned, useConstraint: true, fuzzyMatch: true, null, options);

        FlatBufferBuilder fiQuantizedFbb;
        byte[] fiQuantizedBuffer;
        if (options.Quantization == QuantizationType.NONE)
        {
            fiQuantizedFbb = fiPrunedFbb;
            fiQuantizedBuffer = fiPrunedBuffer;
        }
        else
        {
            Log($"Quantizing weights to {Quantization.UnparseFlag(options.Quantization)}");
            fiQuantizedFbb = new FlatBufferBuilder(1024);
            Offset<FeatureIndexerData> fiQuantizedOffset = FeatureIndexerQuantize.QuantizeFeatureIndexerData(
                GetFeatureIndexerData(fiPrunedBuffer), options.Quantization, fiQuantizedFbb);
            fiQuantizedFbb.Finish(fiQuantizedOffset.Value);
            fiQuantizedBuffer = fiQuantizedFbb.SizedByteArray();
        }
        FeatureIndexer fiQuantized = FeatureIndexer.New(GetFeatureIndexerData(fiQuantizedBuffer));

        Log("Evaluating pruned and quantized weights...");
        RescoreInstances(trainer, featureExtractor, fiQuantized);
        DirectEdgeScorer<G2PTrainNode> edgeScorerQuantized = BuildDirectEdgeScorer(fiQuantized, numGraphemes);
        double trainAccuracyConstrainedFuzzyPrunedQuantized = Evaluate(
            trainer.X, edgeScorerQuantized, useConstraint: true, fuzzyMatch: true, result.TrainErrors, options);
        double testAccuracyConstrainedFuzzyPrunedQuantized = Evaluate(
            trainer.XTest, edgeScorerQuantized, useConstraint: true, fuzzyMatch: true, result.TestErrors, options);

        static string D(double d) => FormatUtil.SixDigits(d);
        result.Metrics =
            "metric\tvalue" +
            "\ntrain_accuracy_unconstrained\t" + D(trainAccUnconstrained) +
            "\ntrain_accuracy_constrained\t" + D(trainAccConstrained) +
            "\ntrain_accuracy_constrained_fuzzy\t" + D(trainAccConstrainedFuzzy) +
            "\ntrain_accuracy_constrained_fuzzy_pruned\t" + D(trainAccuracyConstrainedFuzzyPruned) +
            "\ntrain_accuracy_constrained_fuzzy_pruned_quantized\t" + D(trainAccuracyConstrainedFuzzyPrunedQuantized) +
            "\ntest_accuracy_unconstrained\t" + D(testAccUnconstrained) +
            "\ntest_accuracy_constrained\t" + D(testAccConstrained) +
            "\ntest_accuracy_constrained_fuzzy\t" + D(testAccConstrainedFuzzy) +
            "\ntest_accuracy_constrained_fuzzy_pruned\t" + D(testAccuracyConstrainedFuzzyPruned) +
            "\ntest_accuracy_constrained_fuzzy_pruned_quantized\t" + D(testAccuracyConstrainedFuzzyPrunedQuantized) +
            "\ntrain_size\t" + trainer.Size + "\n" +
            "test_size\t" + trainer.TestSize +
            "\ntrain_skipped\t" + skipped +
            "\ntest_skipped\t" + testSkipped +
            "\nvocab_spellings\t" + vocabulary.NumSpellings +
            "\nvocab_uniq_romaji\t" + vocabulary.NumUniqueRomajiValues +
            "\nnum_features\t" + fi.Size + "\n";

        Log("Serializing model...");
        VectorOffset vocabNested = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(vocabFbb, fbb);
        VectorOffset fiNested = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(fiQuantizedFbb, fbb);
        result.Model = Fbs.ForeignToKanaModelData.CreateForeignToKanaModelData(fbb, 1, fiNested, vocabNested);
        return result;
    }
}
