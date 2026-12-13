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

// Tests of the C# port of google::protobuf::TextFormat (parser and printer).
// Expected outputs are those of C++ TextFormat. The messages come from
// descriptor.proto (proto2: explicit presence, closed enums, required fields)
// and the well-known types (proto3: implicit presence, open enums, maps,
// oneofs, Any).

using System.Text;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using Mecari.Deps.Abseil;
using Subako.Nlp.Textproto;
using FileOptions = Google.Protobuf.Reflection.FileOptions;
using Type = Google.Protobuf.Reflection.FieldDescriptorProto.Types.Type;

namespace Subako.Nlp.Tests.Textproto;

public class TextFormatPrinterTest
{
    private static string Print(IMessage message) => TextFormat.PrintToString(message);

    [Fact]
    public void ScalarTypesInFieldNumberOrder()
    {
        var message = new UninterpretedOption
        {
            StringValue = ByteString.CopyFrom(1, 255, (byte)'\'', (byte)'"', (byte)'\\', (byte)'\n', (byte)'a'),
            DoubleValue = 0.1,
            NegativeIntValue = long.MinValue,
            PositiveIntValue = ulong.MaxValue,
            IdentifierValue = "abc",
        };
        Assert.Equal(
            "identifier_value: \"abc\"\n" +
            "positive_int_value: 18446744073709551615\n" +
            "negative_int_value: -9223372036854775808\n" +
            "double_value: 0.1\n" +
            "string_value: \"\\001\\377\\'\\\"\\\\\\na\"\n",
            Print(message));
    }

    [Fact]
    public void ExplicitPresenceDefaultsArePrinted()
    {
        var message = new FieldDescriptorProto { Name = "", Number = 0 };
        Assert.Equal("name: \"\"\nnumber: 0\n", Print(message));
    }

    [Fact]
    public void ImplicitPresenceDefaultsAreNotPrinted()
    {
        Assert.Equal("", Print(new Int32Value { Value = 0 }));
        Assert.Equal("value: 3\n", Print(new Int32Value { Value = 3 }));
        // Negative zero is non-default in C++ (bitwise comparison).
        Assert.Equal("value: -0\n", Print(new FloatValue { Value = -0.0f }));
        Assert.Equal("value: -0\n", Print(new DoubleValue { Value = -0.0 }));
    }

    [Theory]
    [InlineData(0.1f, "0.1")]
    [InlineData(1.5f, "1.5")]
    [InlineData(100000f, "100000")]
    [InlineData(1000000f, "1e+06")]
    [InlineData(1e20f, "1e+20")]
    [InlineData(0.0001f, "0.0001")]
    [InlineData(0.00001f, "1e-05")]
    [InlineData(3.4028235e38f, "3.40282347e+38")]
    [InlineData(1.001953125f, "1.00195312")]  // Exact tie: round half to even.
    [InlineData(0.3f, "0.3")]
    [InlineData(16777217f, "16777216")]
    [InlineData(1.4e-45f, "1.40129846e-45")]  // Subnormal: strtof() reports ERANGE.
    [InlineData(-2.5f, "-2.5")]
    [InlineData(float.PositiveInfinity, "inf")]
    [InlineData(float.NegativeInfinity, "-inf")]
    [InlineData(float.NaN, "nan")]
    public void FloatFormatting(float value, string expected)
    {
        Assert.Equal($"value: {expected}\n", Print(new FloatValue { Value = value }));
    }

    [Theory]
    [InlineData(0.1, "0.1")]
    [InlineData(1.0 / 3, "0.33333333333333331")]
    [InlineData(2.0 / 3, "0.66666666666666663")]
    [InlineData(1e100, "1e+100")]
    [InlineData(1e15, "1e+15")]
    [InlineData(123456789012345.0, "123456789012345")]
    [InlineData(1e16, "1e+16")]
    [InlineData(123456789012345680.0, "1.2345678901234568e+17")]
    [InlineData(1.00000762939453125, "1.0000076293945312")]  // Exact tie: round half to even.
    [InlineData(5e-324, "4.94065645841247e-324")]
    [InlineData(double.MaxValue, "1.7976931348623157e+308")]
    [InlineData(0.000123, "0.000123")]
    [InlineData(-1.5, "-1.5")]
    [InlineData(double.PositiveInfinity, "inf")]
    [InlineData(double.NegativeInfinity, "-inf")]
    [InlineData(double.NaN, "nan")]
    public void DoubleFormatting(double value, string expected)
    {
        Assert.Equal($"value: {expected}\n", Print(new DoubleValue { Value = value }));
    }

