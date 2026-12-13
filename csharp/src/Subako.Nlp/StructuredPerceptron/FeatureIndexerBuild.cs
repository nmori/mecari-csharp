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

// C# port of subako_nlp/structured_perceptron/feature_indexer_build.h/.cc.

using System.Diagnostics;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Options = Mecari.Deps.EliasFano.Options;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;
using FeatureWeightsFloats = global::subako_nlp.FeatureWeightsFloats;
using FeatureWeightsQuantizedFixed16 = global::subako_nlp.FeatureWeightsQuantizedFixed16;
using FeatureWeightsQuantizedFixed8 = global::subako_nlp.FeatureWeightsQuantizedFixed8;

namespace Subako.Nlp.StructuredPerceptron;

public static class FeatureIndexerBuild
{
    private const int kEliasFanoAlignment = 8;

    public static VectorOffset BuildFeatureKeysData(IReadOnlyList<uint> keys, FlatBufferBuilder fbb)
    {
        // Indexes for both `IteratorAt` and `LowerBound`.
        var encoder = new Encoder2(Options.Index.Zeros | Options.Index.Ones);
        for (int i = 0; i < keys.Count; ++i)
        {
            bool isSorted = encoder.Append(keys[i]);
            Debug.Assert(isSorted);
        }
        byte[] encoded = encoder.Finalize();
        return FlatbuffersBuildShim.CreateVectorFromBytes(encoded, fbb, 1, kEliasFanoAlignment);
    }

    // Copies data.keys().
    public static VectorOffset CopyFeatureKeysData(FeatureIndexerData data, FlatBufferBuilder fbb) =>
        FlatbuffersBuildShim.CreateVectorFromVector(data.GetKeysBytes(), fbb, 1, kEliasFanoAlignment);

