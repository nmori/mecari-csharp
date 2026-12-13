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


// C# port of mecari/lexicon/japanese_lexicon.h/.cc.
//
// Lookups are allocation-free when a reusable `HamlexJapaneseLexicon.Agent`
// is passed (one per thread): spellings and pronunciations are then views of
// the agent's buffers, valid until the agent is used for the next lookup (for
// search results: until the results enumerator moves to the next spelling).
// Without an agent, spellings and pronunciations are copied (like C++, which
// copies them into `std::string`s), and results stay valid.
//
// Typical hot-path use (C++ `for (auto [surface, values] :
// dictionary->PrefixSearch(prefix))`):
//
//     foreach (HamlexJapaneseLexicon.SpellingEntries match in lexicon.PrefixSearch(prefix, agent))
//     {
//         foreach (HamlexJapaneseLexicon.Entry entry in match.Entries)
//         {
//             foreach (var part in entry.Pronunciation) { ... part.CopyPronTo(...) ... }
//             ... entry.Tags ... entry.MecabContextInfo ...
//         }
//     }

using System.Text;
using Mecari.Internal;
using Mecari.MecabMozc;
using Subako.Nlp.Hamlex;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;
using LexiconEntryListTrie = Subako.Nlp.Hamlex.EntryListTrie<
    Subako.Nlp.Hamlex.FieldsDecoder<
        Subako.Nlp.Hamlex.DecoderTypeAlias<Subako.Nlp.Hamlex.Decoders.Varint32Decoder, uint,
                                           Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask>,
        Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask,
        Mecari.Lexicon.FieldDecoders.JapaneseMecabContextInfoDecoder,
        Mecari.MecabMozc.DictionaryMecabContextInfo>,
    Subako.Nlp.Hamlex.FieldValue<Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask,
                                 Mecari.MecabMozc.DictionaryMecabContextInfo>>;
using LexiconEntryListDecoder = Subako.Nlp.Hamlex.EntryListDecoder<
    Subako.Nlp.Hamlex.FieldsDecoder<
        Subako.Nlp.Hamlex.DecoderTypeAlias<Subako.Nlp.Hamlex.Decoders.Varint32Decoder, uint,
                                           Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask>,
        Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask,
        Mecari.Lexicon.FieldDecoders.JapaneseMecabContextInfoDecoder,
        Mecari.MecabMozc.DictionaryMecabContextInfo>,
    Subako.Nlp.Hamlex.FieldValue<Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask,
                                 Mecari.MecabMozc.DictionaryMecabContextInfo>>;
using MarisaAgent = Mecari.Deps.Marisa.Agent;
using PronunciationPart = Mecari.Lexicon.JapanesePronunciationListData.PronunciationPart;
using PronunciationParts = Mecari.Lexicon.JapanesePronunciationListData.PronunciationParts;
using Pronunciations = Mecari.Lexicon.JapanesePronunciationListData.Pronunciations;

namespace Mecari.Lexicon;

// Japanese lexicon, powered by Hamlex core.
public sealed class HamlexJapaneseLexicon
{
    // Reusable lookup buffers. Not thread-safe: use one agent per thread.
    public sealed class Agent
    {
        internal MarisaAgent SpellingAgent { get; } = new();

        internal MarisaAgent PronAgent { get; } = new();
    }

    public readonly struct Entry
    {
        public Entry(PronunciationParts pronunciation, byte tags, DictionaryMecabContextInfo? mecabContextInfo)
        {
            Pronunciation = pronunciation;
            Tags = tags;
            MecabContextInfo = mecabContextInfo;
        }

        public PronunciationParts Pronunciation { get; }

        // C++ `JapaneseDictionaryTagMaskType`.
        public byte Tags { get; }

        public DictionaryMecabContextInfo? MecabContextInfo { get; }

        // C++ `operator<<`.
        public override string ToString()
        {
            var os = new StringBuilder();
            bool spaceBefore = false;
            if (!Pronunciation.IsEmpty)
            {
                os.Append("pron_parts ").Append(Pronunciation.ToString());
                spaceBefore = true;
            }
            if (Tags != 0)
            {
                if (spaceBefore) os.Append(' ');
                os.Append("tags: [").Append(JapaneseDictionaryTags.TagsString(Tags)).Append(']');
                spaceBefore = true;
            }
            if (MecabContextInfo is { } info)
            {
                if (spaceBefore) os.Append(' ');
                os.Append(info.ToString());
            }
            return os.ToString();
        }
    }