    [Fact]
    public void StringEscaping()
    {
        var message = new StringValue { Value = "日本語\t\u0001" };
        Assert.Equal("value: \"\\346\\227\\245\\346\\234\\254\\350\\252\\236\\t\\001\"\n", Print(message));
        Assert.Equal("value: \"日本語\\t\\001\"\n", TextFormat.PrintToUtf8String(message));

        // Bytes are always octal-escaped.
        var bytes = new BytesValue { Value = ByteString.CopyFromUtf8("日") };
        Assert.Equal("value: \"\\346\\227\\245\"\n", TextFormat.PrintToUtf8String(bytes));
    }

    [Fact]
    public void NestedMessagesAndEnums()
    {
        var message = new FileDescriptorProto
        {
            Name = "a.proto",
            MessageType =
            {
                new DescriptorProto
                {
                    Name = "M",
                    Field =
                    {
                        new FieldDescriptorProto
                        {
                            Name = "f",
                            Number = 1,
                            Label = FieldDescriptorProto.Types.Label.Optional,
                            Type = Type.Int32,
                        },
                        new FieldDescriptorProto { Name = "g", Type = (Type)100 },
                    },
                },
            },
            Options = new FileOptions(),
        };
        const string expected = """
                                name: "a.proto"
                                message_type {
                                  name: "M"
                                  field {
                                    name: "f"
                                    number: 1
                                    label: LABEL_OPTIONAL
                                    type: TYPE_INT32
                                  }
                                  field {
                                    name: "g"
                                    type: 100
                                  }
                                }
                                options {
                                }

                                """;
        Assert.Equal(expected.ReplaceLineEndings("\n"), Print(message));

        var printer = new TextFormatPrinter { SingleLineMode = true };
        Assert.Equal(
            "name: \"a.proto\" message_type { name: \"M\" field { name: \"f\" number: 1 label: LABEL_OPTIONAL " +
            "type: TYPE_INT32 } field { name: \"g\" type: 100 } } options { } ",
            printer.PrintToString(message));
        Assert.Equal(
            "name: \"a.proto\" message_type { name: \"M\" field { name: \"f\" number: 1 label: LABEL_OPTIONAL " +
            "type: TYPE_INT32 } field { name: \"g\" type: 100 } } options { }",
            TextFormat.ShortDebugString(message));
    }

    [Fact]
    public void InitialIndentLevel()
    {
        var message = new DescriptorProto { Name = "M", Options = new MessageOptions { Deprecated = true } };
        var printer = new TextFormatPrinter { InitialIndentLevel = 1 };
        Assert.Equal("  name: \"M\"\n  options {\n    deprecated: true\n  }\n", printer.PrintToString(message));
    }

    [Fact]
    public void MapFieldsAreSortedByKey()
    {
        var message = new Struct
        {
            Fields =
            {
                ["b"] = Value.ForNumber(1),
                ["a"] = Value.ForString("x"),
                ["é"] = Value.ForBool(false),
                ["z"] = Value.ForNull(),
            },
        };
        const string expected = """
                                fields {
                                  key: "a"
                                  value {
                                    string_value: "x"
                                  }
                                }
                                fields {
                                  key: "b"
                                  value {
                                    number_value: 1
                                  }
                                }
                                fields {
                                  key: "z"
                                  value {
                                    null_value: NULL_VALUE
                                  }
                                }
                                fields {
                                  key: "\303\251"
                                  value {
                                    bool_value: false
                                  }
                                }

                                """;
        Assert.Equal(expected.ReplaceLineEndings("\n"), Print(message));
    }

