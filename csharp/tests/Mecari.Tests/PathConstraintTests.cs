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

// C# port of mecari/path_constraint_test.cc.
//
// C++ uses minimal `MockNode`/`MockSubNode` types; here they are
// `BaseJapaneseNode<BaseJapaneseSubNode>` nodes (test constructor with the
// span, one sub-node with the pron).

using Mecari.Tests.Testing;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests;

public class PathConstraintTest
{
    private static Node N(int begin, int end, string pron)
    {
        var node = new Node(ReadOnlyMemory<byte>.Empty, begin, end);
        node.SetPron(pron);
        return node;
    }

    private static Token AddToken(AnnotatedSentence sentence)
    {
        var token = new Token();
        sentence.Tokens.Add(token);
        return token;
    }

    private static void AddPronPart(Token token, string pron) =>
        token.PronParts.Add(new Token.Types.PronPart { Pron = pron });

    private static bool Matches(List<Node> path, SentencePathConstraint constraint) =>
        PathConstraintTesting.MatchesPathConstraint<Node, BaseJapaneseSubNode>(path, constraint);

    [Fact]
    public void CompoundInitialTestCaseMatches()
    {
        // Input text: 東野宮
        // pron constraint: ひがしののみや (single COMPOUND token)
        // Token 1: 東野宮, begin: 0, end: 5 (compound)

        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがしののみや");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);

        // Path A: 東 (ひがし) -> 野宮 (ののみや)
        Node n1_a = N(0, 2, "ひがし");
        Node n2_a = N(2, 5, "ののみや");
        List<Node> path_a = [n1_a, n2_a];

        // Path B: 東 (ひがしの) -> 野宮 (のみや)
        Node n1_b = N(0, 2, "ひがしの");
        Node n2_b = N(2, 5, "のみや");
        List<Node> path_b = [n1_b, n2_b];

        // Path C: 東 (ひがし) -> 野宮 (のみや)
        Node n2_c = N(2, 5, "のみや");
        List<Node> path_c = [n1_a, n2_c];

        // Path D: 東 (ひがしの) -> 野宮 (ののみや)
        Node n2_d = N(2, 5, "ののみや");
        List<Node> path_d = [n1_b, n2_d];

        // Path A and Path B both produce "ひがしののみや", so they should match
        Assert.True(Matches(path_a, constraint));
        Assert.True(Matches(path_b, constraint));

        // Path C produces "ひがしのみや", and Path D produces "ひがしのののみや", so
        // they should not match
        Assert.False(Matches(path_c, constraint));
        Assert.False(Matches(path_d, constraint));
    }

