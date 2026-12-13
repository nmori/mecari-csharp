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


// C# port of mecari/japanese_populator_resources_flags.h/.cc.
// absl flags become mutable static properties; Mecari.Cli sets them from
// `--name=value` options.

namespace Mecari;

public static class JapanesePopulatorResourcesFlags
{
    /// <summary>
    /// Path to the rules for number and counter suffix sandhi
    /// (counter_suffix.SuffixWordVerbalizerData FlatBuffer).
    /// Flag: <c>--japanese_suffix_word_verbalizer_data_path</c>.
    /// </summary>
    public static string JapaneseSuffixWordVerbalizerDataPath { get; set; } = "";

    /// <summary>
    /// Path to the Japanese monetary data (JapaneseMonetaryData FlatBuffer).
    /// Flag: <c>--japanese_monetary_data_path</c>.
    /// </summary>
    public static string JapaneseMonetaryDataPath { get; set; } = "";

    /// <summary>
    /// Path to the Japanese time zone data (TimeZoneData FlatBuffer).
    /// Flag: <c>--japanese_time_zone_data_path</c>.
    /// </summary>
    public static string JapaneseTimeZoneDataPath { get; set; } = "";

    /// <summary>
    /// Path to the ForeignToKanaModelData FlatBuffer binary.
    /// Flag: <c>--foreign_to_kana_model_path</c>.
    /// </summary>
    public static string ForeignToKanaModelPath { get; set; } = "";
}
