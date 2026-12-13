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


// C# port of mecari/pitch_accent/accent_label_test.cc.

using System.Runtime.CompilerServices;
using Mecari.PitchAccent;
using Subako.Nlp.Mallocator;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari.Tests.PitchAccent;

public class AccentLabelTest
{
    private static void InitFeatureVectors(int numMoras, MAllocatorOf<IndexedFloatFeature> allocator,
                                           AccentLabel accentLabel)
    {
        List<ArraySegment<IndexedFloatFeature>> featureVectors = accentLabel.MutableFeatureVectors;
        int size = 2 * (numMoras + 1);
        featureVectors.Clear();
        for (int i = 0; i < size; ++i) featureVectors.Add(default);
        for (int i = 0; i < featureVectors.Count; ++i)
        {
            ArraySegment<IndexedFloatFeature> f = allocator.New(1);
            f[0] = new IndexedFloatFeature((uint)i, 1.0f);
            featureVectors[i] = f;
        }
    }

    [Fact]
    public void BasicTest()
    {
        var l = new AccentLabel();

        for (int i = 0; i < 100; ++i)
        {
            Assert.Equal(i / 2, AccentLabel.DecodeType((byte)i));
            Assert.Equal(i % 2 == 1, AccentLabel.DecodeBeginGroup((byte)i));
        }

        Assert.False(l.HasPredictedAccent);
        Assert.False(l.HasOracleAccent);
        Assert.True(l.PredictedFeatureVector().Count == 0);

        l.SetOracleAccent(true, 1);
        Assert.True(l.HasOracleAccent);
        Assert.Equal(1, l.OracleType);
        Assert.True(l.OracleBeginGroup);
        Assert.Equal(new JapaneseAccentLabel(PhraseStart: true, Type: 1), l.GetAccent());

        var allocator = new MAllocatorOf<IndexedFloatFeature>(chunkSize: 64);
        InitFeatureVectors(numMoras: 2, allocator, l);

        Assert.Equal(6, l.FeatureVectorsSize);

        var fi = new MutableFeatureIndexer(global::subako_nlp.FeatureIndexerHashFunction.XXHASH32);
        fi.MutableWeightVector.ParseFromString("0.0 1.0 2.0 0.1 0.5 0.05");

        Assert.True(l.PredictedFeatureVector().Count == 0);

        l.PopulatePredictedAccent(fi);

        Assert.Equal(2.0f, l.Score);
        Assert.True(l.HasPredictedAccent);
        Assert.False(l.PredictedBeginGroup);  // 2 % 2 == 0
        Assert.Equal(1, l.PredictedType);     // 2 / 2 = 1
        Assert.Equal(new JapaneseAccentLabel(PhraseStart: false, Type: 1), l.GetAccent());

        Assert.Equal(l.FeatureVector(3), l.OracleFeatureVector());
        Assert.Equal(l.FeatureVector(2), l.PredictedFeatureVector());

        l.ClearOracleType();
        Assert.Equal(l.FeatureVector(2), l.OracleFeatureVector());

        l.ClearPredictedType();
        Assert.True(l.PredictedFeatureVector().Count == 0);
    }

    [Fact]
    public void SizeTest()
    {
        // C++ checks sizeof(AccentLabel) <= 40 and
        // sizeof(SubNodeLinearAccentLabelDebug) <= 24. C# reference types have
        // no comparable size; check that the node-embedded handle stays small.
        Assert.True(Unsafe.SizeOf<JapaneseSubNodeAccentLabelData>() <= 8);
        Assert.Equal(2, Unsafe.SizeOf<JapaneseAccentLabel>());
    }

    [Fact]
    public void DebugFieldsTest()
    {
        var l = new AccentLabel();
        Assert.False(l.HasDebug);
        Assert.Null(l.Debug);
        Assert.Null(l.MutableDebug);
        Assert.Empty(l.DebugFeatureVectors);

        // Explicit allocation.
        SubNodeLinearAccentLabelDebug debug = l.AllocateDebug();
        Assert.NotNull(debug);
        Assert.True(l.HasDebug);
        Assert.Same(debug, l.Debug);
        Assert.Same(debug, l.MutableDebug);

        debug.DebugFeatureVectors.Add([]);
        debug.DebugFeatureVectors.Add([]);
        debug.DebugFeatureVectors[0].Add(new DebugFeature
        {
            Key = "f0"u8.ToArray(), Value = 1.0f, Index = 0, Score = 0.1f, Fingerprint = 0,
        });
        Assert.Equal(2, l.DebugFeatureVectors.Count);
        Assert.Single(l.DebugFeatureVectors[0]);

        // Test copy preserves debug.
        var copy = new AccentLabel(l);
        Assert.True(copy.HasDebug);
        Assert.NotSame(l.Debug, copy.Debug);
        Assert.Equal(2, copy.DebugFeatureVectors.Count);
        Assert.Single(copy.DebugFeatureVectors[0]);

        // Test Clear deallocates debug.
        l.Clear();
        Assert.False(l.HasDebug);
        Assert.Null(l.Debug);
    }

    [Fact]
    public void AllowedSentinelSpanTest()
    {
        var l = new AccentLabel();
        List<ArraySegment<IndexedFloatFeature>> fvs = l.MutableFeatureVectors;
        fvs.Add(AccentLabelSentinels.AllowedSentinelSpan());
        fvs.Add(default);

        Assert.True(l.IsAllowed(0));
        Assert.False(l.IsAllowed(1));
        Assert.True(l.FeatureVector(0).Count == 0);
        Assert.NotNull(l.FeatureVector(0).Array);
        Assert.True(l.FeatureVector(1).Count == 0);
        Assert.Null(l.FeatureVector(1).Array);
    }
}