    [Fact]
    public void BasicWildcardTest()
    {
        // Token 1: 4, constraint: *, begin: 0, end: 1
        // Token 2: 番, constraint: ばん, begin: 1, end: 2

        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "4";
            AddPronPart(t1, "*");

            var t2 = AddToken(sentence);
            t2.Surface = "番";
            AddPronPart(t2, "ばん");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 1));
        spans.Add(Span.Build(1, 1, 2));

        var constraint = new SentencePathConstraint(sentence, spans);

        Node n1 = N(0, 1, "よん");
        Node n2 = N(1, 2, "ばん");
        List<Node> path = [n1, n2];
        Assert.True(Matches(path, constraint));
    }

    [Fact]
    public void SophisticatedWildcardTest()
    {
        // Token 1: Compound "東野宮", constraint: {"ひがし", "*", "*", "みや"},
        // begin: 0, end: 5
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがし");
            AddPronPart(t1, "*");
            AddPronPart(t1, "*");
            AddPronPart(t1, "みや");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);

        // Path: 東 (ひがし) -> 野 (の) -> 宮の (のみや) -- mismatch count, should not
        // match
        Node n1 = N(0, 2, "ひがし");
        Node n2 = N(2, 3, "の");
        Node n3 = N(3, 5, "ののみや");
        List<Node> path_fail = [n1, n2, n3];
        Assert.False(Matches(path_fail, constraint));

        // Path: 東 (ひがし) -> 野 (の) -> 宮 (の) -> 谷 (みや) -- matches double
        // wildcard
        Node n4 = N(2, 3, "の");
        Node n5 = N(3, 4, "の");
        Node n6 = N(4, 5, "みや");
        List<Node> path_success = [n1, n4, n5, n6];
        Assert.True(Matches(path_success, constraint));
    }

    [Fact]
    public void SpecialPronAndSilenceTest()
    {
        // Token 1: Compound with silences/empty: {"ひがし", "∅", "ののみや", "sil"},
        // begin: 0, end: 5
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがし");
            AddPronPart(t1, "∅");
            AddPronPart(t1, "ののみや");
            AddPronPart(t1, "sil");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);

        // Path A: 東 (ひがし) -> 野宮 (ののみや) -- skipped empty node but contains
        // 0 silence nodes. Because "sil" requires 1 or more silence subnodes to
        // match JapaneseAnnotationPopulator, this correctly evaluates to false.
        Node n1 = N(0, 2, "ひがし");
        Node n2 = N(2, 5, "ののみや");
        List<Node> path_a = [n1, n2];
        Assert.False(Matches(path_a, constraint));

        // Path B: 東 (ひがし) -> empty_node (∅) -> 野宮 (ののみや) -> sil_node (sil)
        // -- explicit match, should match
        Node n_empty = N(2, 2, "∅");
        Node n_sil = N(5, 5, "sil");
        List<Node> path_b = [n1, n_empty, n2, n_sil];
        Assert.True(Matches(path_b, constraint));

        // Path C: same as Path B but n_sil has non-zero length from 5 to 6.
        Node n_sil_nonzero = N(5, 6, "sil");
        List<Node> path_c = [n1, n_empty, n2, n_sil_nonzero];
        Assert.True(Matches(path_c, constraint));
    }

    [Fact]
    public void OneSubnodeToManyPartsTest()
    {
        // Token 1: Compound "一月", constraint: {"いち", "がつ"}, begin: 0, end: 3
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "一月";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "いち");
            AddPronPart(t1, "がつ");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 3));

        var constraint = new SentencePathConstraint(sentence, spans);

        // Path: 一月 (いちがつ) -- 1 subnode matches two parts
        Node n1 = N(0, 3, "いちがつ");
        List<Node> path = [n1];
        Assert.True(Matches(path, constraint));
    }

    [Fact]
    public void SpecificSilNotMatchedAsAnySilTest()
    {
        // Tests trailing swallowable silence subnodes outside the token span.
        // A trailing generic silence subnode ("sil") at the end of the sentence is
        // swallowable per PathConstraintIsSpecialNode. However, a trailing specific
        // silence subnode ("sil-m") is NOT swallowable (IsConstraintSpecialPart is
        // false).
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがしののみや");
            AddPronPart(t1, "sil");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);

        // A trailing any-sil subnode ("sil") should be swallowed and match.
        Node n1 = N(0, 5, "ひがしののみや");
        Node n_anysil = N(5, 5, "sil");
        List<Node> path_anysil = [n1, n_anysil];
        Assert.True(Matches(path_anysil, constraint));

        // A trailing specific-sil subnode ("sil-m") should NOT be swallowed since
        // IsAnySilPrefix("sil-m") is false.
        Node n_specific_sil = N(5, 5, "sil-m");
        List<Node> path_specific_sil = [n1, n_specific_sil];
        Assert.False(Matches(path_specific_sil, constraint));
    }

    [Fact]
    public void AnySilMatchesSpecificSilConstraintTest()
    {
        // A generic "sil" constraint part matches any silence subnode in the lattice
        // (including specific silences like "sil-m") as long as the silence subnode
        // is within the token span.
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがしののみや");
            AddPronPart(t1, "sil");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 6));

        var constraint = new SentencePathConstraint(sentence, spans);

        Node n1 = N(0, 5, "ひがしののみや");
        Node n_specific_sil = N(5, 6, "sil-m");
        List<Node> path = [n1, n_specific_sil];
        Assert.True(Matches(path, constraint));
    }

    [Fact]
    public void ConsecutiveSilencesConstraintTest()
    {
        // A generic "sil" constraint part matches 0 or more consecutive silence
        // subnodes in the lattice (e.g. when a COMPOUND token spans multiple
        // punctuation marks like "、?").
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "、?";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "sil");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 4));

        var constraint = new SentencePathConstraint(sentence, spans);

        Node n1 = N(0, 3, "sil-m");
        Node n2 = N(3, 4, "sil-s");
        List<Node> path = [n1, n2];
        Assert.True(Matches(path, constraint));
    }

    [Fact]
    public void SpecificSilConstraintPartTest()
    {
        // A constraint part "sil-m" (specific silence, NOT IsAnySilPrefix) is not
        // special per IsConstraintSpecialPart, so it is included in constraint_pron
        // and matched via the non-wildcard fast path (FuzzyPronEq), consistent with
        // how PathConstraintIsSpecialNode treats "sil-m" subnodes as non-special.
        //
        // The "sil-m" subnode must be within the token span so that it is collected
        // into token_nodes and its pron is included in path_token_pron.
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがしののみや");
            AddPronPart(t1, "sil-m");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 6));

        var constraint = new SentencePathConstraint(sentence, spans);
        // constraint_pron = "ひがしののみやsil-m" (sil-m is NOT
        // IsConstraintSpecialPart)

        // Path: pron node [0,5) + sil-m node [5,6). Both within span [0,6).
        // path_token_pron = "ひがしののみやsil-m" → matches constraint_pron exactly.
        Node n1 = N(0, 5, "ひがしののみや");
        Node n_specific_sil = N(5, 6, "sil-m");
        List<Node> path_specific_sil = [n1, n_specific_sil];
        Assert.True(Matches(path_specific_sil, constraint));

        // If the path has a generic "sil" instead of "sil-m", the path_token_pron
        // is "ひがしののみやsil" (sil is IsAnySilPrefix → IsConstraintSpecialPart,
        // so it's skipped), giving "ひがしののみや" ≠ constraint_pron → no match.
        Node n_anysil = N(5, 6, "sil");
        List<Node> path_anysil = [n1, n_anysil];
        Assert.False(Matches(path_anysil, constraint));
    }

    [Fact]
    public void EmptyPronSubnodeTest()
    {
        // A constraint part "∅" should match a subnode with pron == "∅"
        // (kEmptyPron), not a subnode with an empty string pron.
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがしののみや");
            AddPronPart(t1, "∅");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);

        // A trailing ∅ subnode should match the ∅ constraint part.
        Node n1 = N(0, 5, "ひがしののみや");
        Node n_empty = N(5, 5, "∅");
        List<Node> path_with_empty = [n1, n_empty];
        Assert.True(Matches(path_with_empty, constraint));

        // A subnode with a literal empty string pron should NOT match "∅".
        Node n_empty_str = N(5, 5, "");
        List<Node> path_with_empty_str = [n1, n_empty_str];
        Assert.False(Matches(path_with_empty_str, constraint));
    }

    [Fact]
    public void EmptyPronFastPathTest()
    {
        // Explains why has_wildcard is NOT needed for "∅".
        // When a token contains "∅" but no wildcards or generic silences, it takes
        // the fast path (FuzzyPronEq). Because IsConstraintSpecialPart("∅") is true,
        // "∅" is excluded from constraint_pron and from path_token_pron, making
        // matching perfectly robust whether the lattice contains explicit "∅"
        // subnodes or not.
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがし");
            AddPronPart(t1, "∅");
            AddPronPart(t1, "ののみや");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);
        // constraint_pron = "ひがしののみや" (has_wildcard = false)

        Node n1 = N(0, 2, "ひがし");
        Node n2 = N(2, 5, "ののみや");
        Node n_empty = N(2, 2, "∅");

        // Case A: Path without explicit "∅" subnode. path_token_pron =
        // "ひがしののみや".
        List<Node> path_no_empty = [n1, n2];
        Assert.True(Matches(path_no_empty, constraint));

        // Case B: Path with explicit "∅" subnode. path_token_pron = "ひがしののみや".
        List<Node> path_with_empty = [n1, n_empty, n2];
        Assert.True(Matches(path_with_empty, constraint));
    }

    [Fact]
    public void EmptyPronConstraintPartTest()
    {
        // Tests the kEmptyPron branch in MatchPathConstraint (wildcard path).
        // A "∅" constraint part matches either:
        //   (a) 0 subnodes (zero-subnode skip), or
        //   (b) exactly 1 subnode whose pron is kEmptyPron.
        // It does NOT consume a subnode with a regular pron.
        //
        // Use a wildcard token (has_wildcard=true) to exercise MatchPathConstraint.
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "東野宮";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "ひがし");
            AddPronPart(t1, "∅");
            AddPronPart(t1, "*");  // wildcard forces MatchPathConstraint
            AddPronPart(t1, "みや");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 5));

        var constraint = new SentencePathConstraint(sentence, spans);

        Node n_higashi = N(0, 2, "ひがし");
        Node n_no = N(2, 3, "の");
        Node n_miya = N(3, 5, "みや");
        Node n_empty_sub = N(2, 2, "∅");

        // (a) Zero-subnode skip: "∅" part skipped with no empty subnode between
        // ひがし and の … みや. The "*" wildcards over の.
        List<Node> path_skip = [n_higashi, n_no, n_miya];
        Assert.True(Matches(path_skip, constraint));

        // (b) Explicit ∅ subnode consumed: "∅" part matches the ∅ subnode.
        // The "*" wildcard then matches の before みや.
        List<Node> path_explicit = [n_higashi, n_empty_sub, n_no, n_miya];
        Assert.True(Matches(path_explicit, constraint));

        // "∅" does NOT consume a regular pron subnode (の): the part after "∅"
        // is "*" which must still match at least 1 subnode, but here the only
        // available subnode after consuming ひがし is みや alone, leaving the "*"
        // unable to match both の and みや as two separate required parts.
        //
        // Specifically: {ひがし, みや} has no subnode for the "*" to consume before
        // みや matches the last part, so this must fail.
        Node n_nomiya = N(2, 5, "のみや");
        List<Node> path_no_wildcard_match = [n_higashi, n_nomiya];
        Assert.False(Matches(path_no_wildcard_match, constraint));
    }

    [Fact]
    public void MultipleEmptyPronConstraintPartsTest()
    {
        // Multiple consecutive "∅" parts are each individually skipped (0 subnodes),
        // collectively matching 0 or more kEmptyPron subnodes.
        var sentence = new AnnotatedSentence();
        {
            var t1 = AddToken(sentence);
            t1.Surface = "AB";
            t1.TokenType = Token.Types.TokenType.Compound;
            AddPronPart(t1, "*");  // wildcard forces MatchPathConstraint
            AddPronPart(t1, "∅");
            AddPronPart(t1, "∅");
            AddPronPart(t1, "みや");
        }

        var spans = new List<Span>();
        spans.Add(Span.Build(0, 0, 2));

        var constraint = new SentencePathConstraint(sentence, spans);

        Node n_no = N(0, 1, "の");
        Node n_miya = N(1, 2, "みや");
        Node n_empty1 = N(1, 1, "∅");
        Node n_empty2 = N(1, 1, "∅");

        // Both "∅" parts skipped (zero-subnode), "*" matches の, then みや matches.
        List<Node> path_both_skip = [n_no, n_miya];
        Assert.True(Matches(path_both_skip, constraint));

        // One "∅" part consumes an explicit ∅ subnode, the other is skipped.
        List<Node> path_one_empty = [n_no, n_empty1, n_miya];
        Assert.True(Matches(path_one_empty, constraint));

        // Both "∅" parts each consume an explicit ∅ subnode.
        List<Node> path_two_empty = [n_no, n_empty1, n_empty2, n_miya];
        Assert.True(Matches(path_two_empty, constraint));
    }
}

