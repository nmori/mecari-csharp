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


// C# port of mecari/pitch_accent/japanese_pitch_accent_annotation_parser_test.cc.

using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using Mecari.PitchAccent;
using Subako.Nlp.Testing;
using static Mecari.PitchAccent.JapanesePitchAccentAnnotationParser;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.PitchAccent;

public class ParsePronWithLexicalAccentsTest
{
    [Fact]
    public void SinglePart_NoAccent()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts { pron: "のう" }
            """, token);
    }

    [Fact]
    public void SinglePart_NoAccent_Spelling()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう/ノウ", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts { pron: "のう" spelling: "ノウ" }
            """, token);
    }

    [Fact]
    public void SinglePart_SingleAccent()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう_1", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts { pron: "のう" lex_accent_type: 1 }
            """, token);
    }

    [Fact]
    public void SinglePart_SingleAccent_Spelling()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう_1/ノウ", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts { pron: "のう" lex_accent_type: 1 spelling: "ノウ" }
            """, token);
    }

    [Fact]
    public void SinglePart_TwoAccents()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう_1,3", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "のう"
              lex_accent_type: [ 1, 3 ]
            }
            """, token);
    }

    [Fact]
    public void MultipleParts_NoAccents()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう あっせんと", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts { pron: "のう" }
            pron_parts { pron: "あっせんと" }
            """, token);
    }

    [Fact]
    public void MultipleParts_OnePartHasAccent()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう あっせんと_3,4", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts { pron: "のう" }
            pron_parts {
              pron: "あっせんと"
              lex_accent_type: [ 3, 4 ]
            }
            """, token);
    }

    [Fact]
    public void MultipleParts_AllPartsHaveAccent()
    {
        var token = new Token();
        ParsePronWithLexicalAccents("のう_0,1 あっせんと_3,4", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "のう"
              lex_accent_type: [ 0, 1 ]
            }
            pron_parts {
              pron: "あっせんと"
              lex_accent_type: [ 3, 4 ]
            }
            """, token);
    }

    [Fact]
    public void Invalid_UnderscoreWithoutAccents()
    {
        var token = new Token();
        Assert.Throws<StatusException>(() => ParsePronWithLexicalAccents("のう_", token.PronParts));
    }

    [Fact]
    public void Invalid_NonNumberAfterUnderscore()
    {
        var token = new Token();
        Assert.Throws<StatusException>(() => ParsePronWithLexicalAccents("のう_x", token.PronParts));
    }

    [Fact]
    public void Invalid_NonNumberAfterAccent()
    {
        var token = new Token();
        Assert.Throws<StatusException>(() => ParsePronWithLexicalAccents("のう_1x", token.PronParts));
        Assert.Throws<StatusException>(() => ParsePronWithLexicalAccents("のう_1,x", token.PronParts));
    }

    [Fact]
    public void Invalid_InlineAccent()
    {
        var token = new Token();
        Assert.Throws<StatusException>(() => ParsePronWithLexicalAccents("^きょう!と", token.PronParts));
    }
}

public class ParsePronPartWithLexicalAccentsTest
{
    [Fact]
    public void SinglePart_NoAccent_Spelling()
    {
        var output = new PronAndLexAccents();
        ParsePronPartWithLexicalAccents("ひゃくとー/百十", output);
        Assert.Equal("ひゃくとー"u8.ToArray(), output.Pron.ToArray());
        Assert.Empty(output.Accents);
        Assert.Equal("百十"u8.ToArray(), output.Spelling.ToArray());
    }
}

public class ParsePronWithInlineAccentsTest
{
    [Fact]
    public void SinglePart_Flat()
    {
        var token = new Token();
        ParsePronWithInlineAccents("はし", token.PronParts);
        ProtoAssert.EqualsProto("""pron_parts { pron: "はし" }""", token);
    }

