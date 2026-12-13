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

// C# port of mecari/semiotic/japanese_numeric_spans_test.cc.

using Mecari.Semiotic;

namespace Mecari.Tests.Semiotic;

public sealed class JapaneseNumericSpansTest
{
    private static List<string> NumericSpans(string input)
    {
        Text text = Text.FromUTF8(input);
        var textSlice = new TextSlice(text);
        List<NumericSpan> spans = JapaneseNumericSpans.FindNumericSpans(textSlice);
        var result = new List<string>(spans.Count);
        foreach (NumericSpan span in spans)
        {
            result.Add(span.DebugString(textSlice));
        }
        return result;
    }

    [Fact]
    public void TestEmpty()
    {
        Assert.Empty(NumericSpans(""));
        Assert.Empty(NumericSpans(" "));
        Assert.Empty(NumericSpans("Hello"));
    }

    [Fact]
    public void TestArabicCardinals()
    {
        Assert.Equal(new[] { "[0] 0" }, NumericSpans("0"));
        Assert.Equal(new[] { "[1] 1" }, NumericSpans("1"));
        Assert.Equal(new[] { "[10] 10" }, NumericSpans("10"));
        Assert.Equal(new[] { "[10,100] 10100 group_separator=[,]" }, NumericSpans("10,100"));
    }

    [Fact]
    public void TestArabicCardinalsWithContext()
    {
        Assert.Equal(new[] { "[1] 1" }, NumericSpans("H1B"));
    }

    [Fact]
    public void TestNotArabicCardinalWithGroupSeparators()
    {
        Assert.Equal(new[] { "[1] 1", "[10] 10", "[100] 100" }, NumericSpans("1,10,100"));
        Assert.Equal(new[] { "[1] 1", "[10] 10", "[100] 100" }, NumericSpans("1,10,100."));
    }

    [Fact]
    public void TestArabicDecimals()
    {
        Assert.Equal(new[] { "[1] 1 is_decimal_int", "[2] 2 is_decimal_frac" }, NumericSpans("1.2"));
        Assert.Equal(new[] { "[1] 1 is_decimal_int", "[2] 2 is_decimal_frac" }, NumericSpans("1.2."));
        Assert.Equal(new[] { "[1] 1", "[2] 2", "[3] 3" }, NumericSpans("1.2.3"));
        Assert.Equal(new[] { "[0] 0 is_decimal_int", "[05] 05 is_decimal_frac" }, NumericSpans("0.05"));
    }

    [Fact]
    public void TestArabicDecimalFollowedByKanjiDigit()
    {
        Assert.Equal(new[] { "[18] 18 is_decimal_int", "[01] 01 is_decimal_frac", "[二] 2 has_kanji_digit" }, NumericSpans("18.01二"));
    }

    [Fact]
    public void TestArabicDecimalWithMiddleDotFollowedByPercent()
    {
        Assert.Equal(new[] { "[10] 10 is_decimal_int", "[2] 2 is_decimal_frac" }, NumericSpans("10・2%"));
    }

    [Fact]
    public void TestCommaSpaceListOfCardinals()
    {
        Assert.Equal(new[] { "[2] 2", " [2000] 2000" }, NumericSpans("2, 2000"));
    }

    [Fact]
    public void TestListOfCardinalsAndDecimals()
    {
        Assert.Equal(new[] { "[1] 1", "[10] 10", "[100] 100 is_decimal_int", "[5] 5 is_decimal_frac" }, NumericSpans("1,10,100.5"));
    }

    [Fact]
    public void TestListOfArabicDecimals()
    {
        Assert.Equal(new[] { "[1] 1 is_decimal_int", "[2] 2 is_decimal_frac", "[100] 100 is_decimal_int", "[5] 5 is_decimal_frac" }, NumericSpans("1.2,100.5"));
    }

    [Fact]
    public void TestDecimal()
    {
        Assert.Equal(new[] { "[2] 2 is_decimal_int", "[05] 05 is_decimal_frac" }, NumericSpans("2.05"));
    }

