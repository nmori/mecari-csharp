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


// C# port of mecari/japanese_util_test.cc.

using Mecari.Deps.Abseil;

namespace Mecari.Tests;

public class JapaneseUtilTest
{
    [Fact]
    public void IsKana()
    {
        Assert.True(JapaneseUtil.IsKana("あいう"));
        Assert.True(JapaneseUtil.IsKana("アイウ"));
        Assert.False(JapaneseUtil.IsKana("京都"));
        Assert.False(JapaneseUtil.IsKana("あ京都"));
        Assert.False(JapaneseUtil.IsKana("ア京都"));
        Assert.False(JapaneseUtil.IsKana(""));
    }

    [Fact]
    public void ToHiragana()
    {
        Assert.Equal("", JapaneseUtil.ToHiragana(""));
        Assert.Equal("あいう", JapaneseUtil.ToHiragana("アイウ"));
        Assert.Equal("ぐーぐる", JapaneseUtil.ToHiragana("グーグル"));
        Assert.Equal("あいうえお", JapaneseUtil.ToHiragana("アイウえお"));
        Assert.Equal("abcあいうde", JapaneseUtil.ToHiragana("abcアイウde"));
        Assert.Equal("ゔぁいおりん", JapaneseUtil.ToHiragana("ヴァイオリン"));

        // ToHiragana doesn't remove the middle dot.
        Assert.Equal("あい・うえお", JapaneseUtil.ToHiragana("アイ・ウエオ"));

        Assert.Equal(
            "あいうえおぁぃぅぇぉかきくけこがぎぐげごさしすせそざじずぜぞたちつてと" +
            "だぢづでどっなにぬねのはひふへほばびぶべぼぱぴぷぺぽまみむめもやゆよゃ" +
            "ゅょらりるれろわゎをんゐゑゔ",
            JapaneseUtil.ToHiragana("アイウエオァィゥェォカキクケコガギグゲゴサシスセソザジズゼゾ" +
                       "タチツテト" +
                       "ダヂヅデドッナニヌネノハヒフヘホバビブベボパピプペポマミムメ" +
                       "モヤユヨャ" +
                       "ュョラリルレロワヮヲンヰヱヴ"));
        Assert.Equal("わたしのなまえはなかのですうまーよろしゅう",
                     JapaneseUtil.ToHiragana("ワタシノナマエハナカノデスウマーヨロシュウ"));
        Assert.Equal("ぐーぐる工藤よろしくabc", JapaneseUtil.ToHiragana("グーグル工藤ヨロシクabc"));

        Assert.Equal("ゕゖ", JapaneseUtil.ToHiragana("ヵヶ"));
        Assert.Equal("ゝ", JapaneseUtil.ToHiragana("ヽ"));
    }

    [Fact]
    public void ToKatakana()
    {
        Assert.Equal("", JapaneseUtil.ToKatakana(""));
        Assert.Equal("アイウ", JapaneseUtil.ToKatakana("あいう"));
        Assert.Equal("グーグル", JapaneseUtil.ToKatakana("ぐーぐる"));
        Assert.Equal("アイウエオ", JapaneseUtil.ToKatakana("あいうえお"));
        Assert.Equal("abcアイウde", JapaneseUtil.ToKatakana("abcあいうde"));
        Assert.Equal("ヴァイオリン", JapaneseUtil.ToKatakana("ゔぁいおりん"));

        // ToHiragana doesn't remove the middle dot.
        Assert.Equal("アイ・ウエオ", JapaneseUtil.ToKatakana("あい・うえお"));

        Assert.Equal(
            "アイウエオァィゥェォカキクケコガギグゲゴサシスセソザジズゼゾタチツテト" +
            "ダヂヅデドッナニヌネノハヒフヘホバビブベボパピプペポマミムメモヤユヨャ" +
            "ュョラリルレロワヮヲンヴ",
            JapaneseUtil.ToKatakana("あいうえおぁぃぅぇぉかきくけこがぎぐげごさしすせそざじずぜぞ" +
                       "たちつてとだぢづでどっなにぬねのはひふへほばびぶべぼぱぴぷぺ" +
                       "ぽまみむめ" +
                       "もやゆよゃ" +
                       "ゅょらりるれろわゎをんゔ"));
        Assert.Equal("ワタシノナマエハナカノデスウマーヨロシュウ",
                     JapaneseUtil.ToKatakana("わたしのなまえはなかのですうまーよろしゅう"));
        Assert.Equal("グーグル工藤ヨロシクabc", JapaneseUtil.ToKatakana("グーグル工藤よろしくabc"));

        Assert.Equal("ヵヶ", JapaneseUtil.ToKatakana("ゕゖ"));
        Assert.Equal("ヽ", JapaneseUtil.ToKatakana("ゝ"));
    }

