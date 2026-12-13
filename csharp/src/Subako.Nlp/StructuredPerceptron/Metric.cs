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

// C# port of subako_nlp/structured_perceptron/metric.h/.cc
// (namespace subako_nlp::evaluation). The C++ comparison operators on the
// `Metric` proto are the static methods Equal, NotEqual, Less, Greater,
// LessOrEqual and GreaterOrEqual (operators cannot be added to the generated
// class without changing its `==` semantics).

using System.Text;
using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using SubakoNlp.Evaluation;

namespace Subako.Nlp.StructuredPerceptron;

public static class MetricUtil
{
    // Add new metric with `name` and `value` to `metrics`.
    public static void AddMetric(string name, float value, Metrics metrics)
    {
        Status.Check(metrics != null);
        AddMetric(name, value, metrics.Metrics_);
    }

    public static void AddMetric(string name, float value, RepeatedField<Metric> metrics)
    {
        Status.Check(metrics != null);
        Status.Check(name.Length != 0);
        metrics.Add(new Metric { Name = name, FloatValue = value });
    }

    // Removes the metrics with `name` in `names` from the `metrics`.
    public static void RemoveMetrics(IEnumerable<string> names, Metrics metrics)
    {
        var namesSet = new HashSet<string>(names, StringComparer.Ordinal);
        var field = metrics.Metrics_;
        for (int i = field.Count - 1; i >= 0; --i)
        {
            if (namesSet.Contains(field[i].Name)) field.RemoveAt(i);
        }
    }

    // Returns the metric with `name`.
    // Crashes (throws) if no metric is found.
    public static Metric GetMetricWithName(Metrics metrics, string name)
    {
        foreach (var metric in metrics.Metrics_)
        {
            if (metric.Name == name) return metric.Clone();
        }
        throw new InvalidOperationException("Cannot find metric with name:" + name);
    }

    // Export metrics as TSV.
    public static string MetricsToTSV(Metrics metrics)
    {
        var result = new StringBuilder();
        foreach (Metric metric in metrics.Metrics_)
        {
            result.Append(metric.Name).Append('\t').Append(MetricValueToString(metric)).Append('\n');
        }
        return result.ToString();
    }

    // Merges multiple metrics.
    public static Metrics MetricsCat(IEnumerable<Metrics> metrics)
    {
        var result = new Metrics();

        foreach (var m in metrics)
            foreach (var metric in m.Metrics_) result.Metrics_.Add(metric.Clone());

        return result;
    }

    public static double GetMetricValue(Metric metric) => metric.ValueCase switch
    {
        Metric.ValueOneofCase.FloatValue => metric.FloatValue,
        Metric.ValueOneofCase.Int32Value => metric.Int32Value,
        _ => 0,
    };

    public static string MetricValueToString(Metric metric) => metric.ValueCase switch
    {
        Metric.ValueOneofCase.FloatValue => AbslFormat.SixDigits(metric.FloatValue),
        Metric.ValueOneofCase.Int32Value => metric.Int32Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => "",
    };

    private static void CheckComparable(Metric a, Metric b)
    {
        Status.Check(a.Name == b.Name, $"({a.Name} vs. {b.Name})", "a.name() == b.name()");
        Status.Check(a.LossMetric == b.LossMetric, null, "a.loss_metric() == b.loss_metric()");
    }

    // Comparators for Metric.
    // When `loss_metric` is true, flip the inequality.
    public static bool Equal(Metric a, Metric b)
    {
        CheckComparable(a, b);
        return GetMetricValue(a) == GetMetricValue(b);
    }

    public static bool Less(Metric a, Metric b)
    {
        CheckComparable(a, b);
        return a.LossMetric ? GetMetricValue(a) > GetMetricValue(b) : GetMetricValue(a) < GetMetricValue(b);
    }

    public static bool Greater(Metric a, Metric b)
    {
        CheckComparable(a, b);
        return a.LossMetric ? GetMetricValue(a) < GetMetricValue(b) : GetMetricValue(a) > GetMetricValue(b);
    }

    public static bool NotEqual(Metric a, Metric b) => !Equal(a, b);

    public static bool LessOrEqual(Metric a, Metric b) => !Greater(a, b);

    public static bool GreaterOrEqual(Metric a, Metric b) => !Less(a, b);
}
