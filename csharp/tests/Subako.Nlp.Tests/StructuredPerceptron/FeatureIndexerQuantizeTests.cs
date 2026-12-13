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

// C# port of subako_nlp/structured_perceptron/feature_indexer_quantize_test.cc.

using System.Text;
using Google.FlatBuffers;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;

namespace Subako.Nlp.Tests.StructuredPerceptron;

// Normal distribution N(0, 1) samples (std::normal_distribution<> is
// implementation-defined; the tests only depend on the distribution).
internal sealed class TestNormalDistribution(uint seed)
{
    private readonly Mt19937 _gen = new(seed);

    public float Next()
    {
        double u1 = (_gen.Next() + 1.0) / 4294967297.0;
        double u2 = _gen.Next() / 4294967296.0;
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
    }
}

public class FeatureIndexerQuantizeTest
{
    private static byte[] Key(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void BasicTest()
    {
        var weights = new List<float>();
        var nd = new TestNormalDistribution(0);

        for (int i = 0; i < 70000; ++i) weights.Add(nd.Next());

        var fbbNonQuantized = new FlatBufferBuilder(1024);
        FeatureIndexerData fiData;

        var fbbQ8 = new FlatBufferBuilder(1024);
        FeatureIndexerData fiDataQ8;

        var fbbQ16 = new FlatBufferBuilder(1024);
        FeatureIndexerData fiDataQ16;
        {
            // Build the non-quantized feature indexer data.
            {
                var mutFeatureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
                DenseFloatFeatureVector wv = mutFeatureIndexer.MutableWeightVector;
                for (int i = 0; i < weights.Count; ++i)
                {
                    uint id = mutFeatureIndexer.Id(Key("key" + i));
                    wv[id] = weights[i];
                }
                var fiDataOffset = mutFeatureIndexer.Save(fbbNonQuantized);
                fiData = FbsTestUtil.GetTemporaryPointer(fbbNonQuantized, fiDataOffset);
            }

            var featureIndexer = FeatureIndexer.New(fiData);
            featureIndexer.CheckStatus();
            Assert.Equal(weights.Count, featureIndexer.Size);

            // The weights are now sorted by key.
            // Verify that they're still the same and update the weights array.
            float[] weightsSortedByKey = fiData.WeightsAsFeatureWeightsFloats().GetWeightsArray();
            {
                Assert.Equal(weights.Count, weightsSortedByKey.Length);

                // Check that `weights` and `weightsSortedByKey` contain the same
                // values (in any order, so we sort `weights` first).
                weights.Sort();
                Assert.Equal(weights, weightsSortedByKey.Order());

                // Finally, update the `weights` array with the new weights order.
                weights = [.. weightsSortedByKey];
            }

            {
                var offset = FeatureIndexerQuantize.QuantizeFeatureIndexerData(
                    fiData, QuantizationType.FIXED8, fbbQ8);
                fiDataQ8 = FbsTestUtil.GetTemporaryPointer(fbbQ8, offset);
            }
            {
                var offset = FeatureIndexerQuantize.QuantizeFeatureIndexerData(
                    fiData, QuantizationType.FIXED16, fbbQ16);
                fiDataQ16 = FbsTestUtil.GetTemporaryPointer(fbbQ16, offset);
            }
        }

        {
            Assert.Equal(FeatureWeightsData.FeatureWeightsQuantizedFixed16, fiDataQ16.WeightsType);
            var featureIndexer = FeatureIndexer.New(fiDataQ16);
            featureIndexer.CheckStatus();
            var wv = new DenseFloatFeatureVector();
            featureIndexer.ExportWeights(wv);
            for (int i = 0; i < weights.Count; ++i)
            {
                uint id = featureIndexer.Id(Key("key" + i));
                Assert.Equal(weights[(int)id], wv[id], 0.05);
                Assert.Equal(weights[(int)id], featureIndexer.Score(id, 1.0f), 0.05);
            }

            var fv = new SparseIndexedFloatFeatureVector
            {
                { featureIndexer.Id(Key("key0")), 1.0f },
                { featureIndexer.Id(Key("key2")), -1.0f },
                { featureIndexer.Id(Key("key6")), 2.0f },
            };
            Assert.Equal(featureIndexer.Dot(fv),
                fv[0].Value * wv[fv[0].Index] + fv[1].Value * wv[fv[1].Index] + fv[2].Value * wv[fv[2].Index],
                0.01);
        }

        {
            Assert.Equal(FeatureWeightsData.FeatureWeightsQuantizedFixed8, fiDataQ8.WeightsType);
            var featureIndexer = FeatureIndexer.New(fiDataQ8);
            featureIndexer.CheckStatus();
            var wv = new DenseFloatFeatureVector();
            featureIndexer.ExportWeights(wv);
            for (int i = 0; i < weights.Count; ++i)
            {
                uint id = featureIndexer.Id(Key("key" + i));
                Assert.Equal(weights[(int)id], wv[id], 0.2);
                Assert.Equal(weights[(int)id], featureIndexer.Score(id, 1.0f), 0.2);
            }

            var fv = new SparseIndexedFloatFeatureVector
            {
                { featureIndexer.Id(Key("key0")), 1.0f },
                { featureIndexer.Id(Key("key3")), -1.0f },
                { featureIndexer.Id(Key("key8")), 2.0f },
            };
            Assert.Equal(featureIndexer.Dot(fv),
                fv[0].Value * wv[fv[0].Index] + fv[1].Value * wv[fv[1].Index] + fv[2].Value * wv[fv[2].Index],
                0.1);
        }
    }
}
