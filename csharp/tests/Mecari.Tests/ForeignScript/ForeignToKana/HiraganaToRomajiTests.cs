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

// C# port of mecari/foreign_script/foreign_to_kana/hiragana_to_romaji_test.cc.

using Mecari.Deps.Abseil;
using static Mecari.ForeignScript.ForeignToKana.HiraganaToRomajiUtil;
using static Mecari.ForeignScript.ForeignToKana.RomajiToKana;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

internal static class RoundTripUtil
{
    // MATCHER(RoundTrips): Hiragana -> Romaji -> Hiragana gives back the input.
    public static void AssertRoundTrips(string hiragana)
    {
        string romaji;
        try
        {
            romaji = HiraganaToRomaji(hiragana);
        }
        catch (StatusException e)
        {
            Assert.Fail($"{hiragana}: failed to convert to Romaji: {e}");
            return;
        }
        string back;
        try
        {
            back = RomajiToHiragana(romaji);
        }
        catch (StatusException e)
        {
            Assert.Fail($"{hiragana}: failed to convert back to Hiragana: {e} (Romaji: {romaji})");
            return;
        }
        Assert.True(back == hiragana, $"expected {hiragana}, but got {back} (Romaji: {romaji})");
    }
}

public sealed class HiraganaToRomajiTest
{
    private static void AssertRoundTrips(string hiragana) => RoundTripUtil.AssertRoundTrips(hiragana);

    [Fact]
    public void FullConversion()
    {
        Assert.Equal("attaka", HiraganaToRomaji("あったか"));
        Assert.Equal("join.araibu", HiraganaToRomaji("じょいんあらいぶ"));
        Assert.Equal("bexe", HiraganaToRomaji("べぇ"));
        Assert.Equal("ecchithi-bi-", HiraganaToRomaji("えっちてぃーびー"));
        Assert.Equal("etthithi-bi-", HiraganaToRomaji("えってぃてぃーびー"));
        Assert.Equal("fu", HiraganaToRomaji("ふ"));
        Assert.Equal("fa", HiraganaToRomaji("ふぁ"));
        Assert.Equal("va", HiraganaToRomaji("ゔぁ"));
        Assert.Equal("che", HiraganaToRomaji("ちぇ"));
        Assert.Equal("bitwun.", HiraganaToRomaji("びとぅん"));
        Assert.Equal("dhu-ra-", HiraganaToRomaji("でゅーらー"));
        Assert.Equal("sutaffuburogu", HiraganaToRomaji("すたっふぶろぐ"));
        Assert.Equal("furushetto", HiraganaToRomaji("ふるしぇっと"));
        // っ before a combined mora (しぃ): doubles base consonant (し→shi→'s').
        Assert.Equal("aresshixi", HiraganaToRomaji("あれっしぃ"));
        Assert.Equal("muu", HiraganaToRomaji("むう"));
    }

    [Fact]
    public void Failure()
    {
        Assert.Throws<StatusException>(void () => HiraganaToRomaji("xyz"));
    }

    [Fact]
    public void RoundTrip()
    {
        AssertRoundTrips("さてゅろす");
        AssertRoundTrips("さちゅろす");
        AssertRoundTrips("むう");
        AssertRoundTrips("ああ");
        AssertRoundTrips("ごっほ");
        AssertRoundTrips("あったか");
        AssertRoundTrips("じょいんあらいぶ");
        AssertRoundTrips("べぇ");
        AssertRoundTrips("ふぁ");
        AssertRoundTrips("ゔぁ");
        AssertRoundTrips("ちぇ");
        AssertRoundTrips("んあ");
        AssertRoundTrips("さんや");
        AssertRoundTrips("びとぅん");
        AssertRoundTrips("でゅーらー");
        AssertRoundTrips("すたっふぶろぐ");
        AssertRoundTrips("ふるしぇっと");
        AssertRoundTrips("あれっしぃ");
        AssertRoundTrips("うぉ");
    }

