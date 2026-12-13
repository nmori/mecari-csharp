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

// C# port of mecari/mecab_mozc/mozc_input_format_test.cc.

using Mecari.MecabMozc;
using Subako.Nlp.Testing;

namespace Mecari.Tests.MecabMozc;

public class MozcInputFormatTest
{
    [Fact]
    public void ParseMozcInputFormat()
    {
        var sentence = new AnnotatedSentence();

        {
            MozcInputFormat.ParseMozcInputFormat("abc", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "abc" token_type: COMPOUND }
                """, sentence);
        }

        {
            MozcInputFormat.ParseMozcInputFormat("ab|cd", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "ab" token_type: COMPOUND }
                tokens { surface: "cd" token_type: COMPOUND }
                """, sentence);
        }

        {
            MozcInputFormat.ParseMozcInputFormat("ab|foo{c:C}bar", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "ab" token_type: COMPOUND }
                tokens { surface: "foo" token_type: COMPOUND }
                tokens { surface: "c" pron_parts { pron: "C" } token_type: COMPOUND }
                tokens { surface: "bar" token_type: COMPOUND }
                """, sentence);
        }
        {
            MozcInputFormat.ParseMozcInputFormat("a| b{foo:FOO} |de", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "a" token_type: COMPOUND }
                tokens { surface: "b" token_type: COMPOUND has_preceding_space: true }
                tokens { surface: "foo" pron_parts { pron: "FOO" } token_type: COMPOUND }
                tokens { surface: "de" token_type: COMPOUND has_preceding_space: true }
                """, sentence);
        }
        {
            MozcInputFormat.ParseMozcInputFormat("a| b{*foo:FOO} |de", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "a" token_type: COMPOUND }
                tokens { surface: "b" token_type: COMPOUND has_preceding_space: true }
                tokens { surface: "foo" pron_parts { pron: "FOO" } token_type: TOKEN }
                tokens { surface: "de" token_type: COMPOUND has_preceding_space: true }
                """, sentence);
        }
        {
            MozcInputFormat.ParseMozcInputFormat("a| b{@foo:FOO} |de", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "a" token_type:COMPOUND }
                tokens { surface: "b" token_type:COMPOUND has_preceding_space: true}
                tokens { surface: "foo" pron_parts { pron: "FOO" } token_type: LITERAL }
                tokens { surface: "de" token_type: COMPOUND has_preceding_space: true }
                """, sentence);
        }
        {
            MozcInputFormat.ParseMozcInputFormat(" a|{foo:FOO} {bar:BAR}abc|de ", sentence);
            ProtoAssert.EqualsProto("""
                tokens { surface: "a"   token_type: COMPOUND }
                tokens { surface: "foo" pron_parts { pron: "FOO" } token_type: COMPOUND }
                tokens { surface: "bar" pron_parts { pron: "BAR" } token_type: COMPOUND has_preceding_space: true }
                tokens { surface: "abc" token_type: COMPOUND }
                tokens { surface: "de" token_type: COMPOUND }
                """, sentence);
        }
    }
}
