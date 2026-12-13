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


// C# port of mecari/fuzzy_pron/japanese_fuzzy_pron_match_test.cc.

using static Mecari.FuzzyPron.JapaneseFuzzyPronMatch;

namespace Mecari.Tests.FuzzyPron;

public class FuzzyPronMatchTest
{
    private static int M(string a, string b) => FuzzyPronMatch(a, b);

    [Fact]
    public void Basic()
    {
        Assert.Equal(0, M("", ""));
        Assert.Equal(0, M("あ", ""));
        Assert.Equal(0, M("あ", "い"));
        Assert.True(M("あー", "ああ") > 0);
        Assert.True(M("ああ", "あー") > 0);
        Assert.True(M("ぢづゐゑを", "じずいえお") > 0);
        Assert.True(M("じずいえお", "ぢづゐゑを") > 0);
        Assert.True(M("おじさん", "をじさん") > 0);
        Assert.True(M("かーさん", "かあさん") > 0);
        Assert.True(M("かあさん", "かーさん") > 0);
        Assert.True(M("くうき", "くーき") > 0);
        Assert.True(M("くーき", "くうき") > 0);
        Assert.True(M("いいとし", "いーとし") > 0);
        Assert.True(M("いーとし", "いいとし") > 0);
        Assert.True(M("けいたい", "けーたい") > 0);
        Assert.True(M("けーたい", "けいたい") > 0);
        Assert.True(M("けえたい", "けーたい") > 0);
        Assert.Equal(0, M("けえたい", "けーたー"));
        Assert.Equal(0, M("けあたい", "けーたい"));
        Assert.Equal(0, M("けうたい", "けーたい"));
        Assert.True(M("ぷれいぼーる", "ぷれーぼうる") > 0);
        Assert.Equal(0, M("きょうと", "きょえと"));
        Assert.True(M("きょうと", "きょーと") > 0);
        Assert.True(M("きょうと", "きょうと") > 0);
        Assert.True(M("おんせいごうせい", "おんせーごーせー") > 0);
        Assert.True(M("おんせいごうせい", "おんせいごーせー") > 0);
        Assert.True(M("しゃあ", "しゃー") > 0);
    }

    [Fact]
    public void Bu()
    {
        Assert.True(M("あばい", "あゔぁい") > 0);
        Assert.True(M("あびい", "あゔぃい") > 0);
        Assert.True(M("あぶい", "あゔい") > 0);
        Assert.True(M("あべい", "あゔぇい") > 0);
        Assert.True(M("あぼい", "あゔぉい") > 0);
        Assert.True(M("あゔぁい", "あばい") > 0);
        Assert.True(M("あゔぃい", "あびい") > 0);
        Assert.True(M("あゔい", "あぶい") > 0);
        Assert.True(M("あゔぇい", "あべい") > 0);
        Assert.True(M("あゔぉい", "あぼい") > 0);
        Assert.True(M("ばい", "ゔぁい") > 0);
        Assert.True(M("びい", "ゔぃい") > 0);
        Assert.True(M("ぶい", "ゔい") > 0);
        Assert.True(M("べい", "ゔぇい") > 0);
        Assert.True(M("ぼい", "ゔぉい") > 0);
        Assert.True(M("ゔぁい", "ばい") > 0);
        Assert.True(M("ゔぃい", "びい") > 0);
        Assert.True(M("ゔい", "ぶい") > 0);
        Assert.True(M("ゔぇい", "べい") > 0);
        Assert.True(M("ゔぉい", "ぼい") > 0);
        Assert.True(M("ば", "ゔぁ") > 0);
        Assert.True(M("び", "ゔぃ") > 0);
        Assert.True(M("ぶ", "ゔ") > 0);
        Assert.True(M("べ", "ゔぇ") > 0);
        Assert.True(M("ぼ", "ゔぉ") > 0);
        Assert.True(M("ゔぁ", "ば") > 0);
        Assert.True(M("ゔぃ", "び") > 0);
        Assert.True(M("ゔ", "ぶ") > 0);
        Assert.True(M("ゔぇ", "べ") > 0);
        Assert.True(M("ゔぉ", "ぼ") > 0);
    }

    [Fact]
    public void MultipleFuzzies()
    {
        Assert.True(M("ばいおりん", "ゔぁいおりん") > 0);
        Assert.True(M("ゔぁいおりん", "ばいおりん") > 0);
        Assert.True(M("べーとーべん", "ゔぇいとうゔぇん") > 0);
        Assert.True(M("ゔぇいとうゔぇん", "べーとーべん") > 0);
        Assert.True(M("えばんげりをん", "ゑゔぁんげりをん") > 0);
        Assert.True(M("ゑゔぁんげりをん", "えばんげりをん") > 0);
        Assert.True(M("しんせーきゑゔぁんげりをん", "しんせいきえばんげりをん") > 0);
    }

