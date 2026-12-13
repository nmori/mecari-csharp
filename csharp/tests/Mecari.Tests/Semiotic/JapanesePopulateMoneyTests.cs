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

// C# port of mecari/semiotic/japanese_populate_money_test.cc.
//
// C++ loads the genrule output japanese_monetary_data.bin; here the same data
// is built from the embedded sources (`JapaneseMonetaryData.Default`).

using Mecari.Semiotic;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.Semiotic;

public sealed class JapanesePopulateMoneyTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static string Run(string text, PronType pronType = PronType.Prons)
    {
        var lattice = new Lattice();
        lattice.SetText(text);
        var semioticPopulator = SemioticLatticePopulator.Create(lattice, pronType);
        JapanesePopulateMoney.PopulateMoney(JapaneseMonetaryData.Default,
                                            JapaneseNumericSpans.FindNumericSpans(lattice.Text), semioticPopulator);
        // We do not call `semioticPopulator.Finish();` in these tests
        // as we're interested in the unreachable nodes as well.
        return lattice.DebugString();
    }

    [Fact]
    public void Cardinal_IsoCode()
    {
        Assert.Equal("300JPY さんびゃく_1 えん_1 0 6 UNK MONEY\n" +
                     "300JPY さんびゃく_1 にほんえん_2 0 6 UNK MONEY_WITH_COUNTRY\n",
                     Run("300JPY"));
    }

    [Fact]
    public void Cardinal_Space_IsoCode()
    {
        Assert.Equal("300 JPY さんびゃく_1 えん_1 0 7 UNK MONEY\n" +
                     "300 JPY さんびゃく_1 にほんえん_2 0 7 UNK MONEY_WITH_COUNTRY\n",
                     Run("300 JPY"));
    }

    [Fact]
    public void IsoCode_Cardinal()
    {
        Assert.Equal("JPY300 さんびゃく_1 えん_1 0 6 UNK MONEY\n" +
                     "JPY300 さんびゃく_1 にほんえん_2 0 6 UNK MONEY_WITH_COUNTRY\n",
                     Run("JPY300"));
    }

    [Fact]
    public void IsoCode_Space_Cardinal()
    {
        Assert.Equal("JPY 300 さんびゃく_1 えん_1 0 7 UNK MONEY\n" +
                     "JPY 300 さんびゃく_1 にほんえん_2 0 7 UNK MONEY_WITH_COUNTRY\n",
                     Run("JPY 300"));
    }

    [Fact]
    public void Cardinal_SymbolAny()
    {
        Assert.Equal("300円 さんびゃく_1 えん_1 0 4 UNK MONEY\n", Run("300円"));
    }

    [Fact]
    public void Cardinal_SymbolWithOrWithoutCountry()
    {
        Assert.Equal("300DM さんびゃく_1 まるく_1 0 5 UNK MONEY\n" +
                     "300DM さんびゃく_1 どいつまるく_4 0 5 UNK MONEY_WITH_COUNTRY\n",
                     Run("300DM"));
    }

    [Fact]
    public void Cardinal_SymbolWithoutCountry()
    {
        Assert.Equal("300円 さんびゃく_1 えん_1 0 4 UNK MONEY\n", Run("300円"));
    }

    [Fact]
    public void Cardinal_SymbolWithCountry()
    {
        Assert.Equal("300日本円 さんびゃく_1 にほんえん_2 0 6 UNK MONEY_WITH_COUNTRY\n", Run("300日本円"));
    }

    [Fact]
    public void CardinalMan_SymbolWithoutCountry()
    {
        Assert.Equal("$3万 さん_0 まん_1 どる_1 0 3 UNK MONEY\n", Run("$3万"));
    }

    [Fact]
    public void CardinalMillion_SymbolWithoutCountry()
    {
        Assert.Equal("$3M さんびゃく_1 まん_1 どる_1 0 3 UNK MONEY\n", Run("$3M"));
    }

    [Fact]
    public void DecimalMan_SymbolWithoutCountry()
    {
        Assert.Equal("$3.2万 さん_0 てん_0 に_1 まん_1 どる_1 0 5 UNK MONEY_AS_DECIMAL\n", Run("$3.2万"));
    }

    [Fact]
    public void DecimalMillion_SymbolWithoutCountry()
    {
        Assert.Equal("$3.2M さんびゃく_1 に_1 じゅー_1 まん_1 どる_1 0 5 UNK" +
                     " MONEY_AS_DECIMAL\n",
                     Run("$3.2M"));
    }

    [Fact]
    public void DecimalSubunit_SymbolWithoutCountry()
    {
        Assert.Equal("$3.2 さん_0 どる_1 に_1 じゅっ_1 せんと_0 0 4 UNK MONEY\n" +
                     "$3.2 さん_0 てん_0 に_1 どる_1 0 4 UNK MONEY_AS_DECIMAL\n",
                     Run("$3.2"));
    }

    [Fact]
    public void Symbol_CardinalRange()
    {
        Assert.Equal("$300 さんびゃく_1 どる_1 0 4 UNK MONEY\n" +
                     "$300-400 さんびゃく_1 から_0 よんひゃく_1 どる_1 0 8 UNK MONEY\n",
                     Run("$300-400"));
    }

    [Fact]
    public void Symbol_CardinalDashNonRange()
    {
        Assert.Equal("¥500 ごひゃく_3 えん_1 0 4 UNK MONEY\n", Run("¥500-"));
    }

    [Fact]
    public void Symbol_DecimalRangeWithQuantity()
    {
        Assert.Equal(
            "$3.2 さん_0 どる_1 に_1 じゅっ_1 せんと_0 0 4 UNK MONEY\n" +
            "$3.2 さん_0 てん_0 に_1 どる_1 0 4 UNK MONEY_AS_DECIMAL\n" +
            "$3.2~4.5M さんびゃく_1 に_1 じゅー_1 まん_1" +
            " から_0" +
            " よんひゃく_1 ご_1 じゅー_1 まん_1 どる_1 0 9 UNK MONEY_AS_DECIMAL\n",
            Run("$3.2~4.5M"));
    }

    [Fact]
    public void TwoAmountsPrefixed()
    {
        Assert.Equal("$100 ひゃく_2 どる_1 0 4 UNK MONEY\n" +
                     "100 $ ひゃく_2 どる_1 1 6 UNK MONEY\n" +
                     "$200 にひゃく_3 どる_1 4 9 UNK MONEY\n",
                     Run("$100 $200"));
    }

    [Fact]
    public void TwoAmountsSuffixed()
    {
        Assert.Equal("100$ ひゃく_2 どる_1 0 4 UNK MONEY\n" +
                     "$ 200 にひゃく_3 どる_1 3 8 UNK MONEY\n" +
                     "200$ にひゃく_3 どる_1 4 9 UNK MONEY\n",
                     Run("100$ 200$"));
    }

    [Fact]
    public void LeftContextPunctuation()
    {
        Assert.Equal(
            "USD 201,142.84 に_1 じゅー_1 まん_1 せん_1 ひゃく_2 よん_1 じゅー_1" +
            " に_1 どる_1 はち_2 じゅー_1 よん_1 せんと_0 1 15 UNK MONEY\n" +
            "USD 201,142.84 に_1 じゅー_1 まん_1 せん_1 ひゃく_2 よん_1 じゅー_1" +
            " にー_1 てん_0 はち_2 よん_1 どる_1 1 15 UNK MONEY_AS_DECIMAL\n" +
            "USD 201,142.84 に_1 じゅー_1 まん_1 せん_1 ひゃく_2 よん_1 じゅー_1" +
            " に_1 あめりかどる_5 はち_2 じゅー_1 よん_1 せんと_0 1 15 UNK" +
            " MONEY_WITH_COUNTRY\n" +
            "USD 201,142.84 に_1 じゅー_1 まん_1 せん_1 ひゃく_2 よん_1 じゅー_1" +
            " にー_1 てん_0 はち_2 よん_1 あめりかどる_5 1 15 UNK" +
            " MONEY_WITH_COUNTRY_AS_DECIMAL\n",
            Run(":USD 201,142.84"));
    }

    [Fact]
    public void EurozoneLegacy_IsoPrefix()
    {
        Assert.Equal("", Run("ESP32"));
    }

    [Fact]
    public void ZeroZero()
    {
        Assert.Equal("00JPY ぜろ_1 えん_1 0 5 UNK MONEY\n" +
                     "00JPY ぜろ_1 にほんえん_2 0 5 UNK MONEY_WITH_COUNTRY\n",
                     Run("00JPY"));
    }

    [Fact]
    public void DecimalWithQuantityAndLeadingZeroFractionalPart()
    {
        Assert.Equal("1.05億米ドル いっ_2 てん_0 ぜろ_1 ご_1 おく_0 べーどる_1 0 8 UNK" +
                     " MONEY_WITH_COUNTRY_AS_DECIMAL\n",
                     Run("1.05億米ドル"));
    }

    [Fact]
    public void LargeDecimalWithQuantityAndLeadingZeroFractionalPart()
    {
        Assert.Equal("1兆1,892.05億米ドル いっちょー_0 せん_1 はっぴゃく_4 きゅー_1 " +
                     "じゅー_1 にー_1 てん_0 ぜろ_1 ご_1 おく_0 べーどる_1 0 14 UNK" +
                     " MONEY_WITH_COUNTRY_AS_DECIMAL\n",
                     Run("1兆1,892.05億米ドル"));
    }
}
