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

// C# port of the library logic of mecari/mecari_train_main.cc.
//
// `MecariTrainOptions` has one property per absl flag (same names in
// PascalCase, same defaults), including the populator resource flags of
// japanese_populator_resources_flags.h (defaulting to the current values of
// `JapanesePopulatorResourcesFlags`). `MecariTrain.Run(options)` is C++
// `Run()`; QCHECK failures throw `StatusException` (InvalidArgument).

using Google.Protobuf.WellKnownTypes;
using Mecari.Deps.Abseil;
using Mecari.PitchAccent;
using SubakoNlp;

namespace Mecari;

public sealed class MecariTrainOptions
{
    // --dictionary: A comma-separated list of dictionary .ltsv(.xz) file globs.
    // These dictionaries will be pruned to exclude prons that do not appear in
    // the training data for surfaces that do appear in the training data with
    // a different non-* pron.
    public string Dictionary { get; set; } = "";

    // --training_data: training data ltsv file(s)
    public string TrainingData { get; set; } = "";

    // --test_data: test data ltsv file(s)
    public string TestData { get; set; } = "";

    // --accent_only_training_data: training data ltsv file(s) - only for the
    // pitch accent model
    public string AccentOnlyTrainingData { get; set; } = "";

    // --accent_only_test_data: test data ltsv file(s) - only for the pitch
    // accent model
    public string AccentOnlyTestData { get; set; } = "";

    // --model_prefix: model_prefix model file
    public string ModelPrefix { get; set; } = "";

    // --pron_type: Pronunciation type: prons, readings, or tenji
    public PronType PronType { get; set; } = PronType.Prons;

    // --output_model_type: Output model type: linear or linear_pron_only.
    //  * linear: produces a JapaneseAnalyzerWithLinearNodeAndAccentScorerData
    //    flatbuffer.
    //  * linear_pron_only: produces a JapaneseAnalyzerWithLinearNodeScorerData
    //    flatbuffer. Implies --ja_train_accent=false.
    public string OutputModelType { get; set; } = "linear";

    // --optimizer: optimizer type (currently only arow_fobos)
    public string Optimizer { get; set; } = "arow_fobos";

    // --optimizer_arow_fobos_r: parameter R for FOBOS+AROW
    public double OptimizerArowFobosR { get; set; } = 0.5;

    // --optimizer_arow_fobos_c: parameter C for FOBOS+AROW
    public double OptimizerArowFobosC { get; set; } = 0.1;

    // --margin_bonus: margin bonus for structured SVM.
    public double MarginBonus { get; set; } = 0.25;

    // --ja_accent_optimizer: Pitch accents: optimizer type (currently only
    // arow_fobos)
    public string JaAccentOptimizer { get; set; } = "arow_fobos";

    // --ja_accent_optimizer_arow_fobos_r: Pitch accents: parameter R for FOBOS+AROW
    public double JaAccentOptimizerArowFobosR { get; set; } = 0.5;

    // --ja_accent_optimizer_arow_fobos_c: Pitch accents: parameter C for FOBOS+AROW
    public double JaAccentOptimizerArowFobosC { get; set; } = 0.1;

    // --ja_accent_margin_bonus: Pitch accents: margin bonus for structured SVM.
    public double JaAccentMarginBonus { get; set; } = 0.25;

    // --train_best_path: Whether to train the path prediction model.
    public bool TrainBestPath { get; set; } = true;

    // --ja_train_accent: Whether to train the pitch accent model.
    public bool JaTrainAccent { get; set; } = true;

    // --populate_lexical_accents: Whether to populate the dictionary lexical
    // accents.
    public bool PopulateLexicalAccents { get; set; } = true;

    // --enable_foreign_to_kana_transliterator: Whether to include a
    // foreign_to_kana transliteration model (FlatBuffer).
    public bool EnableForeignToKanaTransliterator { get; set; } = true;

    // --ja_feature_extractor_config_path: Path to the
    // JapaneseFeatureExtractorConfig textproto
    public string JaFeatureExtractorConfigPath { get; set; } = "mecari/japanese_feature_extractor_config.textproto";

    // --pron_aligner_data_path: Path to the PronAlignerData FlatBuffer file
    // (required when --pron_type=tenji and dictionaries contain archaic kana
    // ゐ/ゑ).
    public string PronAlignerDataPath { get; set; } = "";

    // --lattice_builder_threads: Number of threads to use when building lattices
    public int LatticeBuilderThreads { get; set; } = 8;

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

public static class MecariTrain
{
    // Can't use AbslParseFlag because OutputModelType is defined in a proto.
    public static bool ParseFlag(string text, out JapaneseTrainerSpec.Types.OutputModelType output,
                                 out string error)
    {
        error = "";
        if (text == "linear")
        {
            output = JapaneseTrainerSpec.Types.OutputModelType.OutputLinear;
            return true;
        }
        if (text == "linear_pron_only")
        {
            output = JapaneseTrainerSpec.Types.OutputModelType.OutputLinearPronOnly;
            return true;
        }
        output = JapaneseTrainerSpec.Types.OutputModelType.OutputInvalid;
        error = "unknown model type";
        return false;
    }

