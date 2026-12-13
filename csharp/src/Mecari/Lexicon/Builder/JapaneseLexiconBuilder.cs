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


// C# port of mecari/lexicon/builder/japanese_lexicon_builder.h/.cc.

using System.Globalization;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Collections;
using Mecari.Deps.Marisa;
using Mecari.Lexicon.Builder.FieldEncoders;
using Mecari.MecabMozc;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Builder.Encoders;
using EntryListTrieFb = global::subako_nlp.hamlex.EntryListTrieFb;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;
using JapanesePronunciationListDataFb = global::mecari.JapanesePronunciationListDataFb;
using TagsMask = Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask;
using TagsMaskEncoder = Subako.Nlp.Hamlex.Builder.EncoderTypeAlias<
    Subako.Nlp.Hamlex.Builder.Encoders.Varint32Encoder, uint, Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask>;

namespace Mecari.Lexicon.Builder;

public static class JapaneseLexiconBuilder
{
    private const double kKByte = 1024.0;
    private const double kMByte = kKByte * kKByte;

    private static string DataSizeDebugString1fM(int size) =>
        (size / kMByte).ToString("F1", CultureInfo.InvariantCulture) + "M";

    private static string DataSizeDebugString2fM(ArraySegment<byte>? data) =>
        data is { } d ? (d.Count / kMByte).ToString("F2", CultureInfo.InvariantCulture) + "M" : "0";

    private static string DataSizeDebugString(JapanesePronunciationListDataFb? data)
    {
        if (data is not { } d) return "0";
        return "trie=" + DataSizeDebugString1fM(d.TrieLength) + " spelling_to_trie_index=" +
               DataSizeDebugString1fM(d.SpellingToTrieIndex!.Value.ArrayLength);
    }

    private static string DataSizeDebugString(EntryListTrieFb data) =>
        "trie=" + DataSizeDebugString1fM(data.TrieDataLength) +
        " entries=" + DataSizeDebugString2fM(data.GetEntryListDataBytes()) +
        " entry_offsets=" + DataSizeDebugString2fM(data.GetEntryListOffsetsBytes());

    private static string DataSizeDebugString(HamlexJapaneseLexiconDataFb data) =>
        "entry_list_trie=(" + DataSizeDebugString(data.EntryListTrie!.Value) + ") pronunciation_data=(" +
        DataSizeDebugString(data.PronunciationData) + ")";

    private sealed class SpellingsData
    {
        private SpellingsData(int size, TrieBuilderResult trieBuilderResult)
        {
            Size = size;
            TrieBuilderResult = trieBuilderResult;
        }

        public TrieBuilderResult TrieBuilderResult { get; }

        public int Size { get; }

        private static List<byte[]> GetSpellings(TextDictionary proto)
        {
            var result = new List<byte[]>();
            foreach (Token entry in proto.Entries) result.Add(Encoding.UTF8.GetBytes(entry.Surface));
            result.Sort(ByteArrayComparer.Instance);
            var unique = new List<byte[]>(result.Count);
            foreach (byte[] spelling in result)
            {
                if (unique.Count == 0 || !ByteArrayComparer.Instance.Equals(unique[^1], spelling)) unique.Add(spelling);
            }
            return unique;
        }

        public static SpellingsData Build(TextDictionary proto)
        {
            List<byte[]> spellings = GetSpellings(proto);
            const int spellingsTrieOptions = (int)NodeOrder.Label | (int)CacheLevel.Tiny | (int)TailMode.Binary;
            return new SpellingsData(
                spellings.Count,
                TrieBuilder.BuildWithSmallestsOptions(spellings, [spellingsTrieOptions | 3, spellingsTrieOptions | 4]));
        }
    }

    private static List<(byte[] Spelling, List<Token> Entries)> GroupBySpelling(TextDictionary proto)
    {
        var map = new Dictionary<byte[], List<Token>>(ByteArrayComparer.Instance);
        foreach (Token entry in proto.Entries)
        {
            if (entry.Surface.Length == 0) continue;
            byte[] surface = Encoding.UTF8.GetBytes(entry.Surface);
            if (!map.TryGetValue(surface, out List<Token>? entries))
            {
                entries = [];
                map.Add(surface, entries);
            }
            entries.Add(entry);
        }
        var result = new List<(byte[] Spelling, List<Token> Entries)>(map.Count);
        foreach (var (spelling, entries) in map) result.Add((spelling, entries));
        result.Sort((a, b) => ByteArrayComparer.Instance.Compare(a.Spelling, b.Spelling));
        return result;
    }

    private static JapanesePronunciationListDataBuilderResult BuildPronunciationData(
        TrieBuilderResult spellingsTrie, List<(byte[] Spelling, List<Token> Entries)> entriesPerSpelling)
    {
        var builder = new JapanesePronunciationListDataBuilder(spellingsTrie);
        foreach (var (_, entries) in entriesPerSpelling) builder.Add(entries);
        return builder.Build();
    }

