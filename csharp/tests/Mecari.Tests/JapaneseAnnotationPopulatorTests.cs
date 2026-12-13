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

// C# port of mecari/japanese_annotation_populator_test.cc.

using Google.FlatBuffers;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.MecabMozc;
using Mecari.Tests.Testing;
using static Mecari.Tests.Testing.ParseTextProto;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;

namespace Mecari.Tests;

// In this test suite we only populate the lattice from dictionary.
// (C++ TYPED_TEST_SUITE_P instantiated for JapaneseLatticeMecab,
// JapaneseLatticeMecari and JapaneseLatticeMecariPronOnly.)
public abstract class JapaneseAnnotationPopulatorTest<TLattice, TNode, TSubNode>
    where TLattice : BaseJapaneseLattice<TNode, TSubNode>, new()
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    private JapaneseLatticePopulator<TNode, TSubNode>? _currentLatticePopulator;
    private HamlexJapaneseLexicon? _dictionary;

    private void BuildDictionary(JapaneseDictionaryBuilder builder)
    {
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> dictDataOffset = builder.Build(fbb);
        fbb.Finish(dictDataOffset.Value);
        _dictionary = HamlexJapaneseLexicon.From(fbb.SizedByteArray());
    }

    private JapaneseAnnotationPopulator<TNode, TSubNode> BuildAnnotationPopulator(
        TLattice lattice, AnnotatedSentence? annotation = null, TextDictionary? unknownTokens = null)
    {
        _currentLatticePopulator = BuildLatticePopulator(lattice);
        return new JapaneseAnnotationPopulator<TNode, TSubNode>(
            _currentLatticePopulator, annotation, lattice, null, null);
    }

    private JapaneseLatticePopulator<TNode, TSubNode> BuildLatticePopulator(TLattice lattice) =>
        new(new JapaneseLatticePopulatorResources(_dictionary), lattice);

    private void PopulateLattice(string text, TLattice lattice)
    {
        lattice.SetText(text);
        BuildLatticePopulator(lattice).PopulateNodes();
    }

    private void Populate(AnnotatedSentence annotation, TLattice lattice)
    {
        var ap = BuildAnnotationPopulator(lattice, annotation);
        ap.Populate();
    }

    private static void InsertNode(TLattice lattice, int originalBegin, int begin, int end, params string[] prons)
    {
        TNode node = lattice.Insert(originalBegin, begin, end);
        foreach (string pron in prons) node.AddPron(pron);
    }

    private static void AssertDebugString(TLattice lattice, string expected) =>
        Assert.Equal(expected, lattice.DebugString());

    [Fact]
    public void MatchOrInsertFromAnnotationTest()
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

        BuildDictionary(builder);

        // Format:
        // "surface pron begin end attr"
        // attr 0 => normal node
        // attr 1 => unknown node
        // attr 2 => invalid node
        // attr 3 => unknown and invalid node.

        var lattice = new TLattice();
        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生" pron_parts { pron: "はにゅう" } }
                tokens { surface: "結弦" pron_parts { pron: "ゆづる" } }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 ANNOTATION_MATCH\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "結弦 ゆづる 2 4 ANNOTATION_MATCH\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生" pron_parts { pron: "はにゅう" } }
                tokens { surface: "結弦" pron_parts { pron: "ゆづる" } has_preceding_space: true }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 ANNOTATION_MATCH\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "結弦 ゆづる 2 5 ANNOTATION_MATCH\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽" }
                tokens { surface: "生" }
                tokens { surface: "結" }
                tokens { surface: "弦" }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "生 き 1 2\n" +
                "生 なま 1 2\n" +
                "結弦 ゆづる 2 4 INVALID\n" +
                "結 * 2 3 UNK COMPOUND ANNOTATION_INSERTED\n" +
                "弦 * 3 4 UNK COMPOUND ANNOTATION_INSERTED\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽" }
                tokens { surface: "生" }
                tokens { surface: "結弦" pron_parts { pron: "ゆづる" } has_preceding_space: true }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "生 き 1 2\n" +
                "生 なま 1 2\n" +
                "結弦 ゆづる 2 5 ANNOTATION_MATCH\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生結" }
                tokens { surface: "弦" }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "羽生結 * 0 3 UNK COMPOUND ANNOTATION_INSERTED\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "結弦 ゆづる 2 4 INVALID\n" +
                "弦 * 3 4 UNK COMPOUND ANNOTATION_INSERTED\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生結弦" }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "羽生結弦 * 0 4 UNK COMPOUND ANNOTATION_INSERTED\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "結弦 ゆづる 2 4 INVALID\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生" pron_parts { pron: "はねなま" } }
                tokens { surface: "結弦" pron_parts { pron: "むすぶげん" } }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "羽生 はねなま 0 2 UNK ANNOTATION_INSERTED\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "結弦 ゆづる 2 4 INVALID\n" +
                "結弦 むすぶげん 2 4 UNK ANNOTATION_INSERTED\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生" pron_parts { pron: "はねなま" } token_type: COMPOUND }
                tokens { surface: "結弦" pron_parts { pron: "むすぶげん" } token_type: COMPOUND }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "羽 はね 0 1 ANNOTATION_MATCH\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 ANNOTATION_MATCH\n" +
                "結弦 ゆづる 2 4 INVALID\n" +
                "結弦 むすぶげん 2 4 UNK PARTIAL ANNOTATION_INSERTED\n");
        }

        {
            var innerLattice = new TLattice();
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生結弦" pron_parts { pron: "はにゅうゆづる" } token_type: COMPOUND }
                """);
            Populate(sentence, innerLattice);
            AssertDebugString(innerLattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 ANNOTATION_MATCH\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "結弦 ゆづる 2 4 ANNOTATION_MATCH\n");
        }

        {
            var innerLattice = new TLattice();
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生善治" pron_parts { pron: "はぶよしはる" } token_type: COMPOUND }
                tokens { surface: "羽生結弦" pron_parts { pron: "はにゅうゆづる" } token_type: COMPOUND has_preceding_space: true }
                """);
            Populate(sentence, innerLattice);
            AssertDebugString(innerLattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 ANNOTATION_MATCH\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "善治 よしはる 2 4 ANNOTATION_MATCH\n" +
                "羽 はね 4 6 INVALID\n" +
                "羽生 はぶ 4 7 INVALID\n" +
                "羽生 はにゅう 4 7 ANNOTATION_MATCH\n" +
                "生 き 6 7 INVALID\n" +
                "生 なま 6 7 INVALID\n" +
                "結弦 ゆづる 7 9 ANNOTATION_MATCH\n");
        }

        // Assigns completely irrelevant pron.
        {
            var innerLattice = new TLattice();
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "羽生善治" pron_parts { pron: "しょうぎ" } token_type: COMPOUND }
                tokens { surface: "羽生結弦" pron_parts { pron: "すけーと" } token_type: COMPOUND has_preceding_space: true }
                """);
            Populate(sentence, innerLattice);
            AssertDebugString(innerLattice,
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 INVALID\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "羽生善治 しょうぎ 0 4 UNK COMPOUND PARTIAL ANNOTATION_INSERTED\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "善治 よしはる 2 4 INVALID\n" +
                "羽 はね 4 6 INVALID\n" +
                "羽生 はぶ 4 7 INVALID\n" +
                "羽生 はにゅう 4 7 INVALID\n" +
                "羽生結弦 すけーと 4 9 UNK COMPOUND PARTIAL ANNOTATION_INSERTED\n" +
                "生 き 6 7 INVALID\n" +
                "生 なま 6 7 INVALID\n" +
                "結弦 ゆづる 7 9 INVALID\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND }
                tokens { surface: "筑波山" pron_parts { pron: "つくばさん" } token_type: COMPOUND has_preceding_space: true }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "吉田 よしだ 0 2 ANNOTATION_MATCH\n" +
                "山 さん 2 3 INVALID\n" +
                "山 やま 2 3 ANNOTATION_MATCH\n" +
                "筑波 つくば 3 6 ANNOTATION_MATCH\n" +
                "山 さん 6 7 ANNOTATION_MATCH\n" +
                "山 やま 6 7 INVALID\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND }
                tokens { surface: "筑波山" pron_parts { pron: "つくばさん" } token_type: COMPOUND }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "吉田 よしだ 0 2 ANNOTATION_MATCH\n" +
                "山 さん 2 3 INVALID\n" +
                "山 やま 2 3 ANNOTATION_MATCH\n" +
                "筑波 つくば 3 5 ANNOTATION_MATCH\n" +
                "山 さん 5 6 ANNOTATION_MATCH\n" +
                "山 やま 5 6 INVALID\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND }
                tokens { surface: "筑波山" pron_parts { pron: "つくばさん" } }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "吉田 よしだ 0 2 ANNOTATION_MATCH\n" +
                "山 さん 2 3 INVALID\n" +
                "山 やま 2 3 ANNOTATION_MATCH\n" +
                "筑波 つくば 3 5 INVALID\n" +
                "筑波山 つくばさん 3 6 UNK COMPOUND ANNOTATION_INSERTED\n" +
                "山 さん 5 6 INVALID\n" +
                "山 やま 5 6 INVALID\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "吉田山" pron_parts { pron: "よしだやま" } token_type: COMPOUND }
                tokens { surface: "筑波山" pron_parts { pron: "つくばやま" } token_type: COMPOUND has_preceding_space: true}
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "吉田 よしだ 0 2 ANNOTATION_MATCH\n" +
                "山 さん 2 3 INVALID\n" +
                "山 やま 2 3 ANNOTATION_MATCH\n" +
                "筑波 つくば 3 6 ANNOTATION_MATCH\n" +
                "山 さん 6 7 INVALID\n" +
                "山 やま 6 7 ANNOTATION_MATCH\n");
        }

        {
            // Wildcard can match any nodes.
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "吉田山" pron_parts { pron: "*やま" } token_type: COMPOUND }
                tokens { surface: "筑波山" pron_parts { pron: "つくば*" } token_type: COMPOUND }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "吉田 よしだ 0 2 PARTIAL LITERAL\n" +
                "山 さん 2 3 INVALID\n" +
                "山 やま 2 3 ANNOTATION_MATCH\n" +
                "筑波 つくば 3 5 ANNOTATION_MATCH\n" +
                "山 さん 5 6 PARTIAL LITERAL\n" +
                "山 やま 5 6 PARTIAL LITERAL\n");
        }

        {
            var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
                tokens { surface: "吉田123山" pron_parts { pron: "よしだ*やま" } token_type: COMPOUND }
                """);
            Populate(sentence, lattice);
            AssertDebugString(lattice,
                "吉田 よしだ 0 2 ANNOTATION_MATCH\n" +
                "123 ひゃく_2 に_1 じゅー_1 さん_0 2 5 UNK PARTIAL LITERAL INTEGER\n" +
                "123 いち_2 にー_1 さん_0 2 5 UNK PARTIAL LITERAL DIGITS\n" +
                "123 わん_1 つー_1 すりー_2 2 5 UNK PARTIAL LITERAL DIGITS_EN\n" +
                "山 さん 5 6 INVALID\n" +
                "山 やま 5 6 ANNOTATION_MATCH\n");
        }
    }

    [Fact]
    public void MaybeInsertConstraintNodeTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        BuildDictionary(builder);

        var lattice = new TLattice();
        lattice.SetText("abc ABC");
        InsertNode(lattice, 0, 0, 3, "ABC");
        InsertNode(lattice, 0, 0, 1, "A");
        InsertNode(lattice, 1, 1, 2, "B");
        InsertNode(lattice, 2, 2, 3, "C");
        InsertNode(lattice, 3, 4, 7, "X", "Y", "Z");  // multiple nodes

            var t = new Tokens();

        var ap = BuildAnnotationPopulator(lattice);

        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 3), t.ToToken("ABC"));

        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 1), t.ToToken("A"));

        ap.MaybeInsertConstraintNode(Span.Build(1, 1, 2), t.ToToken("B"));

        ap.MaybeInsertConstraintNode(Span.Build(2, 2, 3), t.ToToken("C"));

        ap.MaybeInsertConstraintNode(Span.Build(3, 4, 7), t.ToToken("XYZ"));

        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 1), t.ToToken(""));

        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 2), t.ToToken("AB"));

        ap.MaybeInsertConstraintNode(Span.Build(1, 1, 3), t.ToToken("BBC"));

        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 3), t.ToToken("PQR"));

        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 1), t.ToToken("P"));

        ap.MaybeInsertConstraintNode(Span.Build(1, 1, 2), t.ToToken("Q"));

        ap.MaybeInsertConstraintNode(Span.Build(2, 2, 3), t.ToToken("R"));

        ap.MaybeInsertConstraintNode(Span.Build(3, 4, 7), t.ToToken("PQR"));

        ap.MaybeInsertConstraintNode(Span.Build(3, 4, 7), t.ToToken(""));

        ap.MaybeInsertConstraintNode(Span.Build(1, 1, 7), t.ToToken(""));

        AssertDebugString(lattice,
            "abc ABC 0 3 INVALID ANNOTATION_MATCH\n" +
            "a A 0 1 INVALID ANNOTATION_MATCH\n" +
            "ab AB 0 2 UNK COMPOUND ANNOTATION_INSERTED\n" +
            "abc PQR 0 3 UNK ANNOTATION_INSERTED\n" +
            "a P 0 1 UNK ANNOTATION_INSERTED\n" +
            "b B 1 2 INVALID ANNOTATION_MATCH\n" +
            "bc BBC 1 3 UNK COMPOUND ANNOTATION_INSERTED\n" +
            "b Q 1 2 UNK ANNOTATION_INSERTED\n" +
            "bc ABC * 1 7 UNK COMPOUND ANNOTATION_INSERTED\n" +
            "c C 2 3 INVALID ANNOTATION_MATCH\n" +
            "c R 2 3 UNK ANNOTATION_INSERTED\n" +
            "ABC X Y Z 3 7 INVALID ANNOTATION_MATCH\n" +  // multiple nodes.
            "ABC PQR 3 7 UNK ANNOTATION_INSERTED\n");
    }

    [Fact]
    public void MaybeInsertConstraintNode_FuzzyMatchTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        BuildDictionary(builder);

        var lattice = new TLattice();
        lattice.SetText("せい絶");

        // There is no node for 絶 by itself, so the only path through this lattice
        // is the full せい絶 node.
        InsertNode(lattice, 0, 0, 1, "せ");
        InsertNode(lattice, 0, 0, 2, "せい");
        InsertNode(lattice, 0, 0, 3, "せーぜつ");
        InsertNode(lattice, 1, 1, 2, "い");

        // せいぜつ should fuzzily match せーぜつ.
        var t = new Tokens();
        var ap = BuildAnnotationPopulator(lattice);
        ap.MaybeInsertConstraintNode(Span.Build(0, 0, 3),
            t.ToToken("せいぜつ"));

        AssertDebugString(lattice,
            "せ せ 0 1\n" +
            "せい せい 0 2\n" +
            "せい絶 せーぜつ 0 3 ANNOTATION_MATCH\n" +
            "い い 1 2\n");
    }

    [Fact]
    public void MaybeInsertLiteralNodeTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        BuildDictionary(builder);

        var lattice = new TLattice();
        lattice.SetText("axyzb");
        InsertNode(lattice, 0, 0, 1, "A");
        InsertNode(lattice, 1, 1, 2, "X");
        InsertNode(lattice, 1, 1, 3, "XY");
        InsertNode(lattice, 2, 2, 3, "Y");
        InsertNode(lattice, 2, 2, 4, "YZ");
        InsertNode(lattice, 3, 3, 4, "Z");
        InsertNode(lattice, 4, 4, 5, "B");

        var t = new Tokens();

        BuildAnnotationPopulator(lattice).MaybeInsertLiteralNode(
            Span.Build(1, 1, 4), t.ToToken("DUMMY"));

        // Existing nodes for "xyz" become LITERAL nodes.
        AssertDebugString(lattice,
            "a A 0 1\n" +
            "x X 1 2 PARTIAL LITERAL\n" +
            "xy XY 1 3 PARTIAL LITERAL\n" +
            "y Y 2 3 PARTIAL LITERAL\n" +
            "yz YZ 2 4 PARTIAL LITERAL\n" +
            "z Z 3 4 PARTIAL LITERAL\n" +
            "b B 4 5\n");
    }

    [Fact]
    public void MaybeInsertCompoundNodeTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add("これ", "これ");
        builder.Add("です", "です");
        builder.Add("羽生", "はぶ");
        builder.Add("羽生", "はにゅう");
        builder.Add("羽", "はね");
        builder.Add("羽", "は");
        builder.Add("生", "なま");
        builder.Add("生", "き");
        builder.Add("生", "にゅう");
        builder.Add("善治", "よしはる");
        builder.Add("結", "ゆ");
        builder.Add("弦", "づる");
        builder.Add("結弦", "ゆづる");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            PopulateLattice("これ羽生結弦です", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(2, 2, 6), t.ToToken("はにゅうゆづる"));
            AssertDebugString(lattice,
                "これ これ 0 2\n" +
                "羽 は 2 3 ANNOTATION_MATCH\n" +
                "羽 はね 2 3 INVALID\n" +
                "羽生 はぶ 2 4 INVALID\n" +
                "羽生 はにゅう 2 4 ANNOTATION_MATCH\n" +
                "生 き 3 4 INVALID\n" +
                "生 なま 3 4 INVALID\n" +
                "生 にゅう 3 4 ANNOTATION_MATCH\n" +
                "結 ゆ 4 5 ANNOTATION_MATCH\n" +
                "結弦 ゆづる 4 6 ANNOTATION_MATCH\n" +
                "弦 づる 5 6 ANNOTATION_MATCH\n" +
                "です です 6 8\n");
        }

        {
            PopulateLattice("これ 羽生結弦です", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(2, 3, 7), t.ToToken("はにゅうゆづる"));
            AssertDebugString(lattice,
                "これ これ 0 2\n" +
                "羽 は 2 4 ANNOTATION_MATCH\n" +
                "羽 はね 2 4 INVALID\n" +
                "羽生 はぶ 2 5 INVALID\n" +
                "羽生 はにゅう 2 5 ANNOTATION_MATCH\n" +
                "生 き 4 5 INVALID\n" +
                "生 なま 4 5 INVALID\n" +
                "生 にゅう 4 5 ANNOTATION_MATCH\n" +
                "結 ゆ 5 6 ANNOTATION_MATCH\n" +
                "結弦 ゆづる 5 7 ANNOTATION_MATCH\n" +
                "弦 づる 6 7 ANNOTATION_MATCH\n" +
                "です です 7 9\n");
        }

        {
            PopulateLattice("羽生善治", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 4), t.ToToken("はぶよしはる"));
            AssertDebugString(lattice,
                "羽 は 0 1 INVALID PARTIALLY_ALIGNED\n" +
                "羽 はね 0 1 INVALID\n" +
                "羽生 はぶ 0 2 ANNOTATION_MATCH\n" +
                "羽生 はにゅう 0 2 INVALID\n" +
                "生 き 1 2 INVALID\n" +
                "生 なま 1 2 INVALID\n" +
                "生 にゅう 1 2 INVALID\n" +
                "善治 よしはる 2 4 ANNOTATION_MATCH\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeSilTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add(".", "∅");
        builder.Add(".", "sil-s");
        builder.Add(".", "sil-m");
        builder.Add(".", "どっと");
        builder.Add("よ", "よ");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            PopulateLattice(".よ", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 2), t.ToToken("sil-mよ"));
            AssertDebugString(lattice,
                ". ∅ 0 1 INVALID PARTIALLY_ALIGNED\n" +
                ". sil-m 0 1 ANNOTATION_MATCH\n" +
                ". sil-s 0 1 INVALID\n" +
                ". どっと 0 1 INVALID\n" +
                "よ よ 1 2 ANNOTATION_MATCH\n");
        }

        // "sil" matches any sil.
        {
            PopulateLattice(".よ", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 2), t.ToToken("silよ"));
            AssertDebugString(lattice,
                ". ∅ 0 1 INVALID\n" +
                ". sil-m 0 1 ANY_SIL ANNOTATION_MATCH\n" +
                ". sil-s 0 1 ANY_SIL ANNOTATION_MATCH\n" +
                ". どっと 0 1 INVALID\n" +
                "よ よ 1 2 ANNOTATION_MATCH\n");
        }

        // COMPOUND "sil" matches a sequence of sils.
        {
            PopulateLattice("..", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 2), t.ToToken("sil"));
            AssertDebugString(lattice,
                ". ∅ 0 1 INVALID\n" +
                ". sil-m 0 1 ANY_SIL ANNOTATION_MATCH\n" +
                ". sil-s 0 1 ANY_SIL ANNOTATION_MATCH\n" +
                ". どっと 0 1 INVALID\n" +
                ". ∅ 1 2 INVALID\n" +
                ". sil-m 1 2 ANY_SIL ANNOTATION_MATCH\n" +
                ". sil-s 1 2 ANY_SIL ANNOTATION_MATCH\n" +
                ". どっと 1 2 INVALID\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeWithFuzzyMatchTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("エヴァ", "えばんげりおん");
        builder.Add("色づく", "いろづく");
        builder.Add("羽生", "はにゅー");
        builder.Add("言う", "ゆー");
        builder.Add("言う", "いう");
        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            PopulateLattice("エヴァ", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 3), t.ToToken("えゔぁんげりをん"));
            AssertDebugString(lattice,
                "エヴァ えばんげりおん 0 3 ANNOTATION_MATCH\n");
        }

        {
            var innerLattice = new TLattice();
            PopulateLattice("色づく", innerLattice);
            BuildAnnotationPopulator(innerLattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 3), t.ToToken("いろずく"));
            AssertDebugString(innerLattice, "色づく いろづく 0 3 ANNOTATION_MATCH\n");
        }

        {
            PopulateLattice("羽生", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 2), t.ToToken("はにゅう"));
            AssertDebugString(lattice, "羽生 はにゅー 0 2 ANNOTATION_MATCH\n");
        }

        {
            PopulateLattice("エヴァ羽生", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 5), t.ToToken("えゔぁんげりをんはにゅう"));
            AssertDebugString(lattice,
                "エヴァ えばんげりおん 0 3 ANNOTATION_MATCH\n" +
                "羽生 はにゅー 3 5 ANNOTATION_MATCH\n");
        }

        // Prefers higher scoring nodes.
        {
            PopulateLattice("言う言う", lattice);
            var ap = BuildAnnotationPopulator(lattice);
            ap.MaybeInsertCompoundNode(Span.Build(0, 0, 2), t.ToToken("いう"));
            ap.MaybeInsertCompoundNode(Span.Build(2, 2, 4), t.ToToken("ゆー"));
            AssertDebugString(lattice,
                "言う いう 0 2 ANNOTATION_MATCH\n" +
                "言う ゆー 0 2 INVALID\n" +
                "言う いう 2 4 INVALID\n" +
                "言う ゆー 2 4 ANNOTATION_MATCH\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeSubnodesTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        BuildDictionary(builder);

        var lattice = new TLattice();
        lattice.SetText("18時ごろ");
        InsertNode(lattice, 0, 0, 2, "じゅー", "はち");
        InsertNode(lattice, 0, 0, 2, "いち", "はち");
        InsertNode(lattice, 0, 0, 2, "18");
        InsertNode(lattice, 2, 2, 3, "じ");
        InsertNode(lattice, 2, 2, 3, "とき");
        InsertNode(lattice, 3, 3, 5, "ごろ");

        var t = new Tokens();

        BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
            Span.Build(0, 0, 5), t.ToToken("じゅーはちじごろ"));
        AssertDebugString(lattice,
            "18 じゅー はち 0 2 ANNOTATION_MATCH\n" +
            "18 いち はち 0 2 INVALID\n" +
            "18 18 0 2 INVALID\n" +
            "時 じ 2 3 ANNOTATION_MATCH\n" +
            "時 とき 2 3 INVALID\n" +
            "ごろ ごろ 3 5 ANNOTATION_MATCH\n");
    }

    [Fact]
    public void MaybeInsertCompoundNodeIncompleteTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add("羽生", "はにゅう");
        builder.Add("羽", "は");
        builder.Add("生", "なま");
        builder.Add("生", "なま");
        builder.Add("結", "けつ");
        builder.Add("弦", "つる");
        builder.Add("選手", "せんしゅ");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            PopulateLattice("羽生結弦選手", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 6), t.ToToken("はにゅうゆづるせんしゅ"));
            AssertDebugString(lattice,
                "羽 は 0 1 INVALID PARTIALLY_ALIGNED\n" +
                "羽生 はにゅう 0 2 INVALID PARTIALLY_ALIGNED\n" +
                "羽生結弦選手 はにゅうゆづるせんしゅ 0 6 UNK COMPOUND PARTIAL" +
                " ANNOTATION_INSERTED\n" +
                "生 なま 1 2 INVALID\n" +
                "結 けつ 2 3 INVALID\n" +
                "弦 つる 3 4 INVALID\n" +
                "選手 せんしゅ 4 6 INVALID\n");
        }

        {
            PopulateLattice("羽生結弦結選手", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 7), t.ToToken("はにゅうゆづるけつせんしゅ"));
            AssertDebugString(lattice,
                "羽 は 0 1 INVALID PARTIALLY_ALIGNED\n" +
                "羽生 はにゅう 0 2 INVALID PARTIALLY_ALIGNED\n" +
                "羽生結弦結選手 はにゅうゆづるけつせんしゅ 0 7 UNK COMPOUND PARTIAL" +
                " ANNOTATION_INSERTED\n" +
                "生 なま 1 2 INVALID\n" +
                "結 けつ 2 3 INVALID\n" +
                "弦 つる 3 4 INVALID\n" +
                "結 けつ 4 5 INVALID\n" +
                "選手 せんしゅ 5 7 INVALID\n");
        }

        {
            PopulateLattice("羽生東京東京東京選手", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 10), t.ToToken("はにゅうゆづるせんしゅ"));
            AssertDebugString(lattice,
                "羽 は 0 1 INVALID PARTIALLY_ALIGNED\n" +
                "羽生 はにゅう 0 2 INVALID PARTIALLY_ALIGNED\n" +
                "羽生東京東京東京選手 はにゅうゆづるせんしゅ 0 10" +
                " UNK COMPOUND PARTIAL ANNOTATION_INSERTED\n" +
                "生 なま 1 2 INVALID\n" +
                "東 * 2 3 UNK INVALID PARTIALLY_ALIGNED\n" +
                "京 * 3 4 UNK INVALID PARTIALLY_ALIGNED\n" +
                "東 * 4 5 UNK INVALID PARTIALLY_ALIGNED\n" +
                "京 * 5 6 UNK INVALID PARTIALLY_ALIGNED\n" +
                "東 * 6 7 UNK INVALID PARTIALLY_ALIGNED\n" +
                "京 * 7 8 UNK INVALID PARTIALLY_ALIGNED\n" +
                "選手 せんしゅ 8 10 INVALID\n");
        }

        {
            PopulateLattice("羽生東京選手", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 6), t.ToToken("はにゅうゆづるせんしゅ"));
            AssertDebugString(lattice,
                "羽 は 0 1 INVALID PARTIALLY_ALIGNED\n" +
                "羽生 はにゅう 0 2 INVALID PARTIALLY_ALIGNED\n" +
                "羽生東京選手 はにゅうゆづるせんしゅ 0 6 UNK COMPOUND PARTIAL" +
                " ANNOTATION_INSERTED\n" +
                "生 なま 1 2 INVALID\n" +
                "東 * 2 3 UNK INVALID PARTIALLY_ALIGNED\n" +
                "京 * 3 4 UNK INVALID PARTIALLY_ALIGNED\n" +
                "選手 せんしゅ 4 6 INVALID\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeDupPrefixTest()
    {
        var builder = new JapaneseDictionaryBuilder();

        builder.Add("北", "きた");
        builder.Add("北", "ほく");
        // This entry shares the prefix with the next token.
        builder.Add("北", "きたの");
        builder.Add("農大", "のうだい");
        builder.Add("農", "のう");
        builder.Add("大", "だい");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            PopulateLattice("北農大", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 3), t.ToToken("きたのうだい"));
            AssertDebugString(lattice,
                "北 きた 0 1 ANNOTATION_MATCH\n" +
                "北 ほく 0 1 INVALID\n" +
                "北 きたの 0 1 INVALID PARTIALLY_ALIGNED\n" +
                "農 のう 1 2 ANNOTATION_MATCH\n" +
                "農大 のうだい 1 3 ANNOTATION_MATCH\n" +
                "大 だい 2 3 ANNOTATION_MATCH\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeMatchesEmptyPronTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("K", "けー");
        builder.Add(".", "sil-m");
        builder.Add(".", "∅");
        builder.Add("1", "わん", 0);
        builder.Add("1", "いち", 2);

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            PopulateLattice("K.1", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 3), t.ToToken("けーわん"));
            AssertDebugString(lattice,
                "K けー 0 1 ANNOTATION_MATCH\n" +
                ". ∅ 1 2 ANNOTATION_MATCH\n" +
                ". sil-m 1 2 INVALID\n" +
                "1 いち_2 2 3 INVALID INTEGER\n" +
                "1 わん_1 2 3 ANNOTATION_MATCH DIGITS_EN\n");
        }

        // Same as above but explicit ∅ in the compound:
        {
            PopulateLattice("K.1", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 3), t.ToToken("けー∅わん"));
            AssertDebugString(lattice,
                "K けー 0 1 ANNOTATION_MATCH\n" +
                ". ∅ 1 2 ANNOTATION_MATCH\n" +
                ". sil-m 1 2 INVALID\n" +
                "1 いち_2 2 3 INVALID INTEGER\n" +
                "1 わん_1 2 3 ANNOTATION_MATCH DIGITS_EN\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeValidEmptyPronBacktrackingTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("造作", "ぞーさ");
        builder.Add("造作", "ぞーさく");
        builder.Add("・", "∅");
        builder.Add("内", "ない");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            // {造作・内:ぞーさくない}
            PopulateLattice("造作・内", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 4), t.ToToken("ぞーさくない"));
            AssertDebugString(lattice,
                "造作 ぞーさ 0 2 INVALID PARTIALLY_ALIGNED\n" +
                "造作 ぞーさく 0 2 ANNOTATION_MATCH\n" +
                "・ ∅ 2 3 ANNOTATION_MATCH\n" +
                "内 ない 3 4 ANNOTATION_MATCH\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeMatchesStarNodeMatchesEmptyPronTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("a", "えー");
        builder.Add("b", "びー");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        {
            // {a・b:えーびー}
            PopulateLattice("a・b", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 3), t.ToToken("えーびー"));
            AssertDebugString(lattice,
                "a えー 0 1 ANNOTATION_MATCH\n" +
                "・ ∅ 1 2 UNK ANNOTATION_MATCH\n" +
                "b びー 2 3 ANNOTATION_MATCH\n");
        }
    }

    [Fact]
    public void MaybeInsertCompoundNodeWithStarSuffixTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("hello", "はろー");
        builder.Add("hello", "はろ");
        builder.Add(".", "sil-m");
        builder.Add(".", "∅");

        BuildDictionary(builder);

        var t = new Tokens();
        var lattice = new TLattice();

        // {hello:はろ} node should be invalid with the "はろー*" constraint.
        {
            PopulateLattice("hello.", lattice);
            BuildAnnotationPopulator(lattice).MaybeInsertCompoundNode(
                Span.Build(0, 0, 6), t.ToToken("はろー*"));
            AssertDebugString(lattice,
                "hello はろ 0 5 INVALID PARTIALLY_ALIGNED\n" +
                "hello はろー 0 5 ANNOTATION_MATCH\n" +
                ". ∅ 5 6 PARTIAL LITERAL\n" +
                ". sil-m 5 6 PARTIAL LITERAL\n");
        }
    }

    [Fact]
    public void MatchCompoundPreferTagsTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.AddWithTags("!", "かんたんふ", Token.Types.DictionaryTag.TagVerbatim);
        builder.Add("!", "sil-m");
        builder.Add(".", "sil-m");
        builder.Add(".", "∅");

        BuildDictionary(builder);

        var lattice = new TLattice();

        {
            PopulateLattice("!.", lattice);
            var token = new Token { Surface = "!.", TokenType = Token.Types.TokenType.CompoundPreferTags };
            token.Tags.Add(Token.Types.DictionaryTag.TagVerbatim);
            BuildAnnotationPopulator(lattice).MatchCompoundPreferTags(
                Span.Build(0, 0, 2), token);
            AssertDebugString(lattice,
                "! sil-m 0 1 INVALID\n" +
                "! かんたんふ 0 1\n" +
                ". ∅ 1 2\n" +
                ". sil-m 1 2\n");
        }
    }

    [Fact]
    public void MatchCompoundPreferTagsLeadingWhitespaceTest()
    {
        var builder = new JapaneseDictionaryBuilder();
        builder.Add("2", "に");
        builder.Add("A", "あ");
        builder.AddWithTags("A", "えー", Token.Types.DictionaryTag.TagVerbatim);

        BuildDictionary(builder);

        var lattice = new TLattice();
        {
            var annotation = new AnnotatedSentence();
            {
                var two = new Token { Surface = "2", TokenType = Token.Types.TokenType.Compound };
                annotation.Tokens.Add(two);
            }
            {
                var a = new Token
                {
                    Surface = "A",
                    TokenType = Token.Types.TokenType.CompoundPreferTags,
                    HasPrecedingSpace = true,
                };
                a.Tags.Add(Token.Types.DictionaryTag.TagVerbatim);
                annotation.Tokens.Add(a);
            }
            BuildAnnotationPopulator(lattice, annotation).Populate();
            AssertDebugString(lattice,
                "2 に_1 0 1 INTEGER\n" +
                "2 にー_1 0 1 UNK DIGITS\n" +
                "2 つー_1 0 1 UNK DIGITS_EN\n" +
                "A あ 1 3 INVALID\n" +
                "A えー 1 3\n");
        }
    }
}