    // Copies data.weights(). Returns the union offset (0 for NONE).
    public static int CopyFeatureWeightsData(FeatureIndexerData data, FlatBufferBuilder fbb)
    {
        switch (data.WeightsType)
        {
            case FeatureWeightsData.FeatureWeightsFloats:
                return FeatureWeightsFloats.CreateFeatureWeightsFloats(
                    fbb,
                    FlatbuffersBuildShim.CreateVectorFromVector(
                        FeatureIndexer.VectorBytes(data.WeightsAsFeatureWeightsFloats().GetWeightsBytes(),
                            data.WeightsAsFeatureWeightsFloats().WeightsLength, sizeof(float)),
                        fbb, sizeof(float), sizeof(float)))
                    .Value;
            case FeatureWeightsData.FeatureWeightsQuantizedFixed8:
            {
                var weights = data.WeightsAsFeatureWeightsQuantizedFixed8();
                var codebook = FlatbuffersBuildShim.CreateVectorFromVector(
                    FeatureIndexer.VectorBytes(weights.GetCodebookBytes(), weights.CodebookLength, sizeof(float)),
                    fbb, sizeof(float), sizeof(float));
                var weightIndices = FlatbuffersBuildShim.CreateVectorFromVector(
                    weights.GetWeightIndicesBytes(), fbb, 1, /*alignment=*/1);
                return FeatureWeightsQuantizedFixed8.CreateFeatureWeightsQuantizedFixed8(fbb, codebook, weightIndices)
                    .Value;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed16:
            {
                var weights = data.WeightsAsFeatureWeightsQuantizedFixed16();
                var codebook = FlatbuffersBuildShim.CreateVectorFromVector(
                    FeatureIndexer.VectorBytes(weights.GetCodebookBytes(), weights.CodebookLength, sizeof(float)),
                    fbb, sizeof(float), sizeof(float));
                var weightIndices = FlatbuffersBuildShim.CreateVectorFromVector(
                    FeatureIndexer.VectorBytes(weights.GetWeightIndicesBytes(), weights.WeightIndicesLength,
                        sizeof(ushort)),
                    fbb, sizeof(ushort), sizeof(ushort));
                return FeatureWeightsQuantizedFixed16.CreateFeatureWeightsQuantizedFixed16(fbb, codebook,
                    weightIndices).Value;
            }
            default:
                return 0;
        }
    }

    // Copies the given `FeatureIndexerData` to the given `FlatBufferBuilder`.
    public static Offset<FeatureIndexerData> CopyFeatureIndexerData(FeatureIndexerData data, FlatBufferBuilder fbb)
    {
        var keys = CopyFeatureKeysData(data, fbb);
        int weights = CopyFeatureWeightsData(data, fbb);
        return FeatureIndexerData.CreateFeatureIndexerData(fbb, keys, data.WeightsType, weights, data.HashFn);
    }

    public static void FeatureIndexMapToVectors<TDebugFeature>(
        Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        List<uint> outKeys, DenseFloatFeatureVector outWeights,
        List<List<TDebugFeature>>? debugFeaturesOpt = null)
    {
        if (debugFeaturesOpt != null)
        {
            Status.RetCheck(dic.Count == debugFeaturesOpt.Count,
                $"({dic.Count} vs. {debugFeaturesOpt.Count})", "dic.size() == debug_features_opt->size()");
        }

        // Filter out zero weights, sort, and copy.
        var nonzero = new List<(uint Fp, float W)>();
        var debugIndices = new List<(uint Fp, uint Idx)>();
        foreach (var (fp, idx) in dic)
        {
            float w = weightVector[(int)idx];
            if (w == 0.0f) continue;
            nonzero.Add((fp, w));
            if (debugFeaturesOpt != null) debugIndices.Add((fp, idx));
        }
        nonzero.Sort(static (a, b) =>
        {
            int c = a.Fp.CompareTo(b.Fp);
            if (c != 0) return c;
            return a.W < b.W ? -1 : b.W < a.W ? 1 : 0;
        });

        // Prune and re-order the debug features.
        if (debugFeaturesOpt != null)
        {
            debugIndices.Sort();
            var debugFeatures = debugFeaturesOpt;
            var result = new List<List<TDebugFeature>>(debugIndices.Count);
            foreach (var (_, idx) in debugIndices) result.Add(debugFeatures[(int)idx]);
            debugFeatures.Clear();
            debugFeatures.AddRange(result);
        }

        Console.Error.WriteLine($"Exporting {AbslFormat.ItoaWithCommas(nonzero.Count)} non-zero weights of " +
                                AbslFormat.ItoaWithCommas(dic.Count));
        outKeys.Capacity = Math.Max(outKeys.Capacity, outKeys.Count + nonzero.Count);
        outWeights.Reserve(outWeights.Count + nonzero.Count);
        foreach (var (k, w) in nonzero)
        {
            outKeys.Add(k);
            outWeights.Add(w);
        }
    }

    public static void FeatureIndexMapToVectors(
        Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        List<uint> outKeys, DenseFloatFeatureVector outWeights) =>
        FeatureIndexMapToVectors<string>(dic, weightVector, outKeys, outWeights, null);

    // Requires: `keys` must be sorted in non-decreasing order.
    public static Offset<FeatureIndexerData> BuildFeatureIndexerDataFromVectors(
        IReadOnlyList<uint> keys, DenseFloatFeatureVector weights, FeatureIndexerHashFunction hashFn,
        FlatBufferBuilder fbb)
    {
        var fbKeys = BuildFeatureKeysData(keys, fbb);
        var fbWeights = FeatureWeightsFloats.CreateFeatureWeightsFloats(
            fbb, FlatbuffersBuildShim.CreateVectorFromBytes(
                ToBytes(weights.AsSpan()), fbb, sizeof(float), sizeof(float)));
        return FeatureIndexerData.CreateFeatureIndexerData(
            fbb, fbKeys, FeatureWeightsData.FeatureWeightsFloats, fbWeights.Value, hashFn);
    }

    internal static byte[] ToBytes(ReadOnlySpan<float> values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        for (int i = 0; i < values.Length; ++i)
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    // Builds `FeatureIndexerData` (for use with `FeatureIndexer`).
    //
    // If `debugFeatures` are given, they will be re-ordered as per the final
    // save order.
    //
    // `TDebugFeature` can be any type.
    public static Offset<FeatureIndexerData> BuildFeatureIndexerData<TDebugFeature>(
        Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector, FeatureIndexerHashFunction hashFn,
        FlatBufferBuilder fbb, List<List<TDebugFeature>>? debugFeaturesOpt)
    {
        var keys = new List<uint>();
        var weights = new DenseFloatFeatureVector();
        FeatureIndexMapToVectors(dic, weightVector, keys, weights, debugFeaturesOpt);
        return BuildFeatureIndexerDataFromVectors(keys, weights, hashFn, fbb);
    }

    public static Offset<FeatureIndexerData> BuildFeatureIndexerData(
        Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector, FeatureIndexerHashFunction hashFn,
        FlatBufferBuilder fbb) =>
        BuildFeatureIndexerData<string>(dic, weightVector, hashFn, fbb, null);

    public static void LoadFeatureIndexerData(
        FeatureIndexerData? featureIndexerData, Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        ref FeatureIndexerHashFunction hashFn)
    {
        dic.Clear();
        weightVector.Clear();
        Status.RetCheck(featureIndexerData is not null, null, "feature_indexer_data != nullptr");
        var data = featureIndexerData.Value;

        hashFn = data.HashFn;

        var keysData = data.GetKeysBytes();
        if (keysData is not { } keys) return;

        var decoder = ForwardDecoder.Make(new ReadOnlyMemory<byte>(keys.Array, keys.Offset, keys.Count));
        int numKeys = (int)decoder.Size;
        dic.EnsureCapacity(numKeys);

        while (!decoder.Done)
        {
            dic.TryAdd((uint)decoder.Value, decoder.Index);
            decoder.Next();
        }
        var fi = FeatureIndexer.New(data);
        fi.CheckStatus();
        fi.ExportWeights(weightVector);
    }
}