    public static string UnparseFlag(JapaneseTrainerSpec.Types.OutputModelType outputModelType) =>
        outputModelType switch
        {
            JapaneseTrainerSpec.Types.OutputModelType.OutputLinear => "linear",
            JapaneseTrainerSpec.Types.OutputModelType.OutputLinearPronOnly => "linear_pron_only",
            _ => throw Status.Internal("Invalid output_model_type"),
        };

    public static JapaneseTrainerSpec.Types.PronType PronTypeToTrainerSpecProto(PronType pronType) => pronType switch
    {
        PronType.Prons => JapaneseTrainerSpec.Types.PronType.Prons,
        PronType.Readings => JapaneseTrainerSpec.Types.PronType.Readings,
        PronType.Tenji => JapaneseTrainerSpec.Types.PronType.Tenji,
        _ => JapaneseTrainerSpec.Types.PronType.Invalid,
    };

    // Parses flags into an OptimizerParamsProto (C++ PARSE_OPTIMIZER_FLAGS).
    private static OptimizerParamsProto ParseOptimizerFlags(string optimizerType, string flagPrefix, double r,
                                                            double c)
    {
        if (optimizerType != "arow_fobos")
        {
            throw Status.InvalidArgument($"--{flagPrefix}optimizer must be arow_fobos");
        }
        return new OptimizerParamsProto { ArowFobos = new ArowFobosOptimizerParamsProto { R = (float)r, C = (float)c } };
    }

    // Builds the `TrainerSpec` from the flags (the first half of C++ `Run()`).
    public static TrainerSpec BuildTrainerSpec(MecariTrainOptions options)
    {
        var trainerSpec = new TrainerSpec();
        trainerSpec.DictionaryData.Add(options.Dictionary);
        trainerSpec.TrainingData.Add(options.TrainingData);
        trainerSpec.TestData.Add(options.TestData);
        trainerSpec.ModelPrefix = options.ModelPrefix;

        var japaneseTrainerSpec = new JapaneseTrainerSpec
        {
            SuffixWordVerbalizerDataPath = options.JapaneseSuffixWordVerbalizerDataPath,
        };

        if (options.EnableForeignToKanaTransliterator)
        {
            japaneseTrainerSpec.ForeignToKanaModelPath = options.ForeignToKanaModelPath;
        }
        japaneseTrainerSpec.MonetaryDataPath = options.JapaneseMonetaryDataPath;
        japaneseTrainerSpec.TimeZoneDataPath = options.JapaneseTimeZoneDataPath;
        japaneseTrainerSpec.PronType = PronTypeToTrainerSpecProto(options.PronType);
        japaneseTrainerSpec.PronAlignerDataPath = options.PronAlignerDataPath;
        japaneseTrainerSpec.PopulateLexicalAccents = options.PopulateLexicalAccents;

        if (!ParseFlag(options.OutputModelType, out JapaneseTrainerSpec.Types.OutputModelType outputModelType,
                       out string error))
        {
            throw Status.InvalidArgument(error);
        }
        japaneseTrainerSpec.OutputModelType = outputModelType;

        var pathTrainerSpec = new PathTrainerSpec
        {
            SkipTrain = !options.TrainBestPath,
            OptimizerParams = ParseOptimizerFlags(options.Optimizer, "", options.OptimizerArowFobosR,
                                                  options.OptimizerArowFobosC),
            MarginBonus = (float)options.MarginBonus,
            JapaneseFeatureExtractorConfig =
                Filesystem.GetTextProto<Fbsproto.JapaneseFeatureExtractorConfig>(options.JaFeatureExtractorConfigPath),
        };
        japaneseTrainerSpec.PathTrainerSpec = pathTrainerSpec;

        var accentTrainerSpec = new PitchAccentTrainerSpec
        {
            JapaneseAccentFeatureExtractorConfig = new Fbsproto.JapaneseAccentFeatureExtractorConfig
            {
                Version = JapaneseAccentFeatureExtractor.LatestVersion,
            },
            SkipTrain = !options.JaTrainAccent,
        };
        if (options.AccentOnlyTrainingData.Length != 0)
        {
            accentTrainerSpec.AccentOnlyTrainingData.Add(options.AccentOnlyTrainingData);
        }
        if (options.AccentOnlyTestData.Length != 0)
        {
            accentTrainerSpec.AccentOnlyTestData.Add(options.AccentOnlyTestData);
        }
        accentTrainerSpec.OptimizerParams = ParseOptimizerFlags(
            options.JaAccentOptimizer, "ja_accent_", options.JaAccentOptimizerArowFobosR,
            options.JaAccentOptimizerArowFobosC);
        accentTrainerSpec.MarginBonus = (float)options.JaAccentMarginBonus;

        if (outputModelType == JapaneseTrainerSpec.Types.OutputModelType.OutputLinearPronOnly)
        {
            accentTrainerSpec.SkipTrain = true;
        }
        japaneseTrainerSpec.PitchAccentTrainerSpec = accentTrainerSpec;

        trainerSpec.LanguageSpec = Any.Pack(japaneseTrainerSpec);
        return trainerSpec;
    }

    // C++ `Run()`: trains and writes `<model_prefix>.model`, `.metrics`,
    // `.diff`, `_test.diff`, `_train.unknown_tokens`, `_test.unknown_tokens`
    // and `_metadata.textproto`.
    public static void Run(MecariTrainOptions options) =>
        Trainer.RunTrainPipeline(BuildTrainerSpec(options), options.LatticeBuilderThreads);
}
