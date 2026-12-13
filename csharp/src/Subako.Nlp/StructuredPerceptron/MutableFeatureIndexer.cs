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

// C# port of subako_nlp/structured_perceptron/mutable_feature_indexer.h/.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;

namespace Subako.Nlp.StructuredPerceptron;

// Mutable feature indexer (used during training).
//
// Not thread-safe: `IdFromFingerprint` adds unknown fingerprints.
public sealed class MutableFeatureIndexer : BaseFeatureIndexer
{
    // Mapping between feature hashes and weight vector indices.
    internal Dictionary<uint, uint> _dic;

    internal DenseFloatFeatureVector _weightVector;

    private readonly StatusException? _status;

    // Throws if `dic` and `weightVector` sizes differ.
    public static MutableFeatureIndexer Make(Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        FeatureIndexerHashFunction hashFn)
    {
        var result = new MutableFeatureIndexer(dic, weightVector, hashFn);
        result.CheckStatus();
        return result;
    }

    public MutableFeatureIndexer(FeatureIndexerHashFunction hashFn) : base(hashFn)
    {
        _dic = [];
        _weightVector = new DenseFloatFeatureVector();
    }

    public MutableFeatureIndexer(FeatureIndexerData? featureIndexerData)
        : base(featureIndexerData?.HashFn ?? FeatureIndexerHashFunction.FARMHASH32)
    {
        _dic = [];
        _weightVector = new DenseFloatFeatureVector();
        try
        {
            Load(featureIndexerData);
        }
        catch (StatusException e)
        {
            _status = e;
        }
    }

    // Takes ownership of `dic` and `weightVector`.
    public MutableFeatureIndexer(Dictionary<uint, uint> dic, DenseFloatFeatureVector weightVector,
        FeatureIndexerHashFunction hashFn) : base(hashFn)
    {
        _dic = dic;
        _weightVector = weightVector;
        if (_dic.Count != _weightVector.Count)
        {
            _status = Status.InvalidArgument(
                $"dic.size() != weight_vector.size() ({_dic.Count} != {_weightVector.Count})");
        }
    }

    public override uint IdFromFingerprint(uint fp)
    {
        if (_dic.TryGetValue(fp, out uint found)) return found;
        uint id = (uint)_weightVector.Count;
        _dic.Add(fp, id);
        _weightVector.Resize((int)id + 1);
        return id;
    }

    public override int Size => _weightVector.Count;

    // Returns the dot product with `fv`.
    public override float Dot(ReadOnlySpan<IndexedFloatFeature> fv) => FeatureOps.Dot(_weightVector.AsSpan(), fv);

    // Returns the weight of a known individual feature
    // for debugging and testing purposes.
    public override float GetWeight(uint index) => _weightVector[(int)index];

    // Returns mutable weight vector.
    public DenseFloatFeatureVector MutableWeightVector => _weightVector;

    // Builds `FeatureIndexerData` (for use with `FeatureIndexer`).
    //
    // If `debugFeatures` are given, they will be re-ordered as per the final
    // save order.
    public Offset<FeatureIndexerData> Save<TDebugFeature>(FlatBufferBuilder fbb,
        List<List<TDebugFeature>>? debugFeaturesOpt)
    {
        CheckStatus();
        return FeatureIndexerBuild.BuildFeatureIndexerData(_dic, _weightVector, _hashFn, fbb, debugFeaturesOpt);
    }

    public Offset<FeatureIndexerData> Save(FlatBufferBuilder fbb) => Save<string>(fbb, null);

    // Adds or a sets a weight for the given key.
    // Saves debug feature information.
    public void AppendWeight<TDebugFeature>(ReadOnlySpan<byte> key, float weight,
        List<List<TDebugFeature>> debugFeatures, TDebugFeature debugFeature)
    {
        int idx = (int)Id(key);
        _weightVector[idx] = weight;
        if (debugFeatures.Count == idx)
        {
            debugFeatures.Add([debugFeature]);
        }
        else
        {
            // hash conflict
            debugFeatures[idx].Add(debugFeature);
        }
    }

    public override StatusException? StatusError => _status;

    private void Load(FeatureIndexerData? featureIndexerData) =>
        FeatureIndexerBuild.LoadFeatureIndexerData(featureIndexerData, _dic, _weightVector, ref _hashFn);
}
