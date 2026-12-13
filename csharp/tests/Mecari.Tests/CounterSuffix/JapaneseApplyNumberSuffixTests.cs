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

// C# port of mecari/counter_suffix/japanese_apply_number_suffix_test.cc.

using Mecari.CounterSuffix;
using Mecari.Semiotic;
using static Mecari.CounterSuffix.JapaneseApplyNumberSuffix;
using static Mecari.Tests.CounterSuffix.SuffixWordVerbalizerTest;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.CounterSuffix;

public sealed class JapaneseApplyNumberSuffixTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static Node InsertNode(Lattice lattice, int begin, int end, string pron,
                                   JapaneseSemioticType semioticType = JapaneseSemioticType.NONE)
    {
        Node node = lattice.Insert(begin, end);
        node.SemioticType = semioticType;
        node.SetPron(pron);
        return node;
    }

    [Fact]
    public void BasicNumPronModified()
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

        var lattice = new Lattice();
        lattice.SetText("6キロ");
        InsertNode(lattice, 0, 1, "ろく", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 1, 3, "きろ");
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("6 ろく 0 1 INTEGER\n" +
                     "6 ろっ 0 1 COUNTER_SANDHI_NUM INTEGER\n" +
                     "キロ きろ 1 3\n",
                     lattice.DebugString());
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

        var lattice = new Lattice();
        lattice.SetText("何分");
        InsertNode(lattice, 0, 1, "なに");
        InsertNode(lattice, 1, 2, "ふん");
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("何 なに 0 1\n" +
                     "何 なん 0 1 COUNTER_SANDHI_NUM\n" +
                     "分 ふん 1 2 <- 何 なに\n" +
                     "分 ぷん 1 2 COUNTER_SANDHI_SUF <- 何 なん\n",
                     lattice.DebugString());
    }

    [Fact]
    public void NumPronModifiedMatchingExists()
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

        var lattice = new Lattice();
        lattice.SetText("6キロ");
        InsertNode(lattice, 0, 1, "ろく", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 1, 3, "きろ");

        // Existing node that is same as a sandhi-modified one.
        // After applying sandhi, no new nodes should be inserted and this node should
        // have the INTEGER semiotic type.
        InsertNode(lattice, 0, 1, "ろっ");

        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("6 ろく 0 1 INTEGER\n" +
                     "6 ろっ 0 1 COUNTER_SANDHI_NUM INTEGER\n" +
                     "キロ きろ 1 3\n",
                     lattice.DebugString());
    }

    [Fact]
    public void BasicNumPronAndSuffixModified()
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

        var lattice = new Lattice();
        lattice.SetText("1本");
        InsertNode(lattice, 0, 1, "いち", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 1, 2, "ほん");
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("1 いち 0 1 INTEGER\n" +
                     "1 いっ 0 1 COUNTER_SANDHI_NUM INTEGER\n" +
                     "本 ほん 1 2 <- 1 いち\n" +
                     "本 ぽん 1 2 COUNTER_SANDHI_SUF <- 1 いっ\n",
                     lattice.DebugString());
    }

    [Fact]
    public void NumPronAndSuffixModifiedAndNonSandhiNum()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("本", "ほん", "ホ混合", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            unidic_category_rule {
              category: "ホ混合"
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
            }
            """);

        var lattice = new Lattice();
        lattice.SetText("1本");
        InsertNode(lattice, 0, 1, "いち", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 0, 1, "わん", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 1, 2, "ほん");
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("1 いち 0 1 INTEGER\n" +
                     "1 わん 0 1 INTEGER\n" +
                     "1 いっ 0 1 COUNTER_SANDHI_NUM INTEGER\n" +
                     "本 ほん 1 2 <- 1 いち | 1 わん\n" +
                     "本 ぽん 1 2 COUNTER_SANDHI_SUF <- 1 いっ\n",
                     lattice.DebugString());
    }

    [Fact]
    public void UnidicSufPronNormalization()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("編", "へん", "ヘ混合", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            unidic_category_rule {
              category: "ヘ混合"
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
            }
            """);

        var lattice = new Lattice();

        // In this example, "いっ" comes from the dictionary.
        // 1(いっ) + 編(へん) should not be matched because いっ initially
        // does not have semiotic type INTEGER.
        {
            lattice.SetText("1編");
            InsertNode(lattice, 0, 1, "いち", JapaneseSemioticType.INTEGER);
            InsertNode(lattice, 0, 1, "いっ");
            InsertNode(lattice, 0, 1, "ひと");
            InsertNode(lattice, 1, 2, "へん");
            InsertNode(lattice, 1, 2, "ぺん");
            ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
            Assert.Equal("1 いち 0 1 INTEGER\n" +
                         "1 いっ 0 1 COUNTER_SANDHI_NUM INTEGER\n" +
                         "1 ひと 0 1\n" +
                         "編 へん 1 2\n" +
                         "編 ぺん 1 2 COUNTER_SANDHI_SUF\n",
                         lattice.DebugString());
        }

        // Here, "じゅー いっ" is not present from the dictionary, so
        // so it is restricted by sandhi.
        {
            lattice.SetText("11編");
            InsertNode(lattice, 0, 2, "じゅー いち", JapaneseSemioticType.INTEGER);
            InsertNode(lattice, 0, 2, "いち いち", JapaneseSemioticType.DIGITS);
            InsertNode(lattice, 0, 2, "わん わん", JapaneseSemioticType.DIGITS_EN);
            InsertNode(lattice, 2, 3, "へん");
            InsertNode(lattice, 2, 3, "ぺん");
            ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
            Assert.Equal("11 じゅー いち 0 2 INTEGER\n" +
                         "11 いち いち 0 2 DIGITS\n" +
                         "11 わん わん 0 2 DIGITS_EN\n" +
                         "11 じゅー いっ 0 2 COUNTER_SANDHI_NUM INTEGER\n" +
                         "編 へん 2 3" +
                         " <- 11 じゅー いち | 11 いち いち | 11 わん わん\n" +
                         "編 ぺん 2 3 COUNTER_SANDHI_SUF\n",
                         lattice.DebugString());
        }
    }

    [Fact]
    public void NumPronAndSuffixWithMultiplePronsModified()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("本", "ほん", "ホ混合", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            unidic_category_rule {
              category: "ホ混合"
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
            }
            """);

        var lattice = new Lattice();
        lattice.SetText("1本");
        InsertNode(lattice, 0, 1, "いち", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 1, 2, "ほん");
        InsertNode(lattice, 1, 2, "ぽん");
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("1 いち 0 1 INTEGER\n" +
                     "1 いっ 0 1 COUNTER_SANDHI_NUM INTEGER\n" +
                     "本 ほん 1 2 <- 1 いち\n" +
                     "本 ぽん 1 2 COUNTER_SANDHI_SUF\n",
                     lattice.DebugString());
    }

    [Fact]
    public void NonSuffix()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("本", "ほん", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            general_category_rule {
              category: DEFAULT_9
              num_pron { val: ICHI sokuon: true suf: DEVOICE }
            }
            """);

        // 世界一早く
        var lattice = new Lattice();
        lattice.SetText("一早く");
        InsertNode(lattice, 0, 1, "いち", JapaneseSemioticType.INTEGER);
        InsertNode(lattice, 1, 3, "はやく");

        string beforeNumberSuffix = lattice.DebugString();
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal(beforeNumberSuffix, lattice.DebugString());
    }

    [Fact]
    public void FractionNumPronModified()
    {
        var mapBuilder = new SuffixWordMapBuilder(PronType.Prons);
        mapBuilder.Add("キロ", "きろ", "", "", "");
        SuffixWordVerbalizer verbalizer = BuildVerbalizer(mapBuilder, """
            general_category_rule {
              category: KILO
              num_pron { val: ROKU sokuon: true }
            }
            """);

        var lattice = new Lattice();
        lattice.SetText("1 6/11キロ");
        InsertNode(lattice, 0, 6, "いち と じゅー いち ぶん の ろく", JapaneseSemioticType.FRACTION);
        InsertNode(lattice, 6, 8, "きろ");
        ApplyNumberSuffix(verbalizer, PronType.Prons, lattice);
        Assert.Equal("1 6/11 いち と じゅー いち ぶん の ろく 0 6 FRACTION\n" +
                     "1 6/11 いち と じゅー いち ぶん の ろっ 0 6 COUNTER_SANDHI_NUM" +
                     " FRACTION\n" +
                     "キロ きろ 6 8\n",
                     lattice.DebugString());
    }
}