    [Fact]
    public void TestDecimalWithQuantity()
    {
        Assert.Equal(new[] { "[2] 2 is_decimal_int", "[5万] 5 has_kanji_power is_decimal_frac(万)" }, NumericSpans("2.5万"));
        Assert.Equal(new[] { "[2] 2 is_decimal_int", "[05万] 05 has_kanji_power is_decimal_frac(万)" }, NumericSpans("2.05万"));
    }

    [Fact]
    public void TestDecimalFollowedByInteger()
    {
        Assert.Equal(new[] { "[2] 2 is_decimal_int", "[5] 5 is_decimal_frac", " [3000] 3000" }, NumericSpans("2.5 3000"));
        Assert.Equal(new[] { "[2] 2 is_decimal_int", "[5] 5 is_decimal_frac", " [3,000] 3000 group_separator=[,]" }, NumericSpans("2.5 3,000"));
    }

    [Fact]
    public void TestNotArabicDecimals()
    {
        Assert.Equal(new[] { "[1] 1", "[2] 2", "[3] 3" }, NumericSpans("1.2.3"));
        Assert.Equal(new[] { "[1] 1", "[2] 2" }, NumericSpans(".1.2"));
        Assert.Equal(new[] { "[00] 00", "[05] 05" }, NumericSpans("00.05"));
    }

