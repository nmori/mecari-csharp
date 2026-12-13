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


// C# port of mecari/lexicon/dictionary_prune.h/.cc.
//
// Deviation: in `MergeSamePronTokens`, the C++ `flat_hash_map` of `keep`
// surfaces (unspecified iteration order) is enumerated in insertion order.

using System.Text;
using Mecari.Deps.Collections;
using Mecari.Deps.Re2;
using Subako.Nlp.Unicode;

namespace Mecari.Lexicon;

public static class DictionaryPrune
{
    private static string JoinPronsWithSpace(Token token) =>
        string.Join(" ", token.PronParts.Select(pronPart => pronPart.Pron));

    private static string FoldCase(string text) =>
        Encoding.UTF8.GetString(Utf8CaseFolding.Utf8FoldCase(Encoding.UTF8.GetBytes(text)));

    private static bool AllSamePron(List<Token> tokens)
    {
        Token first = tokens[0];
        for (int i = 1; i < tokens.Count; ++i)
        {
            Token token = tokens[i];
            if (token.PronParts.Count != first.PronParts.Count) return false;
            for (int j = 0; j < first.PronParts.Count; ++j)
            {
                if (token.PronParts[j].Pron != first.PronParts[j].Pron) return false;
            }
        }
        return true;
    }

    private static void AddTags(IEnumerable<Token.Types.DictionaryTag> tags, HashSet<Token.Types.DictionaryTag> output)
    {
        foreach (Token.Types.DictionaryTag tag in tags) output.Add(tag);
    }

    private static void SetTags(HashSet<Token.Types.DictionaryTag> tags,
                                Google.Protobuf.Collections.RepeatedField<Token.Types.DictionaryTag> output)
    {
        var sortedTags = new List<Token.Types.DictionaryTag>(tags);
        sortedTags.Sort();
        output.Clear();
        output.AddRange(sortedTags);
    }

    private static void MergeSamePronTokens(string foldedSurface, List<Token> tokens, HashSet<Token> toRemove,
                                            TextDictionary textDictionary)
    {
        var surfaceToKeepIndices = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (int i = 0; i < tokens.Count; ++i)
        {
            if (tokens[i].Keep)
            {
                if (!surfaceToKeepIndices.TryGetValue(tokens[i].Surface, out List<int>? indices))
                {
                    indices = [];
                    surfaceToKeepIndices.Add(tokens[i].Surface, indices);
                }
                indices.Add(i);
            }
        }
        void MergeWithFilter(Token output, Func<Token, bool> filterFn)
        {
            var tags = new HashSet<Token.Types.DictionaryTag>();
            AddTags(output.Tags, tags);
            for (int i = 0; i < tokens.Count; ++i)
            {
                if (!filterFn(tokens[i])) continue;
                AddTags(tokens[i].Tags, tags);
                toRemove.Add(tokens[i]);
            }
            SetTags(tags, output.Tags);
        }

        if (surfaceToKeepIndices.Count == 0 ||
            (surfaceToKeepIndices.Count == 1 && surfaceToKeepIndices.First().Key == foldedSurface))
        {
            // Simple case: Merge everything into a single token.
            int keepIndex = surfaceToKeepIndices.Count == 0 ? 0 : surfaceToKeepIndices.First().Value[0];
            Token keepToken = tokens[keepIndex];
            keepToken.Surface = foldedSurface;
            MergeWithFilter(keepToken, token => !ReferenceEquals(token, keepToken));
        }
        else
        {
            // Multiple `keep` tokens with different surfaces: Merge per-surface.
            foreach ((string _, List<int> keepIndices) in surfaceToKeepIndices)
            {
                Token keepToken = tokens[keepIndices[0]];
                MergeWithFilter(keepToken, token => !ReferenceEquals(token, keepToken) &&
                                                    token.Surface == keepToken.Surface);
            }

            // If there was no folded `keep` surface, create one.
            if (!surfaceToKeepIndices.ContainsKey(foldedSurface))
            {
                Token caseFolded = tokens[surfaceToKeepIndices.First().Value[0]].Clone();
                textDictionary.Entries.Add(caseFolded);
                caseFolded.Keep = false;
                caseFolded.Surface = foldedSurface;
                var tags = new HashSet<Token.Types.DictionaryTag>();
                for (int i = 0; i < tokens.Count; ++i)
                {
                    AddTags(tokens[i].Tags, tags);
                    if (!tokens[i].Keep) toRemove.Add(tokens[i]);
                }
                SetTags(tags, caseFolded.Tags);
            }
        }
    }

    private static readonly Re2Regex MixedCase = new(@"\p{Ll}\p{Lu}");

    public static void CaseFoldDictionary(TextDictionary textDictionary)
    {
        var dic = new SortedDictionary<byte[], List<Token>>(ByteArrayComparer.Instance);
        foreach (Token token in textDictionary.Entries)
        {
            if (!Util.IsCaseSensitive(token.Surface)) continue;
            byte[] folded = Utf8CaseFolding.Utf8FoldCase(Encoding.UTF8.GetBytes(token.Surface));
            if (!dic.TryGetValue(folded, out List<Token>? list))
            {
                list = [];
                dic.Add(folded, list);
            }
            list.Add(token);
        }

        bool IsSingleUnknownNode(string surface)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(surface);
            Text text = Text.FromUTF8(utf8);
            return utf8.Length == JapaneseLatticePopulator.FindOovSpan(text).Length;
        }

        static bool HasLowerUpper(string surface) => Re2Regex.PartialMatch(surface, MixedCase);

