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


// C# port of mecari/mcorpus/cst_print_test.cc.

using Mecari.Mcorpus;

namespace Mecari.Tests.Mcorpus;

public class TokenUnannotatedTest
{
    [Fact]
    public void Print()
    {
        Assert.Equal(@"abc 箸 \[\]\{\}\(\)\<\>\#\\", new Cst.TokenUnannotated(@"abc 箸 []{}()<>#\").ToString());
    }
}

public class TokenWithPronTest
{
    [Fact]
    public void Print_ImplicitSpan()
    {
        Assert.Equal("箸{はし}", new Cst.TokenWithPron("箸", "はし", ExplicitSpan: false).ToString());
    }

    [Fact]
    public void Print_ExplicitSpan()
    {
        Assert.Equal("[箸]{はし}", new Cst.TokenWithPron("箸", "はし", ExplicitSpan: true).ToString());
    }
}

public class TokenWithPronAndAccentTest
{
    [Fact]
    public void Print_ImplicitSpan()
    {
        Assert.Equal("箸(^は!し)", new Cst.TokenWithPronAndAccent("箸", "^は!し", ExplicitSpan: false).ToString());
    }

    [Fact]
    public void Print_ExplicitSpan()
    {
        Assert.Equal("[箸](^は!し)", new Cst.TokenWithPronAndAccent("箸", "^は!し", ExplicitSpan: true).ToString());
    }
}

public class TokenTest
{
    [Fact]
    public void Print()
    {
        Cst.Token token = new Cst.TokenWithPronAndAccent("箸", "^は!し", ExplicitSpan: true);
        Assert.Equal("[箸](^は!し)", token.ToString());
    }
}

public class CommentTest
{
    [Fact]
    public void Print()
    {
        Assert.Equal("  # hello", new Cst.Comment("  ", " hello").ToString());
    }
}

public class LineTest
{
    [Fact]
    public void Print_HasNoComment()
    {
        var line = new Cst.Line([new Cst.TokenUnannotated("割り")], comment: null);
        Assert.Equal("割り\n", line.ToString());
    }

    [Fact]
    public void Print_HasAll()
    {
        var line = new Cst.Line(
            [
                new Cst.TokenUnannotated("割り"),
                new Cst.TokenWithPron("箸", "ばし", ExplicitSpan: true),
                new Cst.TokenWithPronAndAccent("だよう", "だよ!ー", ExplicitSpan: true),
            ],
            new Cst.Comment("  ", " test"));
        Assert.Equal("割り[箸]{ばし}[だよう](だよ!ー)  # test\n", line.ToString());
    }
}

public class CstTest
{
    [Fact]
    public void Print_Empty() => Assert.Equal("\n", new Cst().ToString());

    [Fact]
    public void Print_OneLine()
    {
        var cst = new Cst([new Cst.Line([new Cst.TokenUnannotated("割り")], comment: null)]);
        Assert.Equal("割り\n", cst.ToString());
    }

    [Fact]
    public void Print_TwoLines()
    {
        var cst = new Cst(
        [
            new Cst.Line([new Cst.TokenUnannotated("A")], comment: null),
            new Cst.Line([new Cst.TokenUnannotated("B")], comment: null),
        ]);
        Assert.Equal("A\nB\n", cst.ToString());
    }
}
