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

// C# port of subako_nlp/unicode/strip_test.cc.

using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class StripTest
{
    [Fact]
    public void StripLeading()
    {
        byte[] text = U8("':'abc:?!:");
        Func<int, bool> isQuoteOrColon = c => c == '\'' || c == ':';
        Assert.Equal("abc:?!:", Str(Strip.StripLeading(text, isQuoteOrColon)));
    }

    [Fact]
    public void StripLeadingMultibyte()
    {
        byte[] text = U8("äääöabäöücd");
        Func<int, bool> isAOrOUmlaut = c => c == 'ä' || c == 'ö';
        Assert.Equal("abäöücd", Str(Strip.StripLeading(text, isAOrOUmlaut)));
    }

    [Fact]
    public void StripLeadingEmpty()
    {
        byte[] text = [];
        Func<int, bool> isQuoteOrColon = c => c == '\'' || c == ':';
        Assert.True(Strip.StripLeading(text, isQuoteOrColon).IsEmpty);
    }

    [Fact]
    public void StripLeadingNoMatch()
    {
        byte[] text = U8("abc:?!:");
        Func<int, bool> isQuoteOrColon = c => c == '\'' || c == ':';
        Assert.Equal("abc:?!:", Str(Strip.StripLeading(text, isQuoteOrColon)));
    }

    [Fact]
    public void StripLeadingAllMatch()
    {
        byte[] text = U8("':':':");
        Func<int, bool> isQuoteOrColon = c => c == '\'' || c == ':';
        Assert.True(Strip.StripLeading(text, isQuoteOrColon).IsEmpty);
    }

    [Fact]
    public void StripLeadingWhitespace()
    {
        Assert.Equal("hello world", Str(Strip.StripLeading("  hello world"u8, c => c == ' ')));
    }

    [Fact]
    public void StripTrailing()
    {
        byte[] text = U8("?':'!abc?!");
        Func<int, bool> isQuestionOrExclamation = c => c == '?' || c == '!';
        Assert.Equal("?':'!abc", Str(Strip.StripTrailing(text, isQuestionOrExclamation)));
    }

    [Fact]
    public void StripTrailingMultibyte()
    {
        byte[] text = U8("abäöücdööüüü");
        Func<int, bool> isOOrUUmlaut = c => c == 'ö' || c == 'ü';
        Assert.Equal("abäöücd", Str(Strip.StripTrailing(text, isOOrUUmlaut)));
    }

    [Fact]
    public void StripTrailingEmpty()
    {
        Func<int, bool> isQuestionOrExclamation = c => c == '?' || c == '!';
        Assert.Equal("", Str(Strip.StripTrailing(""u8, isQuestionOrExclamation)));
        Assert.Equal("", Str(Strip.StripTrailing(default, isQuestionOrExclamation)));
        Assert.Equal("", Str(Strip.StripTrailing(Array.Empty<byte>(), isQuestionOrExclamation)));
    }

    [Fact]
    public void StripTrailingNoMatch()
    {
        byte[] text = U8("?':'!abc");
        Func<int, bool> isQuestionOrExclamation = c => c == '?' || c == '!';
        Assert.Equal("?':'!abc", Str(Strip.StripTrailing(text, isQuestionOrExclamation)));
    }

    [Fact]
    public void StripTrailingAllMatch()
    {
        byte[] text = U8("?!?!?!?!");
        Func<int, bool> isQuestionOrExclamation = c => c == '?' || c == '!';
        Assert.True(Strip.StripTrailing(text, isQuestionOrExclamation).IsEmpty);
    }

    [Fact]
    public void StripTrailingWhitespace()
    {
        Assert.Equal("hello world", Str(Strip.StripTrailing("hello world  "u8, c => c == ' ')));
    }

    private static bool IsUmlaut(int c) => c == 'ä' || c == 'ö' || c == 'ü';

    [Fact]
    public void StripLeadingAndTrailing()
    {
        byte[] text = U8("äääöabäöücdööüüü");
        Assert.Equal("abäöücd", Str(Strip.StripLeadingAndTrailing(text, IsUmlaut)));
    }

    [Fact]
    public void StripLeadingAndTrailingAscii()
    {
        byte[] text = U8(":::hello:::");
        Func<int, bool> isColon = c => c == ':';
        Assert.Equal("hello", Str(Strip.StripLeadingAndTrailing(text, isColon)));
    }

    [Fact]
    public void StripLeadingAndTrailingEmpty()
    {
        Func<int, bool> isColon = c => c == ':';
        Assert.Equal("", Str(Strip.StripLeadingAndTrailing(""u8, isColon)));
        Assert.Equal("", Str(Strip.StripLeadingAndTrailing(default, isColon)));
        Assert.Equal("", Str(Strip.StripLeadingAndTrailing(Array.Empty<byte>(), isColon)));
    }

    [Fact]
    public void EmptyStringArgumentDoesNotInvokePredicate()
    {
        int calls = 0;
        Func<int, bool> countCalls = _ =>
        {
            ++calls;
            return true;
        };

        Assert.Equal("", Str(Strip.StripLeading(""u8, countCalls)));
        Assert.Equal("", Str(Strip.StripLeading(default, countCalls)));
        Assert.Equal("", Str(Strip.StripLeading(Array.Empty<byte>(), countCalls)));

        Assert.Equal("", Str(Strip.StripTrailing(""u8, countCalls)));
        Assert.Equal("", Str(Strip.StripTrailing(default, countCalls)));
        Assert.Equal("", Str(Strip.StripTrailing(Array.Empty<byte>(), countCalls)));

        Assert.Equal("", Str(Strip.StripLeadingAndTrailing(""u8, countCalls)));
        Assert.Equal("", Str(Strip.StripLeadingAndTrailing(default, countCalls)));
        Assert.Equal("", Str(Strip.StripLeadingAndTrailing(Array.Empty<byte>(), countCalls)));

        Assert.Equal(0, calls);
    }

    [Fact]
    public void StripLeadingAndTrailingAllMatch()
    {
        byte[] text = U8("äääöööüüü");
        Assert.True(Strip.StripLeadingAndTrailing(text, IsUmlaut).IsEmpty);
    }

    [Fact]
    public void StripLeadingAndTrailingNoMatch()
    {
        byte[] text = U8("hello");
        Func<int, bool> isColon = c => c == ':';
        Assert.Equal("hello", Str(Strip.StripLeadingAndTrailing(text, isColon)));
    }

    [Fact]
    public void StripLeadingAndTrailingWhitespace()
    {
        Assert.Equal("hello world", Str(Strip.StripLeadingAndTrailing("  hello world  "u8, c => c == ' ')));
    }
}
