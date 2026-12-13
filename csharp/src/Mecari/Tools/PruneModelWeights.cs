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

// C# port of the library logic of mecari/tools/prune_model_weights_main.cc.
//
// Prunes model weights where abs(weight) <= threshold.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Mecari.PitchAccent;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Fbs = global::mecari;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;
using FeatureWeightsFloats = global::subako_nlp.FeatureWeightsFloats;

namespace Mecari.Tools;

public sealed class PruneModelWeightsOptions
{
    // --model: input model file.
    public string Model { get; set; } = "";

    // --output: output model file.
    public string Output { get; set; } = "";

    // --keep: Ratio of the weights to keep.
    public float Keep { get; set; } = 1.0f;

    // --ja_pitch_accents_keep: Ratio of the weights to keep in the pitch
    // accents model.
    public float JaPitchAccentsKeep { get; set; } = 1.0f;
}

public static class PruneModelWeights
{
    private static Offset<FeatureIndexerData> PruneModelWeightsData(float keepRatio, FeatureIndexerData? dataOpt,
                                                                    FlatBufferBuilder fbb)
    {
        FeatureIndexer fi = FeatureIndexer.New(dataOpt);
        fi.CheckStatus();
        FeatureIndexerData data = dataOpt!.Value;
        if (fi.IsQuantized()) throw Status.FailedPrecondition("Cannot prune a quantized model");

        var outKeys = new List<uint>();
        var outWeights = new List<float>();
        ArraySegment<byte> keys = data.GetKeysBytes() ?? default;
        ForwardDecoder keysDecoder = ForwardDecoder.Make(keys.AsMemory());
        FeatureWeightsFloats weightsFloats = data.WeightsAsFeatureWeightsFloats();
        PruneWeightsUtil.PruneWeights(
            1.0f - keepRatio, FbVector.AsSpan<float>(weightsFloats.GetWeightsBytes(), weightsFloats.WeightsLength),
            keyFn: () => (uint)keysDecoder.Value, nextKeyFn: () => keysDecoder.Next(), outKeys, outWeights);

        // Build `FeatureIndexerData` flatbuffer. (C++ builds the keys and the
        // weights as arguments of the same call; the left-to-right order used
        // here is the one clang uses.)
        VectorOffset keysOffset = FeatureIndexerBuild.BuildFeatureKeysData(outKeys, fbb);
        Offset<FeatureWeightsFloats> weightsOffset = FeatureWeightsFloats.CreateFeatureWeightsFloats(
            fbb, FlatbuffersBuild.CreateVectorFromVector(outWeights.ToArray(), fbb));
        return FeatureIndexerData.CreateFeatureIndexerData(
            fbb, keysOffset, FeatureWeightsData.FeatureWeightsFloats, weightsOffset.Value, data.HashFn);
    }

    // Returns the finished pruned model buffer.
    public static byte[] Prune(byte[] modelBuffer, float keepRatio, float jaPitchAccentsKeepRatio)
    {
        MecariModelData modelData = JapaneseLinearModelManip.LoadMecariModelData(modelBuffer);

        var offsets = new MecariModelOffsets();
        var resultFbb = new FlatBufferBuilder(1024);
        offsets.LatticePopulator =
            FlatbuffersBuild.CreateVectorFromVector(modelData.LatticePopulator ?? default, resultFbb);

        if (keepRatio != 1.0f)
        {
            Console.Error.WriteLine("Pruning path model weights");
            Fbs.JapaneseFeatureExtractorData initialData = modelData.NodeScorerRoot!.Value;
            var fbb = new FlatBufferBuilder(1024);
            Offset<Fbs.JapaneseFeatureExtractorConfig> configOffset =
                JapaneseFeatureExtractorDataManip.Copy(fbb, initialData.Config);
            Offset<FeatureIndexerData> fiDataOffset = PruneModelWeightsData(keepRatio, initialData.Indexer, fbb);
            fbb.Finish(Fbs.JapaneseFeatureExtractorData.CreateJapaneseFeatureExtractorData(fbb, configOffset,
                                                                                          fiDataOffset).Value);
            offsets.NodeScorer = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(fbb, resultFbb);
        }
        else
        {
            offsets.NodeScorer = FlatbuffersBuild.CreateVectorFromVector(modelData.NodeScorer ?? default, resultFbb);
        }

        if (modelData.AccentScorer != null)
        {
            if (jaPitchAccentsKeepRatio != 1.0f)
            {
                Console.Error.WriteLine("Pruning Japanese Pitch Accent model weights");
                Fbs.JapaneseAccentFeatureExtractorData initialData = modelData.AccentScorerRoot!.Value;
                var fbb = new FlatBufferBuilder(1024);
                Offset<Fbs.JapaneseAccentFeatureExtractorConfig> configOffset =
                    JapaneseAccentFeatureExtractorDataManip.Copy(fbb, initialData.Config);
                Offset<FeatureIndexerData> fiDataOffset =
                    PruneModelWeightsData(jaPitchAccentsKeepRatio, initialData.Indexer, fbb);
                fbb.Finish(Fbs.JapaneseAccentFeatureExtractorData.CreateJapaneseAccentFeatureExtractorData(
                    fbb, configOffset, fiDataOffset).Value);
                offsets.AccentScorer = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(fbb, resultFbb);
            }
            else
            {
                offsets.AccentScorer =
                    FlatbuffersBuild.CreateVectorFromVector(modelData.AccentScorer.Value, resultFbb);
            }
        }

        JapaneseLinearModelManip.CreateAndFinishMecariModelData(resultFbb, offsets);
        return FlatbuffersBuild.GetFinishedBytes(resultFbb).ToArray();
    }

    // C++ `Run()`.
    public static void Run(PruneModelWeightsOptions options)
    {
        string modelPath = options.Model;
        if (modelPath.Length == 0) throw Status.InvalidArgument("--model is required");
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");

        byte[] modelBuffer = Filesystem.GetBinaryContents(modelPath);
        Filesystem.SetContents(outputPath, Prune(modelBuffer, options.Keep, options.JaPitchAccentsKeep));
    }
}
