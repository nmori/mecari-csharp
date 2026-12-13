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

// Shared helpers for the foreign_to_kana tests: the hand-crafted test model of
// foreign_to_kana_test.cc and the released model loader.

using Google.FlatBuffers;
using Mecari.Deps.Testing;
using Mecari.ForeignScript.ForeignToKana.Tools;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

internal static class ForeignToKanaTestModels
{
    // Builds a minimal ForeignToKanaModelData FlatBuffer with a hand-crafted
    // vocabulary and zero weights.
    public static byte[] BuildTestModelBuffer()
    {
        var fbb = new FlatBufferBuilder(1024);

        var mutableFi = new MutableFeatureIndexer(global::subako_nlp.FeatureIndexerHashFunction.FARMHASH32);
        var fiFbb = new FlatBufferBuilder(1024);
        var fiOffset = mutableFi.Save(fiFbb);
        fiFbb.Finish(fiOffset.Value);
        var fiNested = Fbs.ForeignToKanaModelData.CreateFeatureIndexerVectorBlock(fbb, fiFbb.SizedByteArray());

        var vocab = new Dictionary<string, HashSet<(string Romaji, float Probability)>>
        {
            ["a"] = [("a", 1.0f)],
            ["aa"] = [("aa", 1.0f)],
            ["b"] = [("bh", 1.0f)],
            ["d"] = [("do", 1.0f)],
            ["l"] = [("ru", 1.0f)],
            ["o"] = [("o", 1.0f)],
            ["or"] = [("o-", 1.0f)],
            ["r"] = [("ru", 1.0f)],
            ["w"] = [("wa", 1.0f)],
        };

        var vocabFbb = new FlatBufferBuilder(1024);
        var vocabOffset = G2PVocabularyBuilder.BuildG2PVocabularyFb(vocabFbb, vocab);
        vocabFbb.Finish(vocabOffset.Value);
        var vocabNested = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(vocabFbb, fbb);

        Fbs.ForeignToKanaModelData.FinishForeignToKanaModelDataBuffer(
            fbb, Fbs.ForeignToKanaModelData.CreateForeignToKanaModelData(fbb, 1, fiNested, vocabNested));
        return fbb.SizedByteArray();
    }

    public static string ReleasedModelPath => Path.Combine(RepoPaths.ModelsDir, "mecari_foreign_to_kana.bin");

    // Returns the released model bytes, or skips the test when the model is absent.
    public static byte[] LoadReleasedModelOrSkip()
    {
        string path = ReleasedModelPath;
        if (!File.Exists(path))
        {
            Assert.Skip($"Released model not found: {path} (set MECARI_MODELS_DIR)");
        }
        return File.ReadAllBytes(path);
    }

    public static Fbs.ForeignToKanaModelData GetModelData(byte[] buffer) =>
        Fbs.ForeignToKanaModelData.GetRootAsForeignToKanaModelData(new ByteBuffer(buffer));
}