    [Fact]
    public void TestMixedKanjiCardinalsWithoutGroupSeparator()
    {
        Assert.Equal(new[] { "[一] 1 has_kanji_digit" }, NumericSpans("一"));
        Assert.Equal(new[] { "[二] 2 has_kanji_digit" }, NumericSpans("二"));
        Assert.Equal(new[] { "[三] 3 has_kanji_digit" }, NumericSpans("三"));
        Assert.Equal(new[] { "[四] 4 has_kanji_digit" }, NumericSpans("四"));
        Assert.Equal(new[] { "[五] 5 has_kanji_digit" }, NumericSpans("五"));
        Assert.Equal(new[] { "[六] 6 has_kanji_digit" }, NumericSpans("六"));
        Assert.Equal(new[] { "[七] 7 has_kanji_digit" }, NumericSpans("七"));
        Assert.Equal(new[] { "[八] 8 has_kanji_digit" }, NumericSpans("八"));
        Assert.Equal(new[] { "[九] 9 has_kanji_digit" }, NumericSpans("九"));
        Assert.Equal(new[] { "[十] 10 has_kanji_power" }, NumericSpans("十"));
        Assert.Equal(new[] { "[十五] 15 has_kanji_digit has_kanji_power" }, NumericSpans("十五"));
        Assert.Equal(new[] { "[二十] 20 has_kanji_digit has_kanji_power" }, NumericSpans("二十"));
        Assert.Equal(new[] { "[二十一] 21 has_kanji_digit has_kanji_power" }, NumericSpans("二十一"));
        Assert.Equal(new[] { "[二十九] 29 has_kanji_digit has_kanji_power" }, NumericSpans("二十九"));
        Assert.Equal(new[] { "[三十] 30 has_kanji_digit has_kanji_power" }, NumericSpans("三十"));
        Assert.Equal(new[] { "[三十六] 36 has_kanji_digit has_kanji_power" }, NumericSpans("三十六"));
        Assert.Equal(new[] { "[四十] 40 has_kanji_digit has_kanji_power" }, NumericSpans("四十"));
        Assert.Equal(new[] { "[四十八] 48 has_kanji_digit has_kanji_power" }, NumericSpans("四十八"));
        Assert.Equal(new[] { "[五十] 50 has_kanji_digit has_kanji_power" }, NumericSpans("五十"));
        Assert.Equal(new[] { "[五十一] 51 has_kanji_digit has_kanji_power" }, NumericSpans("五十一"));
        Assert.Equal(new[] { "[六十] 60 has_kanji_digit has_kanji_power" }, NumericSpans("六十"));
        Assert.Equal(new[] { "[六十七] 67 has_kanji_digit has_kanji_power" }, NumericSpans("六十七"));
        Assert.Equal(new[] { "[七十] 70 has_kanji_digit has_kanji_power" }, NumericSpans("七十"));
        Assert.Equal(new[] { "[七十三] 73 has_kanji_digit has_kanji_power" }, NumericSpans("七十三"));
        Assert.Equal(new[] { "[八十] 80 has_kanji_digit has_kanji_power" }, NumericSpans("八十"));
        Assert.Equal(new[] { "[八十二] 82 has_kanji_digit has_kanji_power" }, NumericSpans("八十二"));
        Assert.Equal(new[] { "[九十] 90 has_kanji_digit has_kanji_power" }, NumericSpans("九十"));
        Assert.Equal(new[] { "[九十四] 94 has_kanji_digit has_kanji_power" }, NumericSpans("九十四"));
        Assert.Equal(new[] { "[百] 100 has_kanji_power" }, NumericSpans("百"));
        Assert.Equal(new[] { "[百三] 103 has_kanji_digit has_kanji_power" }, NumericSpans("百三"));
        Assert.Equal(new[] { "[百二十七] 127 has_kanji_digit has_kanji_power" }, NumericSpans("百二十七"));
        Assert.Equal(new[] { "[二百] 200 has_kanji_digit has_kanji_power" }, NumericSpans("二百"));
        Assert.Equal(new[] { "[二百四十] 240 has_kanji_digit has_kanji_power" }, NumericSpans("二百四十"));
        Assert.Equal(new[] { "[二百八十九] 289 has_kanji_digit has_kanji_power" }, NumericSpans("二百八十九"));
        Assert.Equal(new[] { "[五百] 500 has_kanji_digit has_kanji_power" }, NumericSpans("五百"));
        Assert.Equal(new[] { "[千] 1000 has_kanji_power" }, NumericSpans("千"));
        Assert.Equal(new[] { "[一千] 1000 has_kanji_digit has_kanji_power" }, NumericSpans("一千"));
        Assert.Equal(new[] { "[二千] 2000 has_kanji_digit has_kanji_power" }, NumericSpans("二千"));
        Assert.Equal(new[] { "[一万] 10000 has_kanji_digit has_kanji_power" }, NumericSpans("一万"));
        Assert.Equal(new[] { "[二万] 20000 has_kanji_digit has_kanji_power" }, NumericSpans("二万"));
        Assert.Equal(new[] { "[一万五百五] 10505 has_kanji_digit has_kanji_power" }, NumericSpans("一万五百五"));
        Assert.Equal(new[] { "[二万千二十四] 21024 has_kanji_digit has_kanji_power" }, NumericSpans("二万千二十四"));
        Assert.Equal(new[] { "[二万一千二十四] 21024 has_kanji_digit has_kanji_power" }, NumericSpans("二万一千二十四"));
        Assert.Equal(new[] { "[十万] 100000 has_kanji_power" }, NumericSpans("十万"));
        Assert.Equal(new[] { "[二十万] 200000 has_kanji_digit has_kanji_power" }, NumericSpans("二十万"));
        Assert.Equal(new[] { "[十億] 1000000000 has_kanji_power" }, NumericSpans("十億"));
        Assert.Equal(new[] { "[七千二百万] 72000000 has_kanji_digit has_kanji_power" }, NumericSpans("七千二百万"));
        Assert.Equal(new[] { "[十億一千万千] 1010001000 has_kanji_digit has_kanji_power" }, NumericSpans("十億一千万千"));
        Assert.Equal(new[] { "[十億一千万一千] 1010001000 has_kanji_digit has_kanji_power" }, NumericSpans("十億一千万一千"));
        Assert.Equal(new[] { "[一兆] 1000000000000 has_kanji_digit has_kanji_power" }, NumericSpans("一兆"));
        Assert.Equal(new[] { "[壱万] 10000 has_kanji_digit has_kanji_power" }, NumericSpans("壱万"));
        Assert.Equal(new[] { "[弐万] 20000 has_kanji_digit has_kanji_power" }, NumericSpans("弐万"));
        Assert.Equal(new[] { "[参万] 30000 has_kanji_digit has_kanji_power" }, NumericSpans("参万"));
        Assert.Equal(new[] { "[拾万] 100000 has_kanji_power" }, NumericSpans("拾万"));
        Assert.Equal(new[] { "[弐拾万] 200000 has_kanji_digit has_kanji_power" }, NumericSpans("弐拾万"));
        Assert.Equal(new[] { "[参拾万] 300000 has_kanji_digit has_kanji_power" }, NumericSpans("参拾万"));
        Assert.Equal(new[] { "[壱万] 10000 has_kanji_digit has_kanji_power" }, NumericSpans("壱万"));
        Assert.Equal(new[] { "[弐万] 20000 has_kanji_digit has_kanji_power" }, NumericSpans("弐万"));
        Assert.Equal(new[] { "[参万] 30000 has_kanji_digit has_kanji_power" }, NumericSpans("参万"));
        Assert.Equal(new[] { "[拾万] 100000 has_kanji_power" }, NumericSpans("拾万"));
        Assert.Equal(new[] { "[弐拾万] 200000 has_kanji_digit has_kanji_power" }, NumericSpans("弐拾万"));
        Assert.Equal(new[] { "[参拾万] 300000 has_kanji_digit has_kanji_power" }, NumericSpans("参拾万"));
        Assert.Equal(new[] { "[1万] 10000 has_kanji_power" }, NumericSpans("1万"));
        Assert.Equal(new[] { "[2万] 20000 has_kanji_power" }, NumericSpans("2万"));
        Assert.Equal(new[] { "[1万505] 10505 has_kanji_power" }, NumericSpans("1万505"));
        Assert.Equal(new[] { "[2万1024] 21024 has_kanji_power" }, NumericSpans("2万1024"));
        Assert.Equal(new[] { "[10億] 1000000000 has_kanji_power" }, NumericSpans("10億"));
        Assert.Equal(new[] { "[100億] 10000000000 has_kanji_power" }, NumericSpans("100億"));
        Assert.Equal(new[] { "[10億1000万1000] 1010001000 has_kanji_power" }, NumericSpans("10億1000万1000"));
        Assert.Equal(new[] { "[百十九] 119 has_kanji_digit has_kanji_power" }, NumericSpans("百十九"));
        Assert.Equal(new[] { "[10000000000000000] 10000000000000000" }, NumericSpans("10000000000000000"));
    }