    [Fact]
    public void HistoricalOrthography()
    {
        // https://en.wikipedia.org/wiki/Historical_kana_orthography
        Assert.True(M("けふ", "きょう") > 0);
        Assert.True(M("かは", "かわ") > 0);
        Assert.True(M("こゑ", "こえ") > 0);
        Assert.True(M("みづ", "みず") > 0);
        Assert.True(M("わう", "わふ") > 0);
        Assert.True(M("てふ", "ちょう") > 0);
        Assert.True(M("ゐる", "いる") > 0);
        Assert.True(M("あはれ", "あわれ") > 0);
        Assert.True(M("かへる", "かえる") > 0);
        Assert.True(M("くわし", "かし") > 0);
        Assert.True(M("とうきゃう", "とうきやう") > 0);
        Assert.True(M("とーきょー", "とうきやう") > 0);
        Assert.True(M("おちやのみづ", "おちゃのみず") > 0);
        Assert.True(M("せう", "しょう") > 0);
        Assert.True(M("くわをりをたのしませふ", "かおりをたのしましょう") > 0);
        Assert.True(M("あまんじよー", "あまんじよふ") > 0);
        Assert.True(M("あまんじよー", "あまんぢよふ") > 0);
        Assert.True(M("よっぱろふ", "よっぱろー") > 0);
        Assert.True(M("わびよふ", "わびよー") > 0);
        Assert.True(M("わびよー", "わびよふ") > 0);
        // This is true for historical kana orthography but matching つ to っ is
        // dangerous in general.
        Assert.Equal(0, M("かつた", "かった"));
        Assert.True(M("ぐゎんたん", "がんたん") > 0);
        Assert.True(M("いふげん", "ゆうげん") > 0);
        Assert.True(M("せうと", "しょうと") > 0);
        Assert.True(M("せうと", "しょーと") > 0);
        Assert.True(M("まうす", "もーす") > 0);
        Assert.True(M("たがひに", "たがいに") > 0);
        Assert.True(M("かやう", "かよー") > 0);
        Assert.True(M("いひける", "いーける") > 0);
        Assert.True(M("あらん", "あらむ") > 0);
        Assert.True(M("いふやうなる", "いうようなる") > 0);
        Assert.True(M("すくなふ", "すくのー") > 0);
        Assert.True(M("あふぎ", "おーぎ") > 0);
    }

    [Fact]
    public void Regression()
    {
        Assert.True(M("えくせんれんとゔぃら", "えくせんれんとびら") > 0);
        Assert.True(M("えくれーるゔぃら", "えくれーるびら") > 0);
        Assert.True(M("じぇいしーおー", "じぇーしーおー") > 0);
        Assert.True(M("うぁん", "わん") > 0);
        Assert.True(M("いう", "ゆう") > 0);
        Assert.True(M("いう", "ゆー") > 0);
        Assert.Equal(0, M("いう", "ゆ"));
        Assert.Equal(0, M("い", "ゆう"));
        Assert.True(M("あぐぅ", "あぐー") > 0);
        Assert.True(M("あしょろ", "あしょろ") > M("あしょろ", "あしよろ"));
        Assert.True(M("おおおって", "おおーって") > 0);
        Assert.True(M("たよっていいの", "たよっていーの") > 0);
        Assert.True(M("りみふうだい", "りみふーだい") > 0);
        Assert.True(M("せーかくにゆうと", "せーかくにゆーと") > 0);
        Assert.True(M("じんるいわはんえいえの", "じんるいわはんえーえの") > 0);
        Assert.True(M("りんおかいしてえいぽすの", "りんおかいしてえーぽすの") > 0);
        Assert.True(M("えふしーげーにんのおうんごーる", "えふしーげーにんのおーんごーる") > 0);
        Assert.True(M("がるでろーべれいびょーにてえいえんの", "がるでろーべれーびょーにてえーえんの") > 0);
        Assert.True(M("きもちいいです", "きもちいーです") > 0);
        // グアバ: https://ja.wikipedia.org/wiki/%E3%82%B0%E3%82%A2%E3%83%90
        Assert.True(M("ぐぁば", "ぐあば") > 0);
    }
    [Fact]
    public void ConsumedSize()
    {
        int consumed;
        Assert.True(FuzzyPronStartsWith("きょーとだいがく", "きょうと", out consumed) > 0);
        Assert.Equal(12, consumed);

        Assert.True(FuzzyPronStartsWith("きょーとだいがく", "きょう", out consumed) > 0);
        Assert.Equal(9, consumed);

        Assert.Equal(0, FuzzyPronStartsWith("きょーとだいがく", "", out consumed));

        Assert.True(FuzzyPronStartsWith("ゔぇーかーましゅう", "べいかー", out consumed) >= 0);
        Assert.Equal(15, consumed);

        Assert.Equal(0, FuzzyPronStartsWith("せた", "せたがや", out consumed));
        Assert.True(FuzzyPronStartsWith("せたがや", "せた", out consumed) >= 0);
        Assert.Equal(6, consumed);
    }

    [Fact]
    public void Alignment()
    {
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("けゔぃんさん", "けびん", out _, alignments) > 0);
            Assert.Equal([(0, 0), (3, 3), (9, 6), (12, 9)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("ぐぁば", "ぐあば", out _, alignments) > 0);
            Assert.Equal([(0, 0), (6, 6), (9, 9)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("まー", "まぁ", out _, alignments) > 0);
            Assert.Equal([(0, 0), (6, 6)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("まぁ", "まー", out _, alignments) > 0);
            Assert.Equal([(0, 0), (6, 6)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("きぉぅば", "きぉうば", out _, alignments) > 0);
            Assert.Equal([(0, 0), (3, 3), (9, 9), (12, 12)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("けゔぃけび", "けびけゔぃ", out _, alignments) > 0);
            Assert.Equal([(0, 0), (3, 3), (9, 6), (12, 9), (15, 15)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("さーびす", "さーゔぃす", out _, alignments) > 0);
            Assert.Equal([(0, 0), (3, 3), (6, 6), (9, 12), (12, 15)], alignments);
        }
        {
            var alignments = new List<(int, int)>();
            Assert.True(FuzzyPronStartsWith("ずらたんいぶらひもびっち", "ずらたんいぶらひもゔぃっち", out _,
                                            alignments) > 0);
            Assert.Equal([(0, 0), (3, 3), (6, 6), (9, 9), (12, 12), (15, 15), (18, 18), (21, 21), (24, 24),
                          (27, 27), (30, 33), (33, 36), (36, 39)],
                         alignments);
        }
    }
}
