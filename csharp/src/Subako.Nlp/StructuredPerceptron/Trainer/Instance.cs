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

// C# port of subako_nlp/structured_perceptron/trainer/instance.h/.cc.

using SubakoNlp.Evaluation;

namespace Subako.Nlp.StructuredPerceptron.Trainer;

// Base class of Instance.
public abstract class InstanceInterface
{
    // Called at the beginning of training.
    public virtual void Init()
    {
    }

    public sealed class Result
    {
        // Loss of the decoded result.
        // The loss must be >= 0.0.
        public float Loss;

        // Gradient vector of this result.
        public SparseIndexedFloatFeatureVector Gradient = new();

        // Per-instance metric.
        public ConfusionMatrix Cmatrix = new();

        // Clears result.
        public void Clear()
        {
            Cmatrix.Exact = 0;
            Cmatrix.TruePositive = 0;
            Cmatrix.FalseNegative = 0;
            Cmatrix.FalsePositive = 0;
            Cmatrix.TrueNegative = 0;
            Gradient.Clear();
            Loss = 0.0f;
        }

        // C++ copy (Result is returned by value).
        public Result Clone() => new() { Loss = Loss, Gradient = Gradient.Clone(), Cmatrix = Cmatrix.Clone() };
    }

    // Decodes the current instance with `weightVector` and
    // returns InstanceInterface.Result.
    //
    // The trainer only reads the returned result before the next Decode call
    // on the same instance, so an implementation may return a reused object.
    public abstract Result Decode(DenseFloatFeatureVector weightVector);
}

public static class InstanceUtil
{
    // Converts a map of feature vector diffs to a sparse gradient vector of
    // individual features.
    //
    // The result, `grad`, is a sparse vector equal to ∑_{(v, d) ∈ diff}{dv}.
    //
    // `diff` is keyed by vector identity (C++ pointer keys); use
    // ReferenceEqualityComparer.Instance.
    public static void FeatureVectorDiffsToSparseGradient(
        IEnumerable<KeyValuePair<SparseIndexedFloatFeatureVector, int>> diff, SparseIndexedFloatFeatureVector grad)
    {
        grad.Clear();
        foreach (var (fvec, g) in diff)
        {
            if (fvec is null || g == 0) continue;
            foreach (var (index, value) in fvec) grad.Add(index, g * value);
        }
        grad.Compress();
    }
}
