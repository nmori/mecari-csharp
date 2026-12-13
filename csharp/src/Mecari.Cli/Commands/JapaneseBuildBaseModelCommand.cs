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


// C# port of mecari/japanese_build_base_model_main.cc (logic: Mecari.JapaneseBuildBaseModel).

namespace Mecari.Cli.Commands;

public static class JapaneseBuildBaseModelCommand
{
    public static Command Create() => new(
        "japanese_build_base_model", "mecari/japanese_build_base_model_main.cc",
        "Builds a populator-only (dictionary) base model from LTSV dictionaries.",
        (f, ctx) =>
        {
            var dictionary = f.String("dictionary", "",
                "A comma-separated list of dictionary .ltsv(.xz) file globs. " +
                "These dictionaries will be pruned to exclude prons that do not " +
                "appear in the training data for surfaces that do appear in the " +
                "training data with a different non-* pron.");
            var pronType = CommonFlags.PronTypeFlag(f);
            var output = f.String("output", "", "Output path");
            var resources = PopulatorResourcesFlags.Define(f);
            return _ =>
            {
                JapaneseBuildBaseModel.Run(new JapaneseBuildBaseModelOptions
                {
                    Dictionary = dictionary,
                    PronType = pronType,
                    Output = output,
                    JapaneseSuffixWordVerbalizerDataPath = resources.JapaneseSuffixWordVerbalizerDataPath,
                    JapaneseMonetaryDataPath = resources.JapaneseMonetaryDataPath,
                    JapaneseTimeZoneDataPath = resources.JapaneseTimeZoneDataPath,
                    ForeignToKanaModelPath = resources.ForeignToKanaModelPath,
                });
                return 0;
            };
        });
}
