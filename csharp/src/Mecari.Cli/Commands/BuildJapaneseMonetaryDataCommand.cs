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

// C# port of mecari/semiotic/japanese_monetary_data/build_japanese_monetary_data_main.cc
// (logic: Mecari.Semiotic.BuildJapaneseMonetaryDataMain).

using Mecari.Semiotic;

namespace Mecari.Cli.Commands;

public static class BuildJapaneseMonetaryDataCommand
{
    public static Command Create() => new(
        "build_japanese_monetary_data", "mecari/semiotic/japanese_monetary_data/build_japanese_monetary_data_main.cc",
        "Builds the Japanese monetary data (JapaneseMonetaryDataBuffer FlatBuffer).",
        (f, ctx) =>
        {
            var iso4217Subunits100 = f.String("iso4217_subunits_100", "", "");
            var iso4217Subunits100EurozoneLegacy = f.String("iso4217_subunits_100_eurozone_legacy", "", "");
            var iso4217Subunits1000 = f.String("iso4217_subunits_1000", "", "");
            var iso4217Subunits5 = f.String("iso4217_subunits_5", "", "");
            var iso4217Subunits0 = f.String("iso4217_subunits_0", "", "");
            var symbolsToIso4217 = f.String("symbols_to_iso4217", "", "");
            var symbolsToIso4217WithCountry = f.String("symbols_to_iso4217_with_country", "", "");
            var symbolsToIso4217WithoutCountry = f.String("symbols_to_iso4217_without_country", "", "");
            var symbolsToSymbols = f.String("symbols_to_symbols", "",
                "Paths to mappings from symbols to symbols (symbol alisases).");
            var pronSubunitWithCountry = f.String("pron_subunit_with_country", "", "");
            var pronSubunitWithoutCountry = f.String("pron_subunit_without_country", "", "");
            var pronUnitWithCountry = f.String("pron_unit_with_country", "", "");
            var pronUnitWithoutCountry = f.String("pron_unit_without_country", "", "");
            var output = f.String("output", "", "");
            return _ =>
            {
                BuildJapaneseMonetaryDataMain.Run(new BuildJapaneseMonetaryDataMain.Options
                {
                    Iso4217Subunits100 = iso4217Subunits100,
                    Iso4217Subunits100EurozoneLegacy = iso4217Subunits100EurozoneLegacy,
                    Iso4217Subunits1000 = iso4217Subunits1000,
                    Iso4217Subunits5 = iso4217Subunits5,
                    Iso4217Subunits0 = iso4217Subunits0,
                    SymbolsToIso4217 = symbolsToIso4217,
                    SymbolsToIso4217WithCountry = symbolsToIso4217WithCountry,
                    SymbolsToIso4217WithoutCountry = symbolsToIso4217WithoutCountry,
                    SymbolsToSymbols = symbolsToSymbols,
                    PronSubunitWithCountry = pronSubunitWithCountry,
                    PronSubunitWithoutCountry = pronSubunitWithoutCountry,
                    PronUnitWithCountry = pronUnitWithCountry,
                    PronUnitWithoutCountry = pronUnitWithoutCountry,
                    Output = output,
                });
                return 0;
            };
        });
}