    [Fact]
    public void IsValidPron()
    {
        Assert.True(JapaneseUtil.IsValidPron("ほげ"));
        Assert.True(JapaneseUtil.IsValidPron("ゔぁいおりん"));
        Assert.True(JapaneseUtil.IsValidPron("ぐーぐる"));
        Assert.True(JapaneseUtil.IsValidPron("ふぁみれす"));
        Assert.True(JapaneseUtil.IsValidPron("っ"));
        Assert.True(JapaneseUtil.IsValidPron("って"));

        Assert.False(JapaneseUtil.IsValidPron("ぐーぐる・あーす"));
        Assert.False(JapaneseUtil.IsValidPron("ホゲ"));
        Assert.False(JapaneseUtil.IsValidPron("東京すごい"));
        Assert.False(JapaneseUtil.IsValidPron(""));
        Assert.False(JapaneseUtil.IsValidPron("ーよ"));
        Assert.False(JapaneseUtil.IsValidPron("ゅと"));
        Assert.False(JapaneseUtil.IsValidPron("ゝ"));
        Assert.False(JapaneseUtil.IsValidPron("ぺゝ"));
        Assert.False(JapaneseUtil.IsValidPron("だゖ"));
        Assert.False(JapaneseUtil.IsValidPron("とゖ"));
    }

    private static void AssertStatusIs(StatusCode code, string message, Action action)
    {
        var e = Assert.Throws<StatusException>(action);
        Assert.Equal(code, e.Code);
        Assert.Equal(message, e.Message);
    }

    [Fact]
    public void ValidatePron()
    {
        AssertStatusIs(StatusCode.InvalidArgument, "expected Hiragana, got Katakana ホ",
            () => JapaneseUtil.ValidatePron("ホゲ"));
        AssertStatusIs(StatusCode.InvalidArgument, "cannot start with ゅ",
            () => JapaneseUtil.ValidatePron("ゅと"));
        AssertStatusIs(StatusCode.InvalidArgument, "cannot start with ー; expected Hiragana, got Katakana ゲ",
            () => JapaneseUtil.ValidatePron("ーゲ"));
    }

    [Fact]
    public void IsSpecialSound()
    {
        Assert.True(JapaneseUtil.IsSpecialSound("かった"));
        Assert.False(JapaneseUtil.IsSpecialSound("かた"));
        Assert.True(JapaneseUtil.IsSpecialSound("きょーと"));
        Assert.True(JapaneseUtil.IsSpecialSound("きょーと"));
        Assert.True(JapaneseUtil.IsSpecialSound("きーと"));
        Assert.False(JapaneseUtil.IsSpecialSound("きやうと"));
    }

    [Fact]
    public void IsNumber()
    {
        Assert.True(JapaneseUtil.IsNumber("123"));
        Assert.True(JapaneseUtil.IsNumber("000"));
        Assert.True(JapaneseUtil.IsNumber("4141"));
        Assert.True(JapaneseUtil.IsNumber("百二十三"));
        Assert.True(JapaneseUtil.IsNumber("4141"));
        Assert.False(JapaneseUtil.IsNumber("日本"));
        Assert.False(JapaneseUtil.IsNumber("123円"));
    }

    [Fact]
    public void IsDecimal()
    {
        Assert.True(JapaneseUtil.IsDecimal("10000.00"));
        Assert.True(JapaneseUtil.IsDecimal("3.5"));
        Assert.True(JapaneseUtil.IsDecimal("000"));
        Assert.True(JapaneseUtil.IsDecimal("4141"));
        Assert.False(JapaneseUtil.IsDecimal("日本"));
        Assert.False(JapaneseUtil.IsDecimal("1."));
        Assert.False(JapaneseUtil.IsDecimal("."));
    }

    [Fact]
    public void StartsWithGeminatableHiragana()
    {
        Assert.True(JapaneseUtil.StartsWithGeminatableHiragana("か"));
        Assert.True(JapaneseUtil.StartsWithGeminatableHiragana("ぽ"));
        Assert.False(JapaneseUtil.StartsWithGeminatableHiragana("い"));
    }

    private static uint AccentType(string katakana) => JapaneseUtil.DefaultForeignWordAccentType(JapaneseUtil.ToHiragana(katakana));

