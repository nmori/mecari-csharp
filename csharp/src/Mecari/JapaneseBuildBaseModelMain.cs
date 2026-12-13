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

// C# port of the library logic of mecari/japanese_build_base_model_main.cc.
//
// Builds JapaneseModelBaseData (standalone populator-only model data).
// `JapaneseBuildBaseModelOptions` has one property per absl flag (plus the
// populator resource flags, defaulting to `JapanesePopulatorResourcesFlags`).

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Lexicon.Builder;
using Subako.Nlp.Flatbuffers;
using Fbs = global::mecari;

namespace Mecari;

public sealed class JapaneseBuildBaseModelOptions
{
    // --dictionary: A comma-separated list of dictionary .ltsv(.xz) file globs.
    // These dictionaries will be pruned to exclude prons that do not appear in
    // the training data for surfaces that do appear in the training data with
    // a different non-* pron.
    public string Dictionary { get; set; } = "";

    // --pron_type: Pronunciation type: prons, readings, or tenji
    public PronType PronType { get; set; } = PronType.Prons;

    // --output: Output path
    public string Output { get; set; } = "";

    // --japanese_suffix_word_verbalizer_data_path (japanese_populator_resources_flags)
    public string JapaneseSuffixWordVerbalizerDataPath { get; set; } =
        JapanesePopulatorResourcesFlags.JapaneseSuffixWordVerbalizerDataPath;

    // --japanese_monetary_data_path (japanese_populator_resources_flags)
    public string JapaneseMonetaryDataPath { get; set; } = JapanesePopulatorResourcesFlags.JapaneseMonetaryDataPath;

    // --japanese_time_zone_data_path (japanese_populator_resources_flags)
    public string JapaneseTimeZoneDataPath { get; set; } = JapanesePopulatorResourcesFlags.JapaneseTimeZoneDataPath;

    // --foreign_to_kana_model_path (japanese_populator_resources_flags)
    public string ForeignToKanaModelPath { get; set; } = JapanesePopulatorResourcesFlags.ForeignToKanaModelPath;
}

public static class JapaneseBuildBaseModel
{
    // Returns the finished `JapaneseAnalyzerBaseData` (MJ00) buffer.
    public static byte[] Build(JapaneseBuildBaseModelOptions options)
    {
        var dictionaryFbb = new FlatBufferBuilder(1024);
        // (C++ loads the dictionary with the default pron type, as here.)
        TextDictionary textDictionary = Io.LoadTextDictionaryFromFile(options.Dictionary);
        Offset<Fbs.HamlexJapaneseLexiconDataFb> dictionaryOffset =
            JapaneseDictionaryBuilder.Build(textDictionary, dictionaryFbb);
        dictionaryFbb.Finish(dictionaryOffset.Value);

        var fbb = new FlatBufferBuilder(1024);
        VectorOffset latticePopulatorOffset =
            JapaneseLatticePopulatorDataBuilder.BuildNestedJapaneseLatticePopulatorDataFromFiles(
                dictionaryFbb, options.JapaneseSuffixWordVerbalizerDataPath, options.JapaneseMonetaryDataPath,
                options.JapaneseTimeZoneDataPath, options.ForeignToKanaModelPath,
                PronTypes.PronTypeToJapaneseOutputType(options.PronType), fbb);

        Fbs.JapaneseAnalyzerBaseData.FinishJapaneseAnalyzerBaseDataBuffer(
            fbb, Fbs.JapaneseAnalyzerBaseData.CreateJapaneseAnalyzerBaseData(fbb, latticePopulatorOffset));
        return FlatbuffersBuild.GetFinishedBytes(fbb).ToArray();
    }

    // C++ `Run()`.
    public static void Run(JapaneseBuildBaseModelOptions options)
    {
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");
        Filesystem.SetContents(outputPath, Build(options));
    }
}
