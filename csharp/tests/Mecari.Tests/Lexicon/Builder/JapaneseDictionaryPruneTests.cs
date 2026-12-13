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


// C# port of mecari/lexicon/builder/japanese_dictionary_prune_test.cc.

using Mecari.Lexicon.Builder;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.CorpusTesting;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Lexicon.Builder;

public class JapaneseDictionaryPruneTest
{
    [Fact]
    public void BasicTest()
    {
        var dictionary = new TextDictionary();

        // Unambiguous LSEQs.
        AddEntry("baba", "びーえーびーえー", dictionary);
        AddEntry("ABABABAB", "えーびーえーびーえーびーえーびー", dictionary);

        // Ambiguous LSEQ.
        AddEntry("KOA", "けーおーえー", dictionary);
        AddEntry("KOA", "こあ", dictionary);

        // Not an LSEQ or an LSEQ candidate.
        // Should be kept in dictionary and a case-folded version should be added.
        AddEntry("Dr.", "どくたー", dictionary);

        // Mixed-case LSEQs keep their spelling.
        AddEntry("iOS", "あいおーえす", dictionary);

        var corpus = new TrainingCorpus();
        TextDictionary lseqDictionary = JapaneseDictionaryPrune.DictionaryPrune(dictionary, corpus);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "KOA"
              pron_parts { pron: "けー" lex_accent_type: 1 spelling: "K" }
              pron_parts { pron: "おー" lex_accent_type: 1 spelling: "O" }
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "A" }
            }
            entries {
              surface: "KOA"
              pron_parts { pron: "こあ" }
            }
            entries {
              surface: "Dr."
              pron_parts { pron: "どくたー" }
            }
            entries {
              surface: "iOS"
              pron_parts { pron: "あい" lex_accent_type: 1 spelling: "i" }
              pron_parts { pron: "おー" lex_accent_type: 1 spelling: "O" }
              pron_parts { pron: "えす" lex_accent_type: 1 spelling: "S" }
            }
            entries {
              surface: "dr."
              pron_parts { pron: "どくたー" }
            }
            """, dictionary);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "ABABABAB"
                pron_parts { pron: "えーびーえーびーえーびーえーびー" }
                token_type: COMPOUND
              }
            }
            sentences {
              tokens {
                surface: "baba"
                pron_parts { pron: "びーえーびーえー" }
                token_type: COMPOUND
              }
            }
            """, corpus);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "ABABABAB"
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "A" }
              pron_parts { pron: "びー" lex_accent_type: 1 spelling: "B" }
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "A" }
              pron_parts { pron: "びー" lex_accent_type: 1 spelling: "B" }
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "A" }
              pron_parts { pron: "びー" lex_accent_type: 1 spelling: "B" }
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "A" }
              pron_parts { pron: "びー" lex_accent_type: 1 spelling: "B" }
            }
            entries {
              surface: "baba"
              pron_parts { pron: "びー" lex_accent_type: 1 spelling: "b" }
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "a" }
              pron_parts { pron: "びー" lex_accent_type: 1 spelling: "b" }
              pron_parts { pron: "えー" lex_accent_type: 1 spelling: "a" }
            }
            """, lseqDictionary);
    }

    [Fact]
    public void PitchAccentTest()
    {
        var dictionary = new TextDictionary();
        var hdmi = new Token { Surface = "HDMI" };
        dictionary.Entries.Add(hdmi);
        {
            var part = new Token.Types.PronPart { Pron = "えいちでぃーえむあい" };
            part.LexAccentType.Add(8);
            hdmi.PronParts.Add(part);
        }

        var corpus = new TrainingCorpus();
        TextDictionary lseqDictionary = JapaneseDictionaryPrune.DictionaryPrune(dictionary, corpus);
        ProtoAssert.EqualsProto("", dictionary);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "HDMI"
                pron_parts {
                  pron: "えいちでぃーえむあい"
                  accent { begin_group: true type: 8 }
                }
                token_type: COMPOUND
              }
            }
            """, corpus);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "HDMI"
              pron_parts { pron: "えいち" lex_accent_type: 1 spelling: "H" }
              pron_parts { pron: "でぃー" lex_accent_type: 1 spelling: "D" }
              pron_parts { pron: "えむ" lex_accent_type: 1 spelling: "M" }
              pron_parts { pron: "あい" lex_accent_type: 1 spelling: "I" }
            }
            """, lseqDictionary);
    }

    [Fact]
    public void PruneForTenjiTest()
    {
        var dictionary = ParseTextProtoOrDie<TextDictionary>("""
            entries {
              surface: "hello"
              pron_parts { pron: "はろー" }
            }
            entries {
              surface: "P太"
              pron_parts { pron: "ぴーた" }
            }
            entries {
              surface: "寝る"
              pron_parts { pron: "ねる" }
            }
            """);
        var corpus = ParseTextProtoOrDie<TrainingCorpus>("""
            sentences {
              tokens {
                surface: "hello"
                pron_parts { pron: "はろー" }
              }
              tokens {
                surface: "日本"
                pron_parts { pron: "にほん" }
              }
            }
            """);
        var testCorpus = new TrainingCorpus();
        JapaneseDictionaryPrune.DictionaryPruneForTenji(dictionary, corpus, testCorpus);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "寝る"
              pron_parts { pron: "ねる" }
            }
            """, dictionary);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "hello"
                pron_parts { pron: "*" }
                token_type: LITERAL
              }
              tokens {
                surface: "日本"
                pron_parts { pron: "にほん" }
              }
            }
            """, corpus);
    }
}
