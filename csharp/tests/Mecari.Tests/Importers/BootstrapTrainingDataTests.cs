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


// C# port of mecari/importers/bootstrap_training_data_test.cc.

using Subako.Nlp.Testing;
using static Mecari.Importers.BootstrapTrainingData;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Importers;

public class MarkNumberTokensAsLiteralTest
{
    [Fact]
    public void MergesValidDigitSeparatorGroups()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "1"
              pron_parts { pron: "わん" }
            }
            tokens { surface: "," }
            tokens { surface: "000" }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "1,000"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void MergesPotentialDecimal()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "F2"
              pron_parts { pron: "えふつー" }
            }
            tokens {
              surface: "."
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens {
              surface: "8"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "F2.8"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void DoesNotMergeInvalidDigitSeparatorGroups()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "1"
              pron_parts { pron: "わん" }
            }
            tokens { surface: "," }
            tokens { surface: "0" }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "1"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "," }
            tokens {
              surface: "0"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void MergesKanjiNumber()
    {
        // 1万4,574人
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "1" }
            tokens { surface: "万" }
            tokens { surface: "4" }
            tokens { surface: "," }
            tokens { surface: "574" }
            tokens { surface: "人" }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "1万4,574"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "人" }
            """, sentence);
    }

    [Fact]
    public void MergesKanjiNumberWithQuantity()
    {
        // 8億4,000万
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "8" }
            tokens { surface: "億" }
            tokens { surface: "4" }
            tokens { surface: "," }
            tokens { surface: "000" }
            tokens { surface: "万" }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "8億4,000万"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void MergesDecimal()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "2" }
            tokens { surface: "." }
            tokens { surface: "5" }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "2.5"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void MergesMultiple()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "2" }
            tokens { surface: "." }
            tokens { surface: "5" }
            tokens { surface: "3" has_preceding_space: true }
            tokens { surface: "," }
            tokens { surface: "000" }
            """);
        MarkNumberTokensAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "2.5"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens {
              surface: "3,000"
              pron_parts { pron: "*" }
              token_type: LITERAL
              has_preceding_space: true
            }
            """, sentence);
    }
}

public class MarkForeignAffixAsLiteralTest
{
    [Fact]
    public void Works()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "z'"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens {
              surface: "haus"
              pron_parts { pron: "はうす" }
            }
            """);
        MarkForeignAffixAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "z'"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens {
              surface: "haus"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }
}

public class BootstrapTrainingDataTest
{
    [Fact]
    public void FixOriFuriHomographTest()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "猛烈な雨"
              pron_parts { pron: "もーれつなあめ" }
            }
            tokens {
              surface: "が"
              pron_parts { pron: "が" }
            }
            tokens {
              surface: "降り"
              pron_parts { pron: "おり" }
            }
            """);
        FixOriFuriHomograph(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "猛烈な雨"
              pron_parts { pron: "もーれつなあめ" }
            }
            tokens {
              surface: "が"
              pron_parts { pron: "が" }
            }
            tokens {
              surface: "降り"
              pron_parts { pron: "ふり" }
            }
            """, sentence);
    }

    [Fact]
    public void FixAtoKaraHomographTest()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "後"
              pron_parts { pron: "ご" }
            }
            tokens {
              surface: "から"
              pron_parts { pron: "から" }
            }
            """);
        FixAtoKaraHomograph(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "後"
              pron_parts { pron: "あと" }
            }
            tokens {
              surface: "から"
              pron_parts { pron: "から" }
            }
            """, sentence);
    }

    [Fact]
    public void MarkAsciiAsLiteralAsLiteralTest()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "DX"
              pron_parts { pron: "でらっくす" }
            }
            """);
        MarkAsciiAsLiteral(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "DX"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void FullProcessingTest()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "1" }
            tokens { surface: "兆" }
            tokens { surface: "1000" }
            tokens { surface: "億" }
            tokens { surface: "ドル" }
            tokens {
              surface: "am"
              pron_parts { pron: "えーえむ" }
              has_preceding_space: true
            }
            tokens { surface: "3" }
            tokens {
              surface: ":"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "00" }
            tokens { surface: "、" }
            tokens { surface: "3" }
            tokens {
              surface: "階"
              pron_parts { pron: "かい" }
            }
            """);
        ApplyBootstrapDataFixes(PronType.Prons, sentence);
        RemoveTokensWithEmptySurface(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "1兆1000億"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "ドル" }
            tokens {
              surface: "am3:00"
              has_preceding_space: true
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "、" }
            tokens {
              surface: "3"
              pron_parts { pron: "さん" }
            }
            tokens {
              surface: "階"
              pron_parts { pron: "がい" }
            }
            """, sentence);
    }
}
