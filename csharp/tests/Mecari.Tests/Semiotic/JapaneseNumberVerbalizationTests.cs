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

// C# port of mecari/semiotic/japanese_number_verbalization_test.cc.

using Mecari.Deps.Abseil;
using Mecari.Semiotic;
using Mecari.Tests.Semiotic.Testing;
using N = Mecari.Semiotic.JapaneseNumberVerbalization;

namespace Mecari.Tests.Semiotic;

public sealed class ArabicCardinalTest
{
    // `param`: true for VerbalizeArabicCardinal, false for VerbalizeMixedKanjiCardinal.
    private static List<string> CardinalReadings(bool param, string input, PronType pronType = PronType.Prons)
    {
        byte[] inputUtf8 = System.Text.Encoding.UTF8.GetBytes(input);
        try
        {
            return ReadingsMatcher.Readings(param ? N.VerbalizeArabicCardinal(inputUtf8, pronType)
                                  : N.VerbalizeMixedKanjiCardinal(inputUtf8, pronType));
        }
        catch (StatusException)
        {
            return [];
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Readings(bool param)
    {
        Assert.Equal(new[] { "ぜろ" }, CardinalReadings(param, "0"));
        Assert.Equal(new[] { "いち" }, CardinalReadings(param, "1"));
        Assert.Equal(new[] { "に" }, CardinalReadings(param, "2"));
        Assert.Equal(new[] { "さん" }, CardinalReadings(param, "3"));
        Assert.Equal(new[] { "よん" }, CardinalReadings(param, "4"));
        Assert.Equal(new[] { "ご" }, CardinalReadings(param, "5"));
        Assert.Equal(new[] { "ろく" }, CardinalReadings(param, "6"));
        Assert.Equal(new[] { "なな" }, CardinalReadings(param, "7"));
        Assert.Equal(new[] { "はち" }, CardinalReadings(param, "8"));
        Assert.Equal(new[] { "きゅー" }, CardinalReadings(param, "9"));
        Assert.Equal(new[] { "きゅう" }, CardinalReadings(param, "9", PronType.Readings));
        Assert.Equal(new[] { "じゅー" }, CardinalReadings(param, "10"));
        Assert.Equal(new[] { "じゅう" }, CardinalReadings(param, "10", PronType.Readings));
        Assert.Equal(new[] { "じゅー", "いち" }, CardinalReadings(param, "11"));
        Assert.Equal(new[] { "じゅー", "に" }, CardinalReadings(param, "12"));
        Assert.Equal(new[] { "じゅー", "さん" }, CardinalReadings(param, "13"));
        Assert.Equal(new[] { "じゅー", "よん" }, CardinalReadings(param, "14"));
        Assert.Equal(new[] { "じゅー", "ご" }, CardinalReadings(param, "15"));
        Assert.Equal(new[] { "じゅー", "ろく" }, CardinalReadings(param, "16"));
        Assert.Equal(new[] { "じゅー", "なな" }, CardinalReadings(param, "17"));
        Assert.Equal(new[] { "じゅー", "はち" }, CardinalReadings(param, "18"));
        Assert.Equal(new[] { "じゅー", "きゅー" }, CardinalReadings(param, "19"));
        Assert.Equal(new[] { "に", "じゅー" }, CardinalReadings(param, "20"));
        Assert.Equal(new[] { "に", "じゅー", "いち" }, CardinalReadings(param, "21"));
        Assert.Equal(new[] { "さん", "じゅー", "に" }, CardinalReadings(param, "32"));
        Assert.Equal(new[] { "よん", "じゅー", "さん" }, CardinalReadings(param, "43"));
        Assert.Equal(new[] { "ご", "じゅー", "よん" }, CardinalReadings(param, "54"));
        Assert.Equal(new[] { "ろく", "じゅー", "ご" }, CardinalReadings(param, "65"));
        Assert.Equal(new[] { "なな", "じゅー", "ろく" }, CardinalReadings(param, "76"));
        Assert.Equal(new[] { "はち", "じゅー", "なな" }, CardinalReadings(param, "87"));
        Assert.Equal(new[] { "きゅー", "じゅー", "はち" }, CardinalReadings(param, "98"));
        Assert.Equal(new[] { "ひゃく" }, CardinalReadings(param, "100"));
        Assert.Equal(new[] { "ひゃく", "いち" }, CardinalReadings(param, "101"));
        Assert.Equal(new[] { "ひゃく", "に" }, CardinalReadings(param, "102"));
        Assert.Equal(new[] { "ひゃく", "じゅー" }, CardinalReadings(param, "110"));
        Assert.Equal(new[] { "ひゃく", "じゅー", "に" }, CardinalReadings(param, "112"));
        Assert.Equal(new[] { "ひゃく", "に", "じゅー" }, CardinalReadings(param, "120"));
        Assert.Equal(new[] { "ひゃく", "に", "じゅー", "はち" }, CardinalReadings(param, "128"));
        Assert.Equal(new[] { "さんびゃく" }, CardinalReadings(param, "300"));
        Assert.Equal(new[] { "せん" }, CardinalReadings(param, "1000"));
        Assert.Equal(new[] { "にせん", "じゅー", "さん" }, CardinalReadings(param, "2013"));
        Assert.Equal(new[] { "にせん", "じゅう", "さん" }, CardinalReadings(param, "2013", PronType.Readings));
        Assert.Equal(new[] { "いち", "まん" }, CardinalReadings(param, "10000"));
        Assert.Equal(new[] { "いち", "まん", "にせん" }, CardinalReadings(param, "12000"));
        Assert.Equal(new[] { "に", "まん", "せん" }, CardinalReadings(param, "21000"));
        Assert.Equal(new[] { "じゅー", "まん" }, CardinalReadings(param, "100000"));
        Assert.Equal(new[] { "じゅー", "まん", "ひゃく" }, CardinalReadings(param, "100100"));
        Assert.Equal(new[] { "じゅー", "まん", "せん" }, CardinalReadings(param, "101000"));
        Assert.Equal(new[] { "ひゃく", "まん" }, CardinalReadings(param, "1000000"));
        Assert.Equal(new[] { "にひゃく", "まん" }, CardinalReadings(param, "2000000"));
        Assert.Equal(new[] { "いっせん", "まん" }, CardinalReadings(param, "10000000"));
        Assert.Equal(new[] { "きゅー", "おく" }, CardinalReadings(param, "900000000"));
        Assert.Equal(new[] { "きゅー", "おく", "ひゃく", "まん" }, CardinalReadings(param, "901000000"));
        Assert.Equal(new[] { "きゅー", "おく", "はっせん", "ななひゃく", "ろく", "じゅー", "ご", "まん", "よんせん", "さんびゃく", "に", "じゅー", "いち" }, CardinalReadings(param, "987654321"));
        Assert.Equal(new[] { "じゅー", "おく" }, CardinalReadings(param, "1000000000"));
        Assert.Equal(new[] { "に", "じゅー", "おく" }, CardinalReadings(param, "2000000000"));
        Assert.Equal(new[] { "きゅー", "じゅー", "はち", "おく", "ななせん", "ろっぴゃく", "ご", "じゅー", "よん", "まん", "さんぜん", "にひゃく", "きゅー", "じゅー", "いち" }, CardinalReadings(param, "9876543291"));
        Assert.Equal(new[] { "ひゃく", "おく" }, CardinalReadings(param, "10000000000"));
        Assert.Equal(new[] { "いっせん", "おく" }, CardinalReadings(param, "100000000000"));
        Assert.Equal(new[] { "いっせん", "おく", "いち" }, CardinalReadings(param, "100000000001"));
        Assert.Equal(new[] { "せん", "じゅー", "おく" }, CardinalReadings(param, "101000000000"));
        Assert.Equal(new[] { "せん", "に", "じゅー", "おく" }, CardinalReadings(param, "102000000000"));
        Assert.Equal(new[] { "いっちょー" }, CardinalReadings(param, "1000000000000"));
        Assert.Equal(new[] { "じゅっちょー" }, CardinalReadings(param, "10000000000000"));
        Assert.Equal(new[] { "ごせん", "ちょー" }, CardinalReadings(param, "5000000000000000"));
        Assert.Equal(new[] { "いっけー" }, CardinalReadings(param, "10000000000000000"));
        Assert.Equal(new[] { "にけー" }, CardinalReadings(param, "20000000000000000"));
        Assert.Equal(new[] { "さんけー" }, CardinalReadings(param, "30000000000000000"));
        Assert.Equal(new[] { "よんけー" }, CardinalReadings(param, "40000000000000000"));
        Assert.Equal(new[] { "ごけー" }, CardinalReadings(param, "50000000000000000"));
        Assert.Equal(new[] { "ろっけー" }, CardinalReadings(param, "60000000000000000"));
        Assert.Equal(new[] { "ななけー" }, CardinalReadings(param, "70000000000000000"));
        Assert.Equal(new[] { "はっけー" }, CardinalReadings(param, "80000000000000000"));
        Assert.Equal(new[] { "きゅーけー" }, CardinalReadings(param, "90000000000000000"));
        Assert.Equal(new[] { "じゅっけー" }, CardinalReadings(param, "100000000000000000"));
        Assert.Equal(new[] { "ひゃっ", "けー" }, CardinalReadings(param, "1000000000000000000"));
        Assert.Equal(new[] { "にひゃっ", "けー" }, CardinalReadings(param, "2000000000000000000"));
        Assert.Equal(new[] { "さんびゃっ", "けー" }, CardinalReadings(param, "3000000000000000000"));
        Assert.Equal(new[] { "さんぜん", "けー" }, CardinalReadings(param, "30000000000000000000"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SenIssen(bool param)
    {
        Assert.Equal(new[] { "いっせん", "まん" }, CardinalReadings(param, "10000000"));
        Assert.Equal(new[] { "いっせん", "まん", "いち" }, CardinalReadings(param, "10000001"));
        Assert.Equal(new[] { "いっせん", "まん", "じゅー" }, CardinalReadings(param, "10000010"));
        Assert.Equal(new[] { "いっせん", "まん", "ひゃく" }, CardinalReadings(param, "10000100"));
        Assert.Equal(new[] { "いっせん", "まん", "せん" }, CardinalReadings(param, "10001000"));
        Assert.Equal(new[] { "せん", "いち", "まん" }, CardinalReadings(param, "10010000"));
        Assert.Equal(new[] { "せん", "じゅー", "まん" }, CardinalReadings(param, "10100000"));
        Assert.Equal(new[] { "せん", "ひゃく", "まん" }, CardinalReadings(param, "11000000"));
        Assert.Equal(new[] { "せん", "ななひゃく", "まん" }, CardinalReadings(param, "17000000"));
        Assert.Equal(new[] { "いっせん", "おく" }, CardinalReadings(param, "100000000000"));
        Assert.Equal(new[] { "いっせん", "おく", "いち" }, CardinalReadings(param, "100000000001"));
        Assert.Equal(new[] { "いっせん", "おく", "じゅー" }, CardinalReadings(param, "100000000010"));
        Assert.Equal(new[] { "いっせん", "おく", "ひゃく" }, CardinalReadings(param, "100000000100"));
        Assert.Equal(new[] { "いっせん", "おく", "せん" }, CardinalReadings(param, "100000001000"));
        Assert.Equal(new[] { "いっせん", "おく", "いち", "まん" }, CardinalReadings(param, "100000010000"));
        Assert.Equal(new[] { "いっせん", "おく", "じゅー", "まん" }, CardinalReadings(param, "100000100000"));
        Assert.Equal(new[] { "いっせん", "おく", "ひゃく", "まん" }, CardinalReadings(param, "100001000000"));
        Assert.Equal(new[] { "いっせん", "おく", "いっせん", "まん" }, CardinalReadings(param, "100010000000"));
        Assert.Equal(new[] { "せん", "いち", "おく" }, CardinalReadings(param, "100100000000"));
        Assert.Equal(new[] { "せん", "じゅー", "おく" }, CardinalReadings(param, "101000000000"));
        Assert.Equal(new[] { "せん", "ひゃく", "おく" }, CardinalReadings(param, "110000000000"));
    }
}

internal static class ParseMixedKanjiCardinalHelper
{
    public static string ParseMixedKanjiCardinalStr(string input)
    {
        if (!N.TryParseMixedKanjiCardinal(System.Text.Encoding.UTF8.GetBytes(input), out List<byte> digits, out _))
            return "";
        return DigitsExtensions.DigitsToString(digits.AsDigitsSpan());
    }
}

public sealed class JapaneseUtilTest
{
    private static string ParseMixedKanjiCardinalStr(string input) =>
        ParseMixedKanjiCardinalHelper.ParseMixedKanjiCardinalStr(input);

    [Fact]
    public void ParseMixedKanjiCardinal()
    {
        Assert.Equal("1", ParseMixedKanjiCardinalStr("一"));
        Assert.Equal("2", ParseMixedKanjiCardinalStr("二"));
        Assert.Equal("3", ParseMixedKanjiCardinalStr("三"));
        Assert.Equal("4", ParseMixedKanjiCardinalStr("四"));
        Assert.Equal("5", ParseMixedKanjiCardinalStr("五"));
        Assert.Equal("6", ParseMixedKanjiCardinalStr("六"));
        Assert.Equal("7", ParseMixedKanjiCardinalStr("七"));
        Assert.Equal("8", ParseMixedKanjiCardinalStr("八"));
        Assert.Equal("9", ParseMixedKanjiCardinalStr("九"));
        Assert.Equal("10", ParseMixedKanjiCardinalStr("十"));
        Assert.Equal("15", ParseMixedKanjiCardinalStr("十五"));
        Assert.Equal("20", ParseMixedKanjiCardinalStr("二十"));
        Assert.Equal("21", ParseMixedKanjiCardinalStr("二十一"));
        Assert.Equal("29", ParseMixedKanjiCardinalStr("二十九"));
        Assert.Equal("30", ParseMixedKanjiCardinalStr("三十"));
        Assert.Equal("36", ParseMixedKanjiCardinalStr("三十六"));
        Assert.Equal("40", ParseMixedKanjiCardinalStr("四十"));
        Assert.Equal("48", ParseMixedKanjiCardinalStr("四十八"));
        Assert.Equal("50", ParseMixedKanjiCardinalStr("五十"));
        Assert.Equal("51", ParseMixedKanjiCardinalStr("五十一"));
        Assert.Equal("60", ParseMixedKanjiCardinalStr("六十"));
        Assert.Equal("67", ParseMixedKanjiCardinalStr("六十七"));
        Assert.Equal("70", ParseMixedKanjiCardinalStr("七十"));
        Assert.Equal("73", ParseMixedKanjiCardinalStr("七十三"));
        Assert.Equal("80", ParseMixedKanjiCardinalStr("八十"));
        Assert.Equal("82", ParseMixedKanjiCardinalStr("八十二"));
        Assert.Equal("90", ParseMixedKanjiCardinalStr("九十"));
        Assert.Equal("94", ParseMixedKanjiCardinalStr("九十四"));
        Assert.Equal("100", ParseMixedKanjiCardinalStr("百"));
        Assert.Equal("103", ParseMixedKanjiCardinalStr("百三"));
        Assert.Equal("127", ParseMixedKanjiCardinalStr("百二十七"));
        Assert.Equal("200", ParseMixedKanjiCardinalStr("二百"));
        Assert.Equal("240", ParseMixedKanjiCardinalStr("二百四十"));
        Assert.Equal("289", ParseMixedKanjiCardinalStr("二百八十九"));
        Assert.Equal("500", ParseMixedKanjiCardinalStr("五百"));
        Assert.Equal("1000", ParseMixedKanjiCardinalStr("千"));
        Assert.Equal("1000", ParseMixedKanjiCardinalStr("一千"));
        Assert.Equal("2000", ParseMixedKanjiCardinalStr("二千"));
        Assert.Equal("10000", ParseMixedKanjiCardinalStr("一万"));
        Assert.Equal("20000", ParseMixedKanjiCardinalStr("二万"));
        Assert.Equal("10505", ParseMixedKanjiCardinalStr("一万五百五"));
        Assert.Equal("21024", ParseMixedKanjiCardinalStr("二万千二十四"));
        Assert.Equal("21024", ParseMixedKanjiCardinalStr("二万一千二十四"));
        Assert.Equal("100000", ParseMixedKanjiCardinalStr("十万"));
        Assert.Equal("200000", ParseMixedKanjiCardinalStr("二十万"));
        Assert.Equal("1000000000", ParseMixedKanjiCardinalStr("十億"));
        Assert.Equal("1010001000", ParseMixedKanjiCardinalStr("十億一千万千"));
        Assert.Equal("1010001000", ParseMixedKanjiCardinalStr("十億一千万一千"));
        Assert.Equal("1000000000000", ParseMixedKanjiCardinalStr("一兆"));
        Assert.Equal("10000", ParseMixedKanjiCardinalStr("壱万"));
        Assert.Equal("20000", ParseMixedKanjiCardinalStr("弐万"));
        Assert.Equal("30000", ParseMixedKanjiCardinalStr("参万"));
        Assert.Equal("100000", ParseMixedKanjiCardinalStr("拾万"));
        Assert.Equal("200000", ParseMixedKanjiCardinalStr("弐拾万"));
        Assert.Equal("300000", ParseMixedKanjiCardinalStr("参拾万"));
        Assert.Equal("10000", ParseMixedKanjiCardinalStr("壱万"));
        Assert.Equal("20000", ParseMixedKanjiCardinalStr("弐万"));
        Assert.Equal("30000", ParseMixedKanjiCardinalStr("参万"));
        Assert.Equal("100000", ParseMixedKanjiCardinalStr("拾万"));
        Assert.Equal("200000", ParseMixedKanjiCardinalStr("弐拾万"));
        Assert.Equal("300000", ParseMixedKanjiCardinalStr("参拾万"));
        Assert.Equal("10000", ParseMixedKanjiCardinalStr("1万"));
        Assert.Equal("20000", ParseMixedKanjiCardinalStr("2万"));
        Assert.Equal("10505", ParseMixedKanjiCardinalStr("1万505"));
        Assert.Equal("21024", ParseMixedKanjiCardinalStr("2万1024"));
        Assert.Equal("1000000000", ParseMixedKanjiCardinalStr("10億"));
        Assert.Equal("10000000000", ParseMixedKanjiCardinalStr("100億"));
        Assert.Equal("1010001000", ParseMixedKanjiCardinalStr("10億1000万1000"));

        // Numbers cannot starts with kanji powers >4.
        Assert.Equal("", ParseMixedKanjiCardinalStr("万"));
        Assert.Equal("", ParseMixedKanjiCardinalStr("兆"));
        Assert.Equal("", ParseMixedKanjiCardinalStr("億"));
        Assert.Equal("", ParseMixedKanjiCardinalStr("京"));

        // Numbers without Kanji
        string[] arabicNumbers =
        [
            "0",
            "1",
            "2",
            "3",
            "4",
            "5",
            "6",
            "7",
            "8",
            "9",
            "10",
            "11",
            "12",
            "13",
            "14",
            "15",
            "16",
            "17",
            "18",
            "19",
            "20",
            "21",
            "32",
            "43",
            "54",
            "65",
            "76",
            "87",
            "98",
            "100",
            "101",
            "102",
            "110",
            "112",
            "120",
            "128",
            "300",
            "1000",
            "10000",
            "12000",
            "21000",
            "100000",
            "100100",
            "101000",
            "1000000",
            "2000000",
            "10000000",
            "900000000",
            "901000000",
            "987654321",
            "1000000000",
            "2000000000",
            "9876543291",
            "10000000000",
            "100000000000",
            "100000000001",
            "101000000000",
            "102000000000",
            "1000000000000",
            "10000000000000",
            "5000000000000000",
        ];
        foreach (string num in arabicNumbers)
        {
            Assert.Equal(num, ParseMixedKanjiCardinalStr(num));
        }
    }

    [Fact]
    public void HundredTeen_b143533097()
    {
        Assert.Equal("119", ParseMixedKanjiCardinalStr("百十九"));
        Assert.Equal("111", ParseMixedKanjiCardinalStr("百十一"));
    }
}

public sealed class JaaneseUtilTest
{
    [Fact]
    public void ParseMixedKanjiCardinal_Invalid()
    {
        Assert.Throws<StatusException>(() => { N.ParseMixedKanjiCardinal(""u8); });
        Assert.Throws<StatusException>(() => { N.ParseMixedKanjiCardinal(" "u8); });
        Assert.Throws<StatusException>(() => { N.ParseMixedKanjiCardinal("`"u8); });
        Assert.Throws<StatusException>(() => { N.ParseMixedKanjiCardinal(",,,"u8); });
    }
}

public sealed class ArabicDecimalTest
{
    // `param`: true for VerbalizeArabicDecimal, false for VerbalizeMixedKanjiDecimal.
    private static List<string> DecimalReadings(bool param, string input, string quantity = "")
    {
        byte[] inputUtf8 = System.Text.Encoding.UTF8.GetBytes(input);
        byte[] quantityUtf8 = System.Text.Encoding.UTF8.GetBytes(quantity);
        return ReadingsMatcher.Readings(param
            ? N.VerbalizeArabicDecimal(inputUtf8, quantityUtf8, omitNilFracPart: false,
                                       omitTrailingFracPartZeroes: false, PronType.Prons)
            : N.VerbalizeMixedKanjiDecimal(inputUtf8, quantityUtf8, omitNilFracPart: false,
                                           omitTrailingFracPartZeroes: false, PronType.Prons));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Readings(bool param)
    {
        Assert.Equal(new[] { "いっ", "てん", "ご" }, DecimalReadings(param, "1.5"));
        Assert.Equal(new[] { "よん", "てん", "きゅー" }, DecimalReadings(param, "4.9"));
        Assert.Equal(new[] { "きゅー", "てん", "ぜろ" }, DecimalReadings(param, "9.0"));
        Assert.Equal(new[] { "はっ", "てん", "ご" }, DecimalReadings(param, "8.5"));
        Assert.Equal(new[] { "はっ", "てん", "ごー", "はち" }, DecimalReadings(param, "8.58"));
        Assert.Equal(new[] { "はっ", "てん", "ごー", "はち", "にー" }, DecimalReadings(param, "8.582"));
        Assert.Equal(new[] { "はっ", "てん", "ごー", "はち", "にー", "ぜろ" }, DecimalReadings(param, "8.5820"));
        Assert.Equal(new[] { "はっ", "てん", "ごー", "はち", "にー", "ぜろ", "はち" }, DecimalReadings(param, "8.58208"));
        Assert.Equal(new[] { "さん", "てん", "さん" }, DecimalReadings(param, "3.3"));
        Assert.Equal(new[] { "ろく", "てん", "ご" }, DecimalReadings(param, "6.5"));
        Assert.Equal(new[] { "ろく", "てん", "ごー", "ろく" }, DecimalReadings(param, "6.56"));
        Assert.Equal(new[] { "ろく", "てん", "ごー", "ろく", "にー" }, DecimalReadings(param, "6.562"));
        Assert.Equal(new[] { "ろく", "てん", "ごー", "ろく", "にー", "いち" }, DecimalReadings(param, "6.5621"));
        Assert.Equal(new[] { "ろく", "てん", "ごー", "ろく", "にー", "いち", "にー" }, DecimalReadings(param, "6.56212"));
        Assert.Equal(new[] { "れー", "てん", "れー", "いち", "れー" }, DecimalReadings(param, "0.010"));
        Assert.Equal(new[] { "れー", "てん", "きゅー" }, DecimalReadings(param, "0.9"));
        Assert.Equal(new[] { "にひゃく", "ごー", "てん", "ごー", "にー" }, DecimalReadings(param, "205.52"));
        Assert.Equal(new[] { "ご", "じゅー", "にー", "てん", "に" }, DecimalReadings(param, "52.2"));
        Assert.Equal(new[] { "よん", "てん", "きゅー", "ちょー" }, DecimalReadings(param, "4.9", "兆"));
        Assert.Equal(new[] { "さん", "てん", "ぜろ", "いち", "おく" }, DecimalReadings(param, "3.01", "億"));
        Assert.Equal(new[] { "ごひゃく", "じゅー", "はっ", "てん", "ご", "まん" }, DecimalReadings(param, "518.5", "万"));
        Assert.Equal(new[] { "きゅー", "てん", "に", "せん" }, DecimalReadings(param, "9.2", "千"));
        Assert.Equal(new[] { "じゅー", "いっ", "てん", "いっせん" }, DecimalReadings(param, "11.1", "千"));
        Assert.Equal(new[] { "じゅっ", "てん", "よん", "せん" }, DecimalReadings(param, "10.4", "千"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QuantityMillion(bool param)
    {
        Assert.Equal(new[] { "さんびゃく", "に", "じゅー", "まん" }, DecimalReadings(param, "3.2", "百万"));
        Assert.Equal(new[] { "きゅーひゃく", "に", "じゅー", "まん" }, DecimalReadings(param, "9.2", "百万"));
        Assert.Equal(new[] { "きゅーひゃく", "さん", "じゅー", "まん" }, DecimalReadings(param, "9.3", "百万"));
        Assert.Equal(new[] { "きゅーひゃく", "ろく", "じゅー", "まん" }, DecimalReadings(param, "9.6", "百万"));
        Assert.Equal(new[] { "きゅーひゃく", "はち", "じゅー", "まん" }, DecimalReadings(param, "9.8", "百万"));
        Assert.Equal(new[] { "に", "おく" }, DecimalReadings(param, "200.0", "百万"));
        Assert.Equal(new[] { "に", "おく", "ひゃく", "ご", "じゅー", "まん" }, DecimalReadings(param, "201.5", "百万"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QuantityTenMillion(bool param)
    {
        Assert.Equal(new[] { "きゅーせん", "ひゃく", "まん" }, DecimalReadings(param, "9.1", "千万"));
        Assert.Equal(new[] { "きゅーせん", "にひゃく", "まん" }, DecimalReadings(param, "9.2", "千万"));
        Assert.Equal(new[] { "きゅーせん", "さんびゃく", "まん" }, DecimalReadings(param, "9.3", "千万"));
        Assert.Equal(new[] { "きゅーせん", "はっぴゃく", "まん" }, DecimalReadings(param, "9.8", "千万"));
        Assert.Equal(new[] { "いち", "おく", "せん", "はっぴゃく", "まん" }, DecimalReadings(param, "11.8", "千万"));
        Assert.Equal(new[] { "さん", "おく" }, DecimalReadings(param, "30.0", "千万"));
        Assert.Equal(new[] { "さん", "おく", "さんぜん", "ごひゃく", "まん" }, DecimalReadings(param, "33.5", "千万"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QuantityTenQuadrillion(bool param)
    {
        Assert.Equal(new[] { "きゅー", "てん", "いち", "けー" }, DecimalReadings(param, "9.1", "京"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QuantityBillion(bool param)
    {
        Assert.Equal(new[] { "さん", "じゅー", "に", "おく" }, DecimalReadings(param, "3.2", "十億"));
    }
}

public sealed class VerbalizedMixedKanjiDecimal
{
    [Fact]
    public void Readings()
    {
        Assert.Equal(new[] { "れー", "てん", "れー" }, ReadingsMatcher.Readings(N.VerbalizeMixedKanjiDecimal("0.0"u8, /*quantity=*/""u8, /*omit_nil_frac_part=*/false, /*omit_trailing_frac_part_zeroes=*/false, PronType.Prons)));
        Assert.Equal(new[] { "さん", "まん", "てん", "きゅー" }, ReadingsMatcher.Readings(N.VerbalizeMixedKanjiDecimal("3万.9"u8, /*quantity=*/""u8, /*omit_nil_frac_part=*/false, /*omit_trailing_frac_part_zeroes=*/false, PronType.Prons)));
    }
}

public sealed class VerbalizeArabicDecimal
{
    [Fact]
    public void ZeroOmission()
    {
        Assert.Equal(new[] { "さん" }, ReadingsMatcher.Readings(N.VerbalizeArabicDecimal("3.00"u8, /*quantity=*/""u8, /*omit_nil_frac_part=*/true, /*omit_trailing_frac_part_zeroes=*/false, PronType.Prons)));
        Assert.Equal(new[] { "さん" }, ReadingsMatcher.Readings(N.VerbalizeArabicDecimal("3.00"u8, ""u8, /*omit_nil_frac_part=*/true, /*omit_trailing_frac_part_zeroes=*/true, PronType.Prons)));
        Assert.Equal(new[] { "さん", "てん", "ぜろ" }, ReadingsMatcher.Readings(N.VerbalizeArabicDecimal("3.00"u8, ""u8, /*omit_nil_frac_part=*/false, /*omit_trailing_frac_part_zeroes=*/true, PronType.Prons)));
        Assert.Equal(new[] { "さん", "てん", "ぜろ", "ぜろ" }, ReadingsMatcher.Readings(N.VerbalizeArabicDecimal("3.00"u8, ""u8, /*omit_nil_frac_part=*/false, /*omit_trailing_frac_part_zeroes=*/false, PronType.Prons)));
        Assert.Equal(new[] { "さん", "てん", "いち" }, ReadingsMatcher.Readings(N.VerbalizeArabicDecimal("3.100"u8, ""u8, /*omit_nil_frac_part=*/true, /*omit_trailing_frac_part_zeroes=*/true, PronType.Prons)));
    }
}
