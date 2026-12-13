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

// C# port of mecari/foreign_script/foreign_to_kana/vocabulary/g2p_vocabulary.h/.cc.
//
// The romaji table (a small vector of strings) is decoded once into UTF-8
// byte arrays in `From`; everything else is read zero-copy from the
// flatbuffer, which must stay alive as long as the vocabulary.

using System.Text;
using Mecari.Deps.Abseil;
using MarisaAgent = Mecari.Deps.Marisa.Agent;
using Subako.Nlp.Hamlex;
using Subako.Nlp.IntEncoding;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana.Vocabulary;

// Wrapper for the G2PVocabularyFb FlatBuffer.
// Provides lookup and prefix search capabilities.
public sealed class G2PVocabulary
{
    private readonly Trie _trie;
    private readonly ListOffsets _listOffsets;
    private readonly ReadOnlyMemory<byte> _encodedRomajiData;
    private readonly byte[][] _romajiTable;

    // An entry for a grapheme span in the vocabulary.
    public readonly struct Entry : IEquatable<Entry>
    {
        public Entry(ReadOnlyMemory<byte> romaji)
        {
            Romaji = romaji;
        }

        public Entry(string romaji)
            : this(Encoding.UTF8.GetBytes(romaji))
        {
        }

        public ReadOnlyMemory<byte> Romaji { get; }

        public bool Equals(Entry other) => Romaji.Span.SequenceEqual(other.Romaji.Span);

        public override bool Equals(object? obj) => obj is Entry other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.AddBytes(Romaji.Span);
            return hash.ToHashCode();
        }

        public override string ToString() => $"Entry{{romaji = \"{Encoding.UTF8.GetString(Romaji.Span)}\"}}";
    }

    public struct EntriesEnumerator
    {
        private readonly byte[][]? _romajiTable;
        private ReadOnlyMemory<byte> _encoded;
        private Entry _current;

        internal EntriesEnumerator(ReadOnlyMemory<byte> encoded, byte[][]? romajiTable)
        {
            _encoded = encoded;
            _romajiTable = romajiTable;
            _current = default;
        }

        public readonly Entry Current => _current;

        public bool MoveNext()
        {
            if (_encoded.IsEmpty) return false;
            ReadOnlySpan<byte> span = _encoded.Span;
            int before = span.Length;
            Status.Check(IntDecode.DecodeVarint32(ref span, out uint rId), "DecodeVarint32");
            _encoded = _encoded[(before - span.Length)..];
            _current = new Entry(_romajiTable![rId]);
            return true;
        }
    }

    public readonly struct EntriesRange
    {
        private readonly ReadOnlyMemory<byte> _encoded;
        private readonly byte[][]? _romajiTable;

        internal EntriesRange(ReadOnlyMemory<byte> encoded, byte[][]? romajiTable)
        {
            _encoded = encoded;
            _romajiTable = romajiTable;
        }

        public EntriesEnumerator GetEnumerator() => new(_encoded, _romajiTable);

        // C++ `begin() == end()`.
        public bool IsEmpty => _encoded.IsEmpty;

        public List<Entry> ToList()
        {
            var result = new List<Entry>();
            foreach (Entry e in this) result.Add(e);
            return result;
        }
    }

    private G2PVocabulary(Trie trie, ListOffsets listOffsets, ReadOnlyMemory<byte> encodedRomajiData,
                          byte[][] romajiTable)
    {
        _trie = trie;
        _listOffsets = listOffsets;
        _encodedRomajiData = encodedRomajiData;
        _romajiTable = romajiTable;
    }

    // Creates a G2PVocabulary from a loaded FlatBuffer.
    // The flatbuffer's data must outlive the G2PVocabulary instance.
    public static G2PVocabulary From(Fbs.G2PVocabularyFb? fb)
    {
        if (fb == null)
        {
            throw Status.InvalidArgument("Null G2PVocabularyFb");
        }
        Fbs.G2PVocabularyFb v = fb.Value;
        ArraySegment<byte>? trieData = v.GetTrieDataBytes();
        if (trieData == null)
        {
            throw Status.InvalidArgument("Null trie_data in G2PVocabularyFb");
        }
        ArraySegment<byte>? offsets = v.GetOffsetsBytes();
        if (offsets == null)
        {
            throw Status.InvalidArgument("Null offsets in G2PVocabularyFb");
        }
        ArraySegment<byte>? encodedRomajiData = v.GetEncodedRomajiDataBytes();
        if (encodedRomajiData == null)
        {
            throw Status.InvalidArgument("Null encoded_romaji_data in G2PVocabularyFb");
        }
        ListOffsets listOffsets = ListOffsets.From(offsets.Value);
        var trie = new Trie(trieData.Value);
        var romajiTable = new byte[v.RomajiTableLength][];
        for (int i = 0; i < romajiTable.Length; ++i)
        {
            romajiTable[i] = Encoding.UTF8.GetBytes(v.RomajiTable(i) ?? "");
        }
        return new G2PVocabulary(trie, listOffsets, encodedRomajiData.Value, romajiTable);
    }

    // Returns the list of candidate Romaji for an exact match of `span`.
    public EntriesRange Lookup(ReadOnlySpan<byte> span) => GetRomaji(_trie.Lookup(span));

    public EntriesRange Lookup(string span) => Lookup(Encoding.UTF8.GetBytes(span));

    // Returns all keys in the vocabulary that are prefixes of `query`.
    // Useful for lattice population. `query` must stay alive while the results
    // are used.
    public Trie.SearchResults PrefixSearch(ReadOnlyMemory<byte> query, MarisaAgent? agent = null) =>
        _trie.PrefixSearch(query, agent);

    // Decodes the Romaji list for a given Trie ID.
    public EntriesRange GetRomaji(uint id)
    {
        if (id == Trie.InvalidId)
        {
            return new EntriesRange(ReadOnlyMemory<byte>.Empty, null);
        }
        ListOffsets.Span span = _listOffsets.Get(id);
        return new EntriesRange(_encodedRomajiData.Slice(span.Begin, span.Size), _romajiTable);
    }

    public uint NumSpellings => (uint)_trie.Size;

    public uint NumUniqueRomajiValues => (uint)_romajiTable.Length;

    public ReadOnlyMemory<byte> GetRomajiString(uint id) => _romajiTable[id];
}