    [Fact]
    public void SinglePart_FlatBegin()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^はし", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "はし"
              accent { begin_group: true }
            }
            """, token);
    }

    [Fact]
    public void SinglePart_FirstMora()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^は!し", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "はし"
              accent { begin_group: true type: 1 }
            }
            """, token);
    }

    [Fact]
    public void SinglePart_FirstMora_Spelling()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^は!し/橋", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "はし"
              accent { begin_group: true type: 1 }
              spelling: "橋"
            }
            """, token);
    }

    [Fact]
    public void SinglePart_LastMora()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^はし!", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "はし"
              accent { begin_group: true type: 2 }
            }
            """, token);
    }

    [Fact]
    public void SinglePart_ThreeMora()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^きょう!と", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "きょうと"
              accent { begin_group: true type: 2 }
            }
            """, token);
    }

    [Fact]
    public void MultipleParts()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^きょう! と", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "きょう"
              accent { begin_group: true type: 2 }
            }
            pron_parts { pron: "と" }
            """, token);
    }

    [Fact]
    public void MultiplePartsBeginGroupWithoutSpace()
    {
        var token = new Token();
        ParsePronWithInlineAccents("^きょう!^と はし", token.PronParts);
        ProtoAssert.EqualsProto("""
            pron_parts {
              pron: "きょう"
              accent { begin_group: true type: 2 }
            }
            pron_parts {
              pron: "と"
              accent { begin_group: true }

            }
            pron_parts { pron: "はし" }
            """, token);
    }

    [Fact]
    public void Paralinguistic()
    {
        var token = new Token();
        ParsePronWithInlineAccents("<laugh>", token.PronParts);
        ProtoAssert.EqualsProto("""pron_parts { pron: "<laugh>" }""", token);
    }

    [Fact]
    public void Invalid_HasLexicalAccent()
    {
        var token = new Token();
        Assert.Throws<StatusException>(() => ParsePronWithInlineAccents("^は!し_1", token.PronParts));
    }

    [Fact]
    public void Invalid_HasMultipleDownPitchPositions()
    {
        var token = new Token();
        Assert.Throws<StatusException>(() => ParsePronWithInlineAccents("^は!し!", token.PronParts));
    }
}

// Nested to avoid a clash with the same-named suite in
// japanese_corpus_pitch_accent_test.cc (JapaneseCorpusPitchAccentTests.cs).
public class JapanesePitchAccentAnnotationParserTests
{
    public class PopulateFlatAccentsInPronPartsTest
    {
        [Fact]
        public void BasicTest()
        {
            Token token = ParseTextProtoOrDie<Token>("""
                pron_parts {
                  pron: "きょう"
                  accent { begin_group: true type: 2 }
                }
                pron_parts { pron: "と" }
                pron_parts { pron: "sil" }
                """);
            Token expected = ParseTextProtoOrDie<Token>("""
                pron_parts {
                  pron: "きょう"
                  accent { begin_group: true type: 2 }
                }
                pron_parts {
                  pron: "と"
                  accent {}
                }
                pron_parts { pron: "sil" }
                """);
            JapaneseCorpusPitchAccent.PopulateFlatAccentsInPronParts(token.PronParts);
            ProtoAssert.EqualsProto(expected, token);
        }
    }
}

public class ValidateSingleDownPitchPerAccentPhrase
{
    [Fact]
    public void BasicOk()
    {
        var parts = new RepeatedField<Token.Types.PronPart>();
        ParsePronWithInlineAccents("^は! は ^は!", parts);
        JapanesePitchAccentAnnotationParser.ValidateSingleDownPitchPerAccentPhrase(parts);
    }

    [Fact]
    public void BasicNotOk()
    {
        var parts = new RepeatedField<Token.Types.PronPart>();
        ParsePronWithInlineAccents("^は! は は!", parts);
        Assert.Throws<StatusException>(
            () => JapanesePitchAccentAnnotationParser.ValidateSingleDownPitchPerAccentPhrase(parts));
    }
}

public class ValidateDownPitchMoras
{
    [Fact]
    public void BasicOk()
    {
        var parts = new RepeatedField<Token.Types.PronPart>();
        ParsePronWithInlineAccents("^あ!", parts);
        JapanesePitchAccentAnnotationParser.ValidateDownPitchMoras(parts);
    }

    [Fact]
    public void BasicNotOk()
    {
        var parts = new RepeatedField<Token.Types.PronPart>();
        ParsePronWithInlineAccents("^あん!", parts);
        Assert.Throws<StatusException>(() => JapanesePitchAccentAnnotationParser.ValidateDownPitchMoras(parts));
    }
}
