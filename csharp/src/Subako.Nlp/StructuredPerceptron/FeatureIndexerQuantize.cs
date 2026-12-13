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

// C# port of subako_nlp/structured_perceptron/feature_indexer_quantize.h/.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron.Trainer;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;
using FeatureWeightsQuantizedFixed16 = global::subako_nlp.FeatureWeightsQuantizedFixed16;
using FeatureWeightsQuantizedFixed8 = global::subako_nlp.FeatureWeightsQuantizedFixed8;

namespace Subako.Nlp.StructuredPerceptron;

public static class FeatureIndexerQuantize
{
    // Returns the union type and the union offset.
    public static (FeatureWeightsData Type, int Offset) BuildQuantizedFeatureWeightsData(
        QuantizationType quantizationType, IReadOnlyList<uint> quantizedWeights, IReadOnlyList<float> codebook,
        FlatBufferBuilder fbb)
    {
        var codebookArray = new float[codebook.Count];
        for (int i = 0; i < codebookArray.Length; ++i) codebookArray[i] = codebook[i];
        var fbCodebook = FlatbuffersBuildShim.CreateVectorFromBytes(
            FeatureIndexerBuild.ToBytes(codebookArray), fbb, sizeof(float), sizeof(float));
        if (quantizationType == QuantizationType.FIXED8)
        {
            Status.RetCheck(codebook.Count <= 1 << 8, $"({codebook.Count} vs. {1 << 8})",
                "codebook.size() <= 1u << 8");
            var indices = new byte[quantizedWeights.Count];
            for (int i = 0; i < indices.Length; ++i) indices[i] = unchecked((byte)quantizedWeights[i]);
            var fbWeightsIndex = FeatureWeightsQuantizedFixed8.CreateWeightIndicesVectorBlock(fbb, indices);
            return (FeatureWeightsData.FeatureWeightsQuantizedFixed8,
                FeatureWeightsQuantizedFixed8.CreateFeatureWeightsQuantizedFixed8(fbb, fbCodebook, fbWeightsIndex)
                    .Value);
        }
        if (quantizationType == QuantizationType.FIXED16)
        {
            Status.RetCheck(codebook.Count <= 1 << 16, $"({codebook.Count} vs. {1 << 16})",
                "codebook.size() <= 1u << 16");
            var indices = new byte[quantizedWeights.Count * sizeof(ushort)];
            for (int i = 0; i < quantizedWeights.Count; ++i)
            {
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(
                    indices.AsSpan(i * 2), unchecked((ushort)quantizedWeights[i]));
            }
            var fbWeightsIndex = FlatbuffersBuildShim.CreateVectorFromBytes(
                indices, fbb, sizeof(ushort), sizeof(ushort));
            return (FeatureWeightsData.FeatureWeightsQuantizedFixed16,
                FeatureWeightsQuantizedFixed16.CreateFeatureWeightsQuantizedFixed16(fbb, fbCodebook, fbWeightsIndex)
                    .Value);
        }
        throw Status.InvalidArgument("Invalid quantization type");
    }

    public static Offset<FeatureIndexerData> BuildQuantizedFeatureIndexerData(
        IReadOnlyList<uint> keys, QuantizationType quantizationType, IReadOnlyList<uint> quantizedWeights,
        IReadOnlyList<float> codebook, FeatureIndexerHashFunction hashFn, FlatBufferBuilder fbb)
    {
        var (fbWeightsType, fbWeights) =
            BuildQuantizedFeatureWeightsData(quantizationType, quantizedWeights, codebook, fbb);
        var fbKeys = FeatureIndexerBuild.BuildFeatureKeysData(keys, fbb);
        return FeatureIndexerData.CreateFeatureIndexerData(fbb, fbKeys, fbWeightsType, fbWeights, hashFn);
    }

    public static Offset<FeatureIndexerData> QuantizeFeatureIndexerData(
        FeatureIndexerData data, QuantizationType quantizationType, FlatBufferBuilder fbb)
    {
        var fi = FeatureIndexer.New(data);
        var weights = new DenseFloatFeatureVector();
        fi.ExportWeights(weights);

        var quantizedWeights = new List<uint>();
        var codebook = new List<float>();
        Quantization.Quantize(weights.AsSpan(), quantizationType, quantizedWeights, codebook);
        Status.RetCheck(weights.Count == quantizedWeights.Count,
            $"({weights.Count} vs. {quantizedWeights.Count})", "weights.size() == quantized_weights.size()");

        var (fbWeightsType, fbWeights) =
            BuildQuantizedFeatureWeightsData(quantizationType, quantizedWeights, codebook, fbb);
        var fbKeys = FeatureIndexerBuild.CopyFeatureKeysData(data, fbb);
        return FeatureIndexerData.CreateFeatureIndexerData(fbb, fbKeys, fbWeightsType, fbWeights, data.HashFn);
    }
}
