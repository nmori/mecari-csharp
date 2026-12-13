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

// C# port of subako_nlp/hamlex/trie_map.h.

using System.Diagnostics.CodeAnalysis;
using System.Text;
using MarisaAgent = Mecari.Deps.Marisa.Agent;

namespace Subako.Nlp.Hamlex;

// Provides values based on trie element IDs (C++ `ValueDecoderT`).
public interface ITrieValueDecoder<out T>
{
    T Decode(uint id);
}

// A generic associative container, where keys are strings (stored in a trie)
// and values can be anything decodable from the trie element ID.
//
// Note that values are not stored inline in the trie. Instead, the given
// `TValueDecoder` provides values based on trie element ID.
public class TrieMap<TValueDecoder, TValue>
    where TValueDecoder : ITrieValueDecoder<TValue>
{
    // Incrementing the iterator invalidates `Key`.
    public readonly record struct Value(ReadOnlyMemory<byte> Key, TValue MappedValue);

    private readonly Trie _trie;
    private readonly TValueDecoder _valueDecoder;

    public TrieMap(Trie trie, TValueDecoder valueDecoder)
    {
        _trie = trie;
        _valueDecoder = valueDecoder;
    }

    public Enumerator GetEnumerator() => new(_valueDecoder, _trie.GetEnumerator());

    // Returns true if the trie map is empty, and false otherwise.
    public bool Empty => _trie.Empty;

    // Returns the number of keys in the trie map.
    public int Size => _trie.Size;

    // Looks up the value by key (C++ `operator[](absl::string_view)`).
    public bool TryGetValue(ReadOnlySpan<byte> key, [MaybeNullWhen(false)] out TValue value,
                            MarisaAgent? agent = null)
    {
        uint id = _trie.Lookup(key, agent);
        if (id == Trie.InvalidId)
        {
            value = default;
            return false;
        }
        value = _valueDecoder.Decode(id);
        return true;
    }

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out TValue value) =>
        TryGetValue(Encoding.UTF8.GetBytes(key), out value);

    // Looks up the value by ID (C++ `operator[](Trie::Id)`).
    public TValue this[uint id] => _valueDecoder.Decode(id);

    // Looks up the key by ID.
    public byte[] Key(uint id) => _trie.Key(id);

    public bool Contains(ReadOnlySpan<byte> key) => _trie.Contains(key);

    public bool Contains(string key) => _trie.Contains(key);

    public Trie Keys => _trie;

    public TValueDecoder ValueDecoder => _valueDecoder;

    // Returns key/values which are the prefix of `query`.
    // `query` must stay alive while the results are used.
    public SearchResults PrefixSearch(ReadOnlyMemory<byte> query, MarisaAgent? agent = null) =>
        new(_valueDecoder, _trie.PrefixSearch(query, agent));

    // Returns key/values which are the prefix of `query` (copied into `agent`).
    public SearchResults PrefixSearch(ReadOnlySpan<byte> query, MarisaAgent agent) =>
        new(_valueDecoder, _trie.PrefixSearch(query, agent));

    public SearchResults PrefixSearch(string query) => PrefixSearch(Encoding.UTF8.GetBytes(query));

    // Searches for values that begin with the given `query`.
    // `query` must stay alive while the results are used.
    public SearchResults PredictiveSearch(ReadOnlyMemory<byte> query, MarisaAgent? agent = null) =>
        new(_valueDecoder, _trie.PredictiveSearch(query, agent));

    // Searches for values that begin with the given `query` (copied into
    // `agent`).
    public SearchResults PredictiveSearch(ReadOnlySpan<byte> query, MarisaAgent agent) =>
        new(_valueDecoder, _trie.PredictiveSearch(query, agent));

    public SearchResults PredictiveSearch(string query) => PredictiveSearch(Encoding.UTF8.GetBytes(query));

    // Trie search results range. See `Trie.SearchResults`.
    public readonly struct SearchResults
    {
        private readonly TValueDecoder _valueDecoder;
        private readonly Trie.SearchResults _results;

        internal SearchResults(TValueDecoder valueDecoder, Trie.SearchResults results)
        {
            _valueDecoder = valueDecoder;
            _results = results;
        }

        public Enumerator GetEnumerator() => new(_valueDecoder, _results.GetEnumerator());

        // Returns true if the search results are empty, and false otherwise.
        public bool Empty => _results.Empty;

        // Counts the number of search results in O(n) time.
        public int Count() => _results.Count();
    }

    public struct Enumerator
    {
        private readonly TValueDecoder _valueDecoder;
        private Trie.Enumerator _trieEnumerator;

        internal Enumerator(TValueDecoder valueDecoder, Trie.Enumerator trieEnumerator)
        {
            _valueDecoder = valueDecoder;
            _trieEnumerator = trieEnumerator;
        }

        public bool MoveNext() => _trieEnumerator.MoveNext();

        public readonly Value Current
        {
            get
            {
                Trie.Value value = _trieEnumerator.Current;
                return new Value(value.Key, _valueDecoder.Decode(value.Id));
            }
        }

        // The trie key and ID of the current element.
        public readonly Trie.Value CurrentKey => _trieEnumerator.Current;

        public readonly bool AtEnd => _trieEnumerator.AtEnd;

        // Returns an independent copy of this enumerator (copies the agent).
        public readonly Enumerator Clone() => new(_valueDecoder, _trieEnumerator.Clone());
    }
}
