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


// C# port of mecari/lexicon/builder/japanese_lexicon_normalizer_test.cc.

using Mecari.Lexicon.Builder;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Lexicon.Builder;

public class NormalizeJapaneseLexiconTest
{
    [Fact]
    public void MergesAccentsInMultipartProns()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "AB"
              pron_parts { pron: "あ" lex_accent_type: 1 }
              pron_parts { pron: "び" lex_accent_type: 1 }
            }
            entries {
              surface: "AB"
              pron_parts { pron: "あ" lex_accent_type: 1 }
              pron_parts { pron: "び" lex_accent_type: 2 }
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "AB"
              pron_parts { pron: "あ" lex_accent_type: 1 }
              pron_parts {
                pron: "び"
                lex_accent_type: [ 1, 2 ]
              }
            }
            """);

        ProtoAssert.EqualsProto(expectedOutput, JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(input));
    }

    [Fact]
    public void MergesTags()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "!"
              pron_parts { pron: "かんたんふ" }
              tags: TAG_VERBATIM
            }
            entries {
              surface: "!"
              pron_parts { pron: "かんたんふ" }
              tags: TAG_EMOJI_CONCISE
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "!"
              pron_parts { pron: "かんたんふ" }
              tags: [ TAG_VERBATIM, TAG_EMOJI_CONCISE ]
            }
            """);

        ProtoAssert.EqualsProto(expectedOutput, JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(input));
    }

    [Fact]
    public void RemovesStarPronsWhenNonStarPronsArePresent()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あー" }
            }
            entries {
              surface: "a"
              pron_parts { pron: "*" }
              summary: "This entry will be removed"
            }
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
            }
            entries {
              surface: "a"
              pron_parts { pron: "あー" }
            }
            """);

        ProtoAssert.EqualsProto(expectedOutput, JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(input));
    }

    [Fact]
    public void ClearsStarOnlyProns()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "*" }
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries { surface: "a" }
            """);

        ProtoAssert.EqualsProto(expectedOutput, JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(input));
    }

    [Fact]
    public void MergesSummaries()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
              summary: "summary 1"
            }
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
              summary: "summary 2"
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
              summary: "summary 1, summary 2"
            }
            """);

        ProtoAssert.EqualsProto(expectedOutput, JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(input));
    }

    [Fact]
    public void MergesKeepAttribute()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
            }
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
              keep: true
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
              keep: true
            }
            """);

        ProtoAssert.EqualsProto(expectedOutput, JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(input));
    }

    [Fact]
    public void RemovesMecabInfo()
    {
        var input = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
              pos: "名刺"
              lid: 10
            }
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
            }
            """);
        var expectedOutput = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "a"
              pron_parts { pron: "あ" }
            }
            """);

        ProtoAssert.EqualsProto(
            expectedOutput,
            JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(
                input, new NormalizeJapaneseLexiconOptions { RemoveMecabInfo = true }));
    }
}
