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

// C# port of mecari/importers/import_mozc_dic_main.cc (logic: Mecari.Importers.ImportMozcDicMain).

using Mecari.Importers;

namespace Mecari.Cli.Commands;

public static class ImportMozcDicCommand
{
    public static Command Create() => new(
        "import_mozc_dic", "mecari/importers/import_mozc_dic_main.cc",
        "Imports a Mozc LTSV dictionary into a Mecari text dictionary (+ singleton corpus).",
        (f, ctx) =>
        {
            var baseDictionary = f.String("base_dictionary", "", "base dictionary file(s). (Unidic)");
            var mozcDictionaryLtsv = f.String("mozc_dictionary_ltsv", "",
                "Path to the mozc dictionary in LTSV format with readings, " +
                "pronunciations, and lexical accents.");
            var mozcConnectionSingleColumnTxt = f.String("mozc_connection_single_column_txt", "",
                "Path to the connection_single_column.txt file with transition costs.");
            var output = f.String("output", "", "output mecari text dictionary file.");
            var outputCorpus = f.String("output_corpus", "",
                "training corpus of singleton mozc dictionary entries.");
            var minCompoundLength = f.Size("min_compound_length", 1,
                "The minimum word length to consider it as a potential compound. " +
                "Entries below this length are always imported as single words.");
            var pronType = CommonFlags.PronTypeFlag(f);
            var resources = PopulatorResourcesFlags.Define(f);
            return _ =>
            {
                ImportMozcDicMain.Run(new ImportMozcDicMain.Options
                {
                    BaseDictionary = baseDictionary,
                    MozcDictionaryLtsv = mozcDictionaryLtsv,
                    MozcConnectionSingleColumnTxt = mozcConnectionSingleColumnTxt,
                    Output = output,
                    OutputCorpus = outputCorpus,
                    MinCompoundLength = minCompoundLength,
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