        static bool IsCapitalized(Token token, ReadOnlySpan<byte> folded)
        {
            ReadOnlySpan<byte> folded0 = Utf8Decode.UnsafeFirstUtf8CodePointSlice(folded);
            ReadOnlySpan<byte> surface = Encoding.UTF8.GetBytes(token.Surface);
            // case-folded == decapitalized?
            ReadOnlySpan<byte> surface0 = Utf8Decode.UnsafeFirstUtf8CodePointSlice(surface);
            byte[] foldedSurface0 = Utf8CaseFolding.Utf8FoldCase(surface0);
            return folded0.SequenceEqual(foldedSurface0) &&
                   folded[folded0.Length..].SequenceEqual(surface[surface0.Length..]);
        }

        var toRemove = new HashSet<Token>(ReferenceEqualityComparer.Instance);
        int numAdded = 0;
        foreach ((byte[] foldedBytes, List<Token> tokens) in dic)
        {
            string folded = Encoding.UTF8.GetString(foldedBytes);
            var surfaces = new HashSet<string>(StringComparer.Ordinal);
            foreach (Token token in tokens) surfaces.Add(token.Surface);

            // All the surfaces have the same pron?
            // Merge the tokens if all the surfaces would be processed as a single
            // unknown node.
            bool allSamePron = AllSamePron(tokens);
            if (allSamePron && surfaces.All(IsSingleUnknownNode))
            {
                MergeSamePronTokens(folded, tokens, toRemove, textDictionary);
                continue;
            }

            // Add case-folded if not present (derived from capitalized).
            if (surfaces.Contains(folded)) continue;

            // If tokens that have code points from different scripts, it may be
            // dangerous to case-fold them, e.g. "kΩ" is kilo-ohms but "kω" is not.
            if (Util.IsMultipleScripts(foldedBytes)) continue;

            // All same pron, no case-folded version present, and isn't a single unknown
            // node. Add case-folded version.
            if (allSamePron)
            {
                Token? safeToFold = null;
                foreach (Token token in tokens)
                {
                    // Tokens such as "mA" are not safe to fold.
                    // E.g. "mA" is milli-amperes but "ma" is not.
                    if (HasLowerUpper(token.Surface)) continue;
                    safeToFold = token;
                    break;
                }
                if (safeToFold != null)
                {
                    Token caseFolded = safeToFold.Clone();
                    textDictionary.Entries.Add(caseFolded);
                    ++numAdded;
                    caseFolded.Surface = folded;
                    continue;
                }
            }

            foreach (Token token in tokens)
            {
                // Add a case-folded entry from each capitalized entry.
                if (!IsCapitalized(token, foldedBytes)) continue;
                Token caseFolded = token.Clone();
                textDictionary.Entries.Add(caseFolded);
                ++numAdded;
                caseFolded.Surface = folded;
            }
        }

        var indicesToRemove = new List<int>();
        int index = 0;
        foreach (Token token in textDictionary.Entries)
        {
            if (toRemove.Contains(token)) indicesToRemove.Add(index);
            ++index;
        }
        ProtoUtil.RemoveAt(textDictionary.Entries, indicesToRemove);

        Console.Error.WriteLine("CaseFoldDictionary: Added " + numAdded + ", removed " + indicesToRemove.Count);
    }

    public static void RemoveUnnecessaryVocab(TrainingCorpus trainingCorpus, TextDictionary textDictionary)
    {
        var corpusSurfaceProns = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (AnnotatedSentence sentence in trainingCorpus.Sentences)
        {
            foreach (Token token in sentence.Tokens)
            {
                if (SpecialProns.IsUnkToken(token)) continue;
                string foldedSurface = FoldCase(token.Surface);
                if (!corpusSurfaceProns.TryGetValue(foldedSurface, out HashSet<string>? prons))
                {
                    prons = new HashSet<string>(StringComparer.Ordinal);
                    corpusSurfaceProns.Add(foldedSurface, prons);
                }
                prons.Add(JoinPronsWithSpace(token));
            }
        }

        var output = new TextDictionary();
        foreach (Token token in textDictionary.Entries)
        {
            // Never remove sil and empty prons.
            // These prons may be part of COMPOUND sil tokens in the corpus.
            //
            // Rather than trying to detect them, we simply never remove them,
            // because all the sil and empty entries we have have been added manually
            // anyway.
            if (token.Keep ||
                (token.PronParts.Count == 1 &&
                 (token.PronParts[0].Pron.StartsWith(SpecialProns.AnySil, StringComparison.Ordinal) ||
                  token.PronParts[0].Pron == SpecialProns.EmptyPron)))
            {
                output.Entries.Add(token);
                continue;
            }

            string foldedSurface = FoldCase(token.Surface);
            if (corpusSurfaceProns.TryGetValue(foldedSurface, out HashSet<string>? corpusProns))
            {
                // Seen in the corpus but never with this pron.
                if (corpusProns.Count != 0)
                {
                    string pron = JoinPronsWithSpace(token);
                    if (!corpusProns.Contains(pron))
                    {
                        // VLOG(1) << "Removing unnecessary vocab: " << ltsv;
                        continue;
                    }
                }
            }
            output.Entries.Add(token);
        }

        int numRemoved = textDictionary.Entries.Count - output.Entries.Count;
        if (numRemoved > 0)
        {
            Console.Error.WriteLine(
                "Removed " + numRemoved +
                " prons from the dictionary that were never seen in the training data for surfaces seen in " +
                "training data with other non-* prons");
        }

        textDictionary.Entries.Clear();
        textDictionary.Entries.AddRange(output.Entries);
    }
}
