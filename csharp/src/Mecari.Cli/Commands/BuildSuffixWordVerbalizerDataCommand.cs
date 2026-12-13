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

// C# port of mecari/counter_suffix/build_suffix_word_verbalizer_data_main.cc
// (logic: Mecari.CounterSuffix.BuildSuffixWordVerbalizerData).

using Mecari.CounterSuffix;

namespace Mecari.Cli.Commands;

public static class BuildSuffixWordVerbalizerDataCommand
{
    public static Command Create() => new(
        "build_suffix_word_verbalizer_data", "mecari/counter_suffix/build_suffix_word_verbalizer_data_main.cc",
        "Builds the number/counter suffix sandhi data (SuffixWordVerbalizerData FlatBuffer).",
        (f, ctx) =>
        {
            var dictionary = f.String("dictionary", "", "Unidic dictionary *.lex file");
            var pronAlignerDataPath = f.String("pron_aligner_data_path", "",
                "Path to pronunciation aligner data FlatBuffer file.");
            var mozcReadingsDictionaryDir = f.String("mozc_readings_dictionary_dir", "",
                "mozc dictionary directory which contains id.def and dictionary*.txt");
            var mozcPronsDictionaryDir = f.String("mozc_prons_dictionary_dir", "",
                "mozc TTS dictionary directory which contains id.def and dictionary*.txt");
            var suffixWordVerbalizerRulesPath = f.String("suffix_word_verbalizer_rules_path",
                "mecari/counter_suffix/suffix_word_verbalizer_rules.textproto",
                "Path to the rules for number and counter suffix sandhi " +
                "(mecari.japanese.SuffixWordVerbalizerRules textproto).");
            var additionalCounterSuffixesPath = f.String("additional_counter_suffixes_path",
                "mecari/counter_suffix/ja_counter_suffixes.ltsv",
                "Path to an LTSV with additional counter suffixes");
            var output = f.String("output", "/tmp/suffix_word_data.bin", "Output flatbuffer");
            var outputMapText = f.String("output_map_text", "",
                "Print the suffix map to this path (for debugging)");
            var pronType = CommonFlags.PronTypeFlag(f);
            return _ =>
            {
                BuildSuffixWordVerbalizerData.Run(new BuildSuffixWordVerbalizerDataOptions
                {
                    Dictionary = dictionary,
                    PronAlignerDataPath = pronAlignerDataPath,
                    MozcReadingsDictionaryDir = mozcReadingsDictionaryDir,
                    MozcPronsDictionaryDir = mozcPronsDictionaryDir,
                    SuffixWordVerbalizerRulesPath = suffixWordVerbalizerRulesPath,
                    AdditionalCounterSuffixesPath = additionalCounterSuffixesPath,
                    Output = output,
                    OutputMapText = outputMapText,
                    PronType = pronType,
                });
                return 0;
            };
        });
}
