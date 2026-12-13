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


// C# port of mecari/base_japanese_analyzer_test.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using static Mecari.Tests.Testing.ParseTextProto;
using Analyzer = Mecari.BaseJapaneseAnalyzer<Mecari.JapaneseLatticePopulatorOnly, Mecari.JapaneseNodePopulatorOnly,
                                             Mecari.JapaneseSubNodePopulatorOnly>;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;
using Lattice = Mecari.JapaneseLatticePopulatorOnly;

namespace Mecari.Tests;

public class BaseJapaneseAnalyzerTest
{
    private Analyzer? _analyzer;
    private HamlexJapaneseLexicon? _dictionary;

    private Analyzer BuildAnalyzer(JapaneseDictionaryBuilder builder)
    {
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> dictDataOffset = builder.Build(fbb);
        fbb.Finish(dictDataOffset.Value);
        _dictionary = HamlexJapaneseLexicon.From(fbb.SizedByteArray());
        _analyzer = new Analyzer(new JapaneseLatticePopulatorResources(
            _dictionary, SuffixWordVerbalizer: null, MonetaryData: null, TimeZoneData: null,
            JapaneseTransliterator: null, PronType.Prons));
        return _analyzer;
    }

    private static void PopulateNodes(Analyzer analyzer, string sentence, Lattice lattice) =>
        analyzer.PopulateNodes(System.Text.Encoding.UTF8.GetBytes(sentence), lattice);

