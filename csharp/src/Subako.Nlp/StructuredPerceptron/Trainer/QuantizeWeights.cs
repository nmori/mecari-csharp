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

// C# port of subako_nlp/structured_perceptron/trainer/quantize_weights.h/.cc
// (namespace subako_nlp::quantization).

using Mecari.Deps.Abseil;

namespace Subako.Nlp.StructuredPerceptron.Trainer;

public enum QuantizationType
{
    NONE = 0,     // No quantization.
    FIXED8 = 1,   // quantized to uint8
    FIXED16 = 2,  // quantized to uint16
}

public static class Quantization
{
    // AbslParseFlag.
    public static bool ParseFlag(string text, out QuantizationType result, out string? error)
    {
        error = null;
        result = QuantizationType.NONE;
        if (text == "fixed8")
        {
            result = QuantizationType.FIXED8;
            return true;
        }
        if (text == "fixed16")
        {
            result = QuantizationType.FIXED16;
            return true;
        }
        if (text.Length == 0)
        {
            result = QuantizationType.NONE;
            return true;
        }
        error = "unknown enum value";
        return false;
    }

    // AbslUnparseFlag.
    public static string UnparseFlag(QuantizationType taskType) => taskType switch
    {
        QuantizationType.FIXED16 => "fixed16",
        QuantizationType.FIXED8 => "fixed8",
        _ => "",
    };

    private static float Dist(float c, float w) => MathF.Abs(c - w);

    // Finds the closest codebook using binary search.
    private static int Encode(List<float> cb, float w)
    {
        // std::lower_bound
        int lo = 0, hi = cb.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (cb[mid] < w) lo = mid + 1;
            else hi = mid;
        }
        if (lo == cb.Count) return cb.Count - 1;
        int c = lo;
        return (c > 0 && Dist(cb[c - 1], w) < Dist(cb[c], w)) ? c - 1 : c;
    }

    private static void SortUnique(List<float> v)
    {
        v.Sort(static (a, b) => a < b ? -1 : b < a ? 1 : 0);
        int n = 0;
        for (int i = 0; i < v.Count; ++i)
        {
            if (n == 0 || !(v[n - 1] == v[i])) v[n++] = v[i];
        }
        v.RemoveRange(n, v.Count - n);
    }

    // Performs Vector Quantization using 1D k-means++ algorithm.
    // https://en.wikipedia.org/wiki/K-means%2B%2B
    // codeboook.Count will be at most 256 (FIXED8) or 65536 (FIXED16).
    // Quantized value of weights[i] is encoded as codebook[index[i]].
    // index[i] <= 255 or 65535. So the caller can store them
    // with fewer bits.
    public static void Quantize(ReadOnlySpan<float> weights, QuantizationType type, List<uint> index,
        List<float> codebook)
    {
        Status.RetCheck(type == QuantizationType.FIXED16 || type == QuantizationType.FIXED8);
        Status.RetCheck(index != null, null, "index");
        Status.RetCheck(codebook != null, null, "codebook");

        if (weights.IsEmpty)
        {
            index.Clear();
            codebook.Clear();
            Console.Error.WriteLine("Weights are empty, skipping quantization.");
            return;
        }

        int codebookSize = (type == QuantizationType.FIXED8) ? 1 << 8 : 1 << 16;
        int batchSize = (type == QuantizationType.FIXED8) ? 1 << 2 : 1 << 8;

        // Initializes codebooks with K-means++.
        // https://en.wikipedia.org/wiki/K-means%2B%2B
        var cb = new List<float>();
        {
            Console.Error.WriteLine("Initializing code book with Kmeans++.");
            float[] w = weights.ToArray();
            Array.Sort(w, static (a, b) => a < b ? -1 : b < a ? 1 : 0);

            // The codebook can be smaller than `codebook_size` if there aren't
            // enough unique elements.
            int uniqueSize = Math.Min(w.Length, 1);
            for (int i = 1; i < w.Length; ++i)
            {
                if (w[i] != w[i - 1])
                {
                    ++uniqueSize;
                    if (uniqueSize == codebookSize) break;
                }
            }
            codebookSize = uniqueSize;

            // Initialize the cb with median.
            cb.Add(w.Length == 0 ? 0.0f : w[w.Length / 2]);

            var mt = new Mt19937(0);
            var probs = new float[w.Length];
            while (cb.Count < codebookSize)
            {
                for (int i = 0; i < w.Length; ++i)
                {
                    int c = Encode(cb, w[i]);
                    float d = Dist(cb[c], w[i]);
                    probs[i] = d * d;
                }
                // Samples one item with the prob distribution of d*d.
                var distribution = new StdDiscreteDistribution(probs);
                for (int batch = 0; batch < batchSize && cb.Count < codebookSize; ++batch)
                {
                    cb.Add(w[distribution.Sample(mt)]);
                }
                SortUnique(cb);
            }
        }

        // Main Kmeans loop
        {
            const int kMaxIteration = 16;
            var cluster = new List<int>[codebookSize];
            for (int i = 0; i < codebookSize; ++i) cluster[i] = [];
            for (int iter = 0; iter < kMaxIteration; ++iter)
            {
                foreach (var c in cluster) c.Clear();
                float totalLoss = 0.0f;
                float maxLoss = 0.0f;
                for (int i = 0; i < weights.Length; ++i)
                {
                    int c = Encode(cb, weights[i]);
                    float loss = Dist(cb[c], weights[i]);
                    totalLoss += loss;
                    maxLoss = loss < maxLoss ? maxLoss : loss;  // std::max(loss, max_loss)
                    cluster[c].Add(i);
                }

                Console.Error.WriteLine($"loss={AbslFormat.SixDigits(totalLoss / weights.Length)} " +
                                        $"max_loss={AbslFormat.SixDigits(maxLoss)}");

                var newCb = new List<float>(cb);
                for (int i = 0; i < cluster.Length; ++i)
                {
                    var v = cluster[i];
                    if (v.Count == 0) continue;
                    float sum = 0.0f;
                    foreach (int n in v) sum += weights[n];
                    newCb[i] = sum / v.Count;
                }
                newCb.Sort(static (a, b) => a < b ? -1 : b < a ? 1 : 0);
                cb = newCb;
            }
        }

        index.Capacity = Math.Max(index.Capacity, weights.Length);
        foreach (float weight in weights) index.Add((uint)Encode(cb, weight));

        Console.Error.WriteLine($"Quantization complete. Codebook size={cb.Count}");
        codebook.Clear();
        codebook.AddRange(cb);
    }
}