    // Iterates over entries (C++ `EntriesIteratorRange`).
    //
    // `default` is the empty range.
    public readonly struct EntriesRange
    {
        private readonly LexiconEntryListDecoder _decoder;
        private readonly Pronunciations _prons;

        public EntriesRange(LexiconEntryListDecoder decoder, Pronunciations prons)
        {
            _decoder = decoder;
            _prons = prons;
        }

        public Enumerator GetEnumerator() => new(_decoder.GetEnumerator(), _prons.GetEnumerator());

        public bool IsEmpty => _prons.IsEmpty;

        public int Count => _prons.Count;

        // The pronunciations of the entries.
        public Pronunciations Pronunciations => _prons;

        // Returns the entries (allocates).
        public Entry[] ToArray()
        {
            var result = new List<Entry>(Count);
            foreach (Entry entry in this) result.Add(entry);
            return result.ToArray();
        }

        // Iterator over a list of entries (C++ `EntriesIterator`).
        public struct Enumerator
        {
            private LexiconEntryListDecoder.Enumerator _entriesIterator;
            private Pronunciations.Enumerator _pronunciationsIterator;
            private Entry _value;

            internal Enumerator(LexiconEntryListDecoder.Enumerator entriesIterator,
                                Pronunciations.Enumerator pronunciationsIterator)
            {
                _entriesIterator = entriesIterator;
                _pronunciationsIterator = pronunciationsIterator;
                _value = default;
            }

            public readonly Entry Current => _value;

            public bool MoveNext()
            {
                // Like C++, the iteration ends with the pronunciations.
                if (!_pronunciationsIterator.MoveNext() || !_entriesIterator.MoveNext())
                {
                    _value = default;
                    return false;
                }
                _value = DecodeEntry(ref _entriesIterator.Current, _pronunciationsIterator.Current);
                return true;
            }
        }
    }

    // A spelling and its entries (C++ `Entries`).
    public readonly struct SpellingEntries
    {
        public SpellingEntries(ReadOnlyMemory<byte> spelling, EntriesRange entries)
        {
            Spelling = spelling;
            Entries = entries;
        }

        // UTF-8 spelling.
        public ReadOnlyMemory<byte> Spelling { get; }

        public EntriesRange Entries { get; }

        // C++ `operator<<`.
        public override string ToString()
        {
            var os = new StringBuilder();
            os.Append("spelling: \"").Append(AbslStrings.Utf8SafeCHexEscape(Spelling.Span)).Append("\" entries: [");
            bool first = true;
            foreach (Entry entry in Entries)
            {
                if (!first) os.Append(',');
                first = false;
                os.Append(" { ").Append(entry.ToString()).Append(" }");
            }
            return os.Append(']').ToString();
        }
    }

    // Search results (C++ `QueryResults`).
    //
    // Each `GetEnumerator()` starts the search anew.
    public readonly struct QueryResults
    {
        private readonly HamlexJapaneseLexicon _lexicon;
        private readonly LexiconEntryListTrie.SearchResults _results;
        private readonly Agent? _agent;

        internal QueryResults(HamlexJapaneseLexicon lexicon, LexiconEntryListTrie.SearchResults results, Agent? agent)
        {
            _lexicon = lexicon;
            _results = results;
            _agent = agent;
        }

        public Enumerator GetEnumerator() => new(_lexicon, _results.GetEnumerator(), _agent);

        public bool IsEmpty => _results.Empty;

        // Counts the results in O(n) time.
        public int Count() => _results.Count();

        // Returns the results (copied; allocates).
        public SpellingEntries[] ToArray()
        {
            var result = new List<SpellingEntries>();
            foreach (SpellingEntries entries in this) result.Add(entries);
            return result.ToArray();
        }

        // C++ `operator<<`.
        public override string ToString()
        {
            var os = new StringBuilder();
            bool first = true;
            foreach (SpellingEntries entries in this)
            {
                if (!first) os.Append('\n');
                first = false;
                os.Append(entries.ToString());
            }
            return os.ToString();
        }

        // C++ `Iterator`.
        public struct Enumerator
        {
            private readonly HamlexJapaneseLexicon _lexicon;
            private LexiconEntryListTrie.Enumerator _iterator;
            private readonly Agent? _agent;

            internal Enumerator(HamlexJapaneseLexicon lexicon, LexiconEntryListTrie.Enumerator iterator, Agent? agent)
            {
                _lexicon = lexicon;
                _iterator = iterator;
                _agent = agent;
            }

            public bool MoveNext() => _iterator.MoveNext();

            public readonly SpellingEntries Current
            {
                get
                {
                    var (spelling, entryListDecoder) = _iterator.Current;
                    uint id = entryListDecoder.Id;
                    if (_agent is null)
                    {
                        return new SpellingEntries(
                            spelling.ToArray(),
                            new EntriesRange(entryListDecoder, _lexicon._data.Pronunciations[id]));
                    }
                    return new SpellingEntries(
                        spelling,
                        new EntriesRange(entryListDecoder, _lexicon._data.Pronunciations.Get(id, _agent.PronAgent)));
                }
            }
        }
    }

    private readonly HamlexJapaneseLexiconData _data;

    public HamlexJapaneseLexicon(HamlexJapaneseLexiconData data)
    {
        _data = data;
    }

    // The buffer of `fb` must outlive the result.
    public static HamlexJapaneseLexicon From(HamlexJapaneseLexiconDataFb fb) =>
        new(HamlexJapaneseLexiconData.From(fb));

    // `data` must contain a `HamlexJapaneseLexiconDataFb` flatbuffer with the
    // correct identifier. `data` is referenced, not copied.
    public static HamlexJapaneseLexicon From(byte[] data) => From(new ArraySegment<byte>(data));