    // `analyzer.PopulateNodes(annotation, lattice)`; skips the test while
    // `JapaneseAnnotationPopulator` is not ported on this branch.
    internal static void PopulateNodesFromAnnotation<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, AnnotatedSentence sentence, TLattice lattice)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        analyzer.PopulateNodes(sentence, lattice);
    }

    private static AnnotatedSentence SentenceWithToken(string tokenTextproto)
    {
        var sentence = new AnnotatedSentence();
        sentence.Tokens.Add(ParseTextProtoOrDie<Token>(tokenTextproto));
        return sentence;
    }

    [Fact]
    public void PopulateNodes_SingleCodePointUnk()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("パトゥ", "ぱとぅ");
        builder.Add("トゥ", "とー");
        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        PopulateNodes(analyzer, "a パトゥ", lattice);
        Assert.Equal("a えー_1 0 1 UNK LSEQ\n" +
                     "パトゥ ぱとぅ 1 5\n" +
                     "パ ぱ 1 3 UNK\n" +
                     "トゥ とー 3 5\n",
                     lattice.DebugString());
    }

    // Format:
    // "surface pron begin end attr"
    // attr 0 => normal node
    // attr 1 => unknown node
    // attr 2 => invalid node
    // attr 3 => unknown and invalid node.
    private static readonly string[][] PopulateNodesWithAnnotationCases =
    [
        ["""tokens { surface: "羽生" pron_parts { pron: "はにゅう" } } tokens { surface: "結弦" pron_parts { pron: "ゆづる" } }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 ANNOTATION_MATCH\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n結弦 ゆづる 2 4 ANNOTATION_MATCH\n"],
        ["""tokens { surface: "羽生" pron_parts { pron: "はにゅう" } } tokens { surface: "結弦" pron_parts { pron: "ゆづる" } has_preceding_space: true }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 ANNOTATION_MATCH\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n結弦 ゆづる 2 5 ANNOTATION_MATCH\n"],
        ["""tokens { surface: "羽" } tokens { surface: "生" } tokens { surface: "結" } tokens { surface: "弦" }""",
         "羽 はね 0 1\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n生 き 1 2\n生 なま 1 2\n結弦 ゆづる 2 4 INVALID\n結 * 2 3 UNK COMPOUND ANNOTATION_INSERTED\n弦 * 3 4 UNK COMPOUND ANNOTATION_INSERTED\n"],
        ["""tokens { surface: "羽" } tokens { surface: "生" } tokens { surface: "結弦" pron_parts { pron: "ゆづる" } has_preceding_space: true }""",
         "羽 はね 0 1\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n生 き 1 2\n生 なま 1 2\n結弦 ゆづる 2 5 ANNOTATION_MATCH\n"],
        ["""tokens { surface: "羽生結" } tokens { surface: "弦" }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n羽生結 * 0 3 UNK COMPOUND ANNOTATION_INSERTED\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n結弦 ゆづる 2 4 INVALID\n弦 * 3 4 UNK COMPOUND ANNOTATION_INSERTED\n"],
        ["""tokens { surface: "羽生結弦" }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n羽生結弦 * 0 4 UNK COMPOUND ANNOTATION_INSERTED\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n結弦 ゆづる 2 4 INVALID\n"],
        ["""tokens { surface: "羽生結弦" token_type: COMPOUND}""",
         "羽 はね 0 1\n羽生 はぶ 0 2\n羽生 はにゅう 0 2\n生 き 1 2\n生 なま 1 2\n結弦 ゆづる 2 4\n"],
        ["""tokens { surface: "羽生" pron_parts { pron: "はねなま" } } tokens { surface: "結弦" pron_parts { pron: "むすぶげん" } }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n羽生 はねなま 0 2 UNK ANNOTATION_INSERTED\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n結弦 ゆづる 2 4 INVALID\n結弦 むすぶげん 2 4 UNK ANNOTATION_INSERTED\n"],
        ["""tokens { surface: "羽生" pron_parts { pron: "はねなま" } token_type: COMPOUND } tokens { surface: "結弦" pron_parts { pron: "むすぶげん" } token_type: COMPOUND }""",
         "羽 はね 0 1 ANNOTATION_MATCH\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n生 き 1 2 INVALID\n生 なま 1 2 ANNOTATION_MATCH\n結弦 ゆづる 2 4 INVALID\n結弦 むすぶげん 2 4 UNK PARTIAL ANNOTATION_INSERTED\n"],
        ["""tokens { surface: "羽生結弦" pron_parts { pron: "はにゅうゆづる" } token_type: COMPOUND }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 ANNOTATION_MATCH\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n結弦 ゆづる 2 4 ANNOTATION_MATCH\n"],
        ["""tokens { surface: "羽生善治" pron_parts { pron: "はぶよしはる" } token_type: COMPOUND } tokens { surface: "羽生結弦" pron_parts { pron: "はにゅうゆづる" } token_type: COMPOUND has_preceding_space: true }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 ANNOTATION_MATCH\n羽生 はにゅう 0 2 INVALID\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n善治 よしはる 2 4 ANNOTATION_MATCH\n羽 はね 4 6 INVALID\n羽生 はぶ 4 7 INVALID\n羽生 はにゅう 4 7 ANNOTATION_MATCH\n生 き 6 7 INVALID\n生 なま 6 7 INVALID\n結弦 ゆづる 7 9 ANNOTATION_MATCH\n"],
        ["""tokens { surface: "羽生善治" pron_parts { pron: "しょうぎ" } token_type: COMPOUND } tokens { surface: "羽生結弦" pron_parts { pron: "すけーと" } token_type: COMPOUND has_preceding_space: true }""",
         "羽 はね 0 1 INVALID\n羽生 はぶ 0 2 INVALID\n羽生 はにゅう 0 2 INVALID\n羽生善治 しょうぎ 0 4 UNK COMPOUND PARTIAL ANNOTATION_INSERTED\n生 き 1 2 INVALID\n生 なま 1 2 INVALID\n善治 よしはる 2 4 INVALID\n羽 はね 4 6 INVALID\n羽生 はぶ 4 7 INVALID\n羽生 はにゅう 4 7 INVALID\n羽生結弦 すけーと 4 9 UNK COMPOUND PARTIAL ANNOTATION_INSERTED\n生 き 6 7 INVALID\n生 なま 6 7 INVALID\n結弦 ゆづる 7 9 INVALID\n"],
        ["""tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND } tokens { surface: "筑波山" pron_parts { pron: "つくばさん" } token_type: COMPOUND has_preceding_space: true }""",
         "吉田 よしだ 0 2 ANNOTATION_MATCH\n山 さん 2 3 INVALID\n山 やま 2 3 ANNOTATION_MATCH\n筑波 つくば 3 6 ANNOTATION_MATCH\n山 さん 6 7 ANNOTATION_MATCH\n山 やま 6 7 INVALID\n"],
        ["""tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND } tokens { surface: "筑波山" pron_parts { pron: "つくばさん" } token_type: COMPOUND }""",
         "吉田 よしだ 0 2 ANNOTATION_MATCH\n山 さん 2 3 INVALID\n山 やま 2 3 ANNOTATION_MATCH\n筑波 つくば 3 5 ANNOTATION_MATCH\n山 さん 5 6 ANNOTATION_MATCH\n山 やま 5 6 INVALID\n"],
        ["""tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND } tokens { surface: "筑波山" pron_parts { pron: "つくばさん" } }""",
         "吉田 よしだ 0 2 ANNOTATION_MATCH\n山 さん 2 3 INVALID\n山 やま 2 3 ANNOTATION_MATCH\n筑波 つくば 3 5 INVALID\n筑波山 つくばさん 3 6 UNK COMPOUND ANNOTATION_INSERTED\n山 さん 5 6 INVALID\n山 やま 5 6 INVALID\n"],
        ["""tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND } tokens { surface: "筑波山" pron_parts { pron: "つくばやま" } token_type: COMPOUND has_preceding_space: true}""",
         "吉田 よしだ 0 2 ANNOTATION_MATCH\n山 さん 2 3 INVALID\n山 やま 2 3 ANNOTATION_MATCH\n筑波 つくば 3 6 ANNOTATION_MATCH\n山 さん 6 7 INVALID\n山 やま 6 7 ANNOTATION_MATCH\n"],
        ["""tokens { surface: "吉田山" pron_parts { pron: "*やま" } token_type: COMPOUND } tokens { surface: "筑波山" pron_parts { pron: "つくば*" } token_type: COMPOUND }""",
         "吉田 よしだ 0 2 PARTIAL LITERAL\n山 さん 2 3 INVALID\n山 やま 2 3 ANNOTATION_MATCH\n筑波 つくば 3 5 ANNOTATION_MATCH\n山 さん 5 6 PARTIAL LITERAL\n山 やま 5 6 PARTIAL LITERAL\n"],
        ["""tokens { surface: "吉田123山" pron_parts { pron: "よしだ*やま" } token_type: COMPOUND }""",
         "吉田 よしだ 0 2 ANNOTATION_MATCH\n123 ひゃく_2 に_1 じゅー_1 さん_0 2 5 UNK PARTIAL LITERAL INTEGER\n123 いち_2 にー_1 さん_0 2 5 UNK PARTIAL LITERAL DIGITS\n123 わん_1 つー_1 すりー_2 2 5 UNK PARTIAL LITERAL DIGITS_EN\n山 さん 5 6 INVALID\n山 やま 5 6 ANNOTATION_MATCH\n"],
    ];

    [Fact]
    public void PopulateNodesWithAnnotationTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add("羽生", "はぶ");
        builder.Add("羽生", "はにゅう");
        builder.Add("羽", "はね");
        builder.Add("生", "なま");
        builder.Add("生", "き");
        builder.Add("善治", "よしはる");
        builder.Add("結弦", "ゆづる");
        builder.Add("吉田", "よしだ");
        builder.Add("筑波", "つくば");
        builder.Add("山", "やま");
        builder.Add("山", "さん");

        Analyzer analyzer = BuildAnalyzer(builder);

        Assert.Equal(18, PopulateNodesWithAnnotationCases.Length);
        foreach (string[] c in PopulateNodesWithAnnotationCases)
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>(c[0]);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal(c[1], lattice.DebugString());
        }
    }

    [Fact]
    public void PopulateNodesWithLowerCasedLookupTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add("abc", "あい", 2);
        builder.Add("de", "うえ");
        builder.Add("FG", "かき");

        Analyzer analyzer = BuildAnalyzer(builder);

        {
            var lattice = new Lattice();
            PopulateNodes(analyzer, "ABC DE FG", lattice);
            Assert.Equal("ABC あい_2 0 3\n" +
                         "DE うえ 3 6\n" +
                         "FG かき 6 9\n",
                         lattice.DebugString());
        }
        {
            var lattice = new Lattice();
            PopulateNodes(analyzer, "abc De FG", lattice);
            Assert.Equal("abc あい_2 0 3\n" +
                         "De うえ 3 6\n" +
                         "FG かき 6 9\n",
                         lattice.DebugString());
        }
        {
            var lattice = new Lattice();
            PopulateNodes(analyzer, "ABCDEFG", lattice);
            Assert.Equal("ABCDEFG えー_1 びー_1 しー_1 でぃー_1 いー_1 えふ_1 じー_1 0 7" +
                         " UNK LSEQ\n",
                         lattice.DebugString());
        }
    }

    [Fact]
    public void PopulateNodesWithNfkcLookupTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add(":", "sil-s");
        builder.Add(":", "sil-m");
        builder.Add("アパート", "あぱーと");

        Analyzer analyzer = BuildAnalyzer(builder);

        {
            var lattice = new Lattice();
            PopulateNodes(analyzer, "：", lattice);
            Assert.Equal("： sil-m 0 1\n" +
                         "： sil-s 0 1\n",
                         lattice.DebugString());
        }

        {
            var lattice = new Lattice();
            // Normalized length is larger than the original length (㌀ -> アパート).
            PopulateNodes(analyzer, "㌀", lattice);
            Assert.Equal("㌀ あぱーと 0 1\n", lattice.DebugString());
        }
    }

    private static Analyzer BuildAccentTestAnalyzer(BaseJapaneseAnalyzerTest test)
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("onetwo", "いちにー");
        builder.Add("guava", "ぐぁば");
        builder.Add("kevin", "けゔぃん");
        {
            Token multiPartToken = ParseTextProtoOrDie<Token>("""
                surface: "threefour"
                pron_parts { pron: "さん" }
                pron_parts { pron: "よん" }
                """);
            builder.Add(multiPartToken);
        }
        return test.BuildAnalyzer(builder);
    }

    [Fact]
    public void CompoundAccentTest()
    {
        Analyzer analyzer = BuildAccentTestAnalyzer(this);

        // {onetwo:いちにー} node should be invalid if the token is ^いち ^にー.
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "onetwo"
                pron_parts {
                  pron: "いち"
                  accent { begin_group: true type: 0 }
                }
                pron_parts {
                  pron: "にー"
                  accent { begin_group: true type: 1 }
                }
                token_type: COMPOUND
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("onetwo いちにー 0 6 INVALID\n" +
                         "onetwo いち にー 0 6 UNK PARTIAL ANNOTATION_INSERTED\n",
                         lattice.DebugString());
            Assert.Equal("^いち ^に!ー", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[1]));
        }

        // ^ぐあ!ば + ぐぁば  => ^ぐぁ!ば
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "guava"
                pron_parts {
                  pron: "ぐあば"
                  accent { begin_group: true type: 2 }
                }
                token_type: COMPOUND
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("guava ぐぁば 0 5 ANNOTATION_MATCH\n", lattice.DebugString());
            Assert.Equal("^ぐぁ!ば", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[0]));
        }

        // ^ぐ!あば + ぐぁば => no alignment
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "guava"
                pron_parts {
                  pron: "ぐあば"
                  accent { begin_group: true type: 1 }
                }
                token_type: COMPOUND
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("guava ぐぁば 0 5 INVALID\n" +
                         "guava ぐあば 0 5 UNK PARTIAL ANNOTATION_INSERTED\n",
                         lattice.DebugString());
        }

        // Multi-part token matches multi-part pron.
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "threefour"
                pron_parts {
                  pron: "さん"
                  accent { begin_group: true type: 1 }
                }
                pron_parts {
                  pron: "よん"
                  accent { begin_group: true type: 1 }
                }
                token_type: COMPOUND
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("threefour さん よん 0 9 ANNOTATION_MATCH\n", lattice.DebugString());
            Assert.Equal("^さ!ん ^よ!ん", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[0]));
        }

        // A single token matches a node sequence.
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "guava kevin onetwo"
                pron_parts {
                  pron: "ぐあば"
                  accent { begin_group: true type: 2 }
                }
                pron_parts {
                  pron: "けびん"
                  accent { begin_group: true type: 2 }
                }
                pron_parts {
                  pron: "いち"
                  accent { begin_group: true type: 0 }
                }
                pron_parts {
                  pron: "にー"
                  accent { begin_group: false type: 1 }
                }
                token_type: COMPOUND
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("guava ぐぁば 0 5 ANNOTATION_MATCH\n" +
                         "kevin けゔぃん 5 11 ANNOTATION_MATCH\n" +
                         "onetwo いちにー 11 18 ANNOTATION_MATCH\n",
                         lattice.DebugString());
            Assert.Equal("^ぐぁ!ば", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[0]));
            Assert.Equal("^けゔぃ!ん", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(5)[0]));
            Assert.Equal("^いちに!ー", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(11)[0]));
        }
    }

    [Fact]
    public void ConstraintAccentTest()
    {
        Analyzer analyzer = BuildAccentTestAnalyzer(this);

        // {onetwo:いちにー} node should be invalid if the token is ^いち ^にー.
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "onetwo"
                pron_parts {
                  pron: "いち"
                  accent { begin_group: true type: 0 }
                }
                pron_parts {
                  pron: "にー"
                  accent { begin_group: true type: 1 }
                }
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("onetwo いちにー 0 6 INVALID\n" +
                         "onetwo いち にー 0 6 UNK ANNOTATION_INSERTED\n",
                         lattice.DebugString());
            Assert.Equal("^いち ^に!ー", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[1]));
        }

        // ^ぐあ!ば + ぐぁば  => ^ぐぁ!ば
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "guava"
                pron_parts {
                  pron: "ぐあば"
                  accent { begin_group: true type: 2 }
                }
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("guava ぐぁば 0 5 ANNOTATION_MATCH\n", lattice.DebugString());
            Assert.Equal("^ぐぁ!ば", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[0]));
        }

        // ^ぐ!あば + ぐぁば => no alignment
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "guava"
                pron_parts {
                  pron: "ぐあば"
                  accent { begin_group: true type: 1 }
                }
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("guava ぐぁば 0 5 INVALID\n" +
                         "guava ぐあば 0 5 UNK ANNOTATION_INSERTED\n",
                         lattice.DebugString());
        }

        // Multi-part token matches multi-part pron.
        {
            var lattice = new Lattice();
            AnnotatedSentence sentence = SentenceWithToken("""
                surface: "threefour"
                pron_parts {
                  pron: "さん"
                  accent { begin_group: true type: 1 }
                }
                pron_parts {
                  pron: "よん"
                  accent { begin_group: true type: 1 }
                }
                """);
            PopulateNodesFromAnnotation(analyzer, sentence, lattice);
            Assert.Equal("threefour さん よん 0 9 ANNOTATION_MATCH\n", lattice.DebugString());
            Assert.Equal("^さ!ん ^よ!ん", JapaneseNodeDebug.NodeOracleAccentsDebugString(lattice.BeginNodes(0)[0]));
        }
    }

    [Fact]
    public void AddSemioticConstraintTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("1", "いち");

        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        AnnotatedSentence input = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "20" semiotic_types: DIGITS_EN }
            """);
        PopulateNodesFromAnnotation(analyzer, input, lattice);
        Assert.Equal("20 に_1 じゅー_1 0 2 UNK INVALID INTEGER\n" +
                     "20 にー_1 ぜろ_1 0 2 UNK INVALID DIGITS\n" +
                     "20 にー_1 れー_1 0 2 UNK INVALID DIGITS_ZERO_REI\n" +
                     "20 にー_1 まる_0 0 2 UNK INVALID DIGITS_ZERO_MARU\n" +
                     "20 つー_1 ぜろ_1 0 2 UNK ANNOTATION_MATCH DIGITS_EN\n",
                     lattice.DebugString());
    }

    [Fact]
    public void MixedLatinNumberTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("新橋", "しんばし");

        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        PopulateNodes(analyzer, "H1B", lattice);
        Assert.Equal("H えいち_1 0 1 UNK LSEQ\n" +
                     "1 いち_2 1 2 UNK INTEGER\n" +
                     "1 わん_1 1 2 UNK DIGITS_EN\n" +
                     "B びー_1 2 3 UNK LSEQ\n",
                     lattice.DebugString());
    }

    [Fact]
    public void DecimalTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("1", "いち");

        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        PopulateNodes(analyzer, "1.10", lattice);
        Assert.Equal(
            "1.10 いっ_2 てん_0 いち_2 ぜろ_1 0 4 UNK DECIMAL\n" +
            "1.10 いち_2 がつ_0 とー_0 か_0 0 4 UNK DATE_MD\n" +
            "1.10 じゅー_1 がつ_0 ついたち_4 0 4 UNK DATE_DM\n" +
            "1.10 じゅー_1 ねん_0 いち_2 がつ_0 0 4 UNK DATE_MY\n",
            lattice.DebugString());
    }

    [Fact]
    public void FractionTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("1", "いち");

        Analyzer analyzer = BuildAnalyzer(builder);
        var lattice = new Lattice();
        PopulateNodes(analyzer, "1/2, 1 / 2, 3 1/2, ¾, 1¾, 1 ¾, 20⁄100", lattice);
        Assert.Equal(
            "1/2 に_1 ぶん_0 の_0 いち_2 0 3 UNK FRACTION\n" +
            "1/2 いち_2 がつ_0 ふつ_1 か_0 0 3 UNK DATE_MD\n" +
            ", * 3 4 UNK\n" +
            "1 / 2 に_1 ぶん_0 の_0 いち_2 4 10 UNK FRACTION\n" +
            ", * 10 11 UNK\n" +
            "3 さん_0 11 13 UNK INTEGER\n" +
            "3 すりー_2 11 13 UNK DIGITS_EN\n" +
            "3 1/2 さん_0 と_0 に_1 ぶん_0 の_0 いち_2 11 17 UNK FRACTION\n" +
            "1/2 いち_2 がつ_0 ふつ_1 か_0 13 17 UNK DATE_MD\n" +
            ", * 17 18 UNK\n" +
            "¾ よん_1 ぶん_0 の_0 さん_0 18 20 UNK FRACTION\n" +
            ", * 20 21 UNK\n" +
            "1¾ いち_2 と_0 よん_1 ぶん_0 の_0 さん_0 21 24 UNK FRACTION\n" +
            ", * 24 25 UNK\n" +
            "1 ¾ いち_2 と_0 よん_1 ぶん_0 の_0 さん_0 25 29 UNK FRACTION\n" +
            ", * 29 30 UNK\n" +
            "20⁄100 ひゃく_2 ぶん_0 の_0 に_1 じゅー_1 30 37 UNK FRACTION\n",
            lattice.DebugString());
    }

    [Fact]
    public void TimeTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("1", "いち");

        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        PopulateNodes(analyzer, "15:30", lattice);
        Assert.Equal(
            "15:30 じゅー_1 ご_1 たい_1 さん_0 じゅー_1 0 5 UNK RATIO\n" +
            "15:30 じゅー_1 ご_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 5 UNK TIME_OF_DAY_24\n" +
            "15:30 ごご_1 さん_0 じ_0 さん_0 じゅっ_0 ぷん_0 0 5 UNK " +
            "TIME_OF_DAY_12\n",
            lattice.DebugString());
    }

    [Fact]
    public void LseqTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("1", "いち");  // dictionary cannot be empty
        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        PopulateNodes(analyzer, "NCIS", lattice);
        Assert.Equal("NCIS えぬ_1 しー_1 あい_1 えす_1 0 4 UNK LSEQ\n", lattice.DebugString());
    }

    [Fact]
    public void SemioticAndTransliterated()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("-", "の");
        builder.Add("2", "ふつ");
        Analyzer analyzer = BuildAnalyzer(builder);

        var lattice = new Lattice();
        PopulateNodes(analyzer, "A100-2", lattice);
        Assert.Equal("A えー_1 0 1 UNK LSEQ\n" +
                     "100 ひゃく_2 1 4 UNK INTEGER\n" +
                     "100 いち_2 ぜろ_1 ぜろ_1 1 4 UNK DIGITS\n" +
                     "100 いち_2 れー_1 れー_1 1 4 UNK DIGITS_ZERO_REI\n" +
                     "100 いち_2 まる_0 まる_0 1 4 UNK DIGITS_ZERO_MARU\n" +
                     "100 わん_1 ぜろ_1 ぜろ_1 1 4 UNK DIGITS_EN\n" +
                     "100-2 ひゃく_2 たい_1 に_1 1 6 UNK RATIO\n" +
                     "100-2 ひゃく_2 ねん_0 に_1 がつ_0 1 6 UNK DATE_YM\n" +
                     "- の 4 5\n" +
                     "2 ふつ 5 6\n" +
                     "2 に_1 5 6 UNK INTEGER\n" +
                     "2 にー_1 5 6 UNK DIGITS\n" +
                     "2 つー_1 5 6 UNK DIGITS_EN\n",
                     lattice.DebugString());
    }

    [Fact]
    public void GeminateEdgesRemovedAfterAnnotatedInsertions()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("年", "ねん");
        builder.Add("日", "にち");

        // Impossible pron before `sil`, edges from it should be removed.
        builder.Add("日", "にっ");

        builder.Add("、", "sil-m");
        Analyzer analyzer = BuildAnalyzer(builder);

        var sentence = new AnnotatedSentence();
        {
            // This token won't match the lattice, so a new node should be inserted.
            var token = new Token { Surface = "69年日", TokenType = Token.Types.TokenType.Compound };
            token.PronParts.Add(new Token.Types.PronPart { Pron = "ろくじゅーく" });
            token.PronParts.Add(new Token.Types.PronPart { Pron = "ねん" });
            token.PronParts.Add(new Token.Types.PronPart { Pron = "にち" });
            sentence.Tokens.Add(token);
        }
        {
            var token = new Token { Surface = "、" };
            token.PronParts.Add(new Token.Types.PronPart { Pron = "sil-m" });
            sentence.Tokens.Add(token);
        }

        var lattice = new Lattice();
        PopulateNodesFromAnnotation(analyzer, sentence, lattice);
        Assert.Equal("69 ろく_2 じゅー_1 きゅー_1 0 2 UNK INVALID INTEGER\n" +
                     "69 ろく_2 きゅー_1 0 2 UNK INVALID DIGITS\n" +
                     "69 しっくす_1 ないん_1 0 2 UNK INVALID DIGITS_EN\n" +
                     "69年日 ろくじゅーく ねん にち 0 4 UNK COMPOUND PARTIAL" +
                     " ANNOTATION_INSERTED\n" +
                     "年 ねん 2 3 INVALID\n" +
                     "日 にち 3 4 INVALID\n" +
                     "日 にっ 3 4 INVALID\n" +
                     "、 sil-m 4 5 ANNOTATION_MATCH" +
                     " <- 日 にち | 69年日 ろくじゅーく ねん にち\n",
                     lattice.DebugString());
        Assert.NotEmpty(analyzer.FindBestPath(lattice));
    }

    [Fact]
    public void GeminateEdgesCleanupDoesNotRemoveAnnotationInsertedNodes()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("接", "せつ");
        Analyzer analyzer = BuildAnalyzer(builder);

        var sentence = new AnnotatedSentence();
        {
            // This token won't match the lattice, so a new node should be inserted.
            var token = new Token { Surface = "接" };
            // Invalid at the end of a sentence, but should not be removed because it
            // is annotation-inserted.
            token.PronParts.Add(new Token.Types.PronPart { Pron = "せっ" });
            sentence.Tokens.Add(token);
        }

        var lattice = new Lattice();
        PopulateNodesFromAnnotation(analyzer, sentence, lattice);
        Assert.Equal("接 せつ 0 1 INVALID\n" +
                     "接 せっ 0 1 UNK ANNOTATION_INSERTED\n",
                     lattice.DebugString());
        Assert.NotEmpty(analyzer.FindBestPath(lattice));
    }

    [Fact]
    public void GeminateEdgesCleanupDoesNotRemoveAnnotationMatchNodes()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("接", "せつ");
        builder.Add("接", "せっ");
        Analyzer analyzer = BuildAnalyzer(builder);

        var sentence = new AnnotatedSentence();
        {
            // This token won't match the lattice, so a new node should be inserted.
            var token = new Token { Surface = "接" };
            // Invalid at the end of a sentence, but should not be removed because it
            // is annotation-matched.
            token.PronParts.Add(new Token.Types.PronPart { Pron = "せっ" });
            sentence.Tokens.Add(token);
        }

        var lattice = new Lattice();
        PopulateNodesFromAnnotation(analyzer, sentence, lattice);
        Assert.Equal("接 せっ 0 1 ANNOTATION_MATCH\n" +
                     "接 せつ 0 1 INVALID\n",
                     lattice.DebugString());
        Assert.NotEmpty(analyzer.FindBestPath(lattice));
    }
}
