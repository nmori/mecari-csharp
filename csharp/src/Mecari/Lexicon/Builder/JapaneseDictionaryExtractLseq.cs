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

// C# port of mecari/lexicon/builder/japanese_dictionary_extract_lseq.h/.cc.
//
// Deviation: the C++ `flat_hash_map` of surfaces (unspecified order) is
// enumerated in insertion order and the unambiguous indices are sorted with a
// stable bytewise sort by surface.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Semiotic;

namespace Mecari.Lexicon.Builder;

public static class JapaneseDictionaryExtractLseq
{
    private static string ToLseq(string surface)
    {
        var output = new StringBuilder();
        foreach (byte c in Encoding.UTF8.GetBytes(surface))
        {
            PronAndLexAccent verbalization = JapaneseAsciiVerbalization.VerbalizeAsciiLetter(c)!.Value;
            output.Append(Encoding.UTF8.GetString(verbalization.Pron.Span));
        }
        return output.ToString();
    }

    private static string ConcatTokenProns(Token token)
    {
        var result = new StringBuilder();
        foreach (Token.Types.PronPart part in token.PronParts) result.Append(part.Pron);
        return result.ToString();
    }

    private sealed class LseqTokenIndices
    {
        public List<int> AmbiguousLseqIndices { get; } = [];

        public List<int> UnambiguousLseqIndices { get; } = [];
    }

    private static LseqTokenIndices GetLseqTokenIndices(TextDictionary dictionary)
    {
        var ambiguousSurfaces = new HashSet<string>(StringComparer.Ordinal);
        var surfaceToToken = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        bool IsSingleUnknownNode(string surface)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(surface);
            return utf8.Length == JapaneseLatticePopulator.FindOovSpan(Text.FromUTF8(utf8)).Length;
        }