    // `data` must contain a `HamlexJapaneseLexiconDataFb` flatbuffer with the
    // correct identifier. `data` is referenced, not copied.
    public static HamlexJapaneseLexicon From(ArraySegment<byte> data) => new(HamlexJapaneseLexiconData.From(data));

    public HamlexJapaneseLexiconData Data => _data;

    // Search for spellings that are prefixes of the given query.
    // Without `agent`, `query` must stay alive while the results are used.
    public QueryResults PrefixSearch(ReadOnlyMemory<byte> query, Agent? agent = null) =>
        new(this, _data.Entries.PrefixSearch(query, agent?.SpellingAgent), agent);

    public QueryResults PrefixSearch(string query) => PrefixSearch(Encoding.UTF8.GetBytes(query));

    // Search for spellings that begin with the given `query`.
    // If an empty string is passed, the result is the entire lexicon.
    public QueryResults PredictiveSearch(ReadOnlyMemory<byte> query, Agent? agent = null) =>
        new(this, _data.Entries.PredictiveSearch(query, agent?.SpellingAgent), agent);

    public QueryResults PredictiveSearch(string query) => PredictiveSearch(Encoding.UTF8.GetBytes(query));

    // Search for the given spelling (C++ `operator[]`). The pronunciations are
    // copied.
    public EntriesRange this[ReadOnlySpan<byte> spelling]
    {
        get
        {
            if (!_data.Entries.TryGetValue(spelling, out LexiconEntryListDecoder entries)) return default;
            return new EntriesRange(entries, _data.Pronunciations[entries.Id]);
        }
    }

    public EntriesRange this[string spelling] => this[Encoding.UTF8.GetBytes(spelling)];

    // Search for the given spelling without allocating. The pronunciations are
    // a view of `agent`'s buffers, valid until `agent` is used again.
    public EntriesRange Lookup(ReadOnlySpan<byte> spelling, Agent agent)
    {
        if (!_data.Entries.TryGetValue(spelling, out LexiconEntryListDecoder entries, agent.SpellingAgent))
        {
            return default;
        }
        return new EntriesRange(entries, _data.Pronunciations.Get(entries.Id, agent.PronAgent));
    }

    // Whethere the lexicon contains an entry for the spelling with a single pron
    // part that equals `pron`.
    public bool Contains(ReadOnlySpan<byte> spelling, ReadOnlySpan<byte> pron)
    {
        var agent = new MarisaAgent();
        if (!_data.Entries.TryGetValue(spelling, out LexiconEntryListDecoder entries, agent)) return false;
        Pronunciations pronunciations = _data.Pronunciations.Get(entries.Id, agent);
        foreach (PronunciationParts entryPronParts in pronunciations)
        {
            PronunciationParts.Enumerator it = entryPronParts.GetEnumerator();
            PronunciationPart first = it.MoveNext() ? it.Current : default;
            if (!PronEquals(first, pron)) continue;
            if (!it.MoveNext()) return true;
        }
        return false;
    }

    public bool Contains(string spelling, string pron) =>
        Contains(Encoding.UTF8.GetBytes(spelling), Encoding.UTF8.GetBytes(pron));

    // The number of spellings in the lexicon.
    public int Size => _data.Entries.Size;

    private static bool PronEquals(PronunciationPart part, ReadOnlySpan<byte> pron)
    {
        int length = part.PronLength;
        if (length != pron.Length) return false;
        Span<byte> buffer = length <= 256 ? stackalloc byte[length] : new byte[length];
        part.CopyPronTo(buffer);
        return buffer.SequenceEqual(pron);
    }

    private static Entry DecodeEntry(
        ref EntryDecoder<
            Subako.Nlp.Hamlex.FieldsDecoder<
                Subako.Nlp.Hamlex.DecoderTypeAlias<Subako.Nlp.Hamlex.Decoders.Varint32Decoder, uint,
                                                   HamlexJapaneseLexiconData.TagsMask>,
                HamlexJapaneseLexiconData.TagsMask,
                FieldDecoders.JapaneseMecabContextInfoDecoder,
                DictionaryMecabContextInfo>,
            Subako.Nlp.Hamlex.FieldValue<HamlexJapaneseLexiconData.TagsMask, DictionaryMecabContextInfo>> entry,
        PronunciationParts pronunciation)
    {
        byte tags = 0;
        DictionaryMecabContextInfo? mecabContextInfo = null;
        while (entry.MoveNext())
        {
            if (!entry.CurrentOk)
            {
                Console.Error.WriteLine("Unknown field ID " + entry.CurrentId);
                return default;
            }
            var field = entry.Current;
            if (field.TryGet0(out HamlexJapaneseLexiconData.TagsMask tagsMask))
            {
                tags = unchecked((byte)tagsMask.Value);
            }
            else if (field.TryGet1(out DictionaryMecabContextInfo info))
            {
                mecabContextInfo = info;
            }
        }
        return new Entry(pronunciation, tags, mecabContextInfo);
    }
}
