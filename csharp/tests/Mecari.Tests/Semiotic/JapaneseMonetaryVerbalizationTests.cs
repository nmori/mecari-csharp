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


// C# port of mecari/semiotic/japanese_monetary_verbalization_test.cc.
//
// The C++ test reads the genrule-built japanese_monetary_data.bin; the C#
// port builds the same buffer at runtime from the embedded source data
// (JapaneseMonetaryData.Default).

using Mecari.Semiotic;
using static Mecari.Semiotic.JapaneseMonetaryVerbalization;
using static Mecari.Tests.Semiotic.Testing.ReadingsMatcher;
using CurrencyUnitCountryVerbalizationType = global::mecari.CurrencyUnitCountryVerbalizationType;

namespace Mecari.Tests.Semiotic;

public sealed class VerbalizeMonetaryFromIso4217CodeTest
{
    private static JapaneseMonetaryData GetData() => JapaneseMonetaryData.Default;

    [Fact]
    public void Basic()
    {
        Assert.Equal(new[] { "さん", "どる" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "USD"u8, "3"u8, ""u8, ""u8)));

        // 20 cents
        Assert.Equal(new[] { "に", "じゅっ", "せんと" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "USD"u8, "0"u8, "20"u8, ""u8)));
        Assert.Equal(new[] { "に", "じゅっ", "せんと" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "USD"u8, "0"u8, "2"u8, ""u8)));

        Assert.Equal(new[] { "れー", "てん", "に", "どる" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "USD"u8, "0"u8, "20"u8, ""u8,
                                                               allowSubunits: false)));

        // We don't have country-specific USD subunits verbalization (e.g. US cents).
        Assert.Equal(new[] { "れー", "てん", "に", "あめりかどる" },
                     Readings(VerbalizeMonetaryFromIso4217Code(
                         GetData(), CurrencyUnitCountryVerbalizationType.WITH_COUNTRY, "USD"u8, "0"u8, "20"u8, ""u8,
                         allowSubunits: true, allowNonCountryStandaloneSubunits: false)));
    }

    [Fact]
    public void Sandhi()
    {
        Assert.Equal(new[] { "よ", "えん" },
                     Readings(VerbalizeMonetaryFromIso4217Code(
                         GetData(), CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY, "JPY"u8, "4"u8, ""u8, ""u8)));
        Assert.Equal(new[] { "じゅっ", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(
                         GetData(), CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY, "GBP"u8, "10"u8, ""u8,
                         ""u8)));
    }

    [Fact]
    public void Penny()
    {
        Assert.Equal(new[] { "いち", "ぺにー" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "0"u8, "01"u8, ""u8)));
        Assert.Equal(new[] { "じゅー", "ぺんす" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "0"u8, "1"u8, ""u8)));
    }

    [Fact]
    public void Quantity()
    {
        Assert.Equal(new[] { "じゅー", "おく", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "1"u8, ""u8, "十億"u8)));
        Assert.Equal(new[] { "ひゃく", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "1"u8, ""u8, "百"u8)));
        Assert.Equal(new[] { "せん", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "1"u8, ""u8, "千"u8)));
        Assert.Equal(new[] { "ひゃく", "まん", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "1"u8, ""u8, "百万"u8)));
        Assert.Equal(new[] { "じゅー", "おく", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "1"u8, ""u8, "十億"u8)));
        Assert.Equal(new[] { "いっちょー", "ぽんど" },
                     Readings(VerbalizeMonetaryFromIso4217Code(GetData(), CurrencyUnitCountryVerbalizationType.ANY,
                                                               "GBP"u8, "1"u8, ""u8, "兆"u8)));
        // billion trillion
    }

    [Fact]
    public void AllowSubunitWhenSubunitPronIsMissing()
    {
        // We're missing the subunit pronunciation information for "SVC".
        // The output should be a decimal pronunciation with the unit only (as if
        // `allow_subunits` were false).
        Assert.Equal(new[] { "れー", "てん", "いち", "ころん" },
                     Readings(VerbalizeMonetaryFromIso4217Code(
                         GetData(), CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY,
                         iso4217Code: "SVC"u8,
                         intPart: "0"u8,
                         fracPart: "10"u8,
                         quantity: ""u8,
                         allowSubunits: true,
                         allowNonCountryStandaloneSubunits: true,
                         pronType: PronType.Readings)));
    }
}
