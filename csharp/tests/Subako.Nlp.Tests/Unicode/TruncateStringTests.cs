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

// C# port of subako_nlp/unicode/truncate_string_test.cc.

using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class TruncateStringTest
{
    private static string Truncate(string input, int maxCodePoints) =>
        Str(TruncateString.TruncateStringWithEllipsis(U8(input), maxCodePoints));

    [Fact]
    public void HandlesEmptyInput()
    {
        Assert.Equal("", Truncate("", 5));
    }

    [Fact]
    public void HandlesZeroOrNegativeLimit()
    {
        Assert.Equal("", Truncate("Hello World", -1));
        Assert.Equal("", Truncate("Hello World", 0));
    }

    [Fact]
    public void HandlesEmptyInputWithZeroOrNegativeLimit()
    {
        Assert.Equal("", Truncate("", -1));
        Assert.Equal("", Truncate("", 0));
    }

    [Fact]
    public void NoTruncationWhenShorterThanLimit()
    {
        Assert.Equal("Hello", Truncate("Hello", 10));
    }

    [Fact]
    public void NoTruncationWhenEqualToLimit()
    {
        Assert.Equal("Hello", Truncate("Hello", 5));
    }

    [Fact]
    public void TruncatesASCIIStringAndAppendsEllipsis()
    {
        // Truncated to 5 code points: 4 characters + 1 code point ellipsis ("…")
        Assert.Equal("Hell…", Truncate("Hello World", 5));
    }

    [Fact]
    public void TruncatesUnicodeStringAndAppendsEllipsis()
    {
        // "🌲🌳🌴🍎🍊🍋" contains 6 code points.
        // Truncated to 4 code points: 3 characters + 1 code point ellipsis ("…")
        Assert.Equal("🌲🌳🌴…", Truncate("🌲🌳🌴🍎🍊🍋", 4));
    }

    [Fact]
    public void TruncatesMixedASCIIAndUnicode()
    {
        // "Hello 🌲🌳🌴" has 9 code points.
        // Truncated to 7 code points: 6 characters ("Hello ") + 1 code point
        // ellipsis ("…")
        Assert.Equal("Hello …", Truncate("Hello 🌲🌳🌴", 7));

        // Truncated to 8 code points: 7 characters ("Hello 🌲") + 1 code point
        // ellipsis ("…")
        Assert.Equal("Hello 🌲…", Truncate("Hello 🌲🌳🌴", 8));
    }

    [Fact]
    public void HandlesLimitOfOne()
    {
        // Truncated to 1 code point: 0 characters + 1 code point ellipsis ("…")
        Assert.Equal("…", Truncate("Hello World", 1));
    }
}
