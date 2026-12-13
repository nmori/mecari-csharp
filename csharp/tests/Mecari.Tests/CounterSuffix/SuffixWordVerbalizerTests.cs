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


// Not in C++ (there is no suffix_word_verbalizer_test.cc): verbalizer-level
// checks derived from japanese_apply_number_suffix_test.cc (whose lattice
// tests are ported in JapaneseApplyNumberSuffixTests.cs), plus tests of the
// data builders.

using System.Text;
using Google.FlatBuffers;
using Mecari.CounterSuffix;
using Mecari.Deps.Abseil;
using Mecari.Deps.Testing;
using Mecari.Tests.Testing;
using Fb = global::mecari.counter_suffix;
using RulesProto = Mecari.CounterSuffix.Fbsproto;

namespace Mecari.Tests.CounterSuffix;

public class SuffixWordVerbalizerTest
{
    internal static SuffixWordVerbalizer BuildVerbalizer(SuffixWordMapBuilder mapBuilder, string rulesTextProto,
                                                         PronType pronType = PronType.Prons)
    {
        var rules = ParseTextProto.ParseTextProtoOrDie<RulesProto.SuffixWordVerbalizerRules>(rulesTextProto);
        var fbb = new FlatBufferBuilder(1024);
        Offset<Fb.SuffixWordMapData> map = mapBuilder.BuildFlatBuffer(fbb);
        Offset<Fb.SuffixWordVerbalizerRules> fbRules =
            SuffixWordVerbalizerRulesProtoToFb.ToFlatBuffer(fbb, rules, pronType);
        fbb.Finish(Fb.SuffixWordVerbalizerData.CreateSuffixWordVerbalizerData(fbb, map, fbRules).Value);
        var data = Fb.SuffixWordVerbalizerData.GetRootAsSuffixWordVerbalizerData(
            new ByteBuffer(fbb.SizedByteArray()));
        var verbalizer = new SuffixWordVerbalizer(data);
        verbalizer.CheckStatus();
        return verbalizer;
    }

    internal static (bool Found, string Num, string Suf) Verbalize(SuffixWordVerbalizer verbalizer, string number,
                                                                   string suffix, string numPron, string sufPron,
                                                                   int numDecimalFractionDigits = 0,
                                                                   string codePointBefore = "")
    {
        bool found = verbalizer.Verbalize(Encoding.UTF8.GetBytes(number), Encoding.UTF8.GetBytes(suffix),
                                          Encoding.UTF8.GetBytes(numPron), Encoding.UTF8.GetBytes(sufPron),
                                          numDecimalFractionDigits, Encoding.UTF8.GetBytes(codePointBefore),
                                          out byte[] outNum, out byte[] outSuf);
        return (found, Encoding.UTF8.GetString(outNum), Encoding.UTF8.GetString(outSuf));
    }

