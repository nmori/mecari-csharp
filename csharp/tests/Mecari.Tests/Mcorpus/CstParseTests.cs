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


// C# port of mecari/mcorpus/cst_parse_test.cc.

using Mecari.Deps.Abseil;
using Mecari.Mcorpus;
using static Mecari.Mcorpus.CstParse;

namespace Mecari.Tests.Mcorpus;

public class ParseLineToCstTest
{
    private static Cst.Line Line(params Cst.Token[] tokens) => new(tokens);

    [Fact]
    public void SingleUnannotatedToken()
    {
        Assert.Equal(Line(new Cst.TokenUnannotated("割り")), ParseLineToCst("割り"));
    }

    [Fact]
    public void SingleTokenWithPron_ImplicitSpan()
    {
        Assert.Equal(Line(new Cst.TokenWithPron("箸", "はし", ExplicitSpan: false)), ParseLineToCst("箸{はし}"));
    }

    [Fact]
    public void SingleTokenWithPron_ExplicitSpan()
    {
        Assert.Equal(Line(new Cst.TokenWithPron("箸", "はし", ExplicitSpan: true)), ParseLineToCst("[箸]{はし}"));
    }

    [Fact]
    public void SingleTokenWithPronAndAccent_ImplicitSpan()
    {
        Assert.Equal(Line(new Cst.TokenWithPronAndAccent("箸", "^は!し", ExplicitSpan: false)),
                     ParseLineToCst("箸(^は!し)"));
    }

    [Fact]
    public void SingleTokenWithPronAndAccent_ExplicitSpan()
    {
        Assert.Equal(Line(new Cst.TokenWithPronAndAccent("箸", "^は!し", ExplicitSpan: true)),
                     ParseLineToCst("[箸](^は!し)"));
    }

    [Fact]
    public void BackslashEscapeAfterPronEnd()
    {
        Assert.Equal(
            Line(new Cst.TokenWithPron("日", "にち", ExplicitSpan: false),
                 new Cst.TokenWithPron("(", "sil-s", ExplicitSpan: false)),
            ParseLineToCst("日{にち}\\({sil-s}"));
    }

    [Fact]
    public void BasicMultipleTokens()
    {
        Assert.Equal(
            new Cst.Line(
                [
                    new Cst.TokenUnannotated("割り"),
                    new Cst.TokenWithPron("箸", "ばし", ExplicitSpan: true),
                    new Cst.TokenWithPronAndAccent("だよう", "だよ!ー", ExplicitSpan: false),
                ],
                new Cst.Comment("  ", " test")),
            ParseLineToCst("割り[箸]{ばし}だよう(だよ!ー)  # test"));
    }

    [Fact]
    public void BasicSilSpaceAccent()
    {
        Assert.Equal(
            Line(new Cst.TokenWithPron("-", "sil", ExplicitSpan: true),
                 new Cst.TokenUnannotated(" "),
                 new Cst.TokenWithPronAndAccent("テロップ", "^て!ろっぷ", ExplicitSpan: true)),
            ParseLineToCst("[-]{sil} [テロップ](^て!ろっぷ)"));
    }

    private static void AssertNotOk(string input) =>
        Assert.Throws<StatusException>(() => ParseLineToCst(input));

    [Fact]
    public void ErrorExplicitTextWithoutAnnotation()
    {
        AssertNotOk("[a]");
        AssertNotOk("[a]b");
    }

    [Fact]
    public void ErrorUnclosedParen()
    {
        AssertNotOk("[a");
        AssertNotOk("[a # comment");
        AssertNotOk("a(");
        AssertNotOk("a(x");
        AssertNotOk("[a](x");
        AssertNotOk("[a](");
        AssertNotOk("a{");
    }

    [Fact]
    public void ErrorMismatchedParen()
    {
        AssertNotOk("[a}");
        AssertNotOk("[a)");
        AssertNotOk("a(x]");
        AssertNotOk("a(x}");
        AssertNotOk("a[x)");
        AssertNotOk("a[x}");
        AssertNotOk("[a](x]");
    }

    [Fact]
    public void ErrorEmptySurfaceAndPron()
    {
        AssertNotOk("[]()");
    }
}

public class ParseCorpusToCstTest
{
    private static Cst.Line EmptyCstLine() => new([], comment: null);

    [Fact]
    public void Empty()
    {
        Assert.Equal(new Cst(), ParseCorpusToCst(""));
        Assert.Equal(new Cst([EmptyCstLine()]), ParseCorpusToCst("\n"));
    }

    [Fact]
    public void Basic()
    {
        const string kInput = "# Test corpus\nA\n\nB # hey\n\nC\n";
        var expected = new Cst(
        [
            new Cst.Line([], new Cst.Comment("", " Test corpus")),
            new Cst.Line([new Cst.TokenUnannotated("A")], comment: null),
            EmptyCstLine(),
            new Cst.Line([new Cst.TokenUnannotated("B")], new Cst.Comment(" ", " hey")),
            EmptyCstLine(),
            new Cst.Line([new Cst.TokenUnannotated("C")], comment: null),
        ]);
        Assert.Equal(expected, ParseCorpusToCst(kInput));
    }
}
