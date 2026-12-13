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

// C# port of subako_nlp/structured_perceptron/feature_indexer_build_test.cc.

using Google.FlatBuffers;
using Subako.Nlp.StructuredPerceptron;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;
using FeatureWeightsFloats = global::subako_nlp.FeatureWeightsFloats;

namespace Subako.Nlp.Tests.StructuredPerceptron;

public class BuildFeatureIndexerDataTest
{
    [Fact]
    public void DebugFeatures()
    {
        var fbb = new FlatBufferBuilder(1024);
        var dic = new Dictionary<uint, uint> { { 0, 0 }, { 100, 1 }, { 200, 2 }, { 300, 3 }, { 400, 4 } };
        var weights = new DenseFloatFeatureVector([0.0f, 0.1f, 0.0f, 0.3f, 0.4f]);
        var debugFeatures = new List<List<string>> { new() { "0" }, new() { "1" }, new() { "2" }, new() { "3" }, new() { "4" } };
        var expectedDebugFeatures = new List<List<string>> { new() { "1" }, new() { "3" }, new() { "4" } };

        var fiDataOffset = FeatureIndexerBuild.BuildFeatureIndexerData(
            dic, weights, FeatureIndexerHashFunction.XXHASH32, fbb, debugFeatures);
        // UnorderedElementsAreArray.
        Assert.Equal(
            expectedDebugFeatures.Select(v => string.Join(",", v)).Order(StringComparer.Ordinal),
            debugFeatures.Select(v => string.Join(",", v)).Order(StringComparer.Ordinal));
        var fi = FeatureIndexer.New(FbsTestUtil.GetTemporaryPointer(fbb, fiDataOffset));
        fi.CheckStatus();
    }
}

public class CopyFeatureIndexerDataTest
{
    [Fact]
    public void FloatWeights()
    {
        uint[] keys = [1, 2, 3];
        float[] weights = [0.1f, 0.2f, 0.3f];
        var fbbA = new FlatBufferBuilder(1024);
        var a = FbsTestUtil.GetTemporaryPointer(
            fbbA, FeatureIndexerData.CreateFeatureIndexerData(
                fbbA, FeatureIndexerBuild.BuildFeatureKeysData(keys, fbbA),
                FeatureWeightsData.FeatureWeightsFloats,
                FeatureWeightsFloats.CreateFeatureWeightsFloats(
                    fbbA, FeatureWeightsFloats.CreateWeightsVectorBlock(fbbA, weights)).Value,
                FeatureIndexerHashFunction.XXHASH32));

        var fbbB = new FlatBufferBuilder(1024);
        var b = FbsTestUtil.GetTemporaryPointer(fbbB, FeatureIndexerBuild.CopyFeatureIndexerData(a, fbbB));

        Assert.Equal(a.WeightsType, b.WeightsType);
        var bWeights = b.WeightsAsFeatureWeightsFloats();

        Assert.Equal(weights, bWeights.GetWeightsArray());

        // Not in C++: the copy is a valid FeatureIndexerData with the same keys.
        Assert.Equal(a.GetKeysArray(), b.GetKeysArray());
        Assert.Equal(a.HashFn, b.HashFn);
        var fi = FeatureIndexer.New(b);
        fi.CheckStatus();
        Assert.Equal(1u, fi.IdFromFingerprint(2));
    }
}
