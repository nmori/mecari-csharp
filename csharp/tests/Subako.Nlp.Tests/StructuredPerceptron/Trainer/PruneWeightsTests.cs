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

// C# port of subako_nlp/structured_perceptron/trainer/prune_weights_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Subako.Nlp.Tests.StructuredPerceptron.Trainer;

public class PruneWeights
{
    [Fact]
    public void PruneOneFourthTest()
    {
        uint[] keys = [1, 2, 3, 4, 5, 6, 7, 8];
        float[] weights = [0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f];
        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        int keysIterator = 0;
        PruneWeightsUtil.PruneWeights(
            0.25f, weights,
            keyFn: () => keys[keysIterator],
            nextKeyFn: () => ++keysIterator, outKeys, outWeights);
        Assert.Equal([3u, 4, 5, 6, 7, 8], outKeys);
        Assert.Equal([0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f], outWeights);
    }

    [Fact]
    public void PruneOneThirdTest()
    {
        uint[] keys = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        float[] weights = [0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f];
        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        int keysIterator = 0;
        PruneWeightsUtil.PruneWeights(
            0.33f, weights,
            keyFn: () => keys[keysIterator],
            nextKeyFn: () => ++keysIterator, outKeys, outWeights);
        Assert.Equal([3u, 4, 5, 6, 7, 8, 9], outKeys);
        Assert.Equal([0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f], outWeights);
    }

    [Fact]
    public void EmptyWeightsTest()
    {
        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        PruneWeightsUtil.PruneWeights(
            0.25f, /*weights=*/[],
            keyFn: () => 0,
            nextKeyFn: () => { }, outKeys, outWeights);
        Assert.Empty(outKeys);
        Assert.Empty(outWeights);
    }

    [Fact]
    public void KeepZeroElementsTest()
    {
        uint[] keys = [1, 2, 3, 4, 5, 6, 7, 8];
        float[] weights = [0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f];
        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        int keysIterator = 0;
        // Under keep_ratio = 1.0f - prune_ratio = 0.95f,
        // Inside FindThreshold: ratio = 0.95f, k = (1.0 - 0.95) * 8 = 0.4 -> 0.
        // k == 0 is triggered, so FindThreshold returns max_abs_w = 0.8f.
        // Any |w| <= max_abs_w is skipped. So ALL elements are pruned.
        PruneWeightsUtil.PruneWeights(
            0.05f, weights,
            keyFn: () => keys[keysIterator],
            nextKeyFn: () => ++keysIterator, outKeys, outWeights);
        Assert.Empty(outKeys);
        Assert.Empty(outWeights);
    }

    [Fact]
    public void InvalidPruneRatioTest()
    {
        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        Assert.Throws<StatusException>(() => PruneWeightsUtil.PruneWeights(
            0.0f, [1.0f],
            keyFn: () => 0,
            nextKeyFn: () => { }, outKeys, outWeights));
        Assert.Throws<StatusException>(() => PruneWeightsUtil.PruneWeights(
            -0.5f, [1.0f],
            keyFn: () => 0,
            nextKeyFn: () => { }, outKeys, outWeights));
    }
}
