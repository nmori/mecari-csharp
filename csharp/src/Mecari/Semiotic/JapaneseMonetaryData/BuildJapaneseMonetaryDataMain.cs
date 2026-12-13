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


// C# port of the flag handling of
// mecari/semiotic/japanese_monetary_data/build_japanese_monetary_data_main.cc
// (the build logic is `JapaneseMonetaryDataBuilder.Build`). The command-line
// front end is `mecari-cli build_japanese_monetary_data`.

using Mecari.Deps.Abseil;

namespace Mecari.Semiotic;

public static class BuildJapaneseMonetaryDataMain
{
    /// <summary>
    /// Command-line flags (absl flag names in the comments). Each value is a
    /// comma-separated list of file paths (C++ <c>io::GetFilenames</c>).
    /// </summary>
    public sealed record Options
    {
        /// <summary><c>--iso4217_subunits_100</c>.</summary>
        public string Iso4217Subunits100 { get; init; } = "";

        /// <summary><c>--iso4217_subunits_100_eurozone_legacy</c>.</summary>
        public string Iso4217Subunits100EurozoneLegacy { get; init; } = "";

        /// <summary><c>--iso4217_subunits_1000</c>.</summary>
        public string Iso4217Subunits1000 { get; init; } = "";

        /// <summary><c>--iso4217_subunits_5</c>.</summary>
        public string Iso4217Subunits5 { get; init; } = "";

        /// <summary><c>--iso4217_subunits_0</c>.</summary>
        public string Iso4217Subunits0 { get; init; } = "";

        /// <summary><c>--symbols_to_iso4217</c>.</summary>
        public string SymbolsToIso4217 { get; init; } = "";

        /// <summary><c>--symbols_to_iso4217_with_country</c>.</summary>
        public string SymbolsToIso4217WithCountry { get; init; } = "";

        /// <summary><c>--symbols_to_iso4217_without_country</c>.</summary>
        public string SymbolsToIso4217WithoutCountry { get; init; } = "";

        /// <summary><c>--symbols_to_symbols</c>: Paths to mappings from symbols to symbols (symbol alisases).</summary>
        public string SymbolsToSymbols { get; init; } = "";

        /// <summary><c>--pron_subunit_with_country</c>.</summary>
        public string PronSubunitWithCountry { get; init; } = "";

        /// <summary><c>--pron_subunit_without_country</c>.</summary>
        public string PronSubunitWithoutCountry { get; init; } = "";

        /// <summary><c>--pron_unit_with_country</c>.</summary>
        public string PronUnitWithCountry { get; init; } = "";

        /// <summary><c>--pron_unit_without_country</c>.</summary>
        public string PronUnitWithoutCountry { get; init; } = "";

        /// <summary><c>--output</c>.</summary>
        public string Output { get; init; } = "";
    }

    // C++ `LoadMappingsFromTsvFiles` / `LoadStringsFromTxtFiles` file part:
    // the contents of each file of the comma-separated list.
    private static void AddFiles(string pathsPatterns, List<ReadOnlyMemory<byte>> output)
    {
        foreach (string path in Io.GetFilenames(pathsPatterns))
        {
            output.Add(Filesystem.GetBinaryContents(path));
        }
    }

    /// <summary>Builds the <c>JapaneseMonetaryDataBuffer</c> from the files named by the flags.</summary>
    public static byte[] Build(Options options)
    {
        var inputs = new JapaneseMonetaryDataBuilder.Inputs();
        AddFiles(options.Iso4217Subunits100, inputs.Iso4217Subunits100);
        AddFiles(options.Iso4217Subunits100EurozoneLegacy, inputs.Iso4217Subunits100EurozoneLegacy);
        AddFiles(options.Iso4217Subunits1000, inputs.Iso4217Subunits1000);
        AddFiles(options.Iso4217Subunits5, inputs.Iso4217Subunits5);
        AddFiles(options.Iso4217Subunits0, inputs.Iso4217Subunits0);
        AddFiles(options.SymbolsToIso4217, inputs.SymbolsToIso4217);
        AddFiles(options.SymbolsToIso4217WithCountry, inputs.SymbolsToIso4217WithCountry);
        AddFiles(options.SymbolsToIso4217WithoutCountry, inputs.SymbolsToIso4217WithoutCountry);
        AddFiles(options.SymbolsToSymbols, inputs.SymbolsToSymbols);
        AddFiles(options.PronSubunitWithCountry, inputs.PronSubunitWithCountry);
        AddFiles(options.PronSubunitWithoutCountry, inputs.PronSubunitWithoutCountry);
        AddFiles(options.PronUnitWithCountry, inputs.PronUnitWithCountry);
        AddFiles(options.PronUnitWithoutCountry, inputs.PronUnitWithoutCountry);
        return JapaneseMonetaryDataBuilder.Build(inputs);
    }

    /// <summary>C++ <c>Run()</c>. Throws <see cref="StatusException"/>.</summary>
    public static void Run(Options options)
    {
        if (options.Output.Length == 0) throw Status.InvalidArgument("--output_path is required");
        Filesystem.SetContents(options.Output, Build(options));
    }
}
