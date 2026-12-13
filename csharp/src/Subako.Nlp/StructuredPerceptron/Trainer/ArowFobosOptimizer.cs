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

// C# port of subako_nlp/structured_perceptron/trainer/arow_fobos_optimizer.h/.cc.

// Implements the combined algorithm from following papers:
//
// Training with "Adaptive Regularization of Weight Vectors", AROW.
// https://papers.nips.cc/paper/3848-adaptive-regularization-of-weight-vectors.pdf
//
// L1 regularization with cumulative penalty: Stochastic Gradient Descent
// Training for L1-regularized Log-linear Models with Cumulative Penalty
// http://www.aclweb.org/anthology/P/P09/P09-1054.pdf

using System.Text;
using Mecari.Deps.Abseil;

namespace Subako.Nlp.StructuredPerceptron.Trainer;

public readonly record struct ArowFobosOptimizerParams(float R /* AROW */, float C /* FOBOS */)
{
    public override string ToString() => $"r={AbslFormat.SixDigits(R)} C={AbslFormat.SixDigits(C)}";
}

public sealed class ArowFobosOptimizer : OptimizerInterface
{
    private readonly ArowFobosOptimizerParams _params;
    private readonly DenseFloatFeatureVector _q = new();
    private readonly DenseFloatFeatureVector _covs = new();
    private float _u;

    private ArowFobosOptimizer(ArowFobosOptimizerParams @params) => _params = @params;

    public static ArowFobosOptimizer Build(ArowFobosOptimizerParams @params)
    {
        Status.RetCheck(@params.R > 0.0, $"({@params.R} vs. 0)", "params.r > 0.0");
        Status.RetCheck(@params.C > 0.0, $"({@params.C} vs. 0)", "params.c > 0.0");
        return new ArowFobosOptimizer(@params);
    }

    protected override void PrintDebugString(StringBuilder os) =>
        os.Append("AROW + FOBOS optimizer with ").Append(_params.ToString());

    // std::max / std::min semantics (NaN handling).
    private static float StdMax(float a, float b) => a < b ? b : a;

    private static float StdMin(float a, float b) => b < a ? b : a;

    public override void Optimize(IReadOnlyList<InstanceInterface> xs, InstanceInterface.Result result,
        DenseFloatFeatureVector weights, ref float sumLoss)
    {
        // margin = w * gradient.
        float margin = weights * result.Gradient;

        // Considers margin-based loss.
        float xi = result.Loss - margin;
        if (xi <= 0.0) return;

        sumLoss += xi;

        float confidence = 0.0f;
        foreach (var (idx, val) in result.Gradient)
        {
            _covs.MaybeExpand((int)idx, 1.0f);
            confidence += val * val * _covs[idx];
        }

        // Training with "Adaptive Regularization of Weight Vectors", AROW.
        // https://papers.nips.cc/paper/3848-adaptive-regularization-of-weight-vectors.pdf
        float alpha = (result.Loss - margin) / (confidence + _params.R);
        Status.RetCheck(alpha > 0.0, $"({alpha} vs. 0)", "alpha > 0.0");

        // L1 regularization with cumulative penalty:
        // Stochastic Gradient Descent Training for
        // L1-regularized Log-linear Models with Cumulative Penalty
        // http://www.aclweb.org/anthology/P/P09/P09-1054.pdf
        _u += _params.C / (float)xs.Count;
        foreach (var (idx, v) in result.Gradient)
        {
            weights.MaybeExpand((int)idx);
            _q.MaybeExpand((int)idx);
            float c = _covs[idx];
            float wt = weights[idx] + alpha * c * v;
            if (wt > 0)
            {
                weights[idx] = StdMax(0.0f, wt - (_u + _q[idx]));
            }
            else
            {
                weights[idx] = StdMin(0.0f, wt + (_u - _q[idx]));
            }

            _covs[idx] = (float)(1.0 / ((1.0 / c) + (double)(v * v / _params.R)));
            _q[idx] += weights[idx] - wt;
        }
    }
}
