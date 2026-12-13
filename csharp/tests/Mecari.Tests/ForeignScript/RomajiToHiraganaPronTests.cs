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


// C# port of mecari/foreign_script/romaji_to_hiragana_pron_test.cc.

using Mecari.ForeignScript;

namespace Mecari.Tests.ForeignScript;

public class RomajiToHiraganaTest
{
    private static string? R(string input, RomajiToHiraganaPronOptions? options = null) =>
        RomajiToHiraganaPron.Convert(input, options);

    [Fact]
    public void Basic()
    {
        Assert.Equal("にほん", R("Nihon"));
        Assert.Equal("だいがく", R("daigaku"));
        Assert.Equal("しょーど", R("Shōdo"));
        Assert.Equal("おーにし", R("Ōnishi"));
        Assert.Equal("おーにし", R("Ohnishi"));
        Assert.Equal("おほ", R("oho"));
        Assert.Equal("にっぽん", R("Nippon"));
        Assert.Equal("まーめーみーもーむー", R("māmēmīmōmū"));
        Assert.Equal("らぼ", R("Labo"));
        Assert.Equal("ろと", R("Loto"));
        Assert.Equal("ろご", R("Logo"));
        Assert.Equal("りんご", R("Lingo"));
        Assert.Equal("しょこ", R("Shoko"));
        Assert.Equal("しょこ", R("Shoco"));
        Assert.Equal("ぺる", R("PERU"));
        Assert.Equal("えもじ", R("emoji"));
        Assert.Equal("やゆよ", R("yayuyo"));
        Assert.Equal("きゃきゅきょ", R("kyakyukyo"));
        Assert.Equal("たけい", R("takei"));
        Assert.Equal("じょおー", R("Joō"));
        Assert.Equal("かんなぎ", R("kannagi"));
    }

    [Fact]
    public void Hepburn()
    {
        Assert.Equal("ろーまじ", R("rōmaji"));
        Assert.Equal("ふじさん", R("Fujisan"));
        Assert.Equal("おちゃ", R("ocha"));
        Assert.Equal("ちじ", R("chiji"));
        Assert.Equal("ちじむ", R("chijimu"));
        Assert.Equal("つずく", R("tsuzuku"));
        Assert.Equal("わたし", R("watashi"));
    }

    [Fact]
    public void Macrons()
    {
        Assert.Equal("あーいーうーえーおー", R("ĀĪŪĒŌ"));
        Assert.Equal("あーいーうーえーおー", R("āīūēō"));
    }

    [Fact]
    public void Circumflex()
    {
        Assert.Equal("あーいーうーえーおー", R("ÂÎÛÊÔ"));
        Assert.Equal("あーいーうーえーおー", R("âîûêô"));
    }

    [Fact]
    public void DoubleVowelElongation()
    {
        var defaultOpt = new RomajiToHiraganaPronOptions { DoubleVowelElongation = Mecari.ForeignScript.DoubleVowelElongation.FinalAndInitialOnly };
        var allOpt = new RomajiToHiraganaPronOptions { DoubleVowelElongation = Mecari.ForeignScript.DoubleVowelElongation.All };
        var noneOpt = new RomajiToHiraganaPronOptions { DoubleVowelElongation = Mecari.ForeignScript.DoubleVowelElongation.None };
        // With kFinalAndInitialOnly (default):
        // - Initial is elongated ("oomori" -> "おーもり")
        // - Final is elongated ("kawaii" -> "かわいー", "baree" -> "ばれー")
        // - Internal is NOT elongated ("jaaku" -> "じゃあく", "mizuumi" ->
        // "みずうみ")
        // - "aan" is elongated ("あーん") because 'aa' is initial!
        Assert.Equal("おーもり", R("oomori", defaultOpt));
        Assert.Equal("かわいー", R("kawaii", defaultOpt));
        Assert.Equal("ばれー", R("baree", defaultOpt));
        Assert.Equal("じゃあく", R("jaaku", defaultOpt));
        Assert.Equal("みずうみ", R("mizuumi", defaultOpt));
        Assert.Equal("あーん", R("aan", defaultOpt));
        // With kAll:
        // - Everything is elongated
        Assert.Equal("おーもり", R("oomori", allOpt));
        Assert.Equal("かわいー", R("kawaii", allOpt));
        Assert.Equal("ばれー", R("baree", allOpt));
        Assert.Equal("じゃーく", R("jaaku", allOpt));
        Assert.Equal("みずーみ", R("mizuumi", allOpt));
        Assert.Equal("あーん", R("aan", allOpt));
        // With kNone:
        // - Nothing is elongated
        Assert.Equal("おおもり", R("oomori", noneOpt));
        Assert.Equal("かわいい", R("kawaii", noneOpt));
        Assert.Equal("ばれえ", R("baree", noneOpt));
        Assert.Equal("じゃあく", R("jaaku", noneOpt));
        Assert.Equal("みずうみ", R("mizuumi", noneOpt));
        Assert.Equal("ああん", R("aan", noneOpt));
        // Not affected by the setting (e + i or ū + u/etc.)
        Assert.Equal("がくせい", R("gakusei", defaultOpt));
        Assert.Equal("がくせい", R("gakusei", allOpt));
        Assert.Equal("ゆーうつ", R("yūutsu", defaultOpt));
        Assert.Equal("ゆーうつ", R("yūutsu", allOpt));
    }