public class DecodeWithPathConstraintSearchTest
{
    [Fact]
    public void UnsatisfiableWithManyPathsIsEmpty()
    {
        // Nodes of length 1 and 2 at every position split the token in
        // exponentially many ways, and every split is only rejected once the search
        // reaches the token's left edge.
        const int kTextLength = 60;
        string text = string.Concat(Enumerable.Repeat("あ", kTextLength));
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText(text);
        for (int i = 0; i < kTextLength; ++i)
        {
            lattice.Insert(i, i + 1).SetPron("あ");
            if (i + 2 <= kTextLength) lattice.Insert(i, i + 2).SetPron("ああ");
        }

        var sentence = new AnnotatedSentence();
        var token = new Token { Surface = text };
        sentence.Tokens.Add(token);
        token.PronParts.Add(new Token.Types.PronPart { Pron = "い" });
        List<Span> spans = [Span.Build(0, 0, kTextLength)];
        lattice.SentencePathConstraint = new SentencePathConstraint(sentence, spans);

        Assert.Empty(PathConstraint.DecodeWithPathConstraintSearch(lattice, (l, r) => 0.0f));
    }

    [Fact]
    public void LongLiteralRunMatchesWithoutExplosion()
    {
        const int kDashCount = 80;
        string text = new('-', kDashCount);
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText(text);
        for (int i = 0; i < kDashCount; ++i)
        {
            lattice.Insert(i, i + 1).SetPron("*");
            if (i + 2 <= kDashCount) lattice.Insert(i, i + 2).SetPron("*");
            if (i + 3 <= kDashCount) lattice.Insert(i, i + 3).SetPron("*");
        }

        var sentence = new AnnotatedSentence();
        var token = new Token { Surface = text, TokenType = Token.Types.TokenType.Literal };
        sentence.Tokens.Add(token);
        token.PronParts.Add(new Token.Types.PronPart { Pron = "*" });
        List<Span> spans = [Span.Build(0, 0, kDashCount)];
        lattice.SentencePathConstraint = new SentencePathConstraint(sentence, spans);

        List<JapaneseNodeMecari> path = PathConstraint.DecodeWithPathConstraintSearch(lattice, (l, r) => 0.0f);
        Assert.NotEmpty(path);
    }