    [Fact]
    public void Any()
    {
        var message = Google.Protobuf.WellKnownTypes.Any.Pack(new Int32Value { Value = 5 });
        Assert.Equal("type_url: \"type.googleapis.com/google.protobuf.Int32Value\"\nvalue: \"\\010\\005\"\n",
            Print(message));
        var printer = new TextFormatPrinter { ExpandAny = true };
        Assert.Equal("[type.googleapis.com/google.protobuf.Int32Value] {\n  value: 5\n}\n",
            printer.PrintToString(message));
        Assert.Equal("[type.googleapis.com/google.protobuf.Int32Value] {\n  value: 5\n}\n",
            TextFormat.DebugString(message));
    }

    [Fact]
    public void ShortRepeatedPrimitives()
    {
        var message = new SourceCodeInfo.Types.Location { Path = { 1, 2, 3 }, LeadingDetachedComments = { "a", "b" } };
        var printer = new TextFormatPrinter { UseShortRepeatedPrimitives = true };
        Assert.Equal("path: [1, 2, 3]\nleading_detached_comments: \"a\"\nleading_detached_comments: \"b\"\n",
            printer.PrintToString(message));
        Assert.Equal("path: 1\npath: 2\npath: 3\nleading_detached_comments: \"a\"\nleading_detached_comments: \"b\"\n",
            Print(message));
    }

    [Fact]
    public void UseFieldNumber()
    {
        var message = new FieldDescriptorProto { Name = "f", Number = 3 };
        var printer = new TextFormatPrinter { UseFieldNumber = true };
        Assert.Equal("1: \"f\"\n3: 3\n", printer.PrintToString(message));
    }

    [Fact]
    public void TruncateStringField()
    {
        var message = new FieldDescriptorProto { Name = "abcdef" };
        var printer = new TextFormatPrinter { TruncateStringFieldLongerThan = 3 };
        Assert.Equal("name: \"abc...<truncated>...\"\n", printer.PrintToString(message));
    }

    [Fact]
    public void PrintFieldValueToString()
    {
        var message = new SourceCodeInfo.Types.Location { Path = { 7, 8 } };
        var printer = new TextFormatPrinter();
        Assert.Equal("8", printer.PrintFieldValueToString(
            message, SourceCodeInfo.Types.Location.Descriptor.FindFieldByName("path"), 1));
    }

    [Fact]
    public void CustomFieldValuePrinter()
    {
        var printer = new TextFormatPrinter();
        Assert.True(printer.RegisterFieldValuePrinter(
            FieldDescriptorProto.Descriptor.FindFieldByName("number"), new HexPrinter()));
        Assert.Equal("name: \"f\"\nnumber: 0xff\n",
            printer.PrintToString(new FieldDescriptorProto { Name = "f", Number = 255 }));
    }

    private sealed class HexPrinter : FastFieldValuePrinter
    {
        public override void PrintInt32(int val, BaseTextGenerator generator) =>
            generator.PrintString("0x" + val.ToString("x", System.Globalization.CultureInfo.InvariantCulture));
    }
}

public class TextFormatParserTest
{
    private static T Parse<T>(string text)
        where T : IMessage, new() => TextprotoParse.ParseProtoTextFormat<T>(text);

    private static string ParseError<T>(string text, TextFormatParser? parser = null)
        where T : IMessage, new()
    {
        parser ??= new TextFormatParser();
        var collector = new Collector();
        parser.RecordErrorsTo(collector);
        Assert.False(parser.Parse(text, new T()));
        return collector.Text.ToString();
    }

    private sealed class Collector : ITextFormatErrorCollector
    {
        public StringBuilder Text { get; } = new();

        public void RecordError(int line, int column, string message) =>
            Text.Append($"{line}:{column}: {message}\n");

        public void RecordWarning(int line, int column, string message) =>
            Text.Append($"{line}:{column}: warning: {message}\n");
    }

    [Fact]
    public void ScalarTypes()
    {
        var message = Parse<UninterpretedOption>("""
                                                 identifier_value: "abc"
                                                 positive_int_value: 18446744073709551615
                                                 negative_int_value: -9223372036854775808
                                                 double_value: -1.5e3
                                                 string_value: "\x41\101é\U0001F600😀\n" 'b' "c"
                                                 aggregate_value: 'it''s'
                                                 """);
        Assert.Equal("abc", message.IdentifierValue);
        Assert.Equal(ulong.MaxValue, message.PositiveIntValue);
        Assert.Equal(long.MinValue, message.NegativeIntValue);
        Assert.Equal(-1500.0, message.DoubleValue);
        Assert.Equal("AAé😀😀\nbc", message.StringValue.ToStringUtf8());
        Assert.Equal("its", message.AggregateValue);
    }

