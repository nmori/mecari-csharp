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

// C# port of mecari/corpus/resegment_sentence_test.cc.
//
// The C++ tests (`ResegmentSentenceTest.Basic`, `.Basic2`) load
// mecari/corpus/testdata/test.model, which Bazel builds with
// `genrule_japanese_linear_model`; here it is trained once per test run by
// `Testing.TestModels.CorpusTestModel`. `ResegmentSentenceHelpersTest` is not
// in C++: it covers the analyzer-independent helpers.

using Mecari.Corpus;
using Mecari.Tests.Testing;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Corpus;

public class ResegmentSentenceTest
{
    private static readonly Lazy<JapaneseAnalyzerLinear> Analyzer =
        new(() => JapaneseAnalyzerLinearFileLoader.LoadJapaneseAnalyzerLinear(TestModels.CorpusTestModel));

    private static JapaneseAnalyzerLinear TestAnalyzer() => Analyzer.Value;

    [Fact]
    public void Basic()
    {
        var inputSentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "Drカー"
              pron_parts {
                pron: "どくたー"
                accent { begin_group: true }
              }
              pron_parts {
                pron: "かー"
                accent { type: 1 }
              }
            }
            """);
        var output = new TrainingCorpus();
        var failed = new TrainingCorpus();
        ResegmentSentenceUtil.ResegmentSentence<JapaneseLatticeMecari, JapaneseNodeMecari,
                                                JapaneseSubNodeWithAccentLabel>(
            TestAnalyzer(), inputSentence, "", fallbackWithoutAccents: false, output, failed);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "Dr"
                pron_parts {
                  pron: "どくたー"
                  lex_accent_type: 1
                  accent { begin_group: true }
                }
                summary: "Drカー:^どくたー >か!ー"
              }
              tokens {
                surface: "カー"
                pron_parts {
                  pron: "かー"
                  lex_accent_type: 1
                  accent { type: 1 }
                }
              }
            }
            """, output);
        ProtoAssert.EqualsProto("", failed);
    }

    [Fact]
    public void Basic2()
    {
        var inputSentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "Drカー"
              pron_parts {
                pron: "どくたー"
                accent { begin_group: true type: 3 }
              }
              pron_parts {
                pron: "かー"
                accent {}
              }
            }
            """);
        var output = new TrainingCorpus();
        var failed = new TrainingCorpus();
        ResegmentSentenceUtil.ResegmentSentence<JapaneseLatticeMecari, JapaneseNodeMecari,
                                                JapaneseSubNodeWithAccentLabel>(
            TestAnalyzer(), inputSentence, "", fallbackWithoutAccents: false, output, failed);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "Dr"
                pron_parts {
                  pron: "どくたー"
                  lex_accent_type: 1
                  accent { begin_group: true type: 3 }
                }
                summary: "Drカー:^どくた!ー >かー"
              }
              tokens {
                surface: "カー"
                pron_parts {
                  pron: "かー"
                  lex_accent_type: 1
                  accent {}
                }
              }
            }
            """, output);
        ProtoAssert.EqualsProto("", failed);
    }
}

public class ResegmentSentenceHelpersTest
{
    [Fact]
    public void PopulateSentenceForResegmentation()
    {
        var input = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "a" pron_parts { pron: "あ" } }
            tokens { surface: "b" pron_parts { pron: "び" } has_preceding_space: true }
            tokens { surface: "." pron_parts { pron: "sil-s" } }
            tokens { surface: "c" pron_parts { pron: "*" } }
            tokens { surface: "d" token_type: LITERAL }
            tokens { surface: "," pron_parts { pron: "sil" } }
            tokens { surface: "1" semiotic_types: INTEGER }
            tokens { surface: "e" pron_parts { pron: "え" } }
            """);
        var output = new AnnotatedSentence();
        ResegmentSentenceUtil.PopulateSentenceForResegmentation(input, output);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "a b"
              pron_parts { pron: "あ" }
              pron_parts { pron: "び" }
              token_type: COMPOUND
            }
            tokens { surface: "." pron_parts { pron: "sil-s" } token_type: TOKEN }
            tokens { surface: "c" pron_parts { pron: "*" } token_type: LITERAL }
            tokens { surface: "d" token_type: LITERAL }
            tokens { surface: "," pron_parts { pron: "sil" } token_type: COMPOUND }
            tokens { surface: "1" semiotic_types: INTEGER }
            tokens { surface: "e" pron_parts { pron: "え" } token_type: COMPOUND }
            """, output);
    }

    [Fact]
    public void MakeSummary()
    {
        Assert.Equal("s", ResegmentSentenceInternal.MakeSummary("", "s"));
        Assert.Equal("p:s", ResegmentSentenceInternal.MakeSummary("p", "s"));
        Assert.Equal("p!err:s", ResegmentSentenceInternal.MakeSummary("p", "s", "err"));
        Assert.Equal("!err:s", ResegmentSentenceInternal.MakeSummary("", "s", "err"));
    }

    [Fact]
    public void SentenceForSummary()
    {
        var sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "Drカー"
              pron_parts { pron: "どくたー" accent { begin_group: true } }
              pron_parts { pron: "かー" accent { type: 1 } }
            }
            """);
        Assert.Equal("Drカー:^どくたー >か!ー", ResegmentSentenceInternal.SentenceForSummary(sentence));
    }
}
