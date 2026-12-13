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

// C# port of subako_nlp/structured_perceptron/metric_aggregator.h/.cc
// (namespace subako_nlp::evaluation).

using Mecari.Deps.Abseil;
using SubakoNlp.Evaluation;

namespace Subako.Nlp.StructuredPerceptron;

// Aggregates confusion matrix of one instance and
// calculates corpus-wise metrics, including precision,
// recall, f-score, and accuracy.
public sealed class MetricAggregator
{
    private readonly ConfusionMatrix _cmatrix = new();
    private int _size;
    private float _microPrecision;
    private float _microRecall;
    private float _microAccuracy;
    private float _microFscore;

    // safe_div(x, y) = y == 0 ? 0.0 : 1.0 * x / y, computed in double and
    // returned as float.
    private static float SafeDiv(double x, double y) => (float)(y == 0 ? 0.0 : 1.0 * x / y);

    private static float PrecisionInternal(ConfusionMatrix cmatrix) =>
        SafeDiv(cmatrix.TruePositive, cmatrix.TruePositive + cmatrix.FalsePositive);

    private static float RecallInternal(ConfusionMatrix cmatrix) =>
        SafeDiv(cmatrix.TruePositive, cmatrix.TruePositive + cmatrix.FalseNegative);

    private static float FscoreInternal(ConfusionMatrix cmatrix)
    {
        float p = PrecisionInternal(cmatrix);
        float r = RecallInternal(cmatrix);
        return SafeDiv(2 * p * r, p + r);
    }

    private static float AccuracyInternal(ConfusionMatrix cmatrix) =>
        SafeDiv(cmatrix.TruePositive + cmatrix.TrueNegative,
            cmatrix.TruePositive + cmatrix.FalsePositive + cmatrix.FalseNegative + cmatrix.TrueNegative);

    public void Add(ConfusionMatrix cmatrix)
    {
        if (cmatrix.Exact == 0 && cmatrix.TruePositive == 0 && cmatrix.FalseNegative == 0 &&
            cmatrix.FalsePositive == 0 && cmatrix.TrueNegative == 0)
            return;

        ++_size;
        _cmatrix.Exact += cmatrix.Exact;
        _cmatrix.TruePositive += cmatrix.TruePositive;
        _cmatrix.FalseNegative += cmatrix.FalseNegative;
        _cmatrix.FalsePositive += cmatrix.FalsePositive;
        _cmatrix.TrueNegative += cmatrix.TrueNegative;
        _microPrecision += PrecisionInternal(cmatrix);
        _microRecall += RecallInternal(cmatrix);
        _microAccuracy += AccuracyInternal(cmatrix);
        _microFscore += FscoreInternal(cmatrix);
    }

    public void Merge(MetricAggregator other)
    {
        _size += other._size;
        _cmatrix.Exact += other._cmatrix.Exact;
        _cmatrix.TruePositive += other._cmatrix.TruePositive;
        _cmatrix.FalseNegative += other._cmatrix.FalseNegative;
        _cmatrix.FalsePositive += other._cmatrix.FalsePositive;
        _cmatrix.TrueNegative += other._cmatrix.TrueNegative;

        // micro_*_ fields store the running sum of per-instance metric scores.
        // These sums are divided by size_ when micro_*() getter methods are called.
        _microPrecision += other._microPrecision;
        _microRecall += other._microRecall;
        _microAccuracy += other._microAccuracy;
        _microFscore += other._microFscore;
    }

    public void Clear()
    {
        _cmatrix.Exact = 0;
        _cmatrix.TruePositive = 0;
        _cmatrix.FalseNegative = 0;
        _cmatrix.FalsePositive = 0;
        _cmatrix.TrueNegative = 0;
        _size = 0;
        _microPrecision = _microRecall = _microAccuracy = _microFscore = 0.0f;
    }

    public bool IsValid() =>
        _cmatrix.Exact >= 0 && _cmatrix.TruePositive >= 0 && _cmatrix.FalsePositive >= 0 &&
        _cmatrix.FalseNegative >= 0 && _cmatrix.TrueNegative >= 0;

    // Macro scores.
    public float Precision() => PrecisionInternal(_cmatrix);

    public float Recall() => RecallInternal(_cmatrix);

    public float Fscore() => FscoreInternal(_cmatrix);

    public float Accuracy() => AccuracyInternal(_cmatrix);

    // Word-level exact match accuracy (exact / number of instances).
    public float ExactAccuracy() => _size > 0 ? 1.0f * _cmatrix.Exact / _size : 0.0f;

    public int Size => _size;

    // Micro scores.
    public float MicroPrecision() => SafeDiv(_microPrecision, _size);

    public float MicroRecall() => SafeDiv(_microRecall, _size);

    public float MicroFscore() => SafeDiv(_microFscore, _size);

    public float MicroAccuracy() => SafeDiv(_microAccuracy, _size);

    public void Save(string prefix, Metrics metrics)
    {
        Status.RetCheck(metrics != null, null, "metrics");

        var metricsField = metrics.Metrics_;
        void Add(string name, float v)
        {
            metricsField.Add(new Metric { Name = prefix.Length == 0 ? name : prefix + "/" + name, FloatValue = v });
        }
        void AddInt(string name, float v)
        {
            metricsField.Add(new Metric
            {
                Name = prefix.Length == 0 ? name : prefix + "/" + name,
                Int32Value = (int)v,
            });
        }

        AddInt("size", _size);
        AddInt("exact", _cmatrix.Exact);
        AddInt("true_positive", _cmatrix.TruePositive);
        AddInt("false_negative", _cmatrix.FalseNegative);
        AddInt("false_positive", _cmatrix.FalsePositive);
        AddInt("true_negative", _cmatrix.TrueNegative);
        Add("precision", Precision());
        Add("recall", Recall());
        Add("fscore", Fscore());
        Add("accuracy", Accuracy());
        Add("exact_accuracy", ExactAccuracy());
        Add("micro_precision", MicroPrecision());
        Add("micro_recall", MicroRecall());
        Add("micro_fscore", MicroFscore());
        Add("micro_accuracy", MicroAccuracy());
    }
}