    [Fact]
    public void IntegerFormats()
    {
        Assert.Equal(16, Parse<FieldDescriptorProto>("number: 0x10").Number);
        Assert.Equal(16, Parse<FieldDescriptorProto>("number: 0X10").Number);
        Assert.Equal(8, Parse<FieldDescriptorProto>("number: 010").Number);
        Assert.Equal(-5, Parse<FieldDescriptorProto>("number: -5").Number);
        Assert.Equal(-5, Parse<FieldDescriptorProto>("number: - 5").Number);
        Assert.Equal(int.MinValue, Parse<FieldDescriptorProto>("number: -2147483648").Number);
        Assert.Equal(int.MaxValue, Parse<FieldDescriptorProto>("number: 2147483647").Number);
        Assert.Equal(0, Parse<FieldDescriptorProto>("number: 0").Number);
        Assert.Equal(-1L, Parse<UninterpretedOption>("negative_int_value: -0x1").NegativeIntValue);
        Assert.Equal(uint.MaxValue, Parse<UInt32Value>("value: 4294967295").Value);
    }

    [Fact]
    public void IntegerErrors()
    {
        Assert.Equal("0:8: Integer out of range (2147483648)\n",
            ParseError<FieldDescriptorProto>("number: 2147483648"));
        Assert.Equal("0:9: Integer out of range (2147483649)\n",
            ParseError<FieldDescriptorProto>("number: -2147483649"));
        Assert.Equal("0:7: Integer out of range (4294967296)\n", ParseError<UInt32Value>("value: 4294967296"));
        Assert.Equal("0:7: Expected integer, got: -\n", ParseError<UInt32Value>("value: -1"));
        Assert.Equal("0:8: Expected integer, got: 1.5\n", ParseError<FieldDescriptorProto>("number: 1.5"));
        Assert.Equal(
            "0:9: Numbers starting with leading zero must be in octal.\n0:8: Integer out of range (09)\n",
            ParseError<FieldDescriptorProto>("number: 09"));
        Assert.Equal("0:7: Integer out of range (18446744073709551616)\n",
            ParseError<UInt64Value>("value: 18446744073709551616"));
    }

    [Fact]
    public void FloatFormats()
    {
        Assert.Equal(float.PositiveInfinity, Parse<FloatValue>("value: inf").Value);
        Assert.Equal(float.PositiveInfinity, Parse<FloatValue>("value: Infinity").Value);
        Assert.Equal(float.NegativeInfinity, Parse<FloatValue>("value: -inf").Value);
        Assert.True(float.IsNaN(Parse<FloatValue>("value: nan").Value));
        Assert.True(float.IsNaN(Parse<FloatValue>("value: NaN").Value));
        Assert.Equal(1e5f, Parse<FloatValue>("value: 1e5").Value);
        Assert.Equal(1.5f, Parse<FloatValue>("value: 1.5f").Value);
        Assert.Equal(1.5f, Parse<FloatValue>("value: 1.5F").Value);
        Assert.Equal(2f, Parse<FloatValue>("value: 2f").Value);
        Assert.Equal(0.5f, Parse<FloatValue>("value: .5").Value);
        Assert.Equal(1f, Parse<FloatValue>("value: 1.").Value);
        Assert.Equal(5f, Parse<FloatValue>("value: 5").Value);
        Assert.Equal(-0.25f, Parse<FloatValue>("value: -0.25").Value);
        Assert.Equal((float)0.1, Parse<FloatValue>("value: 0.1").Value);
        // Values beyond the float range become infinity (SafeDoubleToFloat).
        Assert.Equal(float.PositiveInfinity, Parse<FloatValue>("value: 1e39").Value);
        Assert.Equal(float.NegativeInfinity, Parse<FloatValue>("value: -1e39").Value);
        // FLT_MAX is printed as 3.40282347e+38, which is above FLT_MAX as a
        // double, so C++ (and this port) parses it as infinity.
        Assert.Equal(float.PositiveInfinity, Parse<FloatValue>("value: 3.40282347e+38").Value);
        Assert.Equal(0.1, Parse<DoubleValue>("value: 0.1").Value);
        Assert.Equal(1e300, Parse<DoubleValue>("value: 1e300").Value);
        Assert.Equal(1.8446744073709552E+19, Parse<DoubleValue>("value: 18446744073709551616").Value);
        Assert.Equal("0:7: Expect a decimal number, got: 0x10\n", ParseError<DoubleValue>("value: 0x10"));
        Assert.Equal("0:7: Expected double, got: foo\n", ParseError<DoubleValue>("value: foo"));
    }