    [Fact]
    public void ExceptionRuleNumPronModified()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("キロ", "きろ", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            exception_rule {
              suf: "キロ"
              num {
                eq: 6
                pron { num: "ろっ" }
              }
            }
            """);
        Assert.Equal((true, "ろっ", "きろ"), Verbalize(verbalizer, "6", "キロ", "ろく", "きろ"));
        Assert.Equal((false, "ご", "きろ"), Verbalize(verbalizer, "5", "キロ", "ご", "きろ"));
    }

    [Fact]
    public void ExceptionRuleNumPronAndSuffixModified()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("本", "ほん", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            exception_rule {
              suf: "本"
              num {
                eq: 1
                pron { num: "いっ" suf: "ぽん" }
              }
            }
            """);
        Assert.Equal((true, "いっ", "ぽん"), Verbalize(verbalizer, "1", "本", "いち", "ほん"));
        // Leading zero is removed; kanji numbers are recognized.
        Assert.Equal((true, "いっ", "ぽん"), Verbalize(verbalizer, "01", "本", "いち", "ほん"));
        Assert.Equal((true, "いっ", "ぽん"), Verbalize(verbalizer, "一", "本", "いち", "ほん"));
    }

    [Fact]
    public void UniDicRuleNumPronAndSuffixModified()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("本", "ほん", "ホ混合", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            unidic_category_rule {
              category: "ホ混合"
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
            }
            general_category_rule {
              category: NONE
              num_pron { val: SAN suf: VOICE }
            }
            """);
        Assert.Equal((true, "いっ", "ぽん"), Verbalize(verbalizer, "1", "本", "いち", "ほん"));
        Assert.Equal((true, "じゅー いっ", "ぽん"), Verbalize(verbalizer, "11", "本", "じゅー いち", "ほん"));
        // A UniDic category matched: no fallback to the general rules.
        Assert.Equal((false, "さん", "ほん"), Verbalize(verbalizer, "3", "本", "さん", "ほん"));
        Assert.True(verbalizer.IsCounterSuffix("本"u8, "ほん"u8));
        Assert.False(verbalizer.IsCounterSuffix("本"u8, "もと"u8));
        Assert.False(verbalizer.IsCounterSuffix("早く"u8, "はやく"u8));
    }

    [Fact]
    public void NaniPronModified()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("分", "ふん", "フ混合", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            unidic_category_rule {
              category: "ハ半濁"
              category: "ヒ半濁"
              category: "フ半濁"
              category: "フ混合"
              category: "ヘ半濁"
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
              num_pron { val: SAN suf: DEVOICE }
              num_pron { val: YON suf: DEVOICE }
              num_pron { val: ROKU sokuon: true suf: DEVOICE }
              num_pron { val: HACHI sokuon: true suf: DEVOICE }
              num_pron { val: JYUU sokuon: true suf: DEVOICE }
              num_pron { val: HYAKU sokuon: true suf: DEVOICE }
              num_pron { val: SEN suf: DEVOICE }
              num_pron { val: NANI replace: "なん" suf: DEVOICE }
            }
            """);
        Assert.Equal((true, "なん", "ぷん"), Verbalize(verbalizer, "何", "分", "なに", "ふん"));
        Assert.Equal((true, "じゅっ", "ぷん"), Verbalize(verbalizer, "10", "分", "じゅー", "ふん"));
        Assert.Equal((true, "じゅっ", "ぷん"), Verbalize(verbalizer, "10", "分", "じゅう", "ふん"));
        Assert.Equal((true, "ろっぴゃっ", "ぷん"), Verbalize(verbalizer, "600", "分", "ろっぴゃく", "ふん"));
        Assert.Equal((true, "さん", "ぷん"), Verbalize(verbalizer, "3", "分", "さん", "ふん"));
    }

    [Fact]
    public void UnidicSufPronNormalization()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("編", "ぺん", "ヘ混合", "へん", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            unidic_category_rule {
              category: "ヘ混合"
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
            }
            """);
        Assert.Equal((true, "いっ", "ぺん"), Verbalize(verbalizer, "1", "編", "いち", "ぺん"));
        // No rule matched but the suffix reading is normalized.
        Assert.Equal((true, "に", "へん"), Verbalize(verbalizer, "2", "編", "に", "ぺん"));
    }

    [Fact]
    public void GeneralRuleFractionDigits()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("kcal", "きろかろりー", "", "", "");
        mapBuilder.Add("歳", "さい", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            general_category_rule {
              category: KILO
              num_pron { val: ROKU sokuon: true }
            }
            general_category_rule {
              category: DEFAULT_8
              num_pron { val: ICHI sokuon: true decimal_fraction_digits_count_lt: 2 }
            }
            """);
        Assert.Equal((true, "ろっ", "きろかろりー"), Verbalize(verbalizer, "6", "kcal", "ろく", "きろかろりー"));
        // Case-insensitive ASCII lookup.
        Assert.True(verbalizer.IsCounterSuffix("KCal"u8, "きろかろりー"u8));
        Assert.Equal((true, "いっ", "さい"), Verbalize(verbalizer, "1", "歳", "いち", "さい"));
        Assert.Equal((true, "いっ", "さい"), Verbalize(verbalizer, "0.1", "歳", "いち", "さい", 1));
        Assert.Equal((false, "いち", "さい"), Verbalize(verbalizer, "0.01", "歳", "いち", "さい", 2));
    }

    [Fact]
    public void ExceptionRuleMatchers()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            exception_rule {
              suf: "日"
              suf_with_pron { suf: "日間" pron: "にちかん" }
              code_point_before_ne: "."
              num { eq: 1 code_point_before: "第" pron { num: "だいいち" } }
              num { eq: 2 pron { num: "ふつ" suf: "か" } }
              num { eq: 14 pron { preserve: true } }
              last_digit { eq: 4 pron { num: "よっ" suf: "か" } }
              num_text { eq: "幾" pron { suf: "か" } }
              otherwise { pron { suf: "にち" } }
            }
            """);
        Assert.Equal((true, "ふつ", "か"), Verbalize(verbalizer, "2", "日", "に", "にち"));
        Assert.Equal((true, "ふつ", "か"), Verbalize(verbalizer, "2", "日間", "に", "にちかん"));
        Assert.Equal((false, "に", "にち"), Verbalize(verbalizer, "2", "日", "に", "にち", 0, "."));
        // `code_point_before` mismatch, falls to `otherwise`.
        Assert.Equal((true, "いち", "にち"), Verbalize(verbalizer, "1", "日", "いち", "じつ"));
        Assert.Equal((true, "だいいち", "じつ"), Verbalize(verbalizer, "1", "日", "いち", "じつ", 0, "第"));
        // Preserved: found, but the prons are not modified.
        Assert.Equal((false, "よん", "にち"), Verbalize(verbalizer, "14", "日", "よん", "にち"));
        Assert.Equal((true, "よっ", "か"), Verbalize(verbalizer, "24", "日", "よん", "にち"));
        Assert.Equal((true, "いく", "か"), Verbalize(verbalizer, "幾", "日", "いく", "にち"));

        Assert.True(verbalizer.TryGetCounterSuffixType("日"u8, "にち"u8, out ReadOnlySpan<byte> type));
        Assert.Equal("日", Encoding.UTF8.GetString(type));
    }

    [Fact]
    public void Diagnostics()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("キロ", "きろ", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            general_category_rule {
              category: KILO
              num_pron { val: ROKU sokuon: true }
            }
            """);
        var diagnostics = new StringBuilder();
        Assert.True(verbalizer.Verbalize("6"u8, "キロ"u8, "ろく"u8, "きろ"u8, 0, ""u8, out _, out _, diagnostics));
        Assert.Equal("Matched fallback rule for category KILO and suffix キロ (きろ):\n  number: ろく -> ろっ\n",
                     diagnostics.ToString());

        byte[] num = "ろく"u8.ToArray();
        byte[] suf = "きろ"u8.ToArray();
        Assert.True(verbalizer.Verbalize("6"u8, "キロ"u8, ref num, ref suf, 0, ""u8));
        Assert.Equal("ろっ", Encoding.UTF8.GetString(num));
        Assert.Equal("きろ", Encoding.UTF8.GetString(suf));
    }

    [Fact]
    public void GetCounterSuffixType()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("本", "ほん", "ホ混合", "", "");
        mapBuilder.Add("キロ", "きろ", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, "");
        Assert.True(verbalizer.TryGetCounterSuffixType("本"u8, "ほん"u8, out ReadOnlySpan<byte> type));
        Assert.Equal("ホ混合", Encoding.UTF8.GetString(type));
        Assert.True(verbalizer.TryGetCounterSuffixType("キロ"u8, "きろ"u8, out type));
        Assert.Equal("KILO", Encoding.UTF8.GetString(type));
        Assert.False(verbalizer.TryGetCounterSuffixType("キロ"u8, "ほん"u8, out _));
    }

    [Fact]
    public void RewriteSuffixReading()
    {
        static string Rewrite(string reading, CounterSuffixChangeType type, string replacement = "") =>
            Encoding.UTF8.GetString(SuffixWordVerbalizer.Internal.RewriteSuffixReading(
                Encoding.UTF8.GetBytes(reading),
                new CounterSuffixChange { Type = type, Replacement = Encoding.UTF8.GetBytes(replacement) }));

        Assert.Equal("ほん", Rewrite("ほん", CounterSuffixChangeType.NONE));
        Assert.Equal("ぼん", Rewrite("ほん", CounterSuffixChangeType.VOICE));
        Assert.Equal("ぽん", Rewrite("ほん", CounterSuffixChangeType.DEVOICE));
        Assert.Equal("ば`", Rewrite("わ`", CounterSuffixChangeType.VOICE));
        Assert.Equal("ぱ", Rewrite("わ", CounterSuffixChangeType.DEVOICE));
        Assert.Equal("ぐみ", Rewrite("くみ", CounterSuffixChangeType.VOICE));
        Assert.Equal("どう", Rewrite("とう", CounterSuffixChangeType.VOICE));
        Assert.Equal("くみ", Rewrite("くみ", CounterSuffixChangeType.DEVOICE));
        Assert.Equal("", Rewrite("", CounterSuffixChangeType.VOICE));
        Assert.Equal("てすと", Rewrite("ほん", CounterSuffixChangeType.REPLACE, "てすと"));
    }

    [Fact]
    public void GeneralCounterCategories()
    {
        Assert.Equal(Fb.GeneralCategory.DEFAULT_9,
                     SuffixWordVerbalizerRulesUtil.GetGeneralCounterCategory("本"u8, "ほん"u8));
        Assert.Equal(Fb.GeneralCategory.DEFAULT_10,
                     SuffixWordVerbalizerRulesUtil.GetGeneralCounterCategory("羽"u8, "わ"u8));
        Assert.Equal(Fb.GeneralCategory.DEFAULT_2,
                     SuffixWordVerbalizerRulesUtil.GetGeneralCounterCategory("条"u8, "じょう"u8));
        Assert.Equal(Fb.GeneralCategory.DEFAULT_4,
                     SuffixWordVerbalizerRulesUtil.GetGeneralCounterCategory("時"u8, "じ"u8));
        Assert.Equal(Fb.GeneralCategory.DEFAULT_3,
                     SuffixWordVerbalizerRulesUtil.GetGeneralCounterCategory("人"u8, "にん"u8));
        Assert.Equal(Fb.GeneralCategory.DEFAULT_5,
                     SuffixWordVerbalizerRulesUtil.GetGeneralCounterCategory("カロリー"u8, "かろりー"u8));
    }

    [Fact]
    public void InvalidData()
    {
        var verbalizer = new SuffixWordVerbalizer(null);
        Assert.NotNull(verbalizer.Error);
        Assert.Throws<StatusException>(verbalizer.CheckStatus);
    }
}

