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


// C# port of mecari/lexicon/builder/japanese_dictionary_prune.h/.cc.

using Mecari.Deps.Icu;
using Subako.Nlp.Unicode;

namespace Mecari.Lexicon.Builder;

public static class JapaneseDictionaryPrune
{
    // Returns the extracted LSEQ dictionary (C++ `lseq_dictionary` output
    // argument). Throws `StatusException` on errors.
    public static TextDictionary DictionaryPrune(TextDictionary textDictionary, TrainingCorpus trainingCorpus)
    {
        Lexicon.DictionaryPrune.RemoveUnnecessaryVocab(trainingCorpus, textDictionary);
        TextDictionary lseqDictionary =
            JapaneseDictionaryExtractLseq.DictionaryExtractLseq(textDictionary, trainingCorpus);
        Lexicon.DictionaryPrune.CaseFoldDictionary(textDictionary);
        return lseqDictionary;
    }

    private static bool IsLetter(int cp) => (UChar.GetCategoryMask(cp) & UGcMask.L) != 0;

    private static bool IsKanaOrKanji(int cp)
    {
        if (cp == 'ー') return true;
        UErrorCode err = UErrorCode.ZeroError;
        UScriptCode script = UScript.GetScript(cp, ref err);
        return script == UScriptCode.Katakana || script == UScriptCode.Hiragana || script == UScriptCode.Han;
    }

    private static bool ContainsNonKanaOrKanjiLetter(string text)
    {
        ReadOnlySpan<byte> utf8 = System.Text.Encoding.UTF8.GetBytes(text);
        while (!utf8.IsEmpty)
        {
            int cp = Utf8Decode.UnsafeConsumeFirstUtf8CodePoint(ref utf8);
            if (IsLetter(cp) && !IsKanaOrKanji(cp)) return true;
        }
        return false;
    }

    public static void DictionaryPruneForTenji(TextDictionary textDictionary, TrainingCorpus trainingCorpus,
                                               TrainingCorpus testCorpus)
    {
        var prunedIndices = new List<int>();
        for (int i = 0; i < textDictionary.Entries.Count; ++i)
        {
            Token entry = textDictionary.Entries[i];
            if (ContainsNonKanaOrKanjiLetter(entry.Surface))
            {
                prunedIndices.Add(i);
            }
        }

        // Mark the pruned entries with an unknown pron.
        foreach (TrainingCorpus corpus in new[] { trainingCorpus, testCorpus })
        {
            foreach (AnnotatedSentence sentence in corpus.Sentences)
            {
                foreach (Token token in sentence.Tokens)
                {
                    if (ContainsNonKanaOrKanjiLetter(token.Surface))
                    {
                        token.PronParts.Clear();
                        token.PronParts.Add(new Token.Types.PronPart { Pron = "*" });
                        token.TokenType = Token.Types.TokenType.Literal;
                    }
                }
            }
        }

        ProtoUtil.RemoveAt(textDictionary.Entries, prunedIndices);
    }
}