    [Fact]
    public void Bools()
    {
        foreach (string t in new[] { "true", "True", "t", "1" })
        {
            Assert.True(Parse<BoolValue>("value: " + t).Value);
        }
        foreach (string f in new[] { "false", "False", "f", "0" })
        {
            Assert.False(Parse<BoolValue>("value: " + f).Value);
        }
        Assert.Equal("0:10: Invalid value for boolean field \"value\". Value: \"yes\".\n",
            ParseError<BoolValue>("value: yes"));
        Assert.Equal("0:7: Integer out of range (2)\n", ParseError<BoolValue>("value: 2"));
    }

    [Fact]
    public void Enums()
    {
        Assert.Equal(Type.String, Parse<FieldDescriptorProto>("type: TYPE_STRING").Type);
        Assert.Equal(Type.String, Parse<FieldDescriptorProto>("type: 9").Type);
        Assert.Equal("0:9: Unknown enumeration value of \"FOO\" for field \"type\".\n",
            ParseError<FieldDescriptorProto>("type: FOO"));
        // descriptor.proto is proto2: closed enum.
        Assert.Equal("0:9: Unknown enumeration value of \"100\" for field \"type\".\n",
            ParseError<FieldDescriptorProto>("type: 100"));
        // Open enum (proto3): unknown numbers are accepted.
        Assert.Equal(Field.Types.Kind.TypeString, Parse<Field>("kind: TYPE_STRING").Kind);
        Assert.Equal(100, (int)Parse<Field>("kind: 100").Kind);
        Assert.Equal(-1, (int)Parse<Field>("kind: -1").Kind);
        Assert.Equal("0:6: Expected integer or identifier, got: \"x\"\n", ParseError<Field>("kind: \"x\""));

        var parser = new TextFormatParser { AllowUnknownEnum = true };
        var message = new FieldDescriptorProto();
        Assert.True(parser.Parse("type: FOO name: \"x\"", message));
        Assert.False(message.HasType);
        Assert.Equal("x", message.Name);
    }

    [Fact]
    public void NestedMessagesRepeatedFieldsAndSeparators()
    {
        var message = Parse<FileDescriptorProto>("""
                                                 # A comment.
                                                 name: "a.proto"  # Trailing comment.
                                                 message_type {
                                                   name: "M";
                                                   field: { name: "f" number: 1 },
                                                   field < name: "g" number: 2 >
                                                   field [{ name: "h" }, < name: "i" >]
                                                   field []
                                                 }
                                                 dependency: ["x", "y"]
                                                 dependency: "z"
                                                 public_dependency: [1, 2]
                                                 """);
        Assert.Equal("a.proto", message.Name);
        Assert.Equal(["x", "y", "z"], message.Dependency);
        Assert.Equal([1, 2], message.PublicDependency);
        DescriptorProto m = Assert.Single(message.MessageType);
        Assert.Equal("M", m.Name);
        Assert.Equal(["f", "g", "h", "i"], m.Field.Select(f => f.Name));
        Assert.Equal(2, m.Field[1].Number);
    }

    [Fact]
    public void SingularOverwrites()
    {
        Assert.Equal(2, Parse<FieldDescriptorProto>("number: 1 number: 2").Number);
        Assert.Equal("a", Parse<DescriptorProto>("options { deprecated: true } options { map_entry: true } name: 'a'").Name);
        var merged = Parse<DescriptorProto>("options { deprecated: true } options { map_entry: true }");
        Assert.True(merged.Options.Deprecated);
        Assert.True(merged.Options.MapEntry);

        var parser = new TextFormatParser { SingularOverwritePolicy = SingularOverwritePolicy.ForbidSingularOverwrites };
        Assert.Equal("0:16: Non-repeated field \"number\" is specified multiple times.\n",
            ParseError<FieldDescriptorProto>("number: 1 number: 2", parser));
    }

