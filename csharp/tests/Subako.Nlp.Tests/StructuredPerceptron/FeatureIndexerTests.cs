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

// C# port of subako_nlp/structured_perceptron/feature_indexer_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Farmhash;
using Mecari.Deps.XxHash;
using Subako.Nlp.StructuredPerceptron;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;
using FeatureWeightsFloats = global::subako_nlp.FeatureWeightsFloats;

namespace Subako.Nlp.Tests.StructuredPerceptron;

public class FeatureIndexerTest
{
    private static void MakeTestFeatureIndexer(SortedDictionary<string, float> expected,
        MutableFeatureIndexer featureIndexer)
    {
        var w = featureIndexer.MutableWeightVector;
        for (int i = 0; i < 500; ++i)
        {
            string key = "key" + (i % 500);
            float v = i % 100;
            int id = (int)featureIndexer.Id(Encoding.UTF8.GetBytes(key));
            Assert.NotEqual(-1, id);
            expected[key] = v;
            w[id] = v;
        }
    }

    [Fact]
    public void BasicTest()
    {
        var fbb = new FlatBufferBuilder(1024);
        FeatureIndexerData fiData;
        var expected = new SortedDictionary<string, float>(StringComparer.Ordinal);

        {
            var featureIndexer = new MutableFeatureIndexer(FeatureIndexerHashFunction.XXHASH32);
            featureIndexer.CheckStatus();
            Assert.Equal(0, featureIndexer.Size);
            Assert.True(featureIndexer.MutableWeightVector.IsEmpty);
            MakeTestFeatureIndexer(expected, featureIndexer);
            Assert.Equal(500, featureIndexer.Size);
            var dataOffset = featureIndexer.Save(fbb);
            fiData = FbsTestUtil.FinishAndGetRoot(fbb, dataOffset);
        }

        {
            // feature_indexer_proto must be passed for immutable mode.
            var fi = FeatureIndexer.New(null);
            Assert.False(fi.IsOk);
        }

        // Immutable mode.
        {
            var immutableFeatureIndexer = FeatureIndexer.New(fiData);
            immutableFeatureIndexer.CheckStatus();
            // feature with zero weight are ignored.
            Assert.Equal(500 - 5, immutableFeatureIndexer.Size);
            foreach (var (key, expectedWeight) in expected)
            {
                uint id = immutableFeatureIndexer.Id(Encoding.UTF8.GetBytes(key));
                if (id == IndexedFloatFeature.InvalidIndex)
                {
                    Assert.Equal(0.0f, expectedWeight);
                }
                else
                {
                    Assert.Equal(expectedWeight, immutableFeatureIndexer.GetWeight(id));
                }
            }
        }

        // Mutable mode.
        {
            var mutableFeatureIndexer = new MutableFeatureIndexer(fiData);
            mutableFeatureIndexer.CheckStatus();
            Assert.Equal(500 - 5, mutableFeatureIndexer.Size);
            var w = mutableFeatureIndexer.MutableWeightVector;
            foreach (var it in expected)
            {
                uint id = mutableFeatureIndexer.Id(Encoding.UTF8.GetBytes(it.Key));
                Assert.NotEqual(IndexedFloatFeature.InvalidIndex, id);
                Assert.Equal(it.Value, w[id]);
            }
            Assert.Equal(500, mutableFeatureIndexer.Size);
        }
    }

    [Fact]
    public void Invalid_NumKeysNeqNumWeights()
    {
        var fbb = new FlatBufferBuilder(1024);
        var fbKeys = FeatureIndexerBuild.BuildFeatureKeysData([1, 2], fbb);
        var fbWeights = FeatureWeightsFloats.CreateFeatureWeightsFloats(
            fbb, FeatureWeightsFloats.CreateWeightsVectorBlock(fbb, [1.0f]));
        var dataOffset = FeatureIndexerData.CreateFeatureIndexerData(
            fbb, fbKeys, FeatureWeightsData.FeatureWeightsFloats, fbWeights.Value,
            FeatureIndexerHashFunction.XXHASH32);
        var featureIndexer = FeatureIndexer.New(FbsTestUtil.GetTemporaryPointer(fbb, dataOffset));
        Assert.False(featureIndexer.IsOk);
    }
}

