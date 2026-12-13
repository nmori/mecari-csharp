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

// C# port of mecari/importers/make_mecab_unidic_model_main.cc (logic: Mecari.Importers.MakeMecabUnidicModelMain).

using Mecari.Importers;

namespace Mecari.Cli.Commands;

public static class MakeMecabUnidicModelCommand
{
    public static Command Create() => new(
        "make_mecab_unidic_model", "mecari/importers/make_mecab_unidic_model_main.cc",
        "Builds a Mecab-type (MJC0) model from Unidic.",
        (f, ctx) =>
        {
            var unidicDir = f.String("unidic_dir", "", "input Unidic directory.");
            var pronAlignerDataPath = f.String("pron_aligner_data_path", "",
                "Path to pronunciation aligner data FlatBuffer file.");
            var dictionaries = f.String("dictionaries", "",
                "Comma-separated list of LTSV dictionary file patterns to use. " +
                "Default: Unidic");
            var output = f.String("output", "", "output model");
            var pronType = CommonFlags.PronTypeFlag(f);
            var resources = PopulatorResourcesFlags.Define(f);
            return _ =>
            {
                MakeMecabUnidicModelMain.Run(new MakeMecabUnidicModelMain.Options
                {
                    UnidicDir = unidicDir,
                    PronAlignerDataPath = pronAlignerDataPath,
                    Dictionaries = dictionaries,
                    Output = output,
                    PronType = pronType,
                    JapaneseSuffixWordVerbalizerDataPath = resources.JapaneseSuffixWordVerbalizerDataPath,
                    JapaneseMonetaryDataPath = resources.JapaneseMonetaryDataPath,
                    JapaneseTimeZoneDataPath = resources.JapaneseTimeZoneDataPath,
                    ForeignToKanaModelPath = resources.ForeignToKanaModelPath,
                });
                return 0;
            };
        });
}