public class JapaneseAnnotationPopulatorTest_Mecab
    : JapaneseAnnotationPopulatorTest<JapaneseLatticeMecab, JapaneseNodeMecab, JapaneseSubNodeMecab>;

public class JapaneseAnnotationPopulatorTest_Mecari
    : JapaneseAnnotationPopulatorTest<JapaneseLatticeMecari, JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>;

public class JapaneseAnnotationPopulatorTest_MecariPronOnly
    : JapaneseAnnotationPopulatorTest<JapaneseLatticeMecariPronOnly, JapaneseNodeMecariPronOnly,
        JapaneseSubNodeMecariPronOnly>;

public class SentenceHasConstraintTest
{
    [Fact]
    public void Basic()
    {
        var s = new AnnotatedSentence();
        Assert.True(PathConstraint.SentenceHasConstraint(s));

        // No pron:
        var token = new Token { Surface = "test", TokenType = Token.Types.TokenType.Compound };
        s.Tokens.Add(token);
        Assert.False(PathConstraint.SentenceHasConstraint(s));

        // Empty pron:
        var pronPart = new Token.Types.PronPart();
        token.PronParts.Add(pronPart);
        Assert.False(PathConstraint.SentenceHasConstraint(s));

        // Unknown (*) pron:
        pronPart.Pron = SpecialProns.UnkPron;
        Assert.False(PathConstraint.SentenceHasConstraint(s));

        pronPart.Pron = "test";
        Assert.True(PathConstraint.SentenceHasConstraint(s));

        var token2 = new Token { Surface = "test", TokenType = Token.Types.TokenType.Compound };
        s.Tokens.Add(token2);
        Assert.True(PathConstraint.SentenceHasConstraint(s));

        // Still valid even if the first token has no/empty/unknown pron.
        pronPart.Pron = SpecialProns.UnkPron;
        Assert.True(PathConstraint.SentenceHasConstraint(s));

        pronPart.Pron = "";
        Assert.True(PathConstraint.SentenceHasConstraint(s));

        token.PronParts.Clear();
        Assert.True(PathConstraint.SentenceHasConstraint(s));
    }
}
