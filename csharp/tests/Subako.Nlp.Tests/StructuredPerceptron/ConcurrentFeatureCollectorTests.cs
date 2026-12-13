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

// C# port of subako_nlp/structured_perceptron/concurrent_feature_collector_test.cc.
// thread::BoundedBundle(n) is replaced by Parallel.For with
// MaxDegreeOfParallelism = n.

using Subako.Nlp.StructuredPerceptron;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;

namespace Subako.Nlp.Tests.StructuredPerceptron;

public class ConcurrentFeatureCollectorTest
{
    [Fact]
    public void BasicCollectAndConvert()
    {
        var collector = new ConcurrentFeatureCollector(FeatureIndexerHashFunction.FARMHASH32);

        // Initial collection.
        collector.IdFromFingerprint(10);
        collector.IdFromFingerprint(20);
        collector.IdFromFingerprint(10);  // duplicate in same thread

        Assert.True(collector.ApproximateSize() >= 2);

        var weights = collector.ToMutableFeatureWeights();

        Assert.Equal(2, weights.Size);
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(10));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(20));
        Assert.Equal(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(30));
    }

    [Fact]
    public void ConcurrentCollectWithBoundedBundle()
    {
        var collector = new ConcurrentFeatureCollector(FeatureIndexerHashFunction.FARMHASH32);

        const int kNumFibers = 100;
        const int kKeysPerFiber = 1000;
        // Overlapping key space to test cross-thread deduplication.
        const int kMaxKey = 5000;

        Parallel.For(0, kNumFibers, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
        {
            for (int k = 0; k < kKeysPerFiber; ++k)
            {
                uint fp = (uint)((i * 37 + k * 17) % kMaxKey);
                collector.IdFromFingerprint(fp);
            }
        });

        Assert.True(collector.ApproximateSize() >= kMaxKey);

        var weights = collector.ToMutableFeatureWeights();

        Assert.Equal(kMaxKey, weights.Size);
        for (uint fp = 0; fp < kMaxKey; ++fp)
        {
            Assert.NotEqual(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(fp));
        }

        // Not in C++: ids do not depend on thread scheduling (sorted fingerprints).
        for (uint fp = 0; fp < kMaxKey; ++fp) Assert.Equal(fp, weights.IdFromFingerprint(fp));
    }

    [Fact]
    public void MultipleCollectorsSequentialOnSameThreads()
    {
        // Test that thread-local registrations reset across multiple collector
        // instances.
        for (int iter = 0; iter < 3; ++iter)
        {
            var collector = new ConcurrentFeatureCollector(FeatureIndexerHashFunction.FARMHASH32);
            int it = iter;
            Parallel.For(0, 20, new ParallelOptions { MaxDegreeOfParallelism = 8 },
                i => collector.IdFromFingerprint((uint)(i + it * 100)));
            var weights = collector.ToMutableFeatureWeights();
            Assert.Equal(20, weights.Size);
        }
    }

    [Fact]
    public void WarmupToSecondCollector()
    {
        var c1 = new ConcurrentFeatureCollector(FeatureIndexerHashFunction.FARMHASH32);
        c1.IdFromFingerprint(1);
        c1.IdFromFingerprint(2);

        var fi = c1.ToMutableFeatureIndexer();
        Assert.Equal(2, fi.Size);

        // Construct second collector from first.
        var c2 = new ConcurrentFeatureCollector(fi);
        c2.IdFromFingerprint(1);  // already in dic
        c2.IdFromFingerprint(3);  // new

        var weights = c2.ToMutableFeatureWeights();
        Assert.Equal(3, weights.Size);
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(1));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(2));
        Assert.NotEqual(IndexedFloatFeature.InvalidIndex, weights.IdFromFingerprint(3));
    }
}
