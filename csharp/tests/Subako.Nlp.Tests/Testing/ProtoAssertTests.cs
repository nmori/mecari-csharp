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

// Tests for Subako.Nlp.Testing.ProtoAssert (C# replacement of the
// protobuf-matchers library).

using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using SubakoNlp;
using Subako.Nlp.Testing;

namespace Subako.Nlp.Tests.Testing;

public class ProtoAssertTest
{
    private static TestMessage Message() => new()
    {
        Example = { new TestExample { A = 1, B = 2 }, new TestExample { A = 3 } },
        OptionalSingleLineExample = new TestExample { A = 5 },
    };

    [Fact]
    public void EqualsProto()
    {
        ProtoAssert.EqualsProto("""
                                example { a: 1 b: 2 }
                                example { a: 3 }
                                optional_single_line_example { a: 5 }
                                """, Message());
        ProtoAssert.EqualsProto(Message(), Message());
        var e = Assert.Throws<ProtoAssertException>(() =>
            ProtoAssert.EqualsProto("example { a: 1 b: 2 } example { a: 4 }", Message()));
        Assert.Contains("modified: example[1].a: 4 -> 3", e.Message);
        Assert.Contains("added: optional_single_line_example", e.Message);
        Assert.Throws<ProtoAssertException>(() =>
            ProtoAssert.EqualsProto("example { a: 1 b: 2 } optional_single_line_example { a: 5 }", Message()));
        // Explicit presence: an empty submessage differs from an absent one.
        Assert.Throws<ProtoAssertException>(() =>
            ProtoAssert.EqualsProto("optional_single_line_example {}", new TestMessage()));
        ProtoAssert.NotEqualsProto("example { a: 1 }", Message());
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.NotEqualsProto(Message(), Message()));
    }

    [Fact]
    public void ParseErrorFails()
    {
        var e = Assert.Throws<ProtoAssertException>(() => ProtoAssert.EqualsProto("bogus: 1", Message()));
        Assert.Contains("has no field named \"bogus\"", e.Message);
    }

    [Fact]
    public void Partially()
    {
        ProtoAssert.Partially("optional_single_line_example { a: 5 }", Message());
        ProtoAssert.Partially("example { a: 1 } example {}", Message());
        // Repeated fields compared as lists must have the same size.
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.Partially("example { a: 1 }", Message()));
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.Partially("optional_single_line_example { a: 6 }", Message()));
        // TestExample fields have explicit presence (edition 2024 default), so
        // "b: 0" is a set field that the actual message lacks.
        Assert.Throws<ProtoAssertException>(() =>
            ProtoAssert.Partially("optional_single_line_example { a: 5 b: 0 }", Message()));
        // Implicit presence: default values are absent and not compared.
        ProtoAssert.Partially("value: 0", new Int32Value { Value = 3 });
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.EqualsProto("value: 0", new Int32Value { Value = 3 }));
    }

    [Fact]
    public void IgnoringRepeatedFieldOrdering()
    {
        Assert.Throws<ProtoAssertException>(() =>
            ProtoAssert.EqualsProto("example { a: 3 } example { a: 1 b: 2 } optional_single_line_example { a: 5 }",
                Message()));
        ProtoAssert.IgnoringRepeatedFieldOrdering(
            "example { a: 3 } example { a: 1 b: 2 } optional_single_line_example { a: 5 }", Message());
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.IgnoringRepeatedFieldOrdering(
            "example { a: 3 } example { a: 3 } optional_single_line_example { a: 5 }", Message()));
        // Partially + ignoring ordering: subset.
        ProtoAssert.EqualsProto("example { a: 3 }", Message(),
            ProtoComparison.Default.Partially().IgnoringRepeatedFieldOrdering());
    }

    [Fact]
    public void IgnoringFields()
    {
        ProtoAssert.IgnoringFields(["subako_nlp.TestExample.b", "subako_nlp.TestMessage.optional_single_line_example"],
            "example { a: 1 b: 7 } example { a: 3 }", Message());
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.IgnoringFields(["subako_nlp.TestExample.b"],
            "example { a: 1 b: 7 } example { a: 3 }", Message()));
    }

    [Fact]
    public void Approximately()
    {
        var actual = new DoubleValue { Value = 1.0 };
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.EqualsProto("value: 1.0000000000000004", actual));
        ProtoAssert.Approximately("value: 1.0000000000000004", actual);
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.Approximately("value: 1.001", actual));
        ProtoAssert.Approximately("value: 1.001", actual, margin: 0.01);
        ProtoAssert.Approximately("value: 1.001", actual, margin: 0.0, fraction: 0.01);
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.Approximately("value: 1.1", actual, margin: 0.01));

        var f = new FloatValue { Value = 1.0f };
        ProtoAssert.Approximately("value: 1.000001", f);
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.EqualsProto("value: 1.000001", f));
    }

    [Fact]
    public void NaNs()
    {
        var actual = new DoubleValue { Value = double.NaN };
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.EqualsProto("value: nan", actual));
        ProtoAssert.EqualsProto("value: nan", actual, ProtoComparison.Default.TreatingNaNsAsEqual());
    }

    [Fact]
    public void Maps()
    {
        var actual = new Struct { Fields = { ["a"] = Value.ForNumber(1), ["b"] = Value.ForString("x") } };
        ProtoAssert.EqualsProto("fields { key: 'b' value { string_value: 'x' } } fields { key: 'a' value { number_value: 1 } }",
            actual);
        Assert.Throws<ProtoAssertException>(() =>
            ProtoAssert.EqualsProto("fields { key: 'a' value { number_value: 1 } }", actual));
        ProtoAssert.Partially("fields { key: 'a' value { number_value: 1 } }", actual);
    }

    [Fact]
    public void ElementsEqualProto()
    {
        ProtoAssert.ElementsEqualProto(["a: 1 b: 2", "a: 3"], Message().Example);
        Assert.Throws<ProtoAssertException>(() => ProtoAssert.ElementsEqualProto(["a: 1 b: 2"], Message().Example));
    }

    [Fact]
    public void DifferentTypes()
    {
        Assert.False(ProtoAssert.Matches(new FieldDescriptorProto(), new DescriptorProto(), ProtoComparison.Default,
            out string differences));
        Assert.Contains("different message types", differences);
    }
}
