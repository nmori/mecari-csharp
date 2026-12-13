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

// C# port of subako_nlp/structured_perceptron/feature_test.cc.

using System.Text;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Subako.Nlp.Tests.StructuredPerceptron;

// std::uniform_int_distribution<int>(1, 1000) over std::mt19937 (the exact
// values are irrelevant for these tests).
internal sealed class TestUniformInt(int lo, int hi)
{
    public int Next(Mt19937 rnd) => lo + (int)(rnd.Next() % (uint)(hi - lo + 1));
}

public class FeatureVectorTest
{
    [Fact]
    public void SerializeTest()
    {
        var fvec = new SparseIndexedFloatFeatureVector();

        Assert.Equal("", fvec.ToString());
        Assert.True(fvec.ParseFromString(""));
        Assert.Equal("", fvec.ToString());

        Assert.True(fvec.ParseFromString("0:1 1:1 2:1"));
        Assert.False(fvec.ParseFromString("0:1 -1:1 2:1"));
        Assert.False(fvec.ParseFromString("0:1 1 2"));

        var rnd = new Mt19937();
        var dist = new TestUniformInt(1, 1000);

        for (int n = 0; n < 100; ++n)
        {
            int size = dist.Next(rnd);
            var line = new StringBuilder();
            for (int i = 0; i < size; ++i)
            {
                if (i > 0) line.Append(' ');
                line.Append(dist.Next(rnd)).Append(':').Append(dist.Next(rnd) % 3 + 1);
            }
            Assert.True(fvec.ParseFromString(line.ToString()));
            Assert.Equal(line.ToString(), fvec.ToString());
        }
    }

    [Fact]
    public void OperatorTest()
    {
        var fvec = new SparseIndexedFloatFeatureVector();

        fvec.ParseFromString("0:1 1:1 2:1");
        fvec *= 2.0f;
        Assert.Equal("0:2 1:2 2:2", fvec.ToString());
        fvec /= 2.0f;
        Assert.Equal("0:1 1:1 2:1", fvec.ToString());
        fvec += 3.0f;
        Assert.Equal("0:4 1:4 2:4", fvec.ToString());
        fvec -= 2.0f;
        Assert.Equal("0:2 1:2 2:2", fvec.ToString());
        fvec = -fvec;
        Assert.Equal("0:-2 1:-2 2:-2", fvec.ToString());
        fvec = -fvec / 2;
        Assert.Equal("0:1 1:1 2:1", fvec.ToString());

        SparseIndexedFloatFeatureVector fvec2;
        fvec2 = fvec * 2;
        Assert.Equal("0:2 1:2 2:2", fvec2.ToString());
        fvec2 = fvec / 2;
        Assert.Equal("0:0.5 1:0.5 2:0.5", fvec2.ToString());
        fvec2 = fvec + 3;
        Assert.Equal("0:4 1:4 2:4", fvec2.ToString());
        fvec2 = fvec - 2;
        Assert.Equal("0:-1 1:-1 2:-1", fvec2.ToString());
    }

    [Fact]
    public void AddTest()
    {
        var fvec1 = new SparseIndexedFloatFeatureVector();
        var fvec2 = new SparseIndexedFloatFeatureVector();

        Assert.True(fvec1.ParseFromString("0:1 1:2 2:3"));
        Assert.True(fvec2.ParseFromString("0:1 1:2 2:3"));

        fvec1 += fvec2;
        Assert.Equal("0:1 1:2 2:3 0:1 1:2 2:3", fvec1.ToString());

        fvec1 -= fvec2;
        Assert.Equal("0:1 1:2 2:3 0:1 1:2 2:3 " +
                     "0:-1 1:-2 2:-3", fvec1.ToString());
    }

    [Fact]
    public void SortTest()
    {
        var fvec = new SparseIndexedFloatFeatureVector();
        Assert.True(fvec.ParseFromString("2:3 0:1 1:2"));
        fvec.Sort();
        Assert.Equal("0:1 1:2 2:3", fvec.ToString());
    }

    [Fact]
    public void SortTest2()
    {
        var fvec = new SparseIndexedFloatFeatureVector();
        Assert.True(fvec.ParseFromString("0:1 1:2 2:3 0:1 1:2 2:3"));
        fvec.Sort();
        Assert.Equal("0:1 0:1 1:2 1:2 2:3 2:3", fvec.ToString());
    }