public class SuffixWordVerbalizerRulesProtoToFbTest
{
    private static void Build(string rules, PronType pronType = PronType.Prons) =>
        SuffixWordVerbalizerTest.BuildVerbalizer(new SuffixWordMapBuilder(PronType.Prons), rules, pronType);

    [Fact]
    public void DuplicateKeys()
    {
        var e = Assert.Throws<StatusException>(() => Build("""
            exception_rule { suf: "本" otherwise { pron { preserve: true } } }
            exception_rule { suf: "本" otherwise { pron { preserve: true } } }
            """));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Equal("Duplicate key: 本 (exception_rule.suf)", e.Message);

        e = Assert.Throws<StatusException>(() => Build("""
            unidic_category_rule { category: "ホ混合" }
            unidic_category_rule { category: "ホ混合" }
            """));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Equal("Duplicate key: ホ混合 (unidic_category_rule.category)", e.Message);
    }

    [Fact]
    public void EmptyKeys()
    {
        var e = Assert.Throws<StatusException>(() => Build("exception_rule { num_text { eq: \"1\" } }"));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Equal("exception_rule.suf cannot be empty", e.Message);

        e = Assert.Throws<StatusException>(() => Build("unidic_category_rule { num_pron { val: ICHI } }"));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Equal("unidic_category_rule.category cannot be empty", e.Message);
    }

