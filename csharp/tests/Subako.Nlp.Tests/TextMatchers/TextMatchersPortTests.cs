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


// C#-specific tests (no C++ counterpart): boxed matchers, formatting and
// allocation-free matching.

using Mecari.Deps.Icu;
using Subako.Nlp.TextMatchers;
using Subako.Nlp.Unicode;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Subako.Nlp.Tests.TextMatchers;

public class TextMatchersPortTest
{
    private static readonly ITextMatcher s_boxedSegment = Seq(Eq('1'), IsAsciiDigit, Opt(IsAsciiDigit));

    private static readonly UnicodeString s_text = UnicodeString.FromUTF8("123.45 abc");

    [Fact]
    public void BoxedMatcherComposes()
    {
        Assert.Equal(3, MatchFrom(s_text, 0, s_boxedSegment).Pos);
        Assert.Equal(4, MatchFrom(s_text, 0, Seq(s_boxedSegment, Eq('.'))).Pos);
        Assert.Equal(0, MatchBefore(s_text, 3, s_boxedSegment).Pos);
    }

    [Fact]
    public void ToStringFormat()
    {
        Assert.Equal("Seq(Eq(U'\\x61'), Opt(Eq(\"b\\n\")), IsAnchor())",
                     Seq(Eq('a'), Opt(Eq("b\n")), new IsAnchor()).ToString());
        Assert.Equal("RepeatN(2Eq(U'\\x20'))", RepeatN(2, Eq(' ')).ToString());
    }

    [Fact]
    public void UnicodeMatchers()
    {
        var text = UnicodeString.FromUTF8("カナ漢字abc12");
        Assert.Equal(2, MatchFrom(text, 0, Plus(HasScript(UScriptCode.Katakana))).Pos);
        Assert.Equal(4, MatchFrom(text, 2, Plus(IsInBlock(UBlockCode.CjkUnifiedIdeographs))).Pos);
        Assert.Equal(7, MatchFrom(text, 4, Plus(InclusiveRange('a', 'z'))).Pos);
        Assert.Equal(9, MatchFrom(text, 7, Plus(HasGeneralCategoryMask(UGcMask.N))).Pos);
        Assert.True(EndMatches(text, Seq(IsAsciiXDigit, IsAsciiDigit)));
        Assert.Equal(9, MatchFrom(text, 0, Star(AnyCodePoint)).Pos);
    }

    [Fact]
    public void MatchingDoesNotAllocate()
    {
        var matcher = Seq(Plus(IsAsciiDigit), Opt(Seq(Eq('.'), Plus(IsAsciiDigit))),
                          AnyOf(Eq(" "), new IsAnchor()), Not(Eq('x')));
        // NOTE: Not() of a failed match succeeds at the failure position (C++ semantics).
        Assert.Equal(8, MatchFrom(s_text, 0, matcher).Pos);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = 0;
        for (int i = 0; i < 1000; ++i)
        {
            sum += MatchFrom(s_text, 0, matcher).Pos + MatchBefore(s_text, 6, matcher).Pos;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(8000 + 1000 * MatchBefore(s_text, 6, matcher).Pos, sum);
        Assert.Equal(0, allocated);
    }
}