    [Fact]
    public void TestKei()
    {
        // The Kei power (京) is also a character frequently used in normal words.
        // Thus, the kei span must be optional.
        Assert.Equal(new[] { "[1] 1", "[1京] 10000000000000000 has_kanji_power" }, NumericSpans("1京"));
        Assert.Equal(new[] { "[606] 606", "[8321] 8321", "[8321京] 83210000000000000000 has_kanji_power" }, NumericSpans("〒606-8321京都"));
    }

    [Fact]
    public void TestMixedKanjiCardinalsWithGroupSeparator()
    {
        Assert.Equal(new[] { "[一、〇〇〇] 1000 group_separator=[、] has_kanji_digit" }, NumericSpans("一、〇〇〇"));
    }

    [Fact]
    public void TestFraction()
    {
        Assert.Equal(new[] { "[1,200] 1200 group_separator=[,]", "[2] 2" }, NumericSpans("1,200/2"));
    }

    [Fact]
    public void TestNotKanjiCardinals()
    {
        Assert.Empty(NumericSpans("万"));
        Assert.Empty(NumericSpans("兆"));
        Assert.Empty(NumericSpans("億"));
        Assert.Empty(NumericSpans("京"));
        Assert.Empty(NumericSpans("七千二百万万万"));
    }

    [Fact]
    public void TestNotMixedKanjiCardinals_ArabicAfterKanjiDigit()
    {
        Assert.Equal(new[] { "[三] 3 has_kanji_digit", "[1] 1" }, NumericSpans("三1"));
        Assert.Equal(new[] { "[三] 3 has_kanji_digit", "[100] 100" }, NumericSpans("三、100"));
    }

