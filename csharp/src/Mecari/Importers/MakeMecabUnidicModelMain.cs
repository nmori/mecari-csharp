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


// C# port of the library logic of
// mecari/importers/make_mecab_unidic_model_main.cc.
// Tool to make mecari model from MeCab-unidic parameters/dictionary.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.PronConverter;
using Subako.Nlp.Flatbuffers;
using Fbs = global::mecari;

namespace Mecari.Importers;

public static class MakeMecabUnidicModelMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--unidic_dir</c>: input Unidic directory.</summary>
        public string UnidicDir { get; init; } = "";

        /// <summary><c>--pron_aligner_data_path</c>: Path to pronunciation aligner data FlatBuffer file.</summary>
        public string PronAlignerDataPath { get; init; } = "";

        /// <summary>
        /// <c>--dictionaries</c>: Comma-separated list of LTSV dictionary file
        /// patterns to use. Default: Unidic
        /// </summary>
        public string Dictionaries { get; init; } = "";

        /// <summary><c>--output</c>: output model</summary>
        public string Output { get; init; } = "";

        /// <summary><c>--pron_type</c>: Pronunciation type: prons, readings, or tenji</summary>
        public PronType PronType { get; init; } = PronType.Prons;

        /// <summary><c>--japanese_suffix_word_verbalizer_data_path</c> (japanese_populator_resources_flags).</summary>
        public string JapaneseSuffixWordVerbalizerDataPath { get; init; } =
            JapanesePopulatorResourcesFlags.JapaneseSuffixWordVerbalizerDataPath;

        /// <summary><c>--japanese_monetary_data_path</c> (japanese_populator_resources_flags).</summary>
        public string JapaneseMonetaryDataPath { get; init; } = JapanesePopulatorResourcesFlags.JapaneseMonetaryDataPath;

        /// <summary><c>--japanese_time_zone_data_path</c> (japanese_populator_resources_flags).</summary>
        public string JapaneseTimeZoneDataPath { get; init; } = JapanesePopulatorResourcesFlags.JapaneseTimeZoneDataPath;

        /// <summary><c>--foreign_to_kana_model_path</c> (japanese_populator_resources_flags).</summary>
        public string ForeignToKanaModelPath { get; init; } = JapanesePopulatorResourcesFlags.ForeignToKanaModelPath;
    }

    /// <summary>Builds the MJC0 model and returns its bytes.</summary>
    public static byte[] Build(Options options)
    {
        PronType pronType = options.PronType;
        string dictionaries = options.Dictionaries;
        string pronAlignerDataPath = options.PronAlignerDataPath;
        OwnedPronAlignerData? pronAlignerData = null;
        if ((dictionaries.Length == 0 && pronType != PronType.Readings) ||
            (dictionaries.Length != 0 && pronType == PronType.Tenji && pronAlignerDataPath.Length != 0))
        {
            if (pronAlignerDataPath.Length == 0)
            {
                throw Status.InvalidArgument(
                    "--pron_aligner_data_path is required when importing UniDic with " +
                    "--pron_type other than readings");
            }
            pronAlignerData = PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(pronAlignerDataPath);
        }
        MakeMecabUnidicModelResult modelData = MakeMecabUnidicModelUtil.MakeMecabUnidicModel(
            options.UnidicDir, pronType, dictionaries, pronAlignerData?.Data);

        var fbb = new FlatBufferBuilder(1024);
        VectorOffset latticePopulatorDataOffset =
            JapaneseLatticePopulatorDataBuilder.BuildNestedJapaneseLatticePopulatorDataFromFiles(
                modelData.Dictionary, options.JapaneseSuffixWordVerbalizerDataPath, options.JapaneseMonetaryDataPath,
                options.JapaneseTimeZoneDataPath, options.ForeignToKanaModelPath,
                PronTypes.PronTypeToJapaneseOutputType(options.PronType), fbb);
        Fbs.JapaneseAnalyzerMecabData.FinishJapaneseAnalyzerMecabDataBuffer(
            fbb, Fbs.JapaneseAnalyzerMecabData.CreateJapaneseAnalyzerMecabData(
                     fbb, latticePopulatorDataOffset,
                     FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(modelData.TransitionMatrix, fbb)));
        return fbb.SizedByteArray();
    }

    public static void Run(Options options) => Filesystem.SetContents(options.Output, Build(options));
}