    [Fact]
    public void DefaultForeignWordAccentTypeTest()
    {
        Assert.Equal(4u, AccentType("バラクオバマ"));
        Assert.Equal(2u, AccentType("クリントン"));
        Assert.Equal(4u, AccentType("トラベロッジ"));
        Assert.Equal(1u, AccentType("ヤニス"));
        Assert.Equal(1u, AccentType("チャビ"));
        Assert.Equal(2u, AccentType("アレックス"));
        Assert.Equal(1u, AccentType("イアン"));
        Assert.Equal(1u, AccentType("アンソニー"));
        Assert.Equal(1u, AccentType("ブッシュ"));
        Assert.Equal(1u, AccentType("レーガン"));
        Assert.Equal(4u, AccentType("フェイスブック"));
        Assert.Equal(2u, AccentType("ツイッター"));
        Assert.Equal(3u, AccentType("ブリタニア"));
        Assert.Equal(4u, AccentType("オイルショック"));
        Assert.Equal(1u, AccentType("サイモン"));
        Assert.Equal(1u, AccentType("キング"));
        Assert.Equal(4u, AccentType("ブランテーション"));
        Assert.Equal(2u, AccentType("ペヨンジュン"));
        Assert.Equal(2u, AccentType("イミョンバク"));
        Assert.Equal(3u, AccentType("パククンヘ"));
        Assert.Equal(3u, AccentType("カルシウム"));
        Assert.Equal(1u, AccentType("ブリタ"));
        Assert.Equal(2u, AccentType("スティーブ"));
        Assert.Equal(1u, AccentType("ジョブス"));
        Assert.Equal(2u, AccentType("ポテンシャル"));
        Assert.Equal(5u, AccentType("ブルームバーグ"));
        Assert.Equal(4u, AccentType("ハルクホーガン"));
        Assert.Equal(3u, AccentType("コンピューター"));
        Assert.Equal(1u, AccentType("カイザー"));
        Assert.Equal(1u, AccentType("ダンパー"));
        Assert.Equal(3u, AccentType("ハンバーガー"));
        Assert.Equal(1u, AccentType("ヒースロー"));
        Assert.Equal(1u, AccentType("キャメロン"));
        Assert.Equal(3u, AccentType("ビルゲイツ"));
        Assert.Equal(4u, AccentType("ラリーペイジ"));
        Assert.Equal(5u, AccentType("アブストラクト"));
        Assert.Equal(3u, AccentType("エイドリアン"));
        Assert.Equal(6u, AccentType("ピアーズブロスナン"));
        Assert.Equal(3u, AccentType("アイカーン"));
        Assert.Equal(4u, AccentType("ミストバーン"));
        Assert.Equal(3u, AccentType("イチバーン"));
        Assert.Equal(3u, AccentType("キャンペーン"));
        Assert.Equal(1u, AccentType("ジョースター"));
        Assert.Equal(3u, AccentType("ポルナレフ"));
        Assert.Equal(1u, AccentType("ディオ"));
        Assert.Equal(1u, AccentType("ツェペリ"));
        Assert.Equal(2u, AccentType("ギアッチョ"));
        Assert.Equal(3u, AccentType("チョコラータ"));
        Assert.Equal(3u, AccentType("エリザベス"));
        Assert.Equal(2u, AccentType("スペンサー"));
        Assert.Equal(1u, AccentType("ダン"));
        Assert.Equal(1u, AccentType("グーーーーーグル"));
        Assert.Equal(1u, AccentType("ンーーグル"));
        Assert.Equal(1u, AccentType("カンーガル"));
        Assert.Equal(1u, AccentType("キャッッッ"));
        Assert.Equal(5u, AccentType("パーペーポーンッ"));
        Assert.Equal(1u, AccentType("ンッーバ"));
        Assert.Equal(1u, AccentType("ンーーンーーッー"));
        Assert.Equal(1u, AccentType("ッッ"));
        Assert.Equal(6u, AccentType("ボボボーボボーボボ"));
        Assert.Equal(0u, AccentType("リスティング"));
        Assert.Equal(0u, AccentType("キャスティング"));
        Assert.Equal(0u, AccentType("リーディング"));
        Assert.Equal(0u, AccentType("ヒーリング"));
        Assert.Equal(0u, AccentType("ミーティング"));
        Assert.Equal(0u, AccentType("ランニング"));
        Assert.Equal(0u, AccentType("スローイング"));
        // TODO Find/implement better rule to handle the following cases
        // Assert.Equal(1u, AccentType("リチャード"));
        // Assert.Equal(3u, AccentType("インテリジェンス"));
        // Assert.Equal(1u, AccentType("アイデア"));
        // Assert.Equal(1u, AccentType("カジュアル"));
        // Assert.Equal(1u, AccentType("ビジネス"));
        // Assert.Equal(0u, AccentType("ボクシング"));
        // Assert.Equal(0u, AccentType("サイクリング"));
    }
}

public class KanaToHiraganaReadingTest
{
    [Fact]
    public void KatakanaPhoneticExtension()
    {
        Assert.Equal("くぬから", JapaneseUtil.KanaToHiraganaReading("クヌカㇻ"));
        Assert.Equal("とぅ", JapaneseUtil.KanaToHiraganaReading("ト゚"));
    }
}