    [Fact]
    public void CompoundTokenDoesNotPruneValidPronunciationViaIntermediateDeduplication()
    {
        const string text = "ABC";
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText(text);

        JapaneseNodeMecari nodeA = lattice.Insert(0, 1);
        nodeA.SetPron("あ");
        nodeA.Score = 1.0f;

        JapaneseNodeMecari nodeB = lattice.Insert(1, 2);
        nodeB.SetPron("い");
        nodeB.Score = 1.0f;

        JapaneseNodeMecari nodeCGood = lattice.Insert(2, 3);
        nodeCGood.SetPron("う");
        nodeCGood.Score = 5.0f;

        JapaneseNodeMecari nodeCBad = lattice.Insert(2, 3);
        nodeCBad.SetPron("え");
        nodeCBad.Score = 10.0f;

        var sentence = new AnnotatedSentence();
        var token = new Token { Surface = text, TokenType = Token.Types.TokenType.Compound };
        sentence.Tokens.Add(token);
        token.PronParts.Add(new Token.Types.PronPart { Pron = "あいう" });
        List<Span> spans = [Span.Build(0, 0, 3)];
        lattice.SentencePathConstraint = new SentencePathConstraint(sentence, spans);

        List<JapaneseNodeMecari> path =
            PathConstraint.DecodeWithPathConstraintSearch(lattice, (lnode, rnode) => lnode.Score);
        Assert.Equal(3, path.Count);
        Assert.Same(nodeA, path[0]);
        Assert.Same(nodeB, path[1]);
        Assert.Same(nodeCGood, path[2]);
    }
}
