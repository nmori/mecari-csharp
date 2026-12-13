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

// C# port of subako_nlp/structured_perceptron/trainer/online_trainer_test.cc.

using System.Runtime.CompilerServices;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using SubakoNlp;

namespace Subako.Nlp.Tests.StructuredPerceptron.Trainer;

// Decoder for binary classification.
internal sealed class TestInstance : InstanceInterface
{
    private readonly float _y;
    private readonly SparseIndexedFloatFeatureVector _x = new();
    private readonly Result _result = new();

    public TestInstance()
    {
    }

    public TestInstance(float y, ReadOnlySpan<float> x)
    {
        _y = y;
        Mecari.Deps.Abseil.Status.Check(_y == 1.0 || _y == 0.0);
        Mecari.Deps.Abseil.Status.Check(!x.IsEmpty);
        _x.Add(0, -1.0f);
        for (uint i = 0; i < x.Length; ++i) _x.Add(i + 1, -x[(int)i]);
    }

    private static float Sigmoid(float x) => 1.0f / (1.0f + MathF.Exp(-x));

    public override Result Decode(DenseFloatFeatureVector weightVector)
    {
        float p = Sigmoid(_x * weightVector);
        _result.Gradient = (p - _y) * _x;
        _result.Cmatrix.Exact = 0;
        _result.Cmatrix.TruePositive = 0;
        _result.Cmatrix.FalseNegative = 0;
        _result.Cmatrix.FalsePositive = 0;
        _result.Cmatrix.TrueNegative = 0;
        if (_y == 1.0f)
        {
            _result.Loss = -MathF.Log(p);
            if (p >= 0.5)
            {
                _result.Cmatrix.TruePositive = 1;
                _result.Cmatrix.Exact = 1;
            }
            else
            {
                _result.Cmatrix.FalseNegative = 1;
            }
        }
        else
        {
            _result.Loss = -MathF.Log(1 - p);
            if (p >= 0.5)
            {
                _result.Cmatrix.FalsePositive = 1;
            }
            else
            {
                _result.Cmatrix.TrueNegative = 1;
                _result.Cmatrix.Exact = 1;
            }
        }
        return _result.Clone();
    }
}

public class OnlineTrainerTest
{
    // Hyperparameters for the Iris-setosa classifier.
    // AROW + FOBOS:
    private const float ArowFobosR = 2.0f;
    private const float ArowFobosC = 0.1f;

    [Fact]
    public void InstanceResultTest()
    {
        var result = new InstanceInterface.Result();
        result.Loss = 1.0f;
        result.Gradient.Add(1, 1);
        result.Cmatrix.Exact = 2;

        result.Clear();
        Assert.Equal(0.0f, result.Loss);
        Assert.True(result.Gradient.IsEmpty);
        Assert.Equal(0, result.Cmatrix.Exact);
    }

    [Fact]
    public void BasicTest()
    {
        var trainer = new OnlineTrainer();
        trainer.Add(new TestInstance());
        trainer.Add(new TestInstance());
    }

    private sealed record IrisExample(float[] Xs, string Y);

    private static string TestDataPath([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "testdata", "iris.data");

    private static readonly Lazy<List<IrisExample>> Dataset = new(() =>
    {
        var result = new List<IrisExample>();
        foreach (string rawLine in File.ReadLines(TestDataPath()))
        {
            string line = rawLine.TrimEnd('\r');
            if (line.Length == 0) continue;
            string[] fields = line.Split(',');
            Assert.Equal(5, fields.Length);
            var xs = new float[4];
            for (int i = 0; i < 4; ++i)
            {
                Assert.True(float.TryParse(fields[i], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out xs[i]));
            }
            result.Add(new IrisExample(xs, fields[4]));
        }
        return result;
    });

    // Binary classifier for the Iris-setosa class, which is linearly separable
    // from the other classes.
    private static TestInstance IrisSetosaClassifierTestInstance(IrisExample example) =>
        new(example.Y == "Iris-setosa" ? 1.0f : 0, example.Xs);

    private static void IrisSetosaClassifierTestInstance(OnlineTrainer trainer)
    {
        int numInstances = 0;
        foreach (var irisExample in Dataset.Value)
        {
            var instance = IrisSetosaClassifierTestInstance(irisExample);
            if (numInstances++ % 5 == 0)
            {
                trainer.AddTest(instance);
            }
            else
            {
                trainer.Add(instance);
            }
        }
    }

    [Fact]
    public void EndToEndArowFobos()
    {
        var optimizerParams = new OptimizerParamsProto
        {
            ArowFobos = new ArowFobosOptimizerParamsProto { R = ArowFobosR, C = ArowFobosC },
        };
        var optimizer = OptimizerFromParamsUtil.OptimizerFromParams(optimizerParams);

        var trainer = new OnlineTrainer();
        IrisSetosaClassifierTestInstance(trainer);

        var wvec = new DenseFloatFeatureVector();
        float accuracy = trainer.Train(optimizer, wvec);

        Assert.Equal(5, wvec.Count);
        Console.Error.WriteLine("wvec=" + wvec.ToString() + " accuracy=" + accuracy);

        // TODO: Investigate why this fails to produce a good classifier.
        // Assert.Equal(1.0, accuracy);
        // Assert.Contains(0.0f, wvec);

        // Not in C++: training is deterministic.
        var wvec2 = new DenseFloatFeatureVector();
        var trainer2 = new OnlineTrainer();
        IrisSetosaClassifierTestInstance(trainer2);
        float accuracy2 = trainer2.Train(OptimizerFromParamsUtil.OptimizerFromParams(optimizerParams), wvec2);
        Assert.Equal(accuracy, accuracy2);
        Assert.Equal(wvec.AsSpan().ToArray(), wvec2.AsSpan().ToArray());
    }
}