    [Fact]
    public void SufWithPronReadings()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Readings);
        SuffixWordVerbalizer verbalizer = SuffixWordVerbalizerTest.BuildVerbalizer(mapBuilder, """
            exception_rule {
              suf_with_pron { suf: "頭" pron: "とー" reading: "とう" }
              suf: "x"
              num { eq: 1 pron { num: "いっ" } }
            }
            """, PronType.Readings);
        Assert.Equal((true, "いっ", "とう"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "1", "頭", "いち", "とう"));
        Assert.Equal((false, "いち", "とー"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "1", "頭", "いち", "とー"));
    }

    [Fact]
    public void RepositoryRules()
    {
        // The rules and additional suffixes from the repository, without
        // UniDic / Mozc dictionaries.
        foreach (PronType pronType in new[] { PronType.Prons, PronType.Readings })
        {
            byte[] data = BuildSuffixWordVerbalizerData.Build(new BuildSuffixWordVerbalizerDataOptions
            {
                SuffixWordVerbalizerRulesPath =
                    RepoPaths.Resolve("mecari/counter_suffix/suffix_word_verbalizer_rules.textproto"),
                AdditionalCounterSuffixesPath = RepoPaths.Resolve("mecari/counter_suffix/ja_counter_suffixes.ltsv"),
                PronType = pronType,
            }, out SuffixWordMapBuilder mapBuilder);
            var verbalizer = new SuffixWordVerbalizer(
                Fb.SuffixWordVerbalizerData.GetRootAsSuffixWordVerbalizerData(new ByteBuffer(data)));
            verbalizer.CheckStatus();

            string sys = pronType == PronType.Prons ? "けー" : "けい";
            Assert.True(verbalizer.IsCounterSuffix("系"u8, Encoding.UTF8.GetBytes(sys)));
            Assert.True(verbalizer.IsCounterSuffix("KCAL"u8, "きろかろりー"u8));
            Assert.Equal((true, "いっ", "ちーむ"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "1", "チーム", "いち", "ちーむ"));
            Assert.Equal((true, "よー", "かかん"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "8", "日間", "はち", "にちかん"));
            Assert.Equal((true, "にじゅー いち", "にちかん"),
                         SuffixWordVerbalizerTest.Verbalize(verbalizer, "21", "日間", "にじゅー いち", "かかん"));
            // 対 has its own (manual) category: no sokuon on 8.
            Assert.Equal((false, "はち", "たい"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "8", "対", "はち", "たい"));
            Assert.Equal((true, "いっ", "たい"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "1", "対", "いち", "たい"));

            var text = new MemoryStream();
            using (var output = new StreamWritableFileForTest(text)) mapBuilder.Print(output);
            string printed = Encoding.UTF8.GetString(text.ToArray());
            Assert.Contains("対\tたい\t対\t\tmanual\n", printed);
            Assert.Contains($"系\t{sys}\t\t\tmanual\n", printed);
        }
    }

    private sealed class StreamWritableFileForTest(Stream stream) : WritableFile
    {
        public override StatusException? Error => null;

        public override bool Write(ReadOnlySpan<byte> data)
        {
            stream.Write(data);
            return true;
        }
    }
}