    [Fact]
    public void UnambiguousKeysRoundTrip()
    {
        AssertRoundTrips("あ");
        AssertRoundTrips("ぁ");
        AssertRoundTrips("い");
        AssertRoundTrips("ぃ");
        AssertRoundTrips("いぇ");
        AssertRoundTrips("う");
        AssertRoundTrips("ゔ");
        AssertRoundTrips("ぅ");
        AssertRoundTrips("ゔぁ");
        AssertRoundTrips("ゔぃ");
        AssertRoundTrips("うぃ");
        AssertRoundTrips("ゔぇ");
        AssertRoundTrips("うぇ");
        AssertRoundTrips("ゔぉ");
        AssertRoundTrips("ゔゃ");
        AssertRoundTrips("ゔゅ");
        AssertRoundTrips("ゔょ");
        AssertRoundTrips("え");
        AssertRoundTrips("ぇ");
        AssertRoundTrips("お");
        AssertRoundTrips("ぉ");
        AssertRoundTrips("が");
        AssertRoundTrips("か");
        AssertRoundTrips("ぎ");
        AssertRoundTrips("き");
        AssertRoundTrips("ぎゃ");
        AssertRoundTrips("きゃ");
        AssertRoundTrips("ぎゅ");
        AssertRoundTrips("きゅ");
        AssertRoundTrips("ぎょ");
        AssertRoundTrips("きょ");
        AssertRoundTrips("ぐ");
        AssertRoundTrips("く");
        AssertRoundTrips("ぐぁ");
        AssertRoundTrips("くぁ");
        AssertRoundTrips("ぐぃ");
        AssertRoundTrips("くぃ");
        AssertRoundTrips("ぐぇ");
        AssertRoundTrips("くぇ");
        AssertRoundTrips("ぐぉ");
        AssertRoundTrips("くぉ");
        AssertRoundTrips("げ");
        AssertRoundTrips("け");
        AssertRoundTrips("ご");
        AssertRoundTrips("こ");
        AssertRoundTrips("さ");
        AssertRoundTrips("ざ");
        AssertRoundTrips("じ");
        AssertRoundTrips("し");
        AssertRoundTrips("じぇ");
        AssertRoundTrips("しぇ");
        AssertRoundTrips("じゃ");
        AssertRoundTrips("しゃ");
        AssertRoundTrips("じゅ");
        AssertRoundTrips("しゅ");
        AssertRoundTrips("じょ");
        AssertRoundTrips("しょ");
        AssertRoundTrips("す");
        AssertRoundTrips("ず");
        AssertRoundTrips("ずぃ");
        AssertRoundTrips("せ");
        AssertRoundTrips("ぜ");
        AssertRoundTrips("そ");
        AssertRoundTrips("ぞ");
        AssertRoundTrips("だ");
        AssertRoundTrips("た");
        AssertRoundTrips("ち");
        AssertRoundTrips("ぢ");
        AssertRoundTrips("ちぇ");
        AssertRoundTrips("ちゃ");
        AssertRoundTrips("ちゅ");
        AssertRoundTrips("ちょ");
        AssertRoundTrips("っ");
        AssertRoundTrips("づ");
        AssertRoundTrips("つ");
        AssertRoundTrips("つぁ");
        AssertRoundTrips("つぃ");
        AssertRoundTrips("つぇ");
        AssertRoundTrips("つぉ");
        AssertRoundTrips("で");
        AssertRoundTrips("て");
        AssertRoundTrips("でぃ");
        AssertRoundTrips("てぃ");
        AssertRoundTrips("でゅ");
        AssertRoundTrips("ど");
        AssertRoundTrips("と");
        AssertRoundTrips("どぅ");
        AssertRoundTrips("とぅ");
        AssertRoundTrips("な");
        AssertRoundTrips("に");
        AssertRoundTrips("にゃ");
        AssertRoundTrips("にゅ");
        AssertRoundTrips("にょ");
        AssertRoundTrips("ぬ");
        AssertRoundTrips("ね");
        AssertRoundTrips("の");
        AssertRoundTrips("ば");
        AssertRoundTrips("は");
        AssertRoundTrips("ぱ");
        AssertRoundTrips("び");
        AssertRoundTrips("ひ");
        AssertRoundTrips("ぴ");
        AssertRoundTrips("びゃ");
        AssertRoundTrips("ひゃ");
        AssertRoundTrips("ぴゃ");
        AssertRoundTrips("びゅ");
        AssertRoundTrips("ひゅ");
        AssertRoundTrips("ぴゅ");
        AssertRoundTrips("びょ");
        AssertRoundTrips("ひょ");
        AssertRoundTrips("ぴょ");
        AssertRoundTrips("ぶ");
        AssertRoundTrips("ふ");
        AssertRoundTrips("ぷ");
        AssertRoundTrips("ふぁ");
        AssertRoundTrips("ふぃ");
        AssertRoundTrips("ふぇ");
        AssertRoundTrips("ふぉ");
        AssertRoundTrips("ふゃ");
        AssertRoundTrips("ふゅ");
        AssertRoundTrips("ふょ");
        AssertRoundTrips("べ");
        AssertRoundTrips("へ");
        AssertRoundTrips("ぺ");
        AssertRoundTrips("ぼ");
        AssertRoundTrips("ほ");
        AssertRoundTrips("ぽ");
        AssertRoundTrips("ま");
        AssertRoundTrips("み");
        AssertRoundTrips("みゃ");
        AssertRoundTrips("みゅ");
        AssertRoundTrips("みょ");
        AssertRoundTrips("む");
        AssertRoundTrips("め");
        AssertRoundTrips("も");
        AssertRoundTrips("や");
        AssertRoundTrips("ゆ");
        AssertRoundTrips("よ");
        AssertRoundTrips("ら");
        AssertRoundTrips("り");
        AssertRoundTrips("りゃ");
        AssertRoundTrips("りゅ");
        AssertRoundTrips("りょ");
        AssertRoundTrips("る");
        AssertRoundTrips("れ");
        AssertRoundTrips("ろ");
        AssertRoundTrips("わ");
        AssertRoundTrips("を");
        AssertRoundTrips("ん");
    }

    [Fact]
    public void AmbiguousKeysMapToCorrectRomaji()
    {
        Assert.Equal("dya", HiraganaToRomaji("でゃ"));
        Assert.Equal("tha", HiraganaToRomaji("てゃ"));
        Assert.Equal("thu", HiraganaToRomaji("てゅ"));
        Assert.Equal("dyo", HiraganaToRomaji("でょ"));
        Assert.Equal("tho", HiraganaToRomaji("てょ"));
    }
}
