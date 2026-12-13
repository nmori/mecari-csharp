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

// C# port of subako_nlp/structured_perceptron/metric_aggregator_test.cc.

using Subako.Nlp.StructuredPerceptron;
using SubakoNlp.Evaluation;

namespace Subako.Nlp.Tests.StructuredPerceptron;

public class MetricAggregatorTest
{
    // Expected metric precision.
    private const float kAbsError = 0.001f;

    private static ConfusionMatrix M1() =>
        new() { Exact = 0, TruePositive = 2, FalseNegative = 3, FalsePositive = 4, TrueNegative = 5 };

    private static ConfusionMatrix M2() =>
        new() { Exact = 0, TruePositive = 3, FalseNegative = 4, FalsePositive = 5, TrueNegative = 0 };

    private static void AssertNear(double expected, double actual) => Assert.Equal(expected, actual, kAbsError);

    private static void AssertAllZero(MetricAggregator ma)
    {
        AssertNear(0, ma.Precision());
        AssertNear(0, ma.Recall());
        AssertNear(0, ma.Fscore());
        AssertNear(0, ma.Accuracy());
        AssertNear(0, ma.ExactAccuracy());
        Assert.Equal(0, ma.Size);

        AssertNear(0, ma.MicroPrecision());
        AssertNear(0, ma.MicroRecall());
        AssertNear(0, ma.MicroFscore());
        AssertNear(0, ma.MicroAccuracy());
    }

    [Fact]
    public void EmptyMetrics()
    {
        var ma = new MetricAggregator();
        AssertAllZero(ma);
    }

    [Fact]
    public void ClearProducesEmptyAggregator()
    {
        var ma = new MetricAggregator();
        ma.Add(M1());

        ma.Clear();

        AssertAllZero(ma);
    }

    [Fact]
    public void EmptyAggregatorIsValid()
    {
        var ma = new MetricAggregator();
        Assert.True(ma.IsValid());
    }

    [Fact]
    public void SingleMatrixMetrics()
    {
        var ma = new MetricAggregator();
        ma.Add(M1());

        AssertNear(1.0 * 2 / (2 + 4), ma.Precision());
        AssertNear(1.0 * 2 / (2 + 3), ma.Recall());
        AssertNear(2 * ma.Precision() * ma.Recall() / (ma.Precision() + ma.Recall()), ma.Fscore());
        AssertNear(1.0 * (2 + 5) / (2 + 3 + 4 + 5), ma.Accuracy());
        AssertNear(0.0, ma.ExactAccuracy());
        Assert.Equal(1, ma.Size);

        AssertNear(1.0 * 2 / (2 + 4), ma.MicroPrecision());
        AssertNear(1.0 * 2 / (2 + 3), ma.MicroRecall());
        AssertNear(2 * ma.Precision() * ma.Recall() / (ma.Precision() + ma.Recall()), ma.MicroFscore());
        AssertNear(1.0 * (2 + 5) / (2 + 3 + 4 + 5), ma.MicroAccuracy());
    }

    [Fact]
    public void TwoMatrixMetrics()
    {
        var ma = new MetricAggregator();
        ma.Add(M1());
        ma.Add(M2());

        AssertNear(1.0 * (2 + 3) / (2 + 4 + 3 + 5), ma.Precision());
        AssertNear(1.0 * (2 + 3) / (2 + 3 + 3 + 4), ma.Recall());
        AssertNear(2 * ma.Precision() * ma.Recall() / (ma.Precision() + ma.Recall()), ma.Fscore());
        AssertNear(1.0 * (2 + 5 + 3 + 0) / (2 + 3 + 4 + 5 + 3 + 4 + 5 + 0), ma.Accuracy());
        AssertNear(0.0, ma.ExactAccuracy());
        Assert.Equal(2, ma.Size);

        AssertNear(0.5 * (2.0 / (2 + 4) + 3.0 / (3 + 5)), ma.MicroPrecision());
        AssertNear(0.5 * (2.0 / (2 + 3) + 3.0 / (3 + 4)), ma.MicroRecall());
        float p1 = (float)(2.0 / (2 + 4));
        float r1 = (float)(2.0 / (2 + 3));
        float p2 = (float)(3.0 / (3 + 4));
        float r2 = (float)(3.0 / (3 + 5));
        AssertNear(0.5 * 2 * p1 * r1 / (p1 + r1) + 0.5 * 2 * p2 * r2 / (p2 + r2), ma.MicroFscore());
        AssertNear(0.5 * (2 + 5) / (2 + 3 + 4 + 5) + 0.5 * (3 + 0) / (3 + 4 + 5 + 0), ma.MicroAccuracy());
    }

    private static Metrics Expected(params (string Name, object Value)[] metrics)
    {
        var result = new Metrics();
        foreach (var (name, value) in metrics)
        {
            var m = new Metric { Name = name };
            if (value is int i) m.Int32Value = i;
            else m.FloatValue = (float)value;
            result.Metrics_.Add(m);
        }
        return result;
    }

    [Fact]
    public void SaveEmpty()
    {
        var ma = new MetricAggregator();

        var metrics = new Metrics();
        ma.Save("train", metrics);

        Assert.Equal(
            Expected(
                ("train/size", 0),
                ("train/exact", 0),
                ("train/true_positive", 0),
                ("train/false_negative", 0),
                ("train/false_positive", 0),
                ("train/true_negative", 0),
                ("train/precision", 0f),
                ("train/recall", 0f),
                ("train/fscore", 0f),
                ("train/accuracy", 0f),
                ("train/exact_accuracy", 0f),
                ("train/micro_precision", 0f),
                ("train/micro_recall", 0f),
                ("train/micro_fscore", 0f),
                ("train/micro_accuracy", 0f)),
            metrics);
    }

    [Fact]
    public void SaveSingle()
    {
        var ma = new MetricAggregator();
        ma.Add(M1());

        var metrics = new Metrics();
        ma.Save("train", metrics);

        Assert.Equal(
            Expected(
                ("train/size", 1),
                ("train/exact", 0),
                ("train/true_positive", 2),
                ("train/false_negative", 3),
                ("train/false_positive", 4),
                ("train/true_negative", 5),
                ("train/precision", 0.33333334f),
                ("train/recall", 0.4f),
                ("train/fscore", 0.36363637f),
                ("train/accuracy", 0.5f),
                ("train/exact_accuracy", 0f),
                ("train/micro_precision", 0.33333334f),
                ("train/micro_recall", 0.4f),
                ("train/micro_fscore", 0.36363637f),
                ("train/micro_accuracy", 0.5f)),
            metrics);
    }

    [Fact]
    public void SaveMulti()
    {
        var ma = new MetricAggregator();
        ma.Add(M1());
        ma.Add(M2());

        var metrics = new Metrics();
        ma.Save("train", metrics);

        Assert.Equal(
            Expected(
                ("train/size", 2),
                ("train/exact", 0),
                ("train/true_positive", 5),
                ("train/false_negative", 7),
                ("train/false_positive", 9),
                ("train/true_negative", 5),
                ("train/precision", 0.35714287f),
                ("train/recall", 0.41666666f),
                ("train/fscore", 0.38461536f),
                ("train/accuracy", 0.3846154f),
                ("train/exact_accuracy", 0f),
                ("train/micro_precision", 0.3541667f),
                ("train/micro_recall", 0.41428572f),
                ("train/micro_fscore", 0.38181818f),
                ("train/micro_accuracy", 0.375f)),
            metrics);
    }
}
