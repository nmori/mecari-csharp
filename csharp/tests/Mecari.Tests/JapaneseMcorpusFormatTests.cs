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


// C# port of mecari/japanese_mcorpus_format_test.cc.

using System.Text;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests;

public class ParseMcorpusTest
{
    [Fact]
    public void PronOnlyWithComments()
    {
        var corpus = new TrainingCorpus();
        const string kMcorpus =
            "\n# comment\n\nSix{しっくす}-{}Gun{がん} \\({sil-s}2013{にせん じゅー さん}\\){sil-s} # inline\n";
        JapaneseMcorpusFormat.ParseMcorpus(kMcorpus, addLineSummary: true, "basic-test", corpus);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "Six"
                pron_parts { pron: "しっくす" }
                summary: "basic-test:4"
              }
              tokens {
                surface: "-"
                pron_parts { pron: "∅" }
              }
              tokens {
                surface: "Gun"
                pron_parts { pron: "がん" }
              }
              tokens {
                surface: "("
                pron_parts { pron: "sil-s" }
                has_preceding_space: true
              }
              tokens {
                surface: "2013"
                pron_parts { pron: "にせん" }
                pron_parts { pron: "じゅー" }
                pron_parts { pron: "さん" }
              }
              tokens {
                surface: ")"
                pron_parts { pron: "sil-s" }
              }
            }
            """, corpus);
    }

    [Fact]
    public void WithPitchAccents()
    {
        var corpus = new TrainingCorpus();
        const string kMcorpus = "箸(^は!し)です(です)!{sil}";
        JapaneseMcorpusFormat.ParseMcorpus(kMcorpus, addLineSummary: true, "basic-test", corpus);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "箸"
                pron_parts {
                  pron: "はし"
                  accent { begin_group: true type: 1 }
                }
                summary: "basic-test:1"
              }
              tokens {
                surface: "です"
                pron_parts {
                  pron: "です"
                  accent {}
                }
              }
              tokens {
                surface: "!"
                pron_parts { pron: "sil" }
                token_type: COMPOUND
              }
            }
            """, corpus);
    }

    [Fact]
    public void Unannotated()
    {
        var corpus = new TrainingCorpus();
        const string kMcorpus = "[『]{sil}ハインツ[・]{}マーラー[』!]{sil}";
        JapaneseMcorpusFormat.ParseMcorpus(kMcorpus, addLineSummary: true, "basic-test", corpus);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "『"
                pron_parts { pron: "sil" }
                token_type: COMPOUND
                summary: "basic-test:1"
              }
              tokens {
                surface: "ハインツ"
                pron_parts { pron: "*" }
                token_type: LITERAL
              }
              tokens {
                surface: "・"
                pron_parts { pron: "∅" }
              }
              tokens {
                surface: "マーラー"
                pron_parts { pron: "*" }
                token_type: LITERAL
              }
              tokens {
                surface: "』!"
                pron_parts { pron: "sil" }
                token_type: COMPOUND
              }
            }
            """, corpus);
    }

    [Fact]
    public void UnannotatedFollowedBySpaceAndExplicit()
    {
        var corpus = new TrainingCorpus();
        JapaneseMcorpusFormat.ParseMcorpus("☆ [-]{sil-s}\n", addLineSummary: false, "", corpus);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "☆"
                pron_parts { pron: "*" }
                token_type: LITERAL
              }
              tokens {
                surface: "-"
                pron_parts { pron: "sil-s" }
                has_preceding_space: true
              }
            }
            """, corpus);
    }

    [Fact]
    public void ExplicitAnnotatedWithSpaceInBetween()
    {
        var corpus = new TrainingCorpus();
        JapaneseMcorpusFormat.ParseMcorpus("[a]{sil} [b]{sil}", addLineSummary: false, "", corpus);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "a"
                pron_parts { pron: "sil" }
                token_type: COMPOUND
              }
              tokens {
                surface: "b"
                pron_parts { pron: "sil" }
                has_preceding_space: true
                token_type: COMPOUND
              }
            }
            """, corpus);
    }

    [Fact]
    public void PrecededByCompoundSil()
    {
        var corpus = new TrainingCorpus();
        JapaneseMcorpusFormat.ParseMcorpus("[-]{sil} [テロップ](^て!ろっぷ)", addLineSummary: false, "", corpus);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "-"
                pron_parts { pron: "sil" }
                token_type: COMPOUND
              }
              tokens {
                surface: "テロップ"
                pron_parts {
                  pron: "てろっぷ"
                  accent { begin_group: true type: 1 }
                }
                has_preceding_space: true
              }
            }
            """, corpus);
    }
}

