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


// C# port of mecari/mecari_train_main.cc (logic: Mecari.MecariTrain).

namespace Mecari.Cli.Commands;

public static class MecariTrainCommand
{
    public static Command Create() => new(
        "mecari_train", "mecari/mecari_train_main.cc",
        "Trains a linear Mecari model (path + pitch accents) from LTSV/mcorpus training data.",
        (f, ctx) =>
        {
            var dictionary = f.String("dictionary", "",
                "A comma-separated list of dictionary .ltsv(.xz) file globs. " +
                "These dictionaries will be pruned to exclude prons that do not " +
                "appear in the training data for surfaces that do appear in the " +
                "training data with a different non-* pron.");
            var trainingData = f.String("training_data", "", "training data ltsv file(s)");
            var testData = f.String("test_data", "", "test data ltsv file(s)");
            var accentOnlyTrainingData = f.String("accent_only_training_data", "",
                "training data ltsv file(s) - only for the pitch accent model");
            var accentOnlyTestData = f.String("accent_only_test_data", "",
                "test data ltsv file(s) - only for the pitch accent model");
            var modelPrefix = f.String("model_prefix", "", "model_prefix model file");
            var pronType = CommonFlags.PronTypeFlag(f);
            var outputModelType = f.String("output_model_type", "linear",
                "Output model type: linear or linear_pron_only.\n" +
                " * linear: produces a JapaneseAnalyzerWithLinearNodeAndAccentScorerData" +
                " flatbuffer.\n" +
                " * linear_pron_only: produces a JapaneseAnalyzerWithLinearNodeScorerData" +
                " flatbuffer. Implies --ja_train_accent=false.");
            // DEFINE_TRAINING_FLAGS(, "")
            var optimizer = f.String("optimizer", "arow_fobos", "optimizer type (currently only arow_fobos)");
            var optimizerArowFobosR = f.Double("optimizer_arow_fobos_r", 0.5, "parameter R for FOBOS+AROW");
            var optimizerArowFobosC = f.Double("optimizer_arow_fobos_c", 0.1, "parameter C for FOBOS+AROW");
            var marginBonus = f.Double("margin_bonus", 0.25, "margin bonus for structured SVM.");
            // DEFINE_TRAINING_FLAGS(ja_accent_, "Pitch accents: ")
            var jaAccentOptimizer = f.String("ja_accent_optimizer", "arow_fobos",
                "Pitch accents: optimizer type (currently only arow_fobos)");
            var jaAccentOptimizerArowFobosR = f.Double("ja_accent_optimizer_arow_fobos_r", 0.5,
                "Pitch accents: parameter R for FOBOS+AROW");
            var jaAccentOptimizerArowFobosC = f.Double("ja_accent_optimizer_arow_fobos_c", 0.1,
                "Pitch accents: parameter C for FOBOS+AROW");
            var jaAccentMarginBonus = f.Double("ja_accent_margin_bonus", 0.25,
                "Pitch accents: margin bonus for structured SVM.");
            var trainBestPath = f.Bool("train_best_path", true, "Whether to train the path prediction model.");
            var jaTrainAccent = f.Bool("ja_train_accent", true, "Whether to train the pitch accent model.");
            var populateLexicalAccents = f.Bool("populate_lexical_accents", true,
                "Whether to populate the dictionary lexical accents.");
            var enableForeignToKanaTransliterator = f.Bool("enable_foreign_to_kana_transliterator", true,
                "Whether to include a foreign_to_kana transliteration model (FlatBuffer).");
            var jaFeatureExtractorConfigPath = f.String("ja_feature_extractor_config_path",
                "mecari/japanese_feature_extractor_config.textproto",
                "Path to the JapaneseFeatureExtractorConfig textproto");
            var pronAlignerDataPath = f.String("pron_aligner_data_path", "",
                "Path to the PronAlignerData FlatBuffer file (required when " +
                "--pron_type=tenji and dictionaries contain archaic kana ゐ/ゑ).");
            var latticeBuilderThreads = f.Size("lattice_builder_threads", 8,
                "Number of threads to use when building lattices");
            var resources = PopulatorResourcesFlags.Define(f);
            return _ =>
            {
                MecariTrain.Run(new MecariTrainOptions
                {
                    Dictionary = dictionary,
                    TrainingData = trainingData,
                    TestData = testData,
                    AccentOnlyTrainingData = accentOnlyTrainingData,
                    AccentOnlyTestData = accentOnlyTestData,
                    ModelPrefix = modelPrefix,
                    PronType = pronType,
                    OutputModelType = outputModelType,
                    Optimizer = optimizer,
                    OptimizerArowFobosR = optimizerArowFobosR,
                    OptimizerArowFobosC = optimizerArowFobosC,
                    MarginBonus = marginBonus,
                    JaAccentOptimizer = jaAccentOptimizer,
                    JaAccentOptimizerArowFobosR = jaAccentOptimizerArowFobosR,
                    JaAccentOptimizerArowFobosC = jaAccentOptimizerArowFobosC,
                    JaAccentMarginBonus = jaAccentMarginBonus,
                    TrainBestPath = trainBestPath,
                    JaTrainAccent = jaTrainAccent,
                    PopulateLexicalAccents = populateLexicalAccents,
                    EnableForeignToKanaTransliterator = enableForeignToKanaTransliterator,
                    JaFeatureExtractorConfigPath = jaFeatureExtractorConfigPath,
                    PronAlignerDataPath = pronAlignerDataPath,
                    LatticeBuilderThreads = latticeBuilderThreads,
                    JapaneseSuffixWordVerbalizerDataPath = resources.JapaneseSuffixWordVerbalizerDataPath,
                    JapaneseMonetaryDataPath = resources.JapaneseMonetaryDataPath,
                    JapaneseTimeZoneDataPath = resources.JapaneseTimeZoneDataPath,
                    ForeignToKanaModelPath = resources.ForeignToKanaModelPath,
                });
                return 0;
            };
        });
}
