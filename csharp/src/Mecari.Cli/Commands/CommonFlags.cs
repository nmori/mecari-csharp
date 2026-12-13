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


// Flag types and flags shared by several binaries.

using Mecari.Cli.Flags;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Mecari.Cli.Commands;

public static class CommonFlags
{
    /// <summary>mecari/pron_type.h <c>AbslParseFlag(PronType)</c>.</summary>
    public static bool ParsePronType(string text, out PronType value, out string? error)
    {
        error = null;
        switch (text)
        {
            case "prons":
                value = PronType.Prons;
                return true;
            case "readings":
                value = PronType.Readings;
                return true;
            case "tenji":
                value = PronType.Tenji;
                return true;
            default:
                value = PronType.Prons;
                error = "Invalid boundary type";
                return false;
        }
    }

    /// <summary>mecari/pron_type.h <c>AbslUnparseFlag(PronType)</c>.</summary>
    public static string UnparsePronType(PronType value) => value switch
    {
        PronType.Prons => "prons",
        PronType.Readings => "readings",
        PronType.Tenji => "tenji",
        _ => "",
    };

    /// <summary><c>ABSL_FLAG(mecari::PronType, pron_type, kProns, ...)</c> (declared in several binaries).</summary>
    public static Flag<PronType> PronTypeFlag(FlagSet flags) =>
        flags.Custom("pron_type", PronType.Prons, "Pronunciation type: prons, readings, or tenji", ParsePronType,
                     UnparsePronType);

    /// <summary>subako_nlp quantize_weights.cc <c>AbslParseFlag(QuantizationType)</c>.</summary>
    public static bool ParseQuantizationType(string text, out QuantizationType value, out string? error)
    {
        error = null;
        switch (text)
        {
            case "fixed8":
                value = QuantizationType.FIXED8;
                return true;
            case "fixed16":
                value = QuantizationType.FIXED16;
                return true;
            case "":
                value = QuantizationType.NONE;
                return true;
            default:
                value = QuantizationType.NONE;
                error = "unknown enum value";
                return false;
        }
    }

    /// <summary>subako_nlp quantize_weights.cc <c>AbslUnparseFlag(QuantizationType)</c>.</summary>
    public static string UnparseQuantizationType(QuantizationType value) => value switch
    {
        QuantizationType.FIXED16 => "fixed16",
        QuantizationType.FIXED8 => "fixed8",
        _ => "",
    };

    public static Flag<QuantizationType> QuantizationTypeFlag(FlagSet flags, string name) =>
        flags.Custom(name, QuantizationType.FIXED8, "quantized type: fixed8 or fixed16.", ParseQuantizationType,
                     UnparseQuantizationType);
}

/// <summary>
/// The flags of mecari/japanese_populator_resources_flags.cc, accepted by the
/// binaries that link that library (mecari_train, japanese_build_base_model,
/// import_mozc_dic, make_mecab_unidic_model).
/// </summary>
public sealed class PopulatorResourcesFlags
{
    public const string Group = "mecari/japanese_populator_resources_flags.cc";

    private PopulatorResourcesFlags(FlagSet flags)
    {
        string group = flags.CurrentGroup;
        flags.CurrentGroup = Group;
        JapaneseSuffixWordVerbalizerDataPath = flags.String(
            "japanese_suffix_word_verbalizer_data_path", JapanesePopulatorResourcesFlags.JapaneseSuffixWordVerbalizerDataPath,
            "Path to the rules for number and counter suffix sandhi " +
            "(counter_suffix.SuffixWordVerbalizerData FlatBuffer).");
        JapaneseMonetaryDataPath = flags.String(
            "japanese_monetary_data_path", JapanesePopulatorResourcesFlags.JapaneseMonetaryDataPath,
            "Path to the Japanese monetary data (JapaneseMonetaryData FlatBuffer).");
        JapaneseTimeZoneDataPath = flags.String(
            "japanese_time_zone_data_path", JapanesePopulatorResourcesFlags.JapaneseTimeZoneDataPath,
            "Path to the Japanese time zone data (TimeZoneData FlatBuffer).");
        ForeignToKanaModelPath = flags.String(
            "foreign_to_kana_model_path", JapanesePopulatorResourcesFlags.ForeignToKanaModelPath,
            "Path to the ForeignToKanaModelData FlatBuffer binary.");
        flags.CurrentGroup = group;
    }

    public static PopulatorResourcesFlags Define(FlagSet flags) => new(flags);

    public Flag<string> JapaneseSuffixWordVerbalizerDataPath { get; }

    public Flag<string> JapaneseMonetaryDataPath { get; }

    public Flag<string> JapaneseTimeZoneDataPath { get; }

    public Flag<string> ForeignToKanaModelPath { get; }
}