public class SerializeMcorpusTest
{
    [Fact]
    public void BasicTest()
    {
        TrainingCorpus corpus = ParseTextProtoOrDie<TrainingCorpus>("""
            sentences {
              tokens {
                surface: "Six"
                pron_parts { pron: "しっくす" }
                summary: "basic-test:4"
              }
              tokens {
                surface: "-"
                pron_parts { pron: "∅" }
              }
              tokens {
                surface: "Gun"
                pron_parts { pron: "がん" }
              }
              tokens {
                surface: "("
                pron_parts { pron: "sil-s" }
                has_preceding_space: true
              }
              tokens {
                surface: "2013"
                pron_parts { pron: "にせん" }
                pron_parts { pron: "じゅー" }
                pron_parts { pron: "さん" }
              }
              tokens {
                surface: ")"
                pron_parts { pron: "sil-s" }
              }
            }
            sentences {
              tokens {
                surface: "箸"
                pron_parts {
                  pron: "はし"
                  accent { begin_group: true type: 1 }
                }
                summary: "basic-test:1"
              }
              tokens {
                surface: "です"
                pron_parts {
                  pron: "です"
                  accent {}
                }
              }
              tokens {
                surface: "!"
                pron_parts { pron: "sil" }
                token_type: COMPOUND
              }
            }
            sentences {
              tokens {
                surface: "Six"
                pron_parts { pron: "しっくす" }
                summary: "basic-test:4"
              }
              tokens {
                surface: "-"
                pron_parts { pron: "∅" }
              }
              tokens {
                surface: "Gun"
                pron_parts { pron: "がん" }
              }
              tokens {
                surface: "("
                pron_parts { pron: "sil-s" }
                has_preceding_space: true
              }
              tokens {
                surface: "2013"
                pron_parts { pron: "にせん" }
                pron_parts { pron: "じゅー" }
                pron_parts { pron: "さん" }
              }
              tokens {
                surface: ")"
                pron_parts { pron: "sil-s" }
              }
            }
            """);
        var output = new StringBuilder();
        JapaneseMcorpusFormat.SerializeMcorpus(corpus, output);
        Assert.Equal(
            "# basic-test:4\n" +
            "Six{しっくす}-{}Gun{がん} \\({sil-s}2013{にせん じゅー さん}\\){sil-s}\n" +
            "\n" +
            "# basic-test:1\n" +
            "箸(^は!し)です(です)!{sil}\n" +
            "\n" +
            "# basic-test:4\n" +
            "Six{しっくす}-{}Gun{がん} \\({sil-s}2013{にせん じゅー さん}\\){sil-s}\n",
            output.ToString());
    }
}

public class SerializeMcorpusLineTest
{
    [Fact]
    public void UnknownPron()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
              surface: "☆"
              pron_parts { pron: "*" }
            }
            tokens {
              surface: "-"
              pron_parts { pron: "sil-s" }
              has_preceding_space: true
            }
            """);
        string output = JapaneseMcorpusFormat.SerializeMcorpusLine(sentence);
        Assert.Equal("☆ [-]{sil-s}\n", output);
    }

    [Fact]
    public void UnannotatedPron()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "Test" token_type: COMPOUND }
            """);
        string output = JapaneseMcorpusFormat.SerializeMcorpusLine(sentence);
        Assert.Equal("Test\n", output);
    }
}
