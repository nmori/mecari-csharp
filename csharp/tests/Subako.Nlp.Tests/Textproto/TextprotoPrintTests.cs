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

// C# port of subako_nlp/textproto/textproto_print_test.cc.

using Google.Protobuf.Reflection;
using SubakoNlp;
using Subako.Nlp.Textproto;

namespace Subako.Nlp.Tests.Textproto;

public class TextprotoPrintTest
{
    private readonly TestMessage _message = new();
    private readonly TextFormatPrinter _printer = new();

    public TextprotoPrintTest()
    {
        TextprotoPrint.RegisterSingleLineFieldValuePrinter(SingleLineExampleField(), _printer);
        TextprotoPrint.RegisterSingleLineFieldValuePrinter(
            TestMessage.Descriptor.FindFieldByNumber(TestMessage.OptionalSingleLineExampleFieldNumber), _printer);

        TextprotoParse.ParseProtoTextFormat("""
                                            single_line_example { a: 1 b: 2 }
                                            single_line_example { a: 3 b: 4 }
                                            example { a: 10 b: 20 }
                                            """,
            _message);
    }

    internal static FieldDescriptor SingleLineExampleField() =>
        TestMessage.Descriptor.FindFieldByNumber(TestMessage.SingleLineExampleFieldNumber);

    [Fact]
    public void MultiLineMode()
    {
        _printer.SingleLineMode = false;
        string result = _printer.PrintToString(_message);
        Assert.Equal("""
                     single_line_example { a: 1 b: 2 }
                     single_line_example { a: 3 b: 4 }
                     example {
                       a: 10
                       b: 20
                     }

                     """.ReplaceLineEndings("\n"), result);
    }

    [Fact]
    public void SingleLineMode()
    {
        _printer.SingleLineMode = true;
        string result = _printer.PrintToString(_message);
        Assert.Equal(
            "single_line_example { a: 1 b: 2 } " +
            "single_line_example { a: 3 b: 4 } " +
            "example { a: 10 b: 20 } ",
            result);
    }

    [Fact]
    public void SingleLineUtf8TextProtoTest()
    {
        Assert.Equal(
            "single_line_example { a: 1 b: 2 } " +
            "single_line_example { a: 3 b: 4 } " +
            "example { a: 10 b: 20 }",
            TextprotoPrint.SingleLineUtf8TextProto(_message));
    }

    [Fact]
    public void Utf8TextProtoTest()
    {
        const string kExpected = """
                                 single_line_example {
                                   a: 1
                                   b: 2
                                 }
                                 single_line_example {
                                   a: 3
                                   b: 4
                                 }
                                 example {
                                   a: 10
                                   b: 20
                                 }

                                 """;
        Assert.Equal(kExpected.ReplaceLineEndings("\n"), TextprotoPrint.Utf8TextProto(_message));
    }

    [Fact]
    public void HandlesEmptyMessages()
    {
        Assert.Equal("", TextprotoPrint.SingleLineUtf8TextProto(new TestMessage()));
    }

    [Fact]
    public void EmptySingleLineSubmessage()
    {
        var message = new TestMessage
        {
            OptionalSingleLineExample = new TestExample(),  // creates empty field
        };
        string result = _printer.PrintToString(message);
        Assert.Equal("optional_single_line_example {}\n", result);
    }
}

public class TextprotoPrintRegistrationTest
{
    [Fact]
    public void ReturnsFalseOnFailure()
    {
        var printer = new TextFormatPrinter();
        Assert.True(TextprotoPrint.RegisterSingleLineFieldValuePrinter(
            TextprotoPrintTest.SingleLineExampleField(), printer));
        Assert.False(TextprotoPrint.RegisterSingleLineFieldValuePrinter(
            TextprotoPrintTest.SingleLineExampleField(), printer));
    }
}

// Additional tests for the other registration helpers (no C++ tests).
public class TextprotoPrintExtraTest
{
    [Fact]
    public void CompactRepeatedFieldValuePrinter()
    {
        var printer = new TextFormatPrinter();
        Assert.True(TextprotoPrint.RegisterCompactRepeatedFieldValuePrinter(
            TestMessage.Descriptor.FindFieldByNumber(TestMessage.ExampleFieldNumber), printer));
        var message = new TestMessage();
        TextprotoParse.ParseProtoTextFormat("example { a: 1 b: 1 } example { a: 2 b: 2 }", message);
        Assert.Equal("example: [{ a: 1 b: 1 }, { a: 2 b: 2 }]\n", printer.PrintToString(message));
    }

    [Fact]
    public void ConstMessagePrinter()
    {
        var printer = new TextFormatPrinter();
        Assert.True(TextprotoPrint.RegisterConstMessagePrinter(TestExample.Descriptor, printer));
        Assert.False(TextprotoPrint.RegisterConstMessagePrinter(TestExample.Descriptor, printer));
        var message = new TestMessage();
        TextprotoParse.ParseProtoTextFormat("example { a: 1 b: 1 }", message);
        Assert.Equal("example {\n  (skipped)\n}\n", printer.PrintToString(message));
        printer.SingleLineMode = true;
        Assert.Equal("example { (skipped) } ", printer.PrintToString(message));
    }

    [Fact]
    public void WriteToOutputStreamUtf8()
    {
        var message = new TestMessage();
        TextprotoParse.ParseProtoTextFormat("example { a: 1 }", message);
        using var stream = new MemoryStream();
        TextprotoPrint.WriteToOutputStreamUtf8(message, stream);
        Assert.Equal("example {\n  a: 1\n}\n", System.Text.Encoding.UTF8.GetString(stream.ToArray()));
    }
}
