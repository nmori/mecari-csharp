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


// C# port of subako_nlp/text_matchers/text_matchers_test.cc.

using Subako.Nlp.TextMatchers;
using Subako.Nlp.Unicode;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Subako.Nlp.Tests.TextMatchers;

public class TextMatchersTest
{
    private static readonly UnicodeString s_text = UnicodeString.FromUTF8("a b c");

    private static UnicodeString GetText() => s_text;

    private static MatchResult Before<TM>(int focus, TM matcher) where TM : ITextMatcher =>
        MatchBefore(GetText(), focus, matcher);

    private MatchResult Before<TM>(TM matcher) where TM : ITextMatcher => Before(_pos, matcher);

    private static MatchResult Match<TM>(int focus, TM matcher) where TM : ITextMatcher =>
        MatchFrom(GetText(), focus, matcher);

    private MatchResult Match<TM>(TM matcher) where TM : ITextMatcher => Match(_pos, matcher);

    private static MatchResult After<TM>(int focus, TM matcher) where TM : ITextMatcher =>
        MatchAfter(GetText(), focus, matcher);

    private MatchResult After<TM>(TM matcher) where TM : ITextMatcher => After(_pos, matcher);

    private readonly int _pos = 2;  // b

    [Fact]
    public void BeforeNotTest()
    {
        Assert.False(Before(Not(Eq(' '))).Ok);
        Assert.Equal(_pos - 1, Before(Not(Not(Eq(' ')))).Pos);
    }

    [Fact]
    public void AfterNotTest()
    {
        Assert.False(After(Not(Eq(' '))).Ok);
        Assert.Equal(_pos + 1, After(Not(Not(Eq(' ')))).Pos);
    }

    [Fact]
    public void BeforeEqTest()
    {
        Assert.Equal(_pos - 1, Before(Eq(" ")).Pos);
        Assert.Equal(_pos - 2, Before(Eq("a ")).Pos);
        Assert.False(Before(Eq("xa ")).Ok);
    }

    [Fact]
    public void AfterEqTest()
    {
        Assert.Equal(_pos + 1, After(Eq(" ")).Pos);
        Assert.Equal(_pos + 2, After(Eq(" c")).Pos);
        Assert.False(After(Eq(" cd")).Ok);
    }

    [Fact]
    public void BeforeSeqTest()
    {
        Assert.Equal(_pos - 2, Before(Seq(Eq("a"), Eq(" "))).Pos);
    }

    [Fact]
    public void AfterSeqTest()
    {
        Assert.Equal(_pos + 2, After(Seq(Eq(" "), Eq("c"))).Pos);
        Assert.Equal(_pos + 2, After(Seq(Not(Eq("x")), Eq("c"))).Pos);
        Assert.Equal(_pos + 3, Match(Seq(Not(Eq("xx")), Eq("c"))).Pos);
        Assert.False(Match(Seq(Eq("b"), Eq(" "), Not(Eq("c")))).Ok);
    }

    [Fact]
    public void CodePointIsTest()
    {
        Func<int, bool> isSpaceCp = c => c == ' ';

        Assert.Equal(_pos + 1, After(Seq(CodePointIs(isSpaceCp))).Pos);
        Assert.Equal(_pos - 1, Before(Seq(CodePointIs(isSpaceCp))).Pos);

        Func<ReadOnlySpan<byte>, bool> isSpaceStr = c => c.SequenceEqual(" "u8);
        Assert.Equal(_pos + 1, After(Seq(CodePointIs(isSpaceStr))).Pos);
        Assert.Equal(_pos - 1, Before(Seq(CodePointIs(isSpaceStr))).Pos);

        Func<UnicodeStringSlice, int, bool> isSpacePos = (text, pos) => text.CodePoint(pos) == ' ';
        Assert.Equal(_pos + 1, After(Seq(CodePointIs(isSpacePos))).Pos);
        Assert.Equal(_pos - 1, Before(Seq(CodePointIs(isSpacePos))).Pos);
    }

    [Fact]
    public void StarTest()
    {
        Assert.Equal(_pos + 2, Match(Star(AnyOf(Eq("b"), Eq(" ")))).Pos);
        Assert.Equal(_pos - 2, Before(Star(AnyOf(Eq("a"), Eq(" ")))).Pos);
        Assert.Equal(_pos, Match(Star(Eq("x"))).Pos);
        Assert.Equal(_pos, Before(Star(Eq("x"))).Pos);
    }

    [Fact]
    public void PlusTest()
    {
        Assert.Equal(_pos + 2, Match(Plus(AnyOf(Eq("b"), Eq(" ")))).Pos);
        Assert.Equal(_pos - 2, Before(Plus(AnyOf(Eq("a"), Eq(" ")))).Pos);
        Assert.Equal(-(_pos + 1) - 1, Match(Plus(Eq("x"))).Pos);
        Assert.Equal(-(_pos - 1) - 1, Before(Plus(Eq("x"))).Pos);
    }

    [Fact]
    public void PeekTest()
    {
        Assert.Equal(_pos + 1, Match(Seq(Eq('b'), Peek(Eq(' ')))).Pos);
        Assert.Equal(-(_pos + 1) - 1, Match(Seq(Eq('b'), Peek(Eq('z')))).Pos);
    }
}

public class TextMatchersNotTest
{
    [Fact]
    public void BasicTest()
    {
        var text = new UnicodeString();
        text.Set(""u8.ToArray());
        Assert.Equal(0, MatchFrom(text, 0, Not(Eq('a'))).Pos);

        text.Set("a"u8.ToArray());
        Assert.Equal(1, MatchFrom(text, 0, Seq(Eq('a'), Not(Eq('a')))).Pos);
        Assert.Equal(-2, MatchFrom(text, 0, Not(Eq('a'))).Pos);
    }
}

public class TextMatchersRepeatTest
{
    [Fact]
    public void BasicTest()
    {
        var text = new UnicodeString();
        text.Set("ababab"u8.ToArray());
        Assert.Equal(6, MatchFrom(text, 0, Repeat(1, 3, Eq("ab"))).Pos);
        Assert.Equal(4, MatchFrom(text, 0, Repeat(1, 2, Eq("ab"))).Pos);
        Assert.Equal(4, MatchFrom(text, 0, RepeatN(2, Eq("ab"))).Pos);
        Assert.Equal(6, MatchFrom(text, 0, Repeat(1, 4, Eq("ab"))).Pos);
        Assert.Equal(0, MatchFrom(text, 0, Repeat(0, 4, Eq("x"))).Pos);
        Assert.Equal(6, MatchFrom(text, 0, AtLeast(2, Eq("ab"))).Pos);
        Assert.Equal(6, MatchFrom(text, 0, AtLeast(0, Eq("ab"))).Pos);

        Assert.Equal(-7, MatchFrom(text, 0, Repeat(4, 5, Eq("ab"))).Pos);
        Assert.Equal(-7, MatchFrom(text, 0, RepeatN(4, Eq("ab"))).Pos);
    }
}
