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

// C# port of mecari/japanese_lattice_populator_test.cc.

using Google.FlatBuffers;
using Mecari.CharCategory;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.Tests.Testing;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests;

public class JapaneseLatticePopulatorTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private HamlexJapaneseLexicon? _dictionary;
    private MockTransliterator _mockTransliterator = new();

    private void BuildDictionary(JapaneseDictionaryBuilder builder)
    {
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> dictDataOffset = builder.Build(fbb);
        fbb.Finish(dictDataOffset.Value);
        _dictionary = HamlexJapaneseLexicon.From(fbb.SizedByteArray());
    }

    private JapaneseLatticePopulator<Node, BaseJapaneseSubNode> MakePopulator(
        Lattice lattice, PronType pronType = PronType.Prons) =>
        new(new JapaneseLatticePopulatorResources(
                _dictionary, SuffixWordVerbalizer: null, MonetaryData: null, TimeZoneData: null,
                _mockTransliterator, pronType),
            lattice);

    private void MockTransliterations(params (string Surface, string[] Prons)[] transliterations) =>
        _mockTransliterator = new MockTransliterator(transliterations);

    private static Span S(int beginWs, int begin, int end) => Span.Build(beginWs, begin, end);

    [Fact]
    public void IsValidNodeTest()
    {
        var lattice = new Lattice();
        var populator = new JapaneseLatticePopulator<Node, BaseJapaneseSubNode>(
            new JapaneseLatticePopulatorResources(), lattice);

        lattice.SetText("");
        populator.PopulateValidBoundaries();

        lattice.SetText("新橋10");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 1)));  // 新
        Assert.True(populator.IsValidNode(S(0, 0, 2)));  // 新橋
        Assert.False(populator.IsValidNode(S(2, 2, 3)));  // 1
        Assert.True(populator.IsValidNode(S(2, 2, 4)));  // 10

        lattice.SetText("BlockAttack");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 5)));  // Block
        Assert.True(populator.IsValidNode(S(5, 5, 11)));  // Attack
        Assert.True(populator.IsValidNode(S(0, 0, 11)));  // BlockAttack

        lattice.SetText("5²");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 1)));  // 5
        Assert.True(populator.IsValidNode(S(1, 1, 2)));  // ²

        lattice.SetText("..");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 1)));  // .
        Assert.True(populator.IsValidNode(S(1, 1, 2)));  // .

        lattice.SetText("Ab");
        populator.PopulateValidBoundaries();
        Assert.False(populator.IsValidNode(S(0, 0, 1)));  // A
        Assert.False(populator.IsValidNode(S(1, 1, 2)));  // b

        lattice.SetText("helloworld");
        lattice.SetBoundaryConstraint(5, BoundaryConstraintType.BoundarySplit);
        populator.PopulateValidBoundaries();
        Assert.False(populator.IsValidNode(S(0, 0, 1)));  // h
        Assert.False(populator.IsValidNode(S(0, 0, 4)));  // hell
        Assert.True(populator.IsValidNode(S(0, 0, 5)));  // hello
        Assert.False(populator.IsValidNode(S(5, 5, 7)));  // ow
        Assert.True(populator.IsValidNode(S(5, 5, 10)));  // world

        // Boundary between decimal digits of different scripts is allowed.
        lattice.SetText("૨5");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 1)));
        Assert.True(populator.IsValidNode(S(1, 1, 2)));

        lattice.SetText("きょうと");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 2)));  // きょ
        Assert.False(populator.IsValidNode(S(0, 0, 1)));  // き
        Assert.False(populator.IsValidNode(S(1, 1, 3)));  // ょう

        lattice.SetText("キョウト");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 2)));  // キョ
        Assert.False(populator.IsValidNode(S(0, 0, 1)));  // キ
        Assert.False(populator.IsValidNode(S(1, 1, 3)));  // ョウ

        // "き" => "ョ" is valid.
        lattice.SetText("きョウト");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 2)));  // きョ
        Assert.True(populator.IsValidNode(S(0, 0, 1)));  // き
        Assert.True(populator.IsValidNode(S(1, 1, 3)));  // ョウ

        lattice.SetText("き ょうと");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 1)));  // き
        Assert.True(populator.IsValidNode(S(1, 2, 4)));  // _ょう

        lattice.SetText("ょう");
        populator.PopulateValidBoundaries();
        Assert.True(populator.IsValidNode(S(0, 0, 2)));  // ょう
    }

    [Fact]
    public void Populate()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("a", "あ");
        BuildDictionary(builder);

        var lattice = new Lattice();
        lattice.SetText("aぉぃ");
        MakePopulator(lattice).PopulateNodes();
        Assert.Equal("a あ 0 1\n" +
                     "ぉぃ ぉぃ 1 3 UNK\n", lattice.DebugString());

        lattice.SetText("ぉゖぉ");
        MakePopulator(lattice).PopulateNodes();
        Assert.Equal("ぉ ぉ 0 1 UNK\n" +
                     "ゖぉ けぉ 1 3 UNK\n", lattice.DebugString());
    }

    [Fact]
    public void RemoveInvalidGeminateEdges()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("ニツ", "にっ");
        builder.Add("ニ", "に");
        builder.Add("池", "ち");
        builder.Add("池", "いけ");
        // ツ{つ} will be populated by fallback.
        BuildDictionary(builder);

        {
            var lattice = new Lattice();
            lattice.SetText("ニツ池");
            var populator = MakePopulator(lattice);
            populator.PopulateNodes();
            populator.PostProcess();
            Assert.Equal("ニ に 0 1\n" +
                         "ニツ にっ 0 2\n" +
                         "ツ つ 1 2 UNK\n" +
                         "池 ち 2 3\n" +
                         "池 いけ 2 3 <- ツ つ\n", lattice.DebugString());
        }

        // Sentence-final geminate
        {
            var lattice = new Lattice();
            lattice.SetText("ニツ");
            var populator = MakePopulator(lattice);
            populator.PopulateNodes();
            populator.PostProcess();
            Assert.Equal("ニ に 0 1\n" +
                         "ツ つ 1 2 UNK\n", lattice.DebugString());
        }
    }

    [Fact]
    public void RemoveInvalidGeminateEdges_SurfaceGeminate()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("ニッ", "にっ");
        builder.Add("ニッ", "にー");
        BuildDictionary(builder);

        // Geminate indicated in text is not removed
        var lattice = new Lattice();
        lattice.SetText("ニッ");
        var populator = MakePopulator(lattice);
        populator.PopulateNodes();
        populator.PostProcess();
        Assert.Equal("ニッ にっ 0 2\n" +
                     "ニッ にー 0 2\n", lattice.DebugString());
    }

    [Fact]
    public void RemoveInvalidGeminateEdgesPreservesPassthroughNode()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("あっ", "あっ");
        builder.Add("-", "∅");
        builder.Add("あ", "あ");
        BuildDictionary(builder);

        // Mid-sentence passthrough node ending in っ before a vowel-initial node.
        {
            var lattice = new Lattice();
            lattice.SetText("あっ-あ");
            var populator = MakePopulator(lattice);
            populator.PopulateNodes();
            foreach (Node node in lattice.EachBeginNodeIn(0, 3))
            {
                if (node.End <= 3) node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            }
            Node passthrough = lattice.Insert(S(0, 0, 3));
            passthrough.AddAttribute(JapaneseNodeAttribute.PassthroughNode | JapaneseNodeAttribute.PartialNode |
                                     JapaneseNodeAttribute.LiteralNode | JapaneseNodeAttribute.UnkNode);
            passthrough.AddPron("あっ");

            populator.PostProcess();
            Assert.Equal(1, lattice.BeginNodes(3).Length);
            Assert.True(lattice.HasEdge(passthrough, lattice.BeginNodes(3)[0]));
        }

        // Sentence-final passthrough node ending in っ.
        {
            var lattice = new Lattice();
            lattice.SetText("あっ-");
            var populator = MakePopulator(lattice);
            populator.PopulateNodes();
            foreach (Node node in lattice.EachBeginNodeIn(0, 3))
            {
                if (node.End <= 3) node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            }
            Node passthrough = lattice.Insert(S(0, 0, 3));
            passthrough.AddAttribute(JapaneseNodeAttribute.PassthroughNode | JapaneseNodeAttribute.PartialNode |
                                     JapaneseNodeAttribute.LiteralNode | JapaneseNodeAttribute.UnkNode);
            passthrough.AddPron("あっ");

            populator.PostProcess();
            bool foundPassthrough = false;
            foreach (Node node in lattice.EndNodes(3))
            {
                if (node == passthrough) foundPassthrough = true;
            }
            Assert.True(foundPassthrough);
        }
    }

    [Fact]
    public void RemoveInvalidGeminateEdgesIgnoresInvalidNodes()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("ニツ", "にっ");
        builder.Add("ニ", "に");
        builder.Add("池", "いけ");
        BuildDictionary(builder);

        // When the only non-geminate alternative at a boundary is INVALID_NODE, do
        // not sever the edge from the sole valid geminate node.
        {
            var lattice = new Lattice();
            lattice.SetText("ニツ池");
            var populator = MakePopulator(lattice);
            populator.PopulateNodes();
            foreach (Node node in lattice.EndNodes(2))
            {
                if (!node.ConcatPron().AsSpan().SequenceEqual("にっ"u8))
                {
                    node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
                }
            }
            populator.PostProcess();
            Assert.Equal("ニ に 0 1\n" +
                         "ニツ にっ 0 2\n" +
                         "ツ つ 1 2 UNK INVALID\n" +
                         "池 いけ 2 3\n", lattice.DebugString());
        }

        // Sentence-final: when the only non-geminate alternative is INVALID_NODE, do
        // not delete the sole valid geminate node.
        {
            var lattice = new Lattice();
            lattice.SetText("ニツ");
            var populator = MakePopulator(lattice);
            populator.PopulateNodes();
            foreach (Node node in lattice.EndNodes(2))
            {
                if (!node.ConcatPron().AsSpan().SequenceEqual("にっ"u8))
                {
                    node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
                }
            }
            populator.PostProcess();
            Assert.Equal("ニ に 0 1\n" +
                         "ニツ にっ 0 2\n" +
                         "ツ つ 1 2 UNK INVALID\n", lattice.DebugString());
        }
    }

    [Fact]
    public void CaseFoldedMatch()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("IT", "いっと");
        builder.Add("it's", "いっつ");
        builder.Add("'", "くぉーと");
        builder.Add("s", "えす");
        BuildDictionary(builder);

        // The existence of "IT" in the dictionary shouldn't prevent "it's" from
        // matching.
        var lattice = new Lattice();
        lattice.SetText("IT'S");
        MakePopulator(lattice).PopulateNodes();
        Assert.Equal("IT いっと 0 2\n" +
                     "IT'S いっつ 0 4\n" +
                     "' くぉーと 2 3\n" +
                     "S えす 3 4\n", lattice.DebugString());
    }

    [Fact]
    public void QuoteOOv()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("L", "える");
        builder.Add("'", "くぉーと");
        builder.Add("Innocent", "いのせんと");
        BuildDictionary(builder);

        MockTransliterations(("L'Innocent", ["りのせんと"]));

        // Transliteration should happen because the unknown span is case-sensitive
        // and contains a single quote (').
        var lattice = new Lattice();
        lattice.SetText("L'Innocent");
        MakePopulator(lattice).PopulateNodes();
        Assert.Equal("L える 0 1\n" +
                     "L'Innocent りのせんと_3 0 10 UNK ASWD\n" +
                     "' くぉーと 1 2\n" +
                     "Innocent いのせんと 2 10\n", lattice.DebugString());
    }

    [Fact]
    public void IterationMark()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("山", "やま");
        builder.Add("山", "さん");
        builder.Add("々", "∅");
        BuildDictionary(builder);

        var lattice = new Lattice();
        lattice.SetText("山々");
        MakePopulator(lattice).PopulateNodes();
        Assert.Equal("山 さん 0 1\n" +
                     "山 やま 0 1\n" +
                     "々 ∅ 1 2\n" +
                     "々 さん 1 2 <- 山 さん\n" +
                     "々 やま 1 2 <- 山 やま\n", lattice.DebugString());
    }

    [Fact]
    public void LseqInUrl()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("google", "ぐーぐる");
        builder.Add(".", "どっと");
        builder.Add("com", "こむ");
        builder.Add("/", "すらっしゅ");
        BuildDictionary(builder);

        var lattice = new Lattice();
        lattice.SetText("google.com/abcdefghijklmnop");
        MockTransliterations(("abcdefghijklmnop", ["あああ"]));
        MakePopulator(lattice).PopulateNodes();
        Assert.Equal("google ぐーぐる 0 6\n" +
                     ". どっと 6 7\n" +
                     "com こむ 7 10\n" +
                     "/ すらっしゅ 10 11\n" +
                     "abcdefghijklmnop あああ_1 11 27 UNK ASWD\n" +
                     "abcdefghijklmnop えー_1 びー_1 しー_1 でぃー_1 いー_1 えふ_1" +
                     " じー_1 えいち_1 あい_1 じぇー_1 けー_1 える_1 えむ_1 えぬ_1" +
                     " おー_1 ぴー_1 11 27 UNK LSEQ\n", lattice.DebugString());
    }

    [Fact]
    public void GeminateFollowing()
    {
        // Tests that っ is allowed to be at the start of the following word.
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("こんにちは", "こんにちわ");
        builder.Add("こんにち", "こんにち");
        builder.Add("は", "は");
        builder.Add("って", "って");
        BuildDictionary(builder);

        var lattice = new Lattice();
        lattice.SetText("こんにちはって");
        MakePopulator(lattice).PopulateNodes();

        Assert.Equal("こんにち こんにち 0 4\n" +
                     "こんにちは こんにちわ 0 5\n" +
                     "は は 4 5\n" +
                     "って って 5 7\n", lattice.DebugString());
    }

    [Fact]
    public void Bug_238859141_1()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("ツ", "つ");
        builder.Add("y", "わい");
        builder.Add("4", "よん");
        BuildDictionary(builder);

        MockTransliterations(("ży", ["じー"]), ("૮૨", []));

        var lattice = new Lattice();
        lattice.SetText("ツ y૮૨4ży");
        MakePopulator(lattice).PopulateNodes();

        // It is OK to change the expectation here if the valid boundary mechanism
        // changes. What we're testing here is:
        //
        // 1. This does not cause an infinite loop.
        // 2. A traversable lattice is produced.
        Assert.Equal("ツ つ 0 1\n" +
                     "y わい 1 3\n" +
                     "૮૨ * 3 5 UNK\n" +
                     "4 よん_1 5 6 INTEGER\n" +
                     "4 ふぉー_1 5 6 UNK DIGITS_EN\n" +
                     "ży じー_1 6 8 UNK ASWD\n", lattice.DebugString());
    }

    [Fact]
    public void Bug_238859141_2()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("o", "おー");
        BuildDictionary(builder);

        MockTransliterations(("٩", []), ("๑", []), ("۶", []));

        var lattice = new Lattice();
        lattice.SetText("٩ ๑ o ๑ ۶");
        MakePopulator(lattice).PopulateNodes();

        // It is OK to change the expectation here if the valid boundary mechanism
        // changes. What we're testing here is:
        //
        // 1. This does not cause an infinite loop.
        // 2. A traversable lattice is produced.
        Assert.Equal("٩ * 0 1 UNK\n" +
                     "๑ * 1 3 UNK\n" +
                     "o おー 3 5\n" +
                     "๑ * 5 7 UNK\n" +
                     "۶ * 7 9 UNK\n", lattice.DebugString());
    }

    [Fact]
    public void MakeConnected_SimpleTest()
    {
        var lattice = new Lattice();
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(new TextDictionary());
        var populator = new JapaneseLatticePopulator<Node, BaseJapaneseSubNode>(
            new JapaneseLatticePopulatorResources(lexicon), lattice);
        lattice.SetText("ABC");
        // Force a split before "C"
        lattice.SetBoundaryConstraint(2, BoundaryConstraintType.BoundarySplit);
        populator.PopulateValidBoundaries();
        lattice.Insert(0, 2).SetPron("あーびー");  // AB

        populator.MakeTraversable();
        Assert.Equal("AB あーびー 0 2\n" +
                     "C しー_1 2 3 UNK LSEQ\n", lattice.DebugString());
    }

    [Fact]
    public void MakeConnected_ExplicitlyAllowedBoundaryTest()
    {
        var lattice = new Lattice();
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(new TextDictionary());
        var populator = new JapaneseLatticePopulator<Node, BaseJapaneseSubNode>(
            new JapaneseLatticePopulatorResources(lexicon), lattice);
        lattice.SetText("ABC");
        // Force a split before "C"
        lattice.SetBoundaryConstraint(2, BoundaryConstraintType.BoundarySplit);
        populator.PopulateValidBoundaries();
        lattice.Insert(0, 2).SetPron("あーびー");  // BC
        lattice.Insert(1, 3).SetPron("びーしー");  // AB

        // MakeTraversable should insert the A node.
        populator.MakeTraversable();
        Assert.Equal("AB あーびー 0 2\n" +
                     "BC びーしー 1 3\n" +
                     "C しー_1 2 3 UNK LSEQ\n", lattice.DebugString());
    }

    [Fact]
    public void NoOovForPossessiveS()
    {
        var lattice = new Lattice();
        var dictionary = new TextDictionary();
        {
            var entry = new Token { Surface = "john" };
            entry.PronParts.Add(new Token.Types.PronPart { Pron = "じょん" });
            dictionary.Entries.Add(entry);
        }
        {
            var entry = new Token { Surface = "'s" };
            entry.PronParts.Add(new Token.Types.PronPart { Pron = "ず" });
            dictionary.Entries.Add(entry);
        }
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(dictionary);
        var populator = new JapaneseLatticePopulator<Node, BaseJapaneseSubNode>(
            new JapaneseLatticePopulatorResources(lexicon), lattice);
        lattice.SetText("john's");
        populator.PopulateNodes();
        Assert.Equal("john じょん 0 4\n" +
                     "'s ず 4 6\n", lattice.DebugString());
    }

    [Fact]
    public void MakeConnected_ExpandsBoundaryTest()
    {
        var lattice = new Lattice();
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(new TextDictionary());
        var populator = new JapaneseLatticePopulator<Node, BaseJapaneseSubNode>(
            new JapaneseLatticePopulatorResources(lexicon), lattice);
        lattice.SetText("ABC");
        populator.PopulateValidBoundaries();
        lattice.Insert(0, 2).SetPron("あーびー");  // AB
        lattice.Insert(1, 3).SetPron("びーしー");  // BC

        Assert.Equal("AB あーびー 0 2\n" +
                     "BC びーしー 1 3\n", lattice.DebugString());
        // PopulateFallback does not insert any nodes because A|B is not a valid
        // boundary.
        populator.PopulateFallback();
        Assert.Equal("AB あーびー 0 2\n" +
                     "BC びーしー 1 3\n", lattice.DebugString());

        // The only node allowed by IsValidNode here is the entire "ABC".
        populator.MakeTraversable();
        Assert.Equal("AB あーびー 0 2\n" +
                     "ABC えー_1 びー_1 しー_1 0 3 UNK LSEQ\n" +
                     "BC びーしー 1 3\n", lattice.DebugString());
    }

    [Fact]
    public void MakeConnected_WhitespaceTest()
    {
        var lattice = new Lattice();
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(new TextDictionary());
        var populator = new JapaneseLatticePopulator<Node, BaseJapaneseSubNode>(
            new JapaneseLatticePopulatorResources(lexicon), lattice);
        lattice.SetText("AB C");
        populator.PopulateValidBoundaries();
        lattice.Insert(0, 2).SetPron("あーびー");  // AB
        lattice.Insert(1, 4).SetPron("びーしー");  // B C

        populator.MakeTraversable();
        Assert.Equal("AB あーびー 0 2\n" +
                     "B C びーしー 1 4\n" +
                     "C しー_1 2 4 UNK LSEQ\n", lattice.DebugString());
    }

    [Fact]
    public void FindUnknownNodeTest()
    {
        static List<string> ExtractUnks(string v)
        {
            var lattice = new Lattice();
            lattice.SetText(v);
            var results = new List<string>();
            for (Span cur = default;
                 (cur = JapaneseLatticePopulator<Node, BaseJapaneseSubNode>.FindUnknownNode(lattice, (int)cur.End))
                 .Found;)
            {
                results.Add(System.Text.Encoding.UTF8.GetString(lattice.Slice((int)cur.Begin, (int)cur.End).Span));
            }
            return results;
        }

        Assert.Equal(["ABC", "アイウ"], ExtractUnks("ABCアイウ大阪あいう"));
        Assert.Equal(["グーグル", "ABC"], ExtractUnks("グーグルABC"));
        Assert.Equal(["ヤフー", "ABC"], ExtractUnks("ヤフーABC"));
        Assert.Equal(["ク", "ゲ"], ExtractUnks("ク・ゲ"));
        Assert.Equal(["0", "123", "F", "123"], ExtractUnks("+0.123F123あいう"));
        Assert.Equal(["0123", "F", "123"], ExtractUnks("0123F123あいう"));
        Assert.Equal(["2", "300"], ExtractUnks("これは2,300円です"));
        Assert.Equal(["Google", "com"], ExtractUnks("Google.com"));
        Assert.Equal(["I'm"], ExtractUnks("I'm"));
        Assert.Equal(["I", "don't"], ExtractUnks("I don't"));
        Assert.Equal(["O'Sullivan's"], ExtractUnks("O'Sullivan's"));
        Assert.Equal(["L'Oreal"], ExtractUnks("L'Oreal"));
        Assert.Equal(["Mac'n'cheese"], ExtractUnks("Mac'n'cheese"));
        Assert.Equal(["they're"], ExtractUnks("they're"));
        Assert.Equal(["she'd"], ExtractUnks("she'd"));
        Assert.Equal(["you've"], ExtractUnks("you've"));
        Assert.Equal(["y'all's"], ExtractUnks("y'all's"));
        Assert.Equal(["D'Artagnan"], ExtractUnks("D'Artagnan"));
        Assert.Equal(["he'll"], ExtractUnks("he'll"));
        Assert.Equal(["John"], ExtractUnks("'John'"));
        Assert.Equal(["shouldn't've"], ExtractUnks("shouldn't've"));
        Assert.Equal(["hawai'i"], ExtractUnks("hawai'i"));
        Assert.Equal(["🇯🇵", "🏴󠁧󠁢󠁥󠁮󠁧󠁿", "🚬⃠", "👱",
                      "👱🏻‍♀️🏻"],
                     ExtractUnks(
                         // Emoji flag sequence
                         "🇯🇵" +
                         // Emoji tag sequence
                         "🏴󠁧󠁢󠁥󠁮󠁧󠁿" +
                         // Combining marks
                         "🚬⃠" +
                         // Emoji with skin color modifier
                         "👱" +
                         // Emoji ZWJ sequence
                         "👱🏻‍♀️🏻"));

        // Foreign scripts:
        Assert.Equal(["γεια", "Привет"], ExtractUnks("γειαПривет"));

        // Foreign script with some SCRIPT_INHERITED code points:
        Assert.Equal(["العَرَبِيَّة"], ExtractUnks("العَرَبِيَّة"));
    }
}

public class ShouldAttemptTransliterationTest
{
    [Fact]
    public void BasicTest()
    {
        Text text = Text.FromUTF8("ABC 123");
        var categories = new JapaneseCharacterCategories(text);
        Assert.True(JapaneseLatticePopulator.ShouldAttemptTransliteration(categories, 0, 3));
        Assert.False(JapaneseLatticePopulator.ShouldAttemptTransliteration(categories, 4, 7));
    }
}