    [Fact]
    public void ElongationOptions()
    {
        var ohNo = new RomajiToHiraganaPronOptions { SupportOhElongation = false };
        var ohYes = new RomajiToHiraganaPronOptions { SupportOhElongation = true };
        Assert.Null(R("Ohnishi", ohNo));
        Assert.Equal("おーにし", R("Ohnishi", ohYes));
        // "h" at the end of the word represents the long vowel "o".
        Assert.Null(R("tokyoh", ohNo));
        Assert.Equal("ときょー", R("tokyoh", ohYes));
    }

    [Fact]
    public void KunreiShiki()
    {
        Assert.Equal("ろーまじ", R("rômazi"));
        Assert.Equal("ふじさん", R("Huzisan"));
        Assert.Equal("おちゃ", R("otya"));
        Assert.Equal("じゃ", R("zya"));
        Assert.Equal("ちじ", R("tizi"));
        Assert.Equal("ちじむ", R("tizimu"));
        Assert.Equal("つずく", R("tuzuku"));
        Assert.Equal("ぎりしゃ", R("girisya"));
    }

    [Fact]
    public void NihonShiki()
    {
        Assert.Equal("ろーまじ", R("rômazi"));
        Assert.Equal("ふじさん", R("Huzisan"));
        Assert.Equal("おちゃ", R("otya"));
        Assert.Equal("ぢゃ", R("dya"));
        Assert.Equal("ちじ", R("tizi"));
        Assert.Equal("ちぢむ", R("tidimu"));
        Assert.Equal("つづく", R("tuduku"));
    }

    [Fact]
    public void WapuroRomaji()
    {
        // NB: Wāpuro rōmaji is only partially supported.
        //
        // Supporting it fully would result in unlikely pronunciation in the context
        // of TTS inputs (e.g. `xyi` → ぃ, `ltu` → `っ`)
        Assert.Equal("じぇ", R("je"));
        Assert.Equal("じゃ", R("jya"));
        Assert.Equal("ら", R("la"));
        Assert.Equal("ゔ", R("vu"));
        Assert.Equal("ゔぁ", R("va"));
        Assert.Equal("ゔゅ", R("vyu"));
        Assert.Equal("つぁ", R("tsa"));
        Assert.Equal("いぇ", R("ye"));
        Assert.Equal("てぃ", R("thi"));
        Assert.Equal("でぃ", R("dhi"));
        Assert.Equal("にゅ", R("nyu"));
        Assert.Equal("にょ", R("nyo"));
        Assert.Equal("ふゅ", R("fyu"));
        Assert.Equal("ぺっり", R("perri", new RomajiToHiraganaPronOptions { AllowRGemination = true }));
        Assert.Equal("るぅ", R("ruxu", new RomajiToHiraganaPronOptions { SupportXSmallVowels = true }));
        Assert.Equal("ゃ", R("xya", new RomajiToHiraganaPronOptions { SupportXSmallVowels = true }));
        Assert.Equal("うぃ", R("wi"));
        Assert.Equal("う", R("wu"));
        Assert.Equal("うぇ", R("we"));
        Assert.Equal("を", R("wo"));
        // In Nihon-Shiki, `kwa/gwa` → くゎ/ぐゎ.
        // These are obsolete in modern Japanese, so we use Wāpuro rōmaji instead.
        Assert.Equal("くぁ", R("kwa"));
        Assert.Equal("ぐぁ", R("gwa"));
    }

    [Fact]
    public void NotRomaji()
    {
        Assert.Null(R("josh"));
        Assert.Null(R("yide"));
        Assert.Null(R("y"));
        Assert.Null(R("yy"));
        Assert.Null(R("v"));
        Assert.Null(R("vv"));
        Assert.Null(R("w"));
        Assert.Null(R("ww"));
        Assert.Null(R("tt"));
        Assert.Null(R("td"));
        Assert.Null(R("x"));
        Assert.Null(R("Ñ"));
        Assert.Null(R("Ħ"));
        Assert.Null(R("ſ"));
        // "r" is not geminatable by default.
        Assert.Null(R("airrace"));
        // "x" small vowels are not supported by default.
        Assert.Null(R("ruxu"));
        // Triple vowel is not Romaji.
        Assert.Null(R("aaa"));
    }
}
