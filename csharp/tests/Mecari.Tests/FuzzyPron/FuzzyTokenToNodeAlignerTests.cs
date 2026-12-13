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

// C# port of mecari/fuzzy_pron/fuzzy_token_to_node_aligner_test.cc.
//
// The typed test suites are abstract generic classes with one subclass per
// C++ instantiation.

using System.Text;
using Mecari.FuzzyPron;
using Mecari.MecabMozc;
using Mecari.PitchAccent;
using Subako.Nlp.Mallocator;
using static Mecari.FuzzyPron.FuzzyTokenToNodeAlignerInternal;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.FuzzyPron;

internal static class MoraAlignmentAssert
{
    public static void Equal((string[] First, string[] Second)[] expected,
                             List<(List<string> First, List<string> Second)> actual)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (int i = 0; i < expected.Length; ++i)
        {
            Assert.Equal(expected[i].First, actual[i].First);
            Assert.Equal(expected[i].Second, actual[i].Second);
        }
    }
}

public class GetMoraAlignmentTest
{
    private static void Check((string[] First, string[] Second)[] expected, string[] first, string[] second,
                              (int, int)[] alignment) =>
        MoraAlignmentAssert.Equal(expected, GetMoraAlignment(first, second, alignment));

    [Fact]
    public void FuzzyTest() =>
        Check([(["ゆ"], ["い"]), (["ー"], ["う"]), (["な"], ["な"]), (["ら"], ["ら"])],
              ["ゆ", "ー", "な", "ら"], ["い", "う", "な", "ら"], [(0, 0), (6, 6), (12, 12)]);

    [Fact]
    public void FuzzyShorterTest() =>
        Check([(["け"], ["け"]), (["び"], ["ゔぃ"]), (["ん"], ["ん"])],
              ["け", "び", "ん"], ["け", "ゔぃ", "ん"], [(0, 0), (3, 3), (6, 9), (9, 12)]);

    [Fact]
    public void FuzzyLongerTest() =>
        Check([(["け"], ["け"]), (["ゔぃ"], ["び"]), (["ん"], ["ん"])],
              ["け", "ゔぃ", "ん"], ["け", "び", "ん"], [(0, 0), (3, 3), (9, 6), (12, 9)]);

    [Fact]
    public void FuzzyMixedTest() =>
        Check([(["け"], ["け"]), (["ゔぃ"], ["び"]), (["け"], ["け"]), (["び"], ["ゔぃ"])],
              ["け", "ゔぃ", "け", "び"], ["け", "び", "け", "ゔぃ"],
              [(0, 0), (3, 3), (9, 6), (12, 9), (15, 15)]);

    [Fact]
    public void FuzzyAlignmentWithinMoraBoundaryTest() =>
        Check([(["きぉ"], ["きぉ"]), (["ぅ"], ["う"]), (["ば"], ["ば"])],
              ["きぉ", "ぅ", "ば"], ["きぉ", "う", "ば"], [(0, 0), (3, 3), (9, 9), (12, 12)]);

    [Fact]
    public void FuzzyFewerMorasTest() =>
        Check([(["ぐぁ"], ["ぐ", "あ"]), (["ば"], ["ば"])],
              ["ぐぁ", "ば"], ["ぐ", "あ", "ば"], [(0, 0), (3, 3), (9, 9)]);

    [Fact]
    public void FuzzyMoreMorasTest() =>
        Check([(["ぐ", "あ"], ["ぐぁ"]), (["ば"], ["ば"])],
              ["ぐ", "あ", "ば"], ["ぐぁ", "ば"], [(0, 0), (3, 3), (9, 9)]);

    [Fact]
    public void SmallToLong() =>
        Check([(["まぁ"], ["ま", "ー"])], ["まぁ"], ["ま", "ー"], [(0, 0), (6, 6)]);

    [Fact]
    public void LongToSmall() =>
        Check([(["ま", "ー"], ["まぁ"])], ["ま", "ー"], ["まぁ"], [(0, 0), (6, 6)]);

    [Fact]
    public void FuzzyMixedMorasTest() =>
        Check([(["ぐぁ"], ["ぐ", "あ"]), (["ば"], ["ば"]), (["ぐ", "あ"], ["ぐぁ"]), (["ば"], ["ば"])],
              ["ぐぁ", "ば", "ぐ", "あ", "ば"], ["ぐ", "あ", "ば", "ぐぁ", "ば"],
              [(0, 0), (6, 6), (9, 9), (12, 12), (15, 15), (18, 18)]);
}

