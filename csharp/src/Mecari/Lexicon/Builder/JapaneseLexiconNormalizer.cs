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


// C# port of mecari/lexicon/builder/japanese_lexicon_normalizer.h/.cc.

using System.Text;
using Google.Protobuf;
using Mecari.Deps.Collections;

namespace Mecari.Lexicon.Builder;

// Surface filter (C++ `absl::FunctionRef<bool(absl::string_view surface)>`).
// `surface` is UTF-8.
public delegate bool JapaneseLexiconSurfaceFilter(ReadOnlySpan<byte> surface);

public sealed class NormalizeJapaneseLexiconOptions
{
    // If true, `reading_parts` is used instead of `pron_parts` to populate
    // the pronunciations.
    public bool UseReadingInsteadOfPron { get; init; }

    // If true, `pos`, `lid`, `rid`, and `cost` are removed.
    public bool RemoveMecabInfo { get; init; }

    //  Only spellings for which the filter returns true are included.
    public JapaneseLexiconSurfaceFilter Filter { get; init; } = JapaneseLexiconNormalizer.SurfaceNoFilter;
}

public static class JapaneseLexiconNormalizer
{
    // C++ `JapaneseLexiconSurfaceNoFilter`.
    public static bool SurfaceNoFilter(ReadOnlySpan<byte> surface) => true;

    private sealed class MergedAttributes
    {
        // MergedTags
        private byte _tagsMask;

        // MergedAccents
        private List<List<uint>> _partsAccents = [];

        // MergedKeep
        private bool _keep;

        // MergedSummaries
        private readonly List<string> _summaries = [];

        public void Extract(Token token)
        {
            // MergedTags
            foreach (Token.Types.DictionaryTag tag in token.Tags)
            {
                _tagsMask |= (byte)JapaneseDictionaryTags.FromProto((int)tag);
            }
            token.Tags.Clear();

            // MergedAccents
            int numParts = token.PronParts.Count;
            _partsAccents = new List<List<uint>>(numParts);
            for (int i = 0; i < numParts; ++i)
            {
                Token.Types.PronPart pronPart = token.PronParts[i];
                _partsAccents.Add([.. pronPart.LexAccentType]);
                pronPart.LexAccentType.Clear();
            }

            // MergedKeep
            _keep = token.Keep;
            token.Keep = false;

            // MergedSummaries
            if (token.Summary.Length != 0)
            {
                _summaries.Add(token.Summary);
                token.Summary = "";
            }
        }

        public void Merge(MergedAttributes other)
        {
            _tagsMask |= other._tagsMask;
            for (int i = 0; i < _partsAccents.Count; ++i)
            {
                _partsAccents[i].AddRange(other._partsAccents[i]);
                other._partsAccents[i].Clear();
            }
            _keep |= other._keep;
            _summaries.AddRange(other._summaries);
            other._summaries.Clear();
        }

        public void SetOnToken(Token token)
        {
            // MergedTags
            byte dupTags = 0;
            int mask = _tagsMask;
            while (mask != 0)
            {
                int bit = mask & -mask;  // Get the rightmost set bit.
                mask -= bit;
                if ((dupTags & bit) == 1) continue;
                dupTags |= (byte)bit;
                token.Tags.Add(JapaneseDictionaryTags.ToProto((JapaneseDictionaryTag)bit));
            }

            // MergedAccents
            for (int i = 0; i < token.PronParts.Count; ++i)
            {
                List<uint> accents = _partsAccents[i];
                accents.Sort();
                RepeatedFieldAssignUnique(token.PronParts[i].LexAccentType, accents);
            }

            // MergedKeep
            if (_keep) token.Keep = true;

            // MergedSummaries
            if (_summaries.Count != 0) token.Summary = string.Join(", ", _summaries);
        }

        private static void RepeatedFieldAssignUnique(Google.Protobuf.Collections.RepeatedField<uint> field,
                                                      List<uint> sorted)
        {
            field.Clear();
            for (int i = 0; i < sorted.Count; ++i)
            {
                if (i > 0 && sorted[i] == sorted[i - 1]) continue;
                field.Add(sorted[i]);
            }
        }
    }