    private static Offset<HamlexJapaneseLexiconDataFb> Build(FlatBufferBuilder fbb, TextDictionary textDictionary,
                                                              bool populateMecabContextInfo,
                                                              CompileJapaneseLexiconStats? stats)
    {
        SpellingsData spellingsData = SpellingsData.Build(textDictionary);
        if (stats is not null) stats.Spellings = spellingsData.Size;

        List<(byte[] Spelling, List<Token> Entries)> entriesPerSpelling = GroupBySpelling(textDictionary);

        var entryListTrieBuilder = EntryListTrieBuilder.Create(
            spellingsData.TrieBuilderResult,
            new FieldsEncoder<TagsMaskEncoder, TagsMask, JapaneseMecabContextInfoEncoder, DictionaryMecabContextInfo>(
                HamlexJapaneseLexiconData.TagMaskId, new TagsMaskEncoder(new Varint32Encoder()),
                HamlexJapaneseLexiconData.MecabContextInfoId, new JapaneseMecabContextInfoEncoder()));
        var statsEntriesPerTag = new SortedDictionary<Token.Types.DictionaryTag, int>();
        for (int spellingIndex = 0; spellingIndex < entriesPerSpelling.Count; ++spellingIndex)
        {
            List<Token> entries = entriesPerSpelling[spellingIndex].Entries;
            if (stats is not null) stats.Entries += entries.Count;

            using var entryListBuilder = entryListTrieBuilder.Add();
            foreach (Token entry in entries)
            {
                using var entryBuilder = entryListBuilder.AddEntry();
                if (entry.Tags.Count != 0)
                {
                    byte tagsMask = 0;
                    foreach (Token.Types.DictionaryTag tag in entry.Tags)
                    {
                        JapaneseDictionaryTag dictTag = JapaneseDictionaryTags.FromProto((int)tag);
                        tagsMask |= (byte)dictTag;
                        statsEntriesPerTag[tag] = statsEntriesPerTag.GetValueOrDefault(tag) + 1;
                    }
                    entryBuilder.Encode0(new TagsMask(tagsMask));
                }
                if (populateMecabContextInfo && (entry.Cost != 0 || entry.Lid != 0 || entry.Rid != 0))
                {
                    entryBuilder.Encode1(new DictionaryMecabContextInfo(unchecked((short)entry.Cost), entry.Lid,
                                                                        entry.Rid));
                }
            }
            if (stats is not null && entryListBuilder.IsSingleEmptyEntry())
            {
                stats.EmptyEntryLists += 1;
            }
        }

        if (stats is not null)
        {
            foreach (var (tag, count) in statsEntriesPerTag)
            {
                stats.EntriesPerTag.Add(new CompileJapaneseLexiconStats.Types.TagStats { Tag = tag, Count = count });
            }
        }

        Offset<EntryListTrieFb> entryListTrieFb =
            entryListTrieBuilder.Build(out int duplicateEntryLists).ToFlatBuffer(fbb);
        if (stats is not null) stats.DuplicateEntryLists = duplicateEntryLists;

        Offset<JapanesePronunciationListDataFb> pronunciationDataFb = default;
        if (entriesPerSpelling.Count != 0)
        {
            JapanesePronunciationListDataBuilderResult pronunciationData =
                BuildPronunciationData(spellingsData.TrieBuilderResult, entriesPerSpelling);
            if (stats is not null) stats.UniquePronunciationLists = pronunciationData.UniqueSize();

            pronunciationDataFb = pronunciationData.ToFlatBuffer(fbb);
        }

        Offset<HamlexJapaneseLexiconDataFb> result =
            HamlexJapaneseLexiconDataFb.CreateHamlexJapaneseLexiconDataFb(fbb, entryListTrieFb, pronunciationDataFb);
        if (stats is not null)
        {
            stats.DataSizeDebugString = DataSizeDebugString(
                new HamlexJapaneseLexiconDataFb().__assign(fbb.DataBuffer.Length - result.Value, fbb.DataBuffer));
        }
        return result;
    }

    // C++ `CompileJapaneseLexicon`.
    public static Offset<HamlexJapaneseLexiconDataFb> CompileJapaneseLexicon(
        FlatBufferBuilder fbb, TextDictionary textDictionary, bool useReadingInsteadOfPron = false,
        bool populateMecabContextInfo = false, JapaneseLexiconSurfaceFilter? filter = null,
        CompileJapaneseLexiconStats? stats = null)
    {
        TextDictionary normalizedTextDictionary = JapaneseLexiconNormalizer.NormalizeJapaneseLexicon(
            textDictionary,
            new NormalizeJapaneseLexiconOptions
            {
                UseReadingInsteadOfPron = useReadingInsteadOfPron,
                RemoveMecabInfo = !populateMecabContextInfo,
                Filter = filter ?? JapaneseLexiconNormalizer.SurfaceNoFilter,
            });
        return Build(fbb, normalizedTextDictionary, populateMecabContextInfo, stats);
    }

    // C++ `BuildHamlexJapaneseLexicon`. Like C++, `filter` is not used.
    public static HamlexJapaneseLexicon BuildHamlexJapaneseLexicon(
        TextDictionary textDictionary, bool useReadingInsteadOfPron = false, bool populateMecabContextInfo = false,
        JapaneseLexiconSurfaceFilter? filter = null)
    {
        _ = filter;
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> data =
            CompileJapaneseLexicon(fbb, textDictionary, useReadingInsteadOfPron, populateMecabContextInfo);
        fbb.Finish(data.Value);
        return HamlexJapaneseLexicon.From(fbb.SizedByteArray());
    }
}