    [Fact]
    public void TestSpaceSeparatedDigitGroups()
    {
        Assert.Equal(new[] { "[1] 1", "[1 000] 1000 group_separator=[ ]", " [000] 000" }, NumericSpans("1 000"));
        Assert.Equal(new[] { "[1] 1 is_decimal_int", "[2] 2 is_decimal_frac", " [000] 000" }, NumericSpans("1.2 000"));
    }

    [Fact]
    public void TestCommaSeparatedNonDigitGroup()
    {
        Assert.Equal(new[] { "[235] 235", "[257] 257" }, NumericSpans("成りあがり、235、257頁"));
    }

    [Fact]
    public void TestAmbiguousConsecutiveDifferentSeparators()
    {
        Assert.Equal(new[] { "[10] 10", "[20] 20", "[20、2018] 202018 group_separator=[、]", "[2018] 2018" }, NumericSpans("10:20、2018"));
    }

    [Fact]
    public void TestConsecutiveDashDigitSeparators()
    {
        // We do not want "5001、650" here to be parsed as grouped because
        // it is surrounded by \d- ... -\d.
        Assert.Equal(new[] { "[650] 650", "[1234] 1234", "[5001] 5001", "[650] 650", "[1234] 1234", "[5002] 5002" }, NumericSpans("650-1234-5001、650-1234-5002"));
    }

    [Fact]
    public void TestDecimalWithGroupSeparator()
    {
        Assert.Equal(new[] { "[123,456] 123456 group_separator=[,] is_decimal_int", "[78] 78 is_decimal_frac" }, NumericSpans("123,456.78"));
        Assert.Equal(new[] { "[1,2345] 12345 group_separator=[,] is_decimal_int", "[78] 78 is_decimal_frac" }, NumericSpans("1,2345.78"));
    }

    [Fact]
    public void TestSpanDoesNotStartAtDecimalFraction()
    {
        // [8 104] should not be considered a valid span here.
        Assert.Equal(new[] { "[1] 1", " [99] 99 is_decimal_int", "[8] 8 is_decimal_frac", " [104] 104 is_decimal_int", "[3] 3 is_decimal_frac" }, NumericSpans("1 99.8 104.3"));

        // [8 100] should not be considered a valid span here.
        Assert.Equal(new[] { "[1] 1", " [99] 99 is_decimal_int", "[8] 8 is_decimal_frac", " [100] 100" }, NumericSpans("1 99.8 100"));
    }

    [Fact]
    public void TestNonCardinalKanjiFollowedByArabicCardinal()
    {
        // 千万億 is a sequence of kanji used in numbers but it is not a valid number.
        Assert.Equal(new[] { "[1885] 1885" }, NumericSpans("千万億1885"));
        Assert.Equal(new[] { "[1885、0000] 18850000 group_separator=[、]" }, NumericSpans("千万億1885、0000"));

        // Here we fail to detect 万 as the decimal quantity but that's OK.
        Assert.Equal(new[] { "[2] 2 is_decimal_int",
                             // Ideally: "[05万] 05 has_kanji_power is_decimal_frac(万)"
                             "[05] 05 is_decimal_frac" }, NumericSpans("千万億2.05万"));
    }

    [Fact]
    public void TestMixedArabicKanjiDecimal()
    {
        Assert.Equal(new[] { "[700万] 7000000 has_kanji_power", " [160] 160", " [620] 620 is_decimal_int", "[00000] 00000 is_decimal_frac" }, NumericSpans("700万 160 620.00000"));
    }

    [Fact]
    public void TestDecimalOku()
    {
        Assert.Equal(new[] { "[1] 1 is_decimal_int", "[05億] 05 has_kanji_power is_decimal_frac(億)" }, NumericSpans("1.05億米ドル"));
        Assert.Equal(new[] { "[1] 1 is_decimal_int", "[25億] 25 has_kanji_power is_decimal_frac(億)" }, NumericSpans("1.25億米ドル"));
    }
}
