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

// C# port of the library logic of mecari/tools/quantize_model_main.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.PitchAccent;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Fbs = global::mecari;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;

namespace Mecari.Tools;

public sealed class QuantizeModelOptions
{
    // --model: model file.
    public string Model { get; set; } = "";

    // --output: quantized model file.
    public string Output { get; set; } = "";

    // --type: quantized type: fixed8 or fixed16 (parse with
    // `Quantization.ParseFlag`).
    public QuantizationType Type { get; set; } = QuantizationType.FIXED8;
}

public static class QuantizeModel
{
    // Returns the finished quantized model buffer.
    public static byte[] Quantize(byte[] modelBuffer, QuantizationType type)
    {
        MecariModelData modelData = JapaneseLinearModelManip.LoadMecariModelData(modelBuffer);

        var offsets = new MecariModelOffsets();
        var resultFbb = new FlatBufferBuilder(1024);
        offsets.LatticePopulator =
            FlatbuffersBuild.CreateVectorFromVector(modelData.LatticePopulator ?? default, resultFbb);

        {
            Fbs.JapaneseFeatureExtractorData initialData = modelData.NodeScorerRoot!.Value;
            Console.Error.WriteLine($"Quantizing ({FeatureIndexer.New(initialData.Indexer).Size} weights)");

            var fbb = new FlatBufferBuilder(1024);
            Offset<Fbs.JapaneseFeatureExtractorConfig> configOffset =
                JapaneseFeatureExtractorDataManip.Copy(fbb, initialData.Config);
            Offset<FeatureIndexerData> quantizedDataOffset =
                FeatureIndexerQuantize.QuantizeFeatureIndexerData(initialData.Indexer!.Value, type, fbb);
            fbb.Finish(Fbs.JapaneseFeatureExtractorData.CreateJapaneseFeatureExtractorData(
                fbb, configOffset, quantizedDataOffset).Value);
            offsets.NodeScorer = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(fbb, resultFbb);
        }

        if (modelData.AccentScorer != null)
        {
            Fbs.JapaneseAccentFeatureExtractorData initialData = modelData.AccentScorerRoot!.Value;
            Console.Error.WriteLine("Quantizing Japanese pitch accent model " +
                                    $"({FeatureIndexer.New(initialData.Indexer).Size} weights)");
            var fbb = new FlatBufferBuilder(1024);
            Offset<Fbs.JapaneseAccentFeatureExtractorConfig> configOffset =
                JapaneseAccentFeatureExtractorDataManip.Copy(fbb, initialData.Config);
            Offset<FeatureIndexerData> quantizedDataOffset =
                FeatureIndexerQuantize.QuantizeFeatureIndexerData(initialData.Indexer!.Value, type, fbb);
            fbb.Finish(Fbs.JapaneseAccentFeatureExtractorData.CreateJapaneseAccentFeatureExtractorData(
                fbb, configOffset, quantizedDataOffset).Value);
            offsets.AccentScorer = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(fbb, resultFbb);
        }

        JapaneseLinearModelManip.CreateAndFinishMecariModelData(resultFbb, offsets);
        return FlatbuffersBuild.GetFinishedBytes(resultFbb).ToArray();
    }

    // C++ `Run(model_path, type, output_path)` plus the flag checks of `main`.
    public static void Run(QuantizeModelOptions options)
    {
        string modelPath = options.Model;
        if (modelPath.Length == 0) throw Status.InvalidArgument("--model is required");
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");
        if (modelPath == outputPath) throw Status.InvalidArgument("--model and --output must differ");
        if (options.Type == QuantizationType.NONE) throw Status.InvalidArgument("--type must be fixed8 or fixed16");

        byte[] modelBuffer = Filesystem.GetBinaryContents(modelPath);
        Filesystem.SetContents(outputPath, Quantize(modelBuffer, options.Type));
    }
}
