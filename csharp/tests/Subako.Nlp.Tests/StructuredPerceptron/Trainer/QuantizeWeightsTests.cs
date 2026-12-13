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

// C# port of subako_nlp/structured_perceptron/trainer/quantize_weights_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Subako.Nlp.Tests.StructuredPerceptron.Trainer;

public class QuantizerTest
{
    [Fact]
    public void BasicTest()
    {
        var weights = new List<float>();
        var nd = new TestNormalDistribution(0);

        for (int i = 0; i < 100000; ++i) weights.Add(nd.Next());

        List<uint> u8Index = [], u16Index = [];
        List<float> u8Cb = [], u16Cb = [];
        Assert.Throws<StatusException>(() =>
            Quantization.Quantize(weights.ToArray(), QuantizationType.NONE, u8Index, u8Cb));

        Quantization.Quantize(weights.ToArray(), QuantizationType.FIXED8, u8Index, u8Cb);

        Quantization.Quantize(weights.ToArray(), QuantizationType.FIXED16, u16Index, u16Cb);

        Assert.Equal(weights.Count, u8Index.Count);
        Assert.Equal(weights.Count, u16Index.Count);

        for (int i = 0; i < weights.Count; ++i)
        {
            Assert.Equal(weights[i], u8Cb[(int)u8Index[i]], 0.2);
            Assert.Equal(weights[i], u16Cb[(int)u16Index[i]], 0.05);
        }
    }

    [Fact]
    public void FewWeightsTest()
    {
        List<uint> index = [];
        List<float> cb = [];
        Quantization.Quantize([0.0f], QuantizationType.FIXED8, index, cb);
        Assert.Equal([0.0f], cb);
        Quantization.Quantize([0.0f], QuantizationType.FIXED16, index, cb);
        Assert.Equal([0.0f], cb);
    }

    [Fact]
    public void EmptyWeightsTest()
    {
        List<uint> index = [123];
        List<float> cb = [4.56f];

        Quantization.Quantize([], QuantizationType.FIXED8, index, cb);
        Assert.Empty(index);
        Assert.Empty(cb);

        index = [123];
        cb = [4.56f];
        Quantization.Quantize([], QuantizationType.FIXED16, index, cb);
        Assert.Empty(index);
        Assert.Empty(cb);
    }

    [Fact]
    public void FewerUniqueWeightsTest()
    {
        List<uint> index = [];
        List<float> cb = [];

        // 3 unique values: 1.0, 2.0, 3.0
        float[] weights = [1.0f, 2.0f, 3.0f, 1.0f, 2.0f, 3.0f];

        Quantization.Quantize(weights, QuantizationType.FIXED8, index, cb);
        Assert.Equal(3, cb.Count);
        Assert.Equal([1.0f, 2.0f, 3.0f], cb);
        Assert.Equal(weights.Length, index.Count);
        for (int i = 0; i < weights.Length; ++i) Assert.Equal(weights[i], cb[(int)index[i]]);

        index.Clear();
        cb.Clear();
        Quantization.Quantize(weights, QuantizationType.FIXED16, index, cb);
        Assert.Equal(3, cb.Count);
        Assert.Equal([1.0f, 2.0f, 3.0f], cb);
        Assert.Equal(weights.Length, index.Count);
        for (int i = 0; i < weights.Length; ++i) Assert.Equal(weights[i], cb[(int)index[i]]);
    }
}

// Not in C++: the random generators reproduce the C++ standard library.
public class StdRandomTest
{
    [Fact]
    public void Mt19937TenThousandth()
    {
        // [rand.predef]: the 10000th consecutive invocation of a default-constructed
        // object of type mt19937 produces 4123659995.
        var mt = new Mt19937();
        uint v = 0;
        for (int i = 0; i < 10000; ++i) v = mt.Next();
        Assert.Equal(4123659995u, v);
    }

    [Fact]
    public void Mt19937_64TenThousandth()
    {
        // [rand.predef]: mt19937_64 produces 9981545732273789042.
        var mt = new Mt19937_64();
        ulong v = 0;
        for (int i = 0; i < 10000; ++i) v = mt.Next();
        Assert.Equal(9981545732273789042UL, v);
    }

    [Fact]
    public void AbslUniformIntInRange()
    {
        var mt = new Mt19937_64();
        for (int hi = 0; hi < 200; ++hi)
        {
            int v = StdRandom.AbslUniformInt(0, hi, mt);
            Assert.InRange(v, 0, hi);
        }
    }

    [Fact]
    public void DiscreteDistributionRespectsZeroWeights()
    {
        var mt = new Mt19937(0);
        var dist = new StdDiscreteDistribution([0.0f, 1.0f, 0.0f, 3.0f]);
        for (int i = 0; i < 1000; ++i)
        {
            int v = dist.Sample(mt);
            Assert.True(v == 1 || v == 3);
        }
        double c = StdRandom.GenerateCanonical(new Mt19937(0));
        Assert.InRange(c, 0.0, 1.0);
        Assert.True(c < 1.0);
    }
}