    private static bool HasNonStarPron(Token token)
    {
        foreach (Token.Types.PronPart pronPart in token.PronParts)
        {
            if (pronPart.Pron != "*") return true;
        }
        return false;
    }

    private static List<Token> MergeAttributes(SortedSet<byte[]> serializedTokens,
                                               List<string> skippedStarPronSurfaces)
    {
        var tokenToAttributes = new SortedDictionary<byte[], MergedAttributes>(ByteArrayComparer.Instance);
        bool hasPron = false;

        foreach (byte[] serializedToken in serializedTokens)
        {
            Token token = Token.Parser.ParseFrom(serializedToken);
            var tokenAttributes = new MergedAttributes();
            tokenAttributes.Extract(token);
            hasPron = hasPron || HasNonStarPron(token);
            byte[] key = token.ToByteArray();
            if (tokenToAttributes.TryGetValue(key, out MergedAttributes? entry))
            {
                entry.Merge(tokenAttributes);
            }
            else
            {
                tokenToAttributes.Add(key, tokenAttributes);
            }
        }

        var result = new List<Token>();
        foreach (var (serializedToken, attributes) in tokenToAttributes)
        {
            Token token = Token.Parser.ParseFrom(serializedToken);
            if (hasPron && token.PronParts.Count != 0 && !HasNonStarPron(token))
            {
                skippedStarPronSurfaces.Add(token.Surface);
                continue;
            }
            attributes.SetOnToken(token);
            result.Add(token);
        }

        return result;
    }

    private static void ClearStarPron(Token token)
    {
        if (token.PronParts.Count != 0 && !HasNonStarPron(token))
        {
            token.PronParts.Clear();
        }
    }

    private static void ClearMecabInfo(Token token)
    {
        token.Pos = "";
        token.Lid = 0;
        token.Rid = 0;
        token.Cost = 0;
    }

    private static SortedDictionary<byte[], SortedSet<byte[]>> BuildMap(TextDictionary input,
                                                                         bool useReadingInsteadOfPron,
                                                                         bool removeMecabInfo)
    {
        var result = new SortedDictionary<byte[], SortedSet<byte[]>>(ByteArrayComparer.Instance);
        foreach (Token token in input.Entries)
        {
            Token tokenCopy = token.Clone();
            if (token.ReadingParts.Count != 0)
            {
                if (useReadingInsteadOfPron || token.PronParts.Count == 0)
                {
                    tokenCopy.PronParts.Clear();
                    ProtoUtil.ExtractAndAppendElements(tokenCopy.ReadingParts, tokenCopy.PronParts);
                }
                else
                {
                    tokenCopy.ReadingParts.Clear();
                }
            }
            if (removeMecabInfo) ClearMecabInfo(tokenCopy);
            byte[] surface = Encoding.UTF8.GetBytes(token.Surface);
            if (!result.TryGetValue(surface, out SortedSet<byte[]>? set))
            {
                set = new SortedSet<byte[]>(ByteArrayComparer.Instance);
                result.Add(surface, set);
            }
            set.Add(tokenCopy.ToByteArray());
        }
        return result;
    }

    // C++ `NormalizeJapaneseLexicon`.
    public static TextDictionary NormalizeJapaneseLexicon(TextDictionary input,
                                                          NormalizeJapaneseLexiconOptions? options = null)
    {
        options ??= new NormalizeJapaneseLexiconOptions();
        var result = new TextDictionary();
        SortedDictionary<byte[], SortedSet<byte[]>> map =
            BuildMap(input, options.UseReadingInsteadOfPron, options.RemoveMecabInfo);

        var skippedStarPronSurfaces = new List<string>();
        foreach (var (surface, serializedEntries) in map)
        {
            if (!options.Filter(surface)) continue;
            result.Entries.AddRange(MergeAttributes(serializedEntries, skippedStarPronSurfaces));
        }

        foreach (Token entry in result.Entries)
        {
            ClearStarPron(entry);
        }

        if (skippedStarPronSurfaces.Count != 0)
        {
            Console.Error.WriteLine(
                "Assigning both * and valid pron to one surface is not allowed. Skipped " +
                skippedStarPronSurfaces.Count + " entries: " + string.Join(", ", skippedStarPronSurfaces));
        }

        return result;
    }
}
