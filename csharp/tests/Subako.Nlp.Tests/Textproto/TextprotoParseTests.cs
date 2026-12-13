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

// C# port of subako_nlp/textproto/textproto_parse_test.cc.

using Mecari.Deps.Abseil;
using SubakoNlp;
using Subako.Nlp.Textproto;

namespace Subako.Nlp.Tests.Textproto;

public class ParseProtoTextFormatTest
{
    [Fact]
    public void ParsesValidMessageAndReturnsOk()
    {
        var message = new TestExample();
        TextprotoParse.ParseProtoTextFormat("a: 1 b: 2", message);
        Assert.Equal(1, message.A);
        Assert.Equal(2, message.B);
    }

    [Fact]
    public void ReturnsParserErrorsOnFailure()
    {
        var message = new TestExample();
        var e = Assert.Throws<StatusException>(() => TextprotoParse.ParseProtoTextFormat("gibberish", message));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("no field named \"gibberish\".", e.Message);
    }

    [Fact]
    public void ErrorMessageFormat()
    {
        // "Error parsing <type>: <line>(<column>): <message>\n" with 0-based
        // line and column, as in C++.
        var message = new TestExample();
        var e = Assert.Throws<StatusException>(() => TextprotoParse.ParseProtoTextFormat("a: 1\n  gibberish: 2", message));
        Assert.Equal(
            "Error parsing subako_nlp.TestExample: 1(2): Message type \"subako_nlp.TestExample\" has no field named \"gibberish\".\n",
            e.Message);
    }
}
