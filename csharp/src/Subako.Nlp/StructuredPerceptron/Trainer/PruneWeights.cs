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

// C# port of subako_nlp/structured_perceptron/trainer/prune_weights.h.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.StructuredPerceptron.Trainer;

public static class PruneWeightsUtil
{
    // prune_weights_internal::FindThreshold.
    // Finds the minimum weight that is smaller than `ratio` of all elements in
    // weights.
    internal static float FindThreshold(float ratio, ReadOnlySpan<float> weights)
    {
        if (weights.IsEmpty) return 0.0f;
        ulong k = (ulong)((1.0 - ratio) * weights.Length);

        if (k == 0)
        {
            // If k is 0, we want to keep 0 elements. Weights are kept if
            // |w| > threshold. To keep 0 elements, the threshold must be
            // greater than or equal to all |w|. Thus, we return the maximum
            // absolute weight.
            float maxAbsW = 0.0f;
            foreach (float w in weights)
            {
                float a = MathF.Abs(w);
                maxAbsW = maxAbsW < a ? a : maxAbsW;  // std::max(max_abs_w, |w|)
            }
            return maxAbsW;
        }

        // Max-heap to keep track of the k smallest values.
        var pq = new PriorityQueue<float, float>(
            Comparer<float>.Create(static (a, b) => b < a ? -1 : a < b ? 1 : 0));
        foreach (float w in weights)
        {
            float absW = MathF.Abs(w);
            if ((ulong)pq.Count < k)
            {
                pq.Enqueue(absW, absW);
            }
            else if (absW < pq.Peek())
            {
                // If pq has k elements, and the current abs_w is smaller than the largest
                // of the k smallest elements seen so far (pq.top()).
                pq.Dequeue();
                pq.Enqueue(absW, absW);
            }
        }
        return pq.Peek();
    }

    // PruneWeights. `keyFn` returns the key of the current weight and
    // `nextKeyFn` advances to the next key; both are called in weight order.
    public static void PruneWeights(float pruneRatio, ReadOnlySpan<float> weights, Func<uint> keyFn,
        Action nextKeyFn, List<uint> outKeys, List<float> outWeights)
    {
        Status.RetCheck(pruneRatio > 0.0f, $"({pruneRatio} vs. 0)", "prune_ratio > 0.0f");
        float keepRatio = 1.0f - pruneRatio;
        float threshold = FindThreshold(keepRatio, weights);
        int toKeep = 0;
        foreach (float w in weights)
        {
            if (MathF.Abs(w) >= threshold) ++toKeep;
        }
        Console.Error.WriteLine($"Keeping {AbslFormat.SixDigits(keepRatio * 100)}% of {weights.Length} " +
                                $"weights (|w| ≤ {AbslFormat.SixDigits(threshold)})");
        outKeys.Capacity = Math.Max(outKeys.Capacity, toKeep);
        outWeights.Capacity = Math.Max(outWeights.Capacity, toKeep);
        foreach (float w in weights)
        {
            if (MathF.Abs(w) <= threshold)
            {
                nextKeyFn();
                continue;
            }
            outKeys.Add(keyFn());
            outWeights.Add(w);
            nextKeyFn();
        }
        Console.Error.WriteLine($"Pruned {weights.Length - outKeys.Count} weights.\n" +
                                $"Kept {outKeys.Count} of {weights.Length} weights");
    }
}
