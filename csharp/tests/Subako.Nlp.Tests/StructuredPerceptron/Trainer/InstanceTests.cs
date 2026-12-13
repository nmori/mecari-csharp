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

// C# port of subako_nlp/structured_perceptron/trainer/instance_test.cc.

using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Subako.Nlp.Tests.StructuredPerceptron.Trainer;

public class FeatureVectorDiffsToSparseGradient
{
    [Fact]
    public void BasicTest()
    {
        var a = new SparseIndexedFloatFeatureVector { { 1, 0.1f }, { 2, 0.2f }, { 3, -0.3f } };
        var b = new SparseIndexedFloatFeatureVector { { 1, 0.1f }, { 4, -0.4f } };
        var c = new SparseIndexedFloatFeatureVector { { 2, 0.2f } };
        var diff = new Dictionary<SparseIndexedFloatFeatureVector, int>(ReferenceEqualityComparer.Instance)
        {
            { a, 1 }, { b, -1 }, { c, 1 },
        };

        var result = new SparseIndexedFloatFeatureVector();
        InstanceUtil.FeatureVectorDiffsToSparseGradient(diff, result);

        // UnorderedElementsAre(FeatureEq(2, 0.4), FeatureEq(3, -0.3), FeatureEq(4, 0.4)).
        var sorted = result.AsSpan().ToArray().OrderBy(f => f.Index).ToArray();
        Assert.Equal(3, sorted.Length);
        (uint Index, float Value)[] expected = [(2, 0.4f), (3, -0.3f), (4, 0.4f)];
        for (int i = 0; i < 3; ++i)
        {
            Assert.Equal(expected[i].Index, sorted[i].Index);
            // FloatEq: within 4 ULPs.
            Assert.True(Math.Abs(BitConverter.SingleToInt32Bits(expected[i].Value) -
                                 BitConverter.SingleToInt32Bits(sorted[i].Value)) <= 4,
                $"{sorted[i].Value} != {expected[i].Value}");
        }
    }
}
