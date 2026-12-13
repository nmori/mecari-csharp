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


// C# port of subako_nlp/text_matchers/text_matchers_emoji_test.cc.

using System.Text;
using Subako.Nlp.TextMatchers;
using Subako.Nlp.Unicode;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Subako.Nlp.Tests.TextMatchers;

public class TextMatchersEmoji
{
    // C++ MATCHER_P(FullyMatches, input, "").
    private static void AssertFullyMatches<TM>(TM matcher, string input) where TM : ITextMatcher
    {
        var text = new UnicodeString();
        text.Set(Encoding.UTF8.GetBytes(input));
        var matchResult = MatchFrom(text, 0, matcher);
        Assert.True(matchResult.Ok, "does not match");
        Assert.True(matchResult.NextPos == text.Size,
                    $"does not match fully ({matchResult.NextPos} vs {text.Size}");
    }

    [Fact]
    public void TagSequence()
    {
        AssertFullyMatches(MultiCodePointEmoji,
                           "\U0001F3F4\U000E0067\U000E0062\U000E0065\U000E006E\U000E0067\U000E007F");
    }

    [Fact]
    public void WithModifier()
    {
        AssertFullyMatches(MultiCodePointEmoji, "\U0001F471\U0001F3FB");
    }

    [Fact]
    public void Zwj()
    {
        AssertFullyMatches(MultiCodePointEmoji, "\U0001F471\U0001F3FB‍♀️");
    }
}