        for (int idx = 0; idx < dictionary.Entries.Count; ++idx)
        {
            Token entry = dictionary.Entries[idx];
            bool isLseqCandidate = JapaneseLatticePopulator.IsJapaneseLseqCandidate(entry.Surface);

            // We check the uppercase version as well because the analyzer does
            // case-folded lookup for OOV entries, so removing an uppercase LSEQ when a
            // lowercase non-LSEQ exists is not safe: it would always resolve to the
            // lowercase non-LSEQ.
            string upperSurface = AsciiStrToUpper(entry.Surface);
            bool isLseqCandidateUpper = isLseqCandidate || JapaneseLatticePopulator.IsJapaneseLseqCandidate(upperSurface);

            if (!isLseqCandidate && !isLseqCandidateUpper)
            {
                continue;
            }

            if (entry.Keep)
            {
                ambiguousSurfaces.Add(entry.Surface);
                ambiguousSurfaces.Add(upperSurface);
                continue;
            }

            // We cannot remove an entry if the lattice populator would not create a
            // single unknown node for it (e.g. mixed-case words with lower-then-upper
            // like "iOS" that are split by MatchUnknown). Removing such dictionary
            // entries would change the segmentation, causing a training-inference
            // mismatch.
            if (!IsSingleUnknownNode(entry.Surface))
            {
                ambiguousSurfaces.Add(entry.Surface);
                ambiguousSurfaces.Add(upperSurface);
            }

            string pron = ConcatTokenProns(entry);
            if (pron != ToLseq(isLseqCandidate ? entry.Surface : upperSurface))
            {
                ambiguousSurfaces.Add(entry.Surface);
                ambiguousSurfaces.Add(upperSurface);
                continue;
            }

            if (!isLseqCandidate)
            {
                ambiguousSurfaces.Add(entry.Surface);
                continue;
            }

            if (!surfaceToToken.TryGetValue(entry.Surface, out List<int>? indices))
            {
                indices = [];
                surfaceToToken.Add(entry.Surface, indices);
            }
            indices.Add(idx);
        }
        var result = new LseqTokenIndices();
        foreach ((string surface, List<int> tokenIndices) in surfaceToToken)
        {
            if (ambiguousSurfaces.Contains(surface))
            {
                result.AmbiguousLseqIndices.AddRange(tokenIndices);
            }
            else
            {
                result.UnambiguousLseqIndices.AddRange(tokenIndices);
            }
        }
        return result;
    }

    // absl::AsciiStrToUpper.
    private static string AsciiStrToUpper(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length; ++i)
        {
            if (chars[i] is >= 'a' and <= 'z') chars[i] = (char)(chars[i] - 'a' + 'A');
        }
        return new string(chars);
    }

    private static void AddTrainingExample(Token token, TrainingCorpus corpus)
    {
        var sentence = new AnnotatedSentence();
        corpus.Sentences.Add(sentence);
        var trainingToken = new Token { Surface = token.Surface };
        sentence.Tokens.Add(trainingToken);
        trainingToken.PronParts.AddRange(token.PronParts.Select(p => p.Clone()));
        if (trainingToken.PronParts.Count == 1 && trainingToken.PronParts[0].LexAccentType.Count != 0)
        {
            // If there is a single pron part and it has lexical accent,
            // add a pitch accent training example.
            Token.Types.PronPart part = trainingToken.PronParts[0];
            part.Accent ??= new Token.Types.PronPart.Types.Accent();
            part.Accent.BeginGroup = true;
            part.Accent.Type = part.LexAccentType[0];
            int numMoras = JapaneseMoras.LengthInMora(part.Pron);
            if (numMoras < part.Accent.Type)
            {
                string ltsv = CorpusToLtsv.ToLtsv(token, CorpusToLtsv.LtsvDictionaryFlags);
                Console.Error.WriteLine("WARNING: Invalid accent type " + part.Accent.Type + " for a pron with " +
                                        numMoras + " moras:" + ltsv);
                part.Accent.Type = (uint)numMoras;
            }
        }
        foreach (Token.Types.PronPart part in trainingToken.PronParts)
        {
            part.LexAccentType.Clear();
        }
        trainingToken.TokenType = Token.Types.TokenType.Compound;
    }

    private static void TransformToVerbalizedLseq(Token token)
    {
        token.PronParts.Clear();
        byte[] surface = Encoding.UTF8.GetBytes(token.Surface);
        foreach (byte letter in surface)
        {
            var pronPart = new Token.Types.PronPart();
            token.PronParts.Add(pronPart);
            PronAndLexAccent? letterPron = JapaneseAsciiVerbalization.VerbalizeAsciiLetter(letter);
            if (!letterPron.HasValue)
            {
                throw Status.Internal($"Failed to verbalize [{(char)letter}] in [{token.Surface}]");
            }
            pronPart.Pron = Encoding.UTF8.GetString(letterPron.Value.Pron.Span);
            if (surface.Length > 1)
            {
                pronPart.Spelling = ((char)letter).ToString();
            }
            if (letterPron.Value.HasAccent)
            {
                pronPart.LexAccentType.Add(letterPron.Value.Accent);
            }
        }
    }

    // Extracts the unambiguous LSEQ entries of `dictionary` (removed from it)
    // into the returned dictionary (verbalized letter by letter) and adds them
    // as training examples to `corpus`; ambiguous LSEQ entries are verbalized
    // in place. Throws `StatusException` on errors.
    public static TextDictionary DictionaryExtractLseq(TextDictionary dictionary, TrainingCorpus corpus)
    {
        var lseqDictionary = new TextDictionary();
        LseqTokenIndices lseqIndices = GetLseqTokenIndices(dictionary);
        List<int> sortedUnambiguous = [.. lseqIndices.UnambiguousLseqIndices.OrderBy(
            idx => Encoding.UTF8.GetBytes(dictionary.Entries[idx].Surface),
            Mecari.Deps.Collections.ByteArrayComparer.Instance)];
        foreach (int idx in sortedUnambiguous)
        {
            lseqDictionary.Entries.Add(dictionary.Entries[idx].Clone());
        }

        // Normalize unambiguous LSEQs and add them as pitch accent training examples.
        lseqDictionary = JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(
            lseqDictionary, new NormalizeJapaneseLexiconOptions { RemoveMecabInfo = true });
        foreach (Token token in lseqDictionary.Entries)
        {
            AddTrainingExample(token, corpus);
            TransformToVerbalizedLseq(token);
        }

        // Normalize ambiguous LSEQs.
        foreach (int idx in lseqIndices.AmbiguousLseqIndices)
        {
            Token token = dictionary.Entries[idx];
            TransformToVerbalizedLseq(token);
        }

        // Remove unambiguous LSEQs.
        ProtoUtil.RemoveAt(dictionary.Entries, lseqIndices.UnambiguousLseqIndices);

        Console.Error.WriteLine("DictionaryExtractLseq: Extracted " + lseqDictionary.Entries.Count.ToString("N0",
                                    System.Globalization.CultureInfo.InvariantCulture) +
                                " unambiguous LSEQ entries, normalized " +
                                lseqIndices.AmbiguousLseqIndices.Count.ToString("N0",
                                    System.Globalization.CultureInfo.InvariantCulture) + " entries");

        return lseqDictionary;
    }
}