    [Fact]
    public void AddAndCompressTest()
    {
        var fvec1 = new SparseIndexedFloatFeatureVector();
        var fvec2 = new SparseIndexedFloatFeatureVector();

        Assert.True(fvec1.ParseFromString("0:1 1:2 2:3"));
        Assert.True(fvec2.ParseFromString("0:1 1:2 2:3"));

        SparseIndexedFloatFeatureVector fvec3 = fvec1 + fvec2;
        fvec3.Compress();
        Assert.Equal("0:2 1:4 2:6", fvec3.ToString());

        SparseIndexedFloatFeatureVector fvec4 = fvec1 - fvec2;
        fvec4.Compress();
        Assert.Equal("", fvec4.ToString());

        SparseIndexedFloatFeatureVector fvec5 = fvec3 - fvec2;
        fvec5.Compress();
        Assert.Equal("0:1 1:2 2:3", fvec5.ToString());
    }

    [Fact]
    public void DotTest()
    {
        var fvec = new SparseIndexedFloatFeatureVector();

        fvec.ParseFromString("0:1 1:4 2:5");
        Assert.Equal(42, fvec * fvec);

        var fvec2 = new SparseIndexedFloatFeatureVector();
        fvec2.ParseFromString("0:1 1:1 2:1");
        Assert.Equal(10, fvec * fvec2);

        fvec2.ParseFromString("10:1 11:1 12:1");
        Assert.Equal(0, fvec * fvec2);

        fvec2.ParseFromString("10:1 1:1 2:2");
        Assert.Equal(14, fvec * fvec2);
    }
}

public class WeightTest
{
    [Fact]
    public void SerializeTest()
    {
        var wvec = new DenseFloatFeatureVector();

        Assert.Equal("", wvec.ToString());
        Assert.True(wvec.ParseFromString(""));
        Assert.Equal("", wvec.ToString());
        Assert.True(wvec.ParseFromString("1 1 1"));

        var rnd = new Mt19937();
        var dist = new TestUniformInt(1, 1000);

        for (int n = 0; n < 100; ++n)
        {
            int size = dist.Next(rnd);
            var line = new StringBuilder();
            for (int i = 0; i < size; ++i)
            {
                if (i > 0) line.Append(' ');
                line.Append(dist.Next(rnd) % 3 + 1);
            }
            Assert.True(wvec.ParseFromString(line.ToString()));
            Assert.Equal(line.ToString(), wvec.ToString());
        }
    }

    [Fact]
    public void OperatorTest()
    {
        var wvec = new DenseFloatFeatureVector();

        wvec.ParseFromString("1 2 3");
        wvec *= 2.0f;
        Assert.Equal("2 4 6", wvec.ToString());

        wvec /= 2.0f;
        Assert.Equal("1 2 3", wvec.ToString());
        wvec += 3.0f;
        Assert.Equal("4 5 6", wvec.ToString());
        wvec -= 2.0f;
        Assert.Equal("2 3 4", wvec.ToString());
        wvec = -wvec;
        Assert.Equal("-2 -3 -4", wvec.ToString());

        var fvec = new SparseIndexedFloatFeatureVector();
        fvec.ParseFromString("0:4 1:5 2:6");
        wvec.ParseFromString("0 1 2");
        wvec += fvec;
        Assert.Equal("4 6 8", wvec.ToString());

        Assert.True(fvec.ParseFromString("3:1"));
        wvec += fvec;
        Assert.Equal("4 6 8 1", wvec.ToString());

        Assert.True(fvec.ParseFromString("1:5 2:3"));
        wvec -= fvec;
        Assert.Equal("4 1 5 1", wvec.ToString());
    }

    [Fact]
    public void NonZeroTest()
    {
        var wvec = new DenseFloatFeatureVector();

        wvec.ParseFromString("1 2 3");
        Assert.Equal(3, wvec.NonZeroSize());

        wvec.ParseFromString("1 2 0");
        Assert.Equal(2, wvec.NonZeroSize());

        wvec.ParseFromString("0 0 0");
        Assert.Equal(0, wvec.NonZeroSize());
    }

    [Fact]
    public void DotTest()
    {
        var wvec = new DenseFloatFeatureVector();

        var fvec = new SparseIndexedFloatFeatureVector();
        fvec.ParseFromString("0:4 1:5 2:6");
        wvec.ParseFromString("1 2 3");
        Assert.Equal(32, wvec * fvec, 0.001);
        Assert.Equal(32, fvec * wvec, 0.001);
        Assert.Equal(32, FeatureOps.Dot(wvec.AsSpan(), fvec.AsSpan()), 0.001);
        Assert.Equal(32, FeatureOps.Dot(wvec.AsSpan(), fvec.AsSpan()), 0.001);

        fvec.ParseFromString("0:4");
        wvec.ParseFromString("1 2 3");
        Assert.Equal(4, wvec * fvec, 0.001);
        Assert.Equal(4, fvec * wvec, 0.001);
        Assert.Equal(4, FeatureOps.Dot(wvec.AsSpan(), fvec.AsSpan()), 0.001);
        Assert.Equal(4, FeatureOps.Dot(wvec.AsSpan(), fvec.AsSpan()), 0.001);
    }
}
