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


// C# port of mecari/lexicon/dictionary_prune_test.cc.

using Mecari.Lexicon;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.CorpusTesting;

namespace Mecari.Tests.Lexicon;

public class CaseFoldDictionaryTest
{
    [Fact]
    public void BasicTest()
    {
        var textDictionary = new TextDictionary();

        void Add(string surface, string pron) => AddEntry(surface, pron, textDictionary);

        Add("Hello", "1");
        Add("hello", "2");
        Add("WORLD", "3");
        Add("WORLD", "3");  // dup.
        Add("This", "5");
        Add("あいう", "6");
        Add("NO", "7");
        Add("No", "8");  // no case-folded form; should be added
        Add("SYSTEM", "9");
        Add("System", "9");
        Add("LiSA", "10");  // mixed-case, left as-is

        DictionaryPrune.CaseFoldDictionary(textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "Hello"
              pron_parts { pron: "1" }
            }
            entries {
              surface: "hello"
              pron_parts { pron: "2" }
            }
            entries {
              surface: "world"
              pron_parts { pron: "3" }
            }
            entries {
              surface: "this"
              pron_parts { pron: "5" }
            }
            entries {
              surface: "あいう"
              pron_parts { pron: "6" }
            }
            entries {
              surface: "NO"
              pron_parts { pron: "7" }
            }
            entries {
              surface: "No"
              pron_parts { pron: "8" }
            }
            entries {
              surface: "system"
              pron_parts { pron: "9" }
            }
            entries {
              surface: "LiSA"
              pron_parts { pron: "10" }
            }
            entries {
              surface: "no"
              pron_parts { pron: "8" }
            }
            """, textDictionary);
    }

    [Fact]
    public void MultipleSurfacesSamePron()
    {
        var textDictionary = new TextDictionary();
        AddEntry("DON'T", "1", textDictionary);
        AddEntry("Don't", "1", textDictionary);

        DictionaryPrune.CaseFoldDictionary(textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "don't"
              pron_parts { pron: "1" }
            }
            """, textDictionary);
    }

    [Fact]
    public void MultipleSurfacesMultiplePronsMixedCase()
    {
        var textDictionary = new TextDictionary();
        AddEntry("LiSA", "1", textDictionary);
        AddEntry("LISA", "2", textDictionary);

        DictionaryPrune.CaseFoldDictionary(textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "LiSA"
              pron_parts { pron: "1" }
            }
            entries {
              surface: "LISA"
              pron_parts { pron: "2" }
            }
            """, textDictionary);
    }

    [Fact]
    public void SurfacesWithPunctuation()
    {
        var textDictionary = new TextDictionary();
        AddEntry("Dr.", "1", textDictionary);
        AddEntry("Wi-Fi", "2", textDictionary);

        DictionaryPrune.CaseFoldDictionary(textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "Dr."
              pron_parts { pron: "1" }
            }
            entries {
              surface: "Wi-Fi"
              pron_parts { pron: "2" }
            }
            entries {
              surface: "dr."
              pron_parts { pron: "1" }
            }
            entries {
              surface: "wi-fi"
              pron_parts { pron: "2" }
            }
            """, textDictionary);
    }

    [Fact]
    public void MixedCase()
    {
        var textDictionary = new TextDictionary();
        AddEntry("mA", "1", textDictionary);

        DictionaryPrune.CaseFoldDictionary(textDictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "mA"
              pron_parts { pron: "1" }
            }
            """, textDictionary);
    }
}

public class RemoveUnnecessaryVocabTest
{
    [Fact]
    public void BasicTest()
    {
        var textDictionary = new TextDictionary();
        var corpus = new TrainingCorpus();
        var corpusSentence = new AnnotatedSentence();
        corpus.Sentences.Add(corpusSentence);
        AddEntry("A", "a", textDictionary);

        // Remove "A:A" as surface "A" appears in the corpus and its pron is always
        // "a".
        AddEntry("A", "A", textDictionary);
        AddToken("A", "a", corpusSentence);

        // "B:b, B:B" are both kept, as they appear in the corpus.
        AddEntry("B", "b", textDictionary);
        AddEntry("B", "B", textDictionary);
        AddToken("B", "b", corpusSentence);
        AddToken("B", "B", corpusSentence);

        // "C" is kept, as they are not in the corpus.
        // TODO: We want to heuristically disambiguate the pron in this case.
        AddEntry("C", "c", textDictionary);
        AddEntry("C", "C", textDictionary);

        // Kept because it only appears the in the corpus as "*"
        AddEntry("zz", "z", textDictionary);
        AddToken("zz", "*", corpusSentence);

        DictionaryPrune.RemoveUnnecessaryVocab(corpus, textDictionary);
        Assert.Equal(6, textDictionary.Entries.Count);
        Assert.Equal("A", textDictionary.Entries[0].Surface);
        Assert.Equal("a", textDictionary.Entries[0].PronParts[0].Pron);
        Assert.Equal("B", textDictionary.Entries[1].Surface);
        Assert.Equal("b", textDictionary.Entries[1].PronParts[0].Pron);
        Assert.Equal("B", textDictionary.Entries[2].Surface);
        Assert.Equal("B", textDictionary.Entries[2].PronParts[0].Pron);
        Assert.Equal("C", textDictionary.Entries[3].Surface);
        Assert.Equal("c", textDictionary.Entries[3].PronParts[0].Pron);
        Assert.Equal("C", textDictionary.Entries[4].Surface);
        Assert.Equal("C", textDictionary.Entries[4].PronParts[0].Pron);
        Assert.Equal("zz", textDictionary.Entries[5].Surface);
        Assert.Equal("z", textDictionary.Entries[5].PronParts[0].Pron);
    }

    [Fact]
    public void SilAndEmpty()
    {
        var dictionary = new TextDictionary();
        AddEntry("-", "sil-s", dictionary);
        AddEntry("-", "sil-m", dictionary);
        AddEntry("-", SpecialProns.EmptyPron, dictionary);
        TextDictionary originalDictionary = dictionary.Clone();

        var corpus = new TrainingCorpus();
        var sentence = new AnnotatedSentence();
        corpus.Sentences.Add(sentence);
        AddToken("-", SpecialProns.AnySil, sentence).TokenType = Token.Types.TokenType.Compound;
        AddToken("-", SpecialProns.EmptyPron, sentence);
        DictionaryPrune.RemoveUnnecessaryVocab(corpus, dictionary);

        ProtoAssert.EqualsProto(originalDictionary, dictionary);
    }

    [Fact]
    public void SilAndEmptyCompound()
    {
        var dictionary = new TextDictionary();
        AddEntry("-", "sil-s", dictionary);
        AddEntry("-", "sil-m", dictionary);
        AddEntry("[", "sil-s", dictionary);
        AddEntry("[", "sil-m", dictionary);
        AddEntry("[", SpecialProns.EmptyPron, dictionary);
        TextDictionary originalDictionary = dictionary.Clone();

        var corpus = new TrainingCorpus();
        var sentence = new AnnotatedSentence();
        corpus.Sentences.Add(sentence);
        AddToken("-", SpecialProns.EmptyPron, sentence);
        AddToken("[", "sil-s", sentence);
        AddToken("-[", SpecialProns.AnySil, sentence).TokenType = Token.Types.TokenType.Compound;
        DictionaryPrune.RemoveUnnecessaryVocab(corpus, dictionary);

        ProtoAssert.EqualsProto(originalDictionary, dictionary);
    }

    [Fact]
    public void CaseInsensitive()
    {
        var dictionary = new TextDictionary();
        AddEntry("sr", "しにあ", dictionary);
        TextDictionary originalDictionary = dictionary.Clone();

        var corpus = new TrainingCorpus();
        var sentence = new AnnotatedSentence();
        corpus.Sentences.Add(sentence);
        AddToken("Sr", "しにあ", sentence);
        DictionaryPrune.RemoveUnnecessaryVocab(corpus, dictionary);

        ProtoAssert.EqualsProto(originalDictionary, dictionary);
    }
}
