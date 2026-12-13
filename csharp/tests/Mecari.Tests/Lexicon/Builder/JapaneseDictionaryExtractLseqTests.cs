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

// C# port of mecari/lexicon/builder/japanese_dictionary_extract_lseq_test.cc.

using Mecari.Lexicon.Builder;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.CorpusTesting;

namespace Mecari.Tests.Lexicon.Builder;

public class DictionaryExtractLseq
{
    [Fact]
    public void PrunesUnambiguousLseq()
    {
        var textDictionary = new TextDictionary();
        AddEntry("JR", "じぇーあーる", textDictionary);
        var extractedCorpus = new TrainingCorpus();
        TextDictionary extractedDictionary =
            JapaneseDictionaryExtractLseq.DictionaryExtractLseq(textDictionary, extractedCorpus);
        ProtoAssert.EqualsProto("", textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "JR"
              pron_parts { pron: "じぇー" lex_accent_type: 1 spelling: "J" }
              pron_parts { pron: "あーる" lex_accent_type: 1 spelling: "R" }
            }
            """, extractedDictionary);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "JR"
                pron_parts { pron: "じぇーあーる" }
                token_type: COMPOUND
              }
            }
            """, extractedCorpus);
    }

    [Fact]
    public void PreservesAmbiguousCaseFoldedLseq()
    {
        var textDictionary = new TextDictionary();
        AddEntry("JR", "じぇーあーる", textDictionary);
        AddEntry("jr", "じゅにあ", textDictionary);
        var extractedCorpus = new TrainingCorpus();
        TextDictionary extractedDictionary =
            JapaneseDictionaryExtractLseq.DictionaryExtractLseq(textDictionary, extractedCorpus);

        // "JR" is normalized but not removed.
        // If it were removed, the analyzer would case-fold "JR" at lattice
        // construction time and find the non-LSEQ "jr" entry.
        ProtoAssert.EqualsProto("""
            entries {
              surface: "JR"
              pron_parts { pron: "じぇー" lex_accent_type: 1 spelling: "J" }
              pron_parts { pron: "あーる" lex_accent_type: 1 spelling: "R" }
            }
            entries {
              surface: "jr"
              pron_parts { pron: "じゅにあ" }
            }
            """, textDictionary);
        ProtoAssert.EqualsProto("", extractedDictionary);
        ProtoAssert.EqualsProto("", extractedCorpus);
    }

    [Fact]
    public void PreservesMixedCaseLseq()
    {
        var textDictionary = new TextDictionary();
        AddEntry("iOS", "あいおーえす", textDictionary);
        var extractedCorpus = new TrainingCorpus();
        TextDictionary extractedDictionary =
            JapaneseDictionaryExtractLseq.DictionaryExtractLseq(textDictionary, extractedCorpus);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "iOS"
              pron_parts { pron: "あい" lex_accent_type: 1 spelling: "i" }
              pron_parts { pron: "おー" lex_accent_type: 1 spelling: "O" }
              pron_parts { pron: "えす" lex_accent_type: 1 spelling: "S" }
            }
            """, textDictionary);
        ProtoAssert.EqualsProto("", extractedDictionary);
        ProtoAssert.EqualsProto("", extractedCorpus);
    }

    [Fact]
    public void HandlesAmbiguousAndUnambiguousOverlappingEntries()
    {
        var textDictionary = new TextDictionary();
        AddEntry("iOS", "あいおーえす", textDictionary);
        AddEntry("OS", "おーす", textDictionary);
        AddEntry("OS", "おーえす", textDictionary);
        AddEntry("os", "おーす", textDictionary);
        AddEntry("I", "あい", textDictionary);
        AddEntry("I", "いち", textDictionary);
        AddEntry("i", "あい", textDictionary);
        var extractedCorpus = new TrainingCorpus();
        TextDictionary extractedDictionary =
            JapaneseDictionaryExtractLseq.DictionaryExtractLseq(textDictionary, extractedCorpus);

        ProtoAssert.EqualsProto("""
            entries {
              surface: "iOS"
              pron_parts { pron: "あい" lex_accent_type: 1 spelling: "i" }
              pron_parts { pron: "おー" lex_accent_type: 1 spelling: "O" }
              pron_parts { pron: "えす" lex_accent_type: 1 spelling: "S" }
            }
            entries {
              surface: "OS"
              pron_parts { pron: "おーす" }
            }
            entries {
              surface: "OS"
              pron_parts { pron: "おー" lex_accent_type: 1 spelling: "O" }
              pron_parts { pron: "えす" lex_accent_type: 1 spelling: "S" }
            }
            entries {
              surface: "os"
              pron_parts { pron: "おーす" }
            }
            entries {
              surface: "I"
              pron_parts { pron: "あい" lex_accent_type: 1 }
            }
            entries {
              surface: "I"
              pron_parts { pron: "いち" }
            }
            """, textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "i"
              pron_parts { pron: "あい" lex_accent_type: 1 }
            }
            """, extractedDictionary);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens {
                surface: "i"
                pron_parts { pron: "あい" }
                token_type: COMPOUND
              }
            }
            """, extractedCorpus);
    }
}
