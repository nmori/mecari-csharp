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

// C# port of subako_nlp/structured_perceptron/trainer/online_trainer.h/.cc.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.StructuredPerceptron.Trainer;

// Simple online training module based.
// We can perform any online-training including binary-classification,
// multi-class classification, reranking, and structured learning.
public class OnlineTrainer
{
    private readonly List<InstanceInterface> _trainInstances = [];
    private readonly List<InstanceInterface> _testInstances = [];

    // Adds a new instance. Ownership has moved to this instance.
    // Training is performed with the return value of `InstanceInterface.Decode`
    // method.
    public void Add(InstanceInterface instance) => _trainInstances.Add(instance);

    // Adds a new test instance.
    public void AddTest(InstanceInterface instance) => _testInstances.Add(instance);

    public void Reserve(int size) => _trainInstances.Capacity = Math.Max(_trainInstances.Capacity, size);

    public void ReserveTest(int size) => _testInstances.Capacity = Math.Max(_testInstances.Capacity, size);

    public void Resize(int size) => ResizeList(_trainInstances, size);

    public void ResizeTest(int size) => ResizeList(_testInstances, size);

    private static void ResizeList(List<InstanceInterface> list, int size)
    {
        if (size < list.Count) list.RemoveRange(size, list.Count - size);
        while (list.Count < size) list.Add(null!);
    }

    // Sets the training instance at `index`. Used when populating instances
    // concurrently after calling `Resize`.
    public void Set(int index, InstanceInterface instance) => _trainInstances[index] = instance;

    // Sets the test instance at `index`. Used when populating instances
    // concurrently after calling `ResizeTest`.
    public void SetTest(int index, InstanceInterface instance) => _testInstances[index] = instance;

    // Returns the size of training data.
    public int Size => _trainInstances.Count;

    // Returns the size of test data.
    public int TestSize => _testInstances.Count;

    // Returns the training instances.
    public IReadOnlyList<InstanceInterface> X => _trainInstances;

    // Returns the test instances.
    public IReadOnlyList<InstanceInterface> XTest => _testInstances;

    // We use this instead of a library shuffle because the output must not be
    // implementation-defined (matches the C++ Shuffle with
    // absl::uniform_int_distribution).
    private static void Shuffle(List<int> v, Mt19937_64 rnd)
    {
        int size = v.Count;
        for (int i = 1; i < size; ++i)
        {
            int j = StdRandom.AbslUniformInt(0, i, rnd);
            (v[i], v[j]) = (v[j], v[i]);
        }
    }

    private void DecodeTestInstances(DenseFloatFeatureVector weights, MetricAggregator testMetricAggregator)
    {
        var mutex = new Lock();
        Parallel.ForEach(_testInstances, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            testInstance =>
            {
                InstanceInterface.Result result = testInstance.Decode(weights);
                lock (mutex)
                {
                    testMetricAggregator.Add(result.Cmatrix);
                }
            });
    }

