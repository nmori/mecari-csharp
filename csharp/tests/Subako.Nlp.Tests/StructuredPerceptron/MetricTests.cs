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

// C# port of subako_nlp/structured_perceptron/metric_test.cc.

using Subako.Nlp.StructuredPerceptron;
using SubakoNlp.Evaluation;
using static Subako.Nlp.StructuredPerceptron.MetricUtil;

namespace Subako.Nlp.Tests.StructuredPerceptron;

public class MetricTest
{
    [Fact]
    public void MetricCompareTest()
    {
        Metric a = new(), b = new(), c = new();
        a.FloatValue = 1.0f;
        b.FloatValue = 1.0f;
        c.FloatValue = 2.0f;

        Assert.True(Equal(a, b));
        Assert.False(NotEqual(a, b));
        Assert.False(Greater(a, b));
        Assert.False(Less(a, b));
        Assert.True(GreaterOrEqual(a, b));
        Assert.True(LessOrEqual(a, b));

        Assert.False(Equal(a, c));
        Assert.True(NotEqual(a, c));
        Assert.False(Greater(a, c));
        Assert.True(Less(a, c));
        Assert.False(GreaterOrEqual(a, c));
        Assert.True(LessOrEqual(a, c));

        a.LossMetric = true;
        b.LossMetric = true;
        c.LossMetric = true;

        Assert.True(Equal(a, b));
        Assert.False(NotEqual(a, b));
        Assert.False(Greater(a, b));
        Assert.False(Less(a, b));
        Assert.True(GreaterOrEqual(a, b));
        Assert.True(LessOrEqual(a, b));

        Assert.False(Equal(a, c));
        Assert.True(NotEqual(a, c));
        Assert.True(Greater(a, c));
        Assert.False(Less(a, c));
        Assert.True(GreaterOrEqual(a, c));
        Assert.False(LessOrEqual(a, c));
    }

    [Fact]
    public void AddMetric()
    {
        var expected = new Metrics();
        expected.Metrics_.Add(new Metric { Name = "dev/f1", FloatValue = 0.5f });

        var metrics = new Metrics();
        MetricUtil.AddMetric("dev/f1", 0.5f, metrics);

        Assert.Equal(expected, metrics);
    }

    [Fact]
    public void GetMetricWithNameTest()
    {
        var metrics = new Metrics();

        metrics.Metrics_.Add(new Metric { Name = "foo" });
        var expected = new Metric { Name = "dev/f1", FloatValue = 0.5f };
        metrics.Metrics_.Add(expected);
        metrics.Metrics_.Add(new Metric { Name = "bar" });

        var result = GetMetricWithName(metrics, "dev/f1");
        Assert.Equal(expected, result);
    }

    [Fact]
    public void MetricsCatTest()
    {
        Metrics m1 = new(), m2 = new();
        MetricUtil.AddMetric("foo", 0.5f, m1);
        MetricUtil.AddMetric("bar", 1.0f, m1);
        MetricUtil.AddMetric("buz", 2.0f, m2);

        var merged = MetricsCat([m1, m2]);
        Assert.Equal(3, merged.Metrics_.Count);
        Assert.Equal("foo", merged.Metrics_[0].Name);
        Assert.Equal("bar", merged.Metrics_[1].Name);
        Assert.Equal("buz", merged.Metrics_[2].Name);

        Assert.Equal(0.5f, merged.Metrics_[0].FloatValue);
        Assert.Equal(1.0f, merged.Metrics_[1].FloatValue);
        Assert.Equal(2.0f, merged.Metrics_[2].FloatValue);
    }
}