    [Fact]
    public void Oneofs()
    {
        Value value = Parse<Value>("number_value: 1 string_value: 'x'");
        Assert.Equal(Value.KindOneofCase.StringValue, value.KindCase);
        var parser = new TextFormatParser { SingularOverwritePolicy = SingularOverwritePolicy.ForbidSingularOverwrites };
        Assert.Equal(
            "0:28: Field \"string_value\" is specified along with field \"number_value\", another member of oneof \"kind\".\n",
            ParseError<Value>("number_value: 1 string_value: 'x'", parser));
    }

    [Fact]
    public void Maps()
    {
        var message = Parse<Struct>("""
                                    fields { key: "a" value { number_value: 1 } }
                                    fields [{ key: "b" value: { string_value: "x" } }, { key: "c" }]
                                    fields { value { bool_value: true } }
                                    fields { key: "a" value { number_value: 2 } }
                                    """);
        Assert.Equal(4, message.Fields.Count);
        Assert.Equal(2, message.Fields["a"].NumberValue);
        Assert.Equal("x", message.Fields["b"].StringValue);
        Assert.Equal(new Value(), message.Fields["c"]);
        Assert.True(message.Fields[""].BoolValue);
    }

    [Fact]
    public void AnyExpandedSyntax()
    {
        var any = Parse<Google.Protobuf.WellKnownTypes.Any>(
            "[type.googleapis.com/google.protobuf.Int32Value] { value: 5 }");
        Assert.Equal("type.googleapis.com/google.protobuf.Int32Value", any.TypeUrl);
        Assert.Equal(5, any.Unpack<Int32Value>().Value);

        var printer = new TextFormatPrinter { ExpandAny = true };
        string text = printer.PrintToString(any);
        Assert.Equal(any, Parse<Google.Protobuf.WellKnownTypes.Any>(text));

        // Unexpanded form.
        Assert.Equal(any, Parse<Google.Protobuf.WellKnownTypes.Any>(TextFormat.PrintToString(any)));

        Assert.Equal(
            "0:30: Could not find type \"type.googleapis.com/foo.Bar\" stored in google.protobuf.Any.\n",
            ParseError<Google.Protobuf.WellKnownTypes.Any>("[type.googleapis.com/foo.Bar] {}"));
    }

    [Fact]
    public void UnknownFields()
    {
        Assert.Equal("1:2: Message type \"google.protobuf.FieldDescriptorProto\" has no field named \"foo\".\n",
            ParseError<FieldDescriptorProto>("name: 'x'\n  foo: 1"));
        Assert.Equal(
            "0:0: Extension \"foo.bar\" is not defined or is not an extension of \"google.protobuf.FieldDescriptorProto\".\n",
            ParseError<FieldDescriptorProto>("[foo.bar]: 1"));

        var parser = new TextFormatParser { AllowUnknownField = true };
        var message = new FieldDescriptorProto();
        Assert.True(parser.Parse("foo: 1 bar { x: -inf y: [1, 'a'] z <> } baz: 'a' 'b' name: 'n'", message));
        Assert.Equal("n", message.Name);
    }

    [Fact]
    public void FieldNumbers()
    {
        var parser = new TextFormatParser { AllowFieldNumber = true };
        var message = new FieldDescriptorProto();
        Assert.True(parser.Parse("1: 'x' 3: 7", message));
        Assert.Equal("x", message.Name);
        Assert.Equal(7, message.Number);
    }