public abstract class GetTokenNodeMoraAlignmentTest<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    protected abstract TNode NewNode(string surface);

    [Fact]
    public void Basic()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "123"
            pron_parts {
              pron: "いち"
              accent { begin_group: true type: 1 }
            }
            pron_parts {
              pron: "にー"
              accent { begin_group: true type: 0 }
            }
            pron_parts {
              pron: "さん"
              accent { begin_group: true type: 0 }
            }
            """);
        TNode node = NewNode("123");
        node.SetProns("いち", "にー", "さん");
        (int, int)[] alignments = [(0, 0), (18, 18)];
        MoraAlignmentAssert.Equal(
            [(["い"], ["い"]), (["ち"], ["ち"]), (["に"], ["に"]), (["ー"], ["ー"]), (["さ"], ["さ"]),
             (["ん"], ["ん"])],
            GetTokenNodeMoraAlignment(token, node, alignments, 0, 0));
    }
}

public class GetTokenNodeMoraAlignmentTest_MecabNode
    : GetTokenNodeMoraAlignmentTest<JapaneseNodeMecab, JapaneseSubNodeMecab>
{
    protected override JapaneseNodeMecab NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));
}

public class GetTokenNodeMoraAlignmentTest_MecariNode
    : GetTokenNodeMoraAlignmentTest<JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>
{
    protected override JapaneseNodeMecari NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));
}

public abstract class FuzzyTokenToNodeAlignerTest<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    protected abstract TNode NewNode(string surface);

    protected abstract FuzzyTokenToNodeAligner MakeAligner(Token token);

    // Clear begin group (set to true by the previous test).
    protected abstract void ClearFirstSubNodeAccent(TNode node);

    private static string Accents(TNode node) => JapaneseNodeDebug.NodeOracleAccentsDebugString(node);

    [Fact]
    public void Basic()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "123"
            pron_parts {
              pron: "いち"
              accent { begin_group: true type: 1 }
            }
            pron_parts {
              pron: "にー"
              accent { begin_group: true type: 0 }
            }
            pron_parts {
              pron: "さん"
              accent { begin_group: true type: 0 }
            }
            """);

        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("123");
        (int, int)[] alignments = [(0, 0), (18, 18)];
        {
            node.SetProns("いち", "にー", "さん");
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^い!ち ^にー ^さん", Accents(node));
        }
        {
            node.SetProns("い", "ち", "にー", "さ", "ん");
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^い! ち ^にー ^さ ん", Accents(node));
        }
        {
            node.SetProns("いちにーさん");
            Assert.False(aligner.PopulateMatchedAccent(0, 0, alignments, node));
        }
    }

    [Fact]
    public void TokenPronPartLongerThanSubNode()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "カキクケコ"
            pron_parts {
              pron: "かきくけこ"
              accent { begin_group: true type: 3 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("カキクケコ");
        (int, int)[] alignments = [(0, 0), (15, 15)];

        {
            node.SetProns("か", "き", "く", "けこ");
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^か き く! けこ", Accents(node));
        }
        {
            node.SetProns("か", "きく", "けこ");
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^か きく! けこ", Accents(node));
        }
        {
            node.SetProns("かき", "く", "けこ");
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^かき く! けこ", Accents(node));
        }
        {
            node.SetProns("かき", "くけこ");
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^かき く!けこ", Accents(node));
        }
    }

    [Fact]
    public void FuzzyMatchSameLengthPronMultipleParts()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "言うなら"
            pron_parts {
              pron: "ゆ"
              accent { begin_group: true type: 1 }
            }
            pron_parts {
              pron: "ーなら"
              accent { begin_group: false type: 0 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("言うなら");
        (int, int)[] alignments = [(0, 0), (6, 6), (12, 12)];
        node.SetProns("いう", "なら");
        Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
        Assert.Equal("^い!う なら", Accents(node));
    }

    [Fact]
    public void FuzzyMatchSameMoraCountLongerPron()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "Kevin"
            pron_parts {
              pron: "けゔぃん"
              accent { begin_group: true type: 2 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("Kevin");
        node.SetProns("けびん");
        (int, int)[] alignments = [(0, 0), (3, 3), (9, 6), (12, 9)];
        {
            token.PronParts[0].Accent.Type = 1;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^け!びん", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 2;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^けび!ん", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 3;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^けびん!", Accents(node));
        }
    }

    [Fact]
    public void FuzzyMatchSameMoraCountShorterPron()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "Kevin"
            pron_parts {
              pron: "けびん"
              accent { begin_group: true type: 2 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("Kevin");
        node.SetProns("けゔぃん");
        (int, int)[] alignments = [(0, 0), (3, 3), (6, 9), (9, 12)];
        {
            token.PronParts[0].Accent.Type = 1;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^け!ゔぃん", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 2;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^けゔぃ!ん", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 3;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^けゔぃん!", Accents(node));
        }
    }

    [Fact]
    public void FuzzyMatchFewerMora()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "Guava"
            pron_parts {
              pron: "ぐぁば"
              accent { begin_group: true type: 0 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("Guava");
        node.SetProns("ぐあば");
        (int, int)[] alignments = [(0, 0), (6, 6), (9, 9)];
        {
            token.PronParts[0].Accent.Type = 0;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^ぐあば", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 1;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^ぐあ!ば", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 2;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^ぐあば!", Accents(node));
        }
    }

    [Fact]
    public void FuzzyMatchAccentShiftElongatedToSmall()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "まぁ"
            pron_parts {
              pron: "まー"
              accent { begin_group: true type: 1 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("まぁ");
        node.SetProns("まぁ");
        (int, int)[] alignments = [(0, 0), (6, 6)];
        {
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^まぁ!", Accents(node));
        }
    }

    [Fact]
    public void FuzzyMatchMoreMora()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "Guava"
            pron_parts {
              pron: "ぐあば"
              accent { begin_group: true type: 0 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("Guava");
        node.SetProns("ぐぁば");
        (int, int)[] alignments = [(0, 0), (6, 6), (9, 9)];
        {
            token.PronParts[0].Accent.Type = 0;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^ぐぁば", Accents(node));
        }
        {
            // Clear begin group (set to true by the previous test).
            ClearFirstSubNodeAccent(node);
            token.PronParts[0].Accent.Type = 1;
            Assert.False(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("ぐぁば", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 2;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^ぐぁ!ば", Accents(node));
        }
        {
            token.PronParts[0].Accent.Type = 3;
            Assert.True(aligner.PopulateMatchedAccent(0, 0, alignments, node));
            Assert.Equal("^ぐぁば!", Accents(node));
        }
    }

    [Fact]
    public void BoundaryMismatch()
    {
        var token = ParseTextProtoOrDie<Token>("""
            surface: "ズラタンイブラヒモヴィッチ"
            pron_parts {
              pron: "ずらたん"
              accent { begin_group: true }
            }
            pron_parts {
              pron: "いぶらひもびっち"
              accent { begin_group: true type: 6 }
            }
            """);
        FuzzyTokenToNodeAligner aligner = MakeAligner(token);
        TNode node = NewNode("ズラタンイブラヒモヴィッチ");
        node.SetProns("ずらたんいぶらひもゔぃっち");
        (int, int)[] alignments =
        [
            (0, 0), (3, 3), (6, 6), (9, 9), (12, 12), (15, 15), (18, 18),
            (21, 21), (24, 24), (27, 27), (30, 33), (33, 36), (36, 39),
        ];
        Assert.False(aligner.PopulateMatchedAccent(0, 0, alignments, node));
        Assert.Equal("ずらたんいぶらひもゔぃっち", Accents(node));
    }
}

public class FuzzyTokenToNodeAlignerTest_MecabNode
    : FuzzyTokenToNodeAlignerTest<JapaneseNodeMecab, JapaneseSubNodeMecab>
{
    protected override JapaneseNodeMecab NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));

    protected override FuzzyTokenToNodeAligner MakeAligner(Token token) => new((MAllocatorOf<AccentLabel>?)null, token);

    protected override void ClearFirstSubNodeAccent(JapaneseNodeMecab node) =>
        node.SubNodes[0].SetOracleAccent(false, 0);
}

public class FuzzyTokenToNodeAlignerTest_MecariNode
    : FuzzyTokenToNodeAlignerTest<JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>
{
    private readonly MAllocatorOf<AccentLabel> _accentLabelAllocator = new(16);

    protected override JapaneseNodeMecari NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));

    protected override FuzzyTokenToNodeAligner MakeAligner(Token token) => new(_accentLabelAllocator, token);

    protected override void ClearFirstSubNodeAccent(JapaneseNodeMecari node) => node.SubNodes[0].AccentLabel = null;
}

public class FuzzyTokenToNodeAlignerTest_MecariPronOnlyNode
    : FuzzyTokenToNodeAlignerTest<JapaneseNodeMecariPronOnly, JapaneseSubNodeMecariPronOnly>
{
    protected override JapaneseNodeMecariPronOnly NewNode(string surface) => new(Encoding.UTF8.GetBytes(surface));

    protected override FuzzyTokenToNodeAligner MakeAligner(Token token) => new((MAllocatorOf<AccentLabel>?)null, token);

    protected override void ClearFirstSubNodeAccent(JapaneseNodeMecariPronOnly node) =>
        node.SubNodes[0].SetOracleAccent(false, 0);
}