// Not in C++: lookups and dot products on the hot path do not allocate.
public class FeatureIndexerAllocationTest
{
    [Fact]
    public void LookupAndDotDoNotAllocate()
    {
        var mutable = new MutableFeatureIndexer(FeatureIndexerHashFunction.FARMHASH32);
        for (int i = 0; i < 1000; ++i) mutable.MutableWeightVector[(int)mutable.Id(Encoding.UTF8.GetBytes("k" + i))] = i + 1;
        var fbb = new FlatBufferBuilder(1024);
        var fi = FeatureIndexer.New(FbsTestUtil.FinishAndGetRoot(fbb, mutable.Save(fbb)));
        fi.CheckStatus();

        byte[] key = Encoding.UTF8.GetBytes("k123");
        var fv = new SparseIndexedFloatFeatureVector { { fi.Id(key), 1.0f }, { fi.Id("k7"u8), 2.0f } };
        float dot = 0;
        uint id = 0;
        var mixer = new Fingerprint32Mixer(FeatureIndexerHashFunction.XXHASH3_32);
        // Warm up.
        for (int i = 0; i < 10; ++i)
        {
            id += fi.Id(key);
            dot += fi.Dot(fv);
            mixer.Add(id);
            id += mixer.Value();
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; ++i)
        {
            id += fi.Id(key);
            id += fi.IdFromFingerprint((uint)i);
            dot += fi.Dot(fv);
            dot += fi.GetWeight((uint)(i % fi.Size));
            mixer.Add(id);
            id += mixer.Value();
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(dot != 0 || id != 0);
    }
}

public class FeatureIndexersArrayTest
{
    [Fact]
    public void Basic()
    {
        var fbb = new FlatBufferBuilder(1024);
        var fbKeys1 = FeatureIndexerBuild.BuildFeatureKeysData([1, 2], fbb);
        var fbWeights1 = FeatureWeightsFloats.CreateFeatureWeightsFloats(
            fbb, FeatureWeightsFloats.CreateWeightsVectorBlock(fbb, [1.0f, 2.0f]));

        var fbKeys2 = FeatureIndexerBuild.BuildFeatureKeysData([3, 4], fbb);
        var fbWeights2 = FeatureWeightsFloats.CreateFeatureWeightsFloats(
            fbb, FeatureWeightsFloats.CreateWeightsVectorBlock(fbb, [3.0f, 4.0f]));

        FeatureIndexerData[] data =
        [
            FbsTestUtil.GetTemporaryPointer(fbb, FeatureIndexerData.CreateFeatureIndexerData(
                fbb, fbKeys1, FeatureWeightsData.FeatureWeightsFloats, fbWeights1.Value,
                FeatureIndexerHashFunction.XXHASH32)),
            FbsTestUtil.GetTemporaryPointer(fbb, FeatureIndexerData.CreateFeatureIndexerData(
                fbb, fbKeys2, FeatureWeightsData.FeatureWeightsFloats, fbWeights2.Value,
                FeatureIndexerHashFunction.XXHASH32)),
        ];

        var indexers = FeatureIndexersArray.Make(2, i => data[i]);
        Assert.NotNull(indexers);
        Assert.Equal(1.0f, indexers[0].GetWeight(0));
        Assert.Equal(2.0f, indexers[0].GetWeight(1));
        Assert.Equal(3.0f, indexers[1].GetWeight(0));
        Assert.Equal(4.0f, indexers[1].GetWeight(1));
    }
}

public class Fingerprint32MixerTest
{
    private static bool MixAndCheck(ref Fingerprint32Mixer mixer, SortedSet<uint> fingerprints,
        uint constituentFingerprint)
    {
        mixer.Add(constituentFingerprint);
        uint value = mixer.Value();
        // Multiple calls to Value() without adding fingerprints is idempotent and no
        // fingerprint is repeated.
        bool result = value == mixer.Value() && !fingerprints.Contains(value);
        fingerprints.Add(value);
        return result;
    }

    public static TheoryData<FeatureIndexerHashFunction> HashFunctions =>
    [
        FeatureIndexerHashFunction.FARMHASH32,
        FeatureIndexerHashFunction.XXHASH32,
        FeatureIndexerHashFunction.XXHASH3_32,
    ];

    [Theory]
    [MemberData(nameof(HashFunctions))]
    public void Basic(FeatureIndexerHashFunction hashFn)
    {
        // We collect all fingerprints produced by the mixer and check that different
        // sequences of constituent fingerprints yield different overall fingerprints.
        var mixer = new Fingerprint32Mixer(hashFn);
        var fingerprints = new SortedSet<uint>();

        // Fingerprint of the empty sequence.
        fingerprints.Add(mixer.Value());

        // [0, 127] added 3 times (having the same value multiple times should produce
        // different fingerprints).
        for (uint i = 0; i < 128; ++i) Assert.True(MixAndCheck(ref mixer, fingerprints, i));
        for (uint i = 0; i < 128; ++i) Assert.True(MixAndCheck(ref mixer, fingerprints, i));
        for (uint i = 0; i < 128; ++i) Assert.True(MixAndCheck(ref mixer, fingerprints, i));

        // A single bit set.
        for (int i = 0; i < 31; ++i) Assert.True(MixAndCheck(ref mixer, fingerprints, 1u << i));
        // A block of bits set.
        for (int i = 0; i < 31; ++i) Assert.True(MixAndCheck(ref mixer, fingerprints, (1u << i) - 1));

        // All fingerprints produced so far.
        var fingerprintsSoFar = new SortedSet<uint>(fingerprints);
        foreach (uint fingerprint in fingerprintsSoFar)
            Assert.True(MixAndCheck(ref mixer, fingerprints, fingerprint));
    }

    // Not in C++: the mixer hashes the little-endian bytes of its uint32
    // buffer, re-seeding with the current value when the 32-element buffer is
    // full.
    [Theory]
    [MemberData(nameof(HashFunctions))]
    public void HashesLittleEndianBuffer(FeatureIndexerHashFunction hashFn)
    {
        static uint Hash(FeatureIndexerHashFunction fn, ReadOnlySpan<byte> s) => fn switch
        {
            FeatureIndexerHashFunction.FARMHASH32 => FarmhashMk.Hash32(s),
            FeatureIndexerHashFunction.XXHASH32 => XxHashUtil.Hash32(s),
            _ => unchecked((uint)XxHashUtil.Hash3_64(s)),
        };
        static byte[] Le(IEnumerable<uint> values) =>
            values.SelectMany(v => new[] { (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24) }).ToArray();

        var mixer = new Fingerprint32Mixer(hashFn);
        Assert.Equal(Hash(hashFn, []), mixer.Value());
        var buffer = new List<uint>();
        for (uint i = 0; i < 100; ++i)
        {
            uint v = i * 2654435761u;
            if (buffer.Count == 32)
            {
                uint mixed = Hash(hashFn, Le(buffer));
                buffer.Clear();
                buffer.Add(mixed);
            }
            buffer.Add(v);
            mixer.Add(v);
            Assert.Equal(Hash(hashFn, Le(buffer)), mixer.Value());
        }
        Assert.Equal(Hash(hashFn, "abc"u8), BaseFeatureIndexer.Fingerprint(hashFn, "abc"u8));
    }
}