    [Fact]
    public void SyntaxErrors()
    {
        Assert.Equal("0:10: Expected identifier, got: \n", ParseError<DescriptorProto>("options { "));
        Assert.Equal("0:0: Expected identifier, got: }\n", ParseError<DescriptorProto>("}"));
        Assert.Equal("0:5: Expected \":\", found \"1\".\n", ParseError<FieldDescriptorProto>("name 1"));
        Assert.Equal("0:6: Expected string, got: 1\n", ParseError<FieldDescriptorProto>("name: 1"));
        Assert.Equal("0:10: Unexpected end of string.\n", ParseError<FieldDescriptorProto>("name: \"abc"));
        Assert.Equal("0:7: Multiline strings are not allowed. Did you miss a \"?.\n1:1: Unexpected end of string.\n",
            ParseError<FieldDescriptorProto>("name: \"\n\""));
        Assert.Equal("0:8: Invalid escape sequence in string literal.\n",
            ParseError<FieldDescriptorProto>("name: '\\q'"));
        Assert.Equal("0:9: Expected hex digits for escape sequence.\n",
            ParseError<FieldDescriptorProto>("name: '\\xg'"));
        Assert.Equal("0:10: \"0x\" must be followed by hex digits.\n", ParseError<FieldDescriptorProto>("number: 0x"));
        Assert.Equal("0:0: Interpreting non ascii codepoint 230.\n0:0: Expected identifier, got: \uFFFD\n",
            ParseError<FieldDescriptorProto>("日"));
        Assert.Equal("0:0: Invalid control characters encountered in text.\n",
            ParseError<FieldDescriptorProto>("\u0001 "));
    }

    [Fact]
    public void MissingRequiredFields()
    {
        Assert.Equal("-1:0: Message missing required fields: name[0].is_extension\n",
            ParseError<UninterpretedOption>("name { name_part: 'x' }"));
        var e = Assert.Throws<StatusException>(() =>
            TextprotoParse.ParseProtoTextFormat("name { name_part: 'x' }", new UninterpretedOption()));
        Assert.Equal(
            "Error parsing google.protobuf.UninterpretedOption: -1(0): Message missing required fields: name[0].is_extension\n",
            e.Message);
        var parser = new TextFormatParser { AllowPartialMessage = true };
        Assert.True(parser.Parse("name { name_part: 'x' }", new UninterpretedOption()));
    }

    [Fact]
    public void ParseClearsAndMergeDoesNot()
    {
        var message = new FieldDescriptorProto { Name = "x", Number = 3 };
        Assert.True(new TextFormatParser().Merge("number: 4", message));
        Assert.Equal("x", message.Name);
        Assert.Equal(4, message.Number);
        Assert.True(new TextFormatParser().Parse("number: 5", message));
        Assert.False(message.HasName);
        Assert.Equal(5, message.Number);
    }

    [Fact]
    public void DeprecatedFieldWarningDoesNotFail()
    {
        // FileOptions.java_generate_equals_and_hash is deprecated.
        var parser = new TextFormatParser();
        var collector = new Collector();
        parser.RecordErrorsTo(collector);
        var message = new FileOptions();
        Assert.True(parser.Parse("java_generate_equals_and_hash: true", message));
        Assert.Equal("0:35: warning: text format contains deprecated field \"java_generate_equals_and_hash\"\n",
            collector.Text.ToString());
    }

    [Fact]
    public void RoundTrip()
    {
        FileDescriptorProto proto = FileDescriptorProto.Descriptor.File.ToProto();
        string text = TextFormat.PrintToString(proto);
        Assert.Equal(proto, Parse<FileDescriptorProto>(text));
        string utf8 = TextFormat.PrintToUtf8String(proto);
        Assert.Equal(proto, Parse<FileDescriptorProto>(utf8));
        var singleLine = new TextFormatPrinter { SingleLineMode = true }.PrintToString(proto);
        Assert.Equal(proto, Parse<FileDescriptorProto>(singleLine));
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(1.001953125f)]
    [InlineData(3.4028233e38f)]
    [InlineData(1.4e-45f)]
    [InlineData(1.17549435e-38f)]
    [InlineData(123456.789f)]
    public void FloatRoundTrip(float value)
    {
        var message = new FloatValue { Value = value };
        Assert.Equal(value, Parse<FloatValue>(TextFormat.PrintToString(message)).Value);
    }

    [Fact]
    public void ParseFieldValueFromString()
    {
        var message = new FieldDescriptorProto();
        Assert.True(new TextFormatParser().ParseFieldValueFromString(
            "42", FieldDescriptorProto.Descriptor.FindFieldByName("number"), message));
        Assert.Equal(42, message.Number);
    }
}
