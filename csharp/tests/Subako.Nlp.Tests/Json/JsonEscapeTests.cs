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

// C# port of subako_nlp/json/json_escape_test.cc.

using static Subako.Nlp.Json.JsonEscaping;

namespace Subako.Nlp.Tests.Json;

public class JsonEscapeTest
{
    [Fact]
    public void PlainAsciiAndEmpty()
    {
        Assert.Equal("", JsonEscape(""));
        Assert.Equal("hello world 123", JsonEscape("hello world 123"));
    }

    [Fact]
    public void SpecialCharacters()
    {
        Assert.Equal("a\\\"b\\\\c\\nd\\re\\tf", JsonEscape("a\"b\\c\nd\re\tf"));
    }

    [Fact]
    public void SingleQuotesAndSlashesUnescaped()
    {
        Assert.Equal("it's a/b", JsonEscape("it's a/b"));
    }

    [Fact]
    public void ControlCharactersAndDel()
    {
        Assert.Equal("\\u0000\\u0001\\u001f\\u007f"u8.ToArray(), JsonEscape("\x00\x01\x1f\x7f"u8));
        // Control character followed by hex digits should not escape the hex
        // digits.
        Assert.Equal("\\u0001abcdef09AF", JsonEscape("\u0001abcdef09AF"));
        // \b and \f are control characters < 0x20, escaped as \u0008 and \u000c.
        Assert.Equal("\\u0008\\u000c", JsonEscape("\b\f"));
    }

    [Fact]
    public void Utf8Preserved()
    {
        Assert.Equal("日本語 & 😊", JsonEscape("日本語 & 😊"));
        Assert.Equal("日本語"u8.ToArray(), JsonEscape("日本語"u8));
    }
}
