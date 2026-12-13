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

// Not in C++: loads the FeatureIndexerData embedded in the released
// mecari_foreign_to_kana.bin model (schema
// mecari/foreign_script/foreign_to_kana/foreign_to_kana_model_data.fbs, read by
// hand since this project cannot reference Mecari) and checks that it decodes
// and scores consistently.

using Google.FlatBuffers;
using Mecari.Deps.EliasFano;
using Mecari.Deps.Testing;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;

namespace Subako.Nlp.Tests.StructuredPerceptron;

public class FeatureIndexerModelCompatibilityTest
{
    private static FeatureIndexerData LoadForeignToKanaFeatureIndexer(out byte[] bytes)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, "mecari_foreign_to_kana.bin");
        Assert.SkipUnless(File.Exists(path), "model not downloaded: " + path);
        bytes = File.ReadAllBytes(path);
        var bb = new ByteBuffer(bytes);
        // file_identifier "FTK0".
        Assert.Equal("FTK0"u8.ToArray(), bytes.AsSpan(4, 4).ToArray());
        // table ForeignToKanaModelData { version:uint32; feature_indexer:[ubyte]
        //   (nested_flatbuffer: "subako_nlp.FeatureIndexerData"); ... }
        var table = new Table(bb.GetInt(0), bb);
        int o = table.__offset(6);
        Assert.NotEqual(0, o);
        int nestedStart = table.__vector(o);
        int nestedLength = table.__vector_len(o);
        Assert.True(nestedLength > 0);
        return new FeatureIndexerData().__assign(nestedStart + bb.GetInt(nestedStart), bb);
    }

    [Fact]
    public void ForeignToKanaFeatureIndexer()
    {
        FeatureIndexerData data = LoadForeignToKanaFeatureIndexer(out _);
        var fi = FeatureIndexer.New(data);
        fi.CheckStatus();
        Assert.True(fi.Size > 0);
        Assert.Equal(fi.Size, FeatureIndexer.GetNumWeights(data));
        Assert.False(string.IsNullOrEmpty(fi.SizeDebugString()));

        // Every key decodes and maps back to its index.
        var keys = data.GetKeysBytes()!.Value;
        var decoder = ForwardDecoder.Make(new ReadOnlyMemory<byte>(keys.Array, keys.Offset, keys.Count));
        Assert.Equal((uint)fi.Size, decoder.Size);
        var fingerprints = new uint[fi.Size];
        ulong prev = 0;
        while (!decoder.Done)
        {
            ulong v = decoder.Value;
            Assert.True(v <= uint.MaxValue);
            if (decoder.Index > 0) Assert.True(v > prev, "keys must be strictly increasing");
            prev = v;
            fingerprints[decoder.Index] = (uint)v;
            Assert.Equal(decoder.Index, fi.IdFromFingerprint((uint)v));
            decoder.Next();
        }
        // Unknown fingerprints.
        for (int i = 1; i < fingerprints.Length; ++i)
        {
            if (fingerprints[i] - fingerprints[i - 1] > 1)
                Assert.Equal(IndexedFloatFeature.InvalidIndex, fi.IdFromFingerprint(fingerprints[i] - 1));
        }

        // Weights decode (quantized weights through the codebook).
        var weights = new DenseFloatFeatureVector();
        fi.ExportWeights(weights);
        Assert.Equal(fi.Size, weights.Count);
        if (data.WeightsType == FeatureWeightsData.FeatureWeightsQuantizedFixed8)
        {
            Assert.True(fi.IsQuantized());
            var qw = data.WeightsAsFeatureWeightsQuantizedFixed8();
            Assert.Equal(256, qw.CodebookLength);
            for (int i = 0; i < weights.Count; ++i) Assert.Equal(qw.Codebook(qw.WeightIndices(i)), weights[i]);
        }
        else if (data.WeightsType == FeatureWeightsData.FeatureWeightsQuantizedFixed16)
        {
            Assert.True(fi.IsQuantized());
            var qw = data.WeightsAsFeatureWeightsQuantizedFixed16();
            Assert.Equal(65536, qw.CodebookLength);
            for (int i = 0; i < weights.Count; ++i) Assert.Equal(qw.Codebook(qw.WeightIndices(i)), weights[i]);
        }
        else
        {
            Assert.Equal(FeatureWeightsData.FeatureWeightsFloats, data.WeightsType);
            Assert.False(fi.IsQuantized());
            var fw = data.WeightsAsFeatureWeightsFloats();
            for (int i = 0; i < weights.Count; ++i) Assert.Equal(fw.Weights(i), weights[i]);
        }
        for (int i = 0; i < weights.Count; ++i)
        {
            Assert.True(float.IsFinite(weights[i]));
            Assert.Equal(weights[i], fi.GetWeight((uint)i));
        }

        // Dot products equal the sequential float sum (bit-exact).
        var mt = new Mt19937(12345);
        for (int n = 0; n < 1000; ++n)
        {
            var fv = new SparseIndexedFloatFeatureVector();
            int len = (int)(mt.Next() % 64);
            float expected = 0.0f;
            for (int k = 0; k < len; ++k)
            {
                uint index = mt.Next() % (uint)fi.Size;
                float value = (mt.Next() % 5) - 2.0f;
                fv.Add(index, value);
                expected += weights[index] * value;
            }
            Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(fi.Dot(fv)));
        }

        // A MutableFeatureIndexer loads the same data.
        var mutable = new MutableFeatureIndexer(data);
        mutable.CheckStatus();
        Assert.Equal(fi.Size, mutable.Size);
        Assert.Equal(fi.HashFn, mutable.HashFn);
        for (int i = 0; i < fingerprints.Length; i += 97)
        {
            Assert.Equal((uint)i, mutable.IdFromFingerprint(fingerprints[i]));
            Assert.Equal(weights[i], mutable.GetWeight((uint)i));
        }
    }

    [Fact]
    public void ForeignToKanaRoundTripsThroughCopy()
    {
        FeatureIndexerData data = LoadForeignToKanaFeatureIndexer(out _);
        var fbb = new FlatBufferBuilder(1024);
        var offset = FeatureIndexerBuild.CopyFeatureIndexerData(data, fbb);
        var copy = FbsTestUtil.FinishAndGetRoot(fbb, offset);
        var fi = FeatureIndexer.New(data);
        var fiCopy = FeatureIndexer.New(copy);
        fiCopy.CheckStatus();
        Assert.Equal(data.WeightsType, copy.WeightsType);
        Assert.Equal(data.HashFn, copy.HashFn);
        Assert.Equal(fi.Size, fiCopy.Size);
        var w1 = new DenseFloatFeatureVector();
        var w2 = new DenseFloatFeatureVector();
        fi.ExportWeights(w1);
        fiCopy.ExportWeights(w2);
        Assert.Equal(w1.AsSpan().ToArray(), w2.AsSpan().ToArray());
    }
}
