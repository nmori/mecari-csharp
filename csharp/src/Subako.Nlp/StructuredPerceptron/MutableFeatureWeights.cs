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

// C# port of subako_nlp/structured_perceptron/mutable_feature_weights.h.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;

namespace Subako.Nlp.StructuredPerceptron;

// This feature indexer is initialized with a fixed set of
// features and allows adjusting the weights.
//
// `Id` method is thread-safe.
public sealed class MutableFeatureWeights : BaseFeatureIndexer
{
    private readonly StatusException? _status;

    // `dic` and `weightVector` are generally very large; ownership is taken
    // (not copied). Throws if their sizes differ.
    public static MutableFeatureWeights Make(Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        FeatureIndexerHashFunction hashFn)
    {
        var result = new MutableFeatureWeights(dic, weightVector, hashFn);
        result.CheckStatus();
        return result;
    }

    public MutableFeatureWeights(Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        FeatureIndexerHashFunction hashFn) : base(hashFn)
    {
        Dic = dic;
        WeightVector = weightVector;
        if (Dic.Count != WeightVector.Count)
        {
            _status = Status.InvalidArgument(
                $"dic.size() != weight_vector.size() ({Dic.Count} != {WeightVector.Count})");
        }
    }

    public override uint IdFromFingerprint(uint fp) =>
        Dic.TryGetValue(fp, out uint id) ? id : IndexedFloatFeature.InvalidIndex;

    public override int Size => WeightVector.Count;

    public override StatusException? StatusError => _status;

    public override float Dot(ReadOnlySpan<IndexedFloatFeature> fv) => FeatureOps.Dot(WeightVector.AsSpan(), fv);

    public override float GetWeight(uint index) => WeightVector[(int)index];

    public DenseFloatFeatureVector MutableWeightVector => WeightVector;

    public void ExportToVectors(List<uint> outKeys, DenseFloatFeatureVector outWeights)
    {
        CheckStatus();
        FeatureIndexerBuild.FeatureIndexMapToVectors(Dic, WeightVector, outKeys, outWeights);
    }

    // Builds `FeatureIndexerData` (for use with `FeatureIndexer`).
    //
    // If `debugFeatures` are given, they will be re-ordered as per the final
    // save order.
    public Offset<FeatureIndexerData> Save<TDebugFeature>(FlatBufferBuilder fbb,
        List<List<TDebugFeature>>? debugFeaturesOpt)
    {
        CheckStatus();
        return FeatureIndexerBuild.BuildFeatureIndexerData(Dic, WeightVector, _hashFn, fbb, debugFeaturesOpt);
    }

    public Offset<FeatureIndexerData> Save(FlatBufferBuilder fbb) => Save<string>(fbb, null);

    // Must not be modified (C++ `const`).
    public Dictionary<uint, uint> Dic { get; }

    public DenseFloatFeatureVector WeightVector { get; }
}
