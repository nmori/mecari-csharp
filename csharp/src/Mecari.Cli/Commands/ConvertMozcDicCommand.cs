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

// C# port of mecari/importers/convert_mozc_dic_main.cc (logic: Mecari.Importers.ConvertMozcDicMain).

using Mecari.Importers;

namespace Mecari.Cli.Commands;

public static class ConvertMozcDicCommand
{
    public static Command Create() => new(
        "convert_mozc_dic", "mecari/importers/convert_mozc_dic_main.cc",
        "Converts a Mozc dictionary to a Mecari LTSV dictionary (prons + lexical accents).",
        (f, ctx) =>
        {
            var mozcDictionaryDir = f.String("mozc_dictionary_dir", "",
                "Mozc dictionary directory with id.def and dictionary*.txt.");
            var mecariModelPath = f.String("mecari_model_path", "",
                "Mecari model path (used to assign lexical accents)");
            var pronAlignerDataPath = f.String("pron_aligner_data_path", "",
                "Pronunciation aligner data path (mecari_pron_aligner.bin).");
            var output = f.String("output", "", "Path to the output LTSV");
            return _ =>
            {
                ConvertMozcDicMain.Run(new ConvertMozcDicMain.Options
                {
                    MozcDictionaryDir = mozcDictionaryDir,
                    MecariModelPath = mecariModelPath,
                    PronAlignerDataPath = pronAlignerDataPath,
                    Output = output,
                });
                return 0;
            };
        })
    {
        Usage = ConvertMozcDicMain.Usage,
    };
}