    // Performs training with `weights`.
    // You can pass pre-trained non-zero `weights`.
    // Returns the best test accuracy (C++ `best_accuracy`).
    //
    // `seed`: when null, the training instances are not shuffled.
    public float Train(OptimizerInterface optimizer, DenseFloatFeatureVector weights,
        ulong? seed = Mt19937_64.DefaultSeed)
    {
        Status.RetCheck(_trainInstances.Count != 0, null, "!train_instances_.empty()");
        Status.RetCheck(weights != null, null, "weights");

        Console.Error.WriteLine($"Number of sentences:  {_trainInstances.Count}");
        Console.Error.WriteLine($"Initial weights size: {weights.Count}");
        Console.Error.WriteLine(optimizer.ToString());

        foreach (InstanceInterface inst in _trainInstances) inst.Init();
        foreach (InstanceInterface inst in _testInstances) inst.Init();

        // Maximum number of epochs.
        const int kMaxEpoch = 100;

        // Maximum number of consecutive epochs with decreasing accuracy or very small
        // increases of accuracy.
        const int kBestTolerantEpoch = 8;

        var trainMetricAggregator = new MetricAggregator();
        var testMetricAggregator = new MetricAggregator();

        // Before the first optimization pass, compute baseline test accuracy.
        DecodeTestInstances(weights, testMetricAggregator);
        Console.Error.WriteLine(
            $"epoch=INIT Test(acc={AbslFormat.SixDigits(testMetricAggregator.Accuracy())} " +
            $"F1={AbslFormat.SixDigits(testMetricAggregator.Fscore())}) " +
            $"non_zero={AbslFormat.SixDigits(1.0 * weights.NonZeroSize() / weights.Count)}");

        float maxTestAccuracy = testMetricAggregator.Accuracy();
        int converge = 0;  // Epochs in a row without improvement (see below)
        int bestEpoch = 0;
        DenseFloatFeatureVector bestWeights = weights.Clone();

        var instanceIndex = new List<int>(_trainInstances.Count);
        for (int i = 0; i < _trainInstances.Count; ++i) instanceIndex.Add(i);

        // We use a fixed random seed for reproducibility.
        // Models trained from the same data and with the same hyperparameters
        // will be identical.
        ulong seedValue = seed ?? Mt19937_64.DefaultSeed;
        var randGen = new Mt19937_64(seedValue);
        for (int epoch = 0; epoch < kMaxEpoch; ++epoch)
        {
            float sumLoss = 0.0f;
            trainMetricAggregator.Clear();
            testMetricAggregator.Clear();
            if (seed.HasValue)
            {
                Shuffle(instanceIndex, randGen);
            }

            // Starts one epoch.
            for (int i = 0; i < instanceIndex.Count; ++i)
            {
                InstanceInterface.Result result = _trainInstances[instanceIndex[i]].Decode(weights);
                Status.RetCheck(result.Loss >= 0.0, $"({result.Loss} vs. 0)", "result.loss >= 0.0");

                trainMetricAggregator.Add(result.Cmatrix);

                // If the decoder's result is equal to the oracle result, do nothing.
                if (result.Loss == 0.0)
                {
                    continue;
                }

                optimizer.Optimize(_trainInstances, result, weights, ref sumLoss);
            }

            // Compute test set accuracy.
            DecodeTestInstances(weights, testMetricAggregator);

            // End epoch.

            float trainExactAcc = trainMetricAggregator.ExactAccuracy();
            float testExactAcc = testMetricAggregator.ExactAccuracy();
            Console.Error.WriteLine(
                $"epoch={epoch} avg_loss={AbslFormat.SixDigits(sumLoss / _trainInstances.Count)}" +
                $" Train(acc={AbslFormat.SixDigits(trainMetricAggregator.Accuracy())}" +
                $" F1={AbslFormat.SixDigits(trainMetricAggregator.Fscore())}" +
                $" exact={AbslFormat.SixDigits(trainExactAcc)}" +
                $") Test(acc={AbslFormat.SixDigits(testMetricAggregator.Accuracy())}" +
                $" F1={AbslFormat.SixDigits(testMetricAggregator.Fscore())}" +
                $" exact={AbslFormat.SixDigits(testExactAcc)}) non_zero=" +
                AbslFormat.SixDigits(1.0 * weights.NonZeroSize() / weights.Count));

            // Stop the iteration if test accuracy decreases (or doesn't increase).
            if (testMetricAggregator.Accuracy() <= maxTestAccuracy)
            {
                ++converge;
                if (converge == kBestTolerantEpoch) break;
            }
            else
            {
                converge = 0;
            }

            if (epoch == 0 || maxTestAccuracy < testMetricAggregator.Accuracy())
            {
                bestWeights = weights.Clone();
                bestEpoch = epoch;
                maxTestAccuracy = testMetricAggregator.Accuracy();
                Console.Error.WriteLine($"Updating best weights: Test accuracy={AbslFormat.SixDigits(maxTestAccuracy)}" +
                                        $" exact={AbslFormat.SixDigits(testExactAcc)}");
            }

            // If the loss reached zero, further iterations will not change the weights.
            if (sumLoss == 0) break;
        }

        if (bestEpoch + 1 != kMaxEpoch) weights.MoveFrom(bestWeights);
        return maxTestAccuracy;
    }
}
