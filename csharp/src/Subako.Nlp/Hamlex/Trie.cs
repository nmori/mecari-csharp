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

// C# port of subako_nlp/hamlex/trie.h.
//
// Searches use a marisa `Agent` (search state). C++ creates an agent per
// search; here a search allocates one unless the caller passes its own,
// which makes searches allocation-free (hot paths should keep one agent per
// thread and pass it). An agent must not be used by two searches at once.
//
// Keys returned by searches (`Value.Key`) point into the query or into the
// agent and are invalidated by the next `MoveNext()` (as in C++).

using System.Text;
using MarisaAgent = Mecari.Deps.Marisa.Agent;
using MarisaTrie = Mecari.Deps.Marisa.Trie;

namespace Subako.Nlp.Hamlex;

// A trie of strings (without values associated with them).
public sealed class Trie
{
    public const uint InvalidId = Mecari.Deps.Marisa.MarisaConstants.InvalidKeyId;

    // `Value` returned by iterators.
    // Incrementing the iterator invalidates `Key`.
    public readonly record struct Value(ReadOnlyMemory<byte> Key, uint Id);

    private readonly MarisaTrie _marisaTrie = new();

    // `data` must stay alive and unmodified while the trie is used.
    public Trie(ReadOnlyMemory<byte> data)
    {
        _marisaTrie.Map(data);
    }

    internal MarisaTrie MarisaTrie => _marisaTrie;

    // Iterates over all keys (C++ `begin()`/`end()`).
    public Enumerator GetEnumerator() => PredictiveSearch(ReadOnlyMemory<byte>.Empty).GetEnumerator();

    // Returns true if the trie is empty, and false otherwise.
    public bool Empty => _marisaTrie.Empty;

    // Returns the number of keys in the trie.
    public int Size => _marisaTrie.Size;

    // Looks up the key by ID (C++ `operator[](Id)`).
    // Requires: `id < Size`.
    public byte[] this[uint id] => Key(id);

    // Looks up the ID of a key (C++ `operator[](absl::string_view)`).
    // If the given key is not found, returns `InvalidId`.
    public uint this[ReadOnlySpan<byte> key] => Lookup(key);

    // Looks up the key by ID.
    // Requires: `id < Size`.
    public byte[] Key(uint id, MarisaAgent? agent = null)
    {
        agent ??= new MarisaAgent();
        agent.SetQuery(checked((int)id));
        _marisaTrie.ReverseLookup(agent);
        return agent.Key.Span.ToArray();
    }

    // Looks up the ID of a key. If the given key is not found, returns
    // `InvalidId`.
    public uint Lookup(ReadOnlySpan<byte> key, MarisaAgent? agent = null)
    {
        agent ??= new MarisaAgent();
        agent.SetQuery(key);
        return _marisaTrie.Lookup(agent) ? (uint)agent.Key.Id : InvalidId;
    }

    // Looks up the ID of a UTF-8 encoded key.
    public uint Lookup(string key, MarisaAgent? agent = null) => Lookup(Encoding.UTF8.GetBytes(key), agent);

    public bool Contains(ReadOnlySpan<byte> key, MarisaAgent? agent = null)
    {
        agent ??= new MarisaAgent();
        agent.SetQuery(key);
        return _marisaTrie.Lookup(agent);
    }

    public bool Contains(string key) => Contains(Encoding.UTF8.GetBytes(key));

    // Returns key/values which are the prefix of `query`.
    // `query` must stay alive while the results are used.
    public SearchResults PrefixSearch(ReadOnlyMemory<byte> query, MarisaAgent? agent = null) =>
        new(this, SearchKind.CommonPrefix, query, agent);

    // Returns key/values which are the prefix of `query`. The query is copied
    // into `agent`.
    public SearchResults PrefixSearch(ReadOnlySpan<byte> query, MarisaAgent agent) =>
        new(this, SearchKind.CommonPrefix, CopyQuery(query, agent), agent);

    public SearchResults PrefixSearch(string query) => PrefixSearch(Encoding.UTF8.GetBytes(query));

    // Searches for values that begin with the given `query`.
    // `query` must stay alive while the results are used.
    public SearchResults PredictiveSearch(ReadOnlyMemory<byte> query, MarisaAgent? agent = null) =>
        new(this, SearchKind.Predictive, query, agent);

    // Searches for values that begin with the given `query`. The query is
    // copied into `agent`.
    public SearchResults PredictiveSearch(ReadOnlySpan<byte> query, MarisaAgent agent) =>
        new(this, SearchKind.Predictive, CopyQuery(query, agent), agent);

    public SearchResults PredictiveSearch(string query) => PredictiveSearch(Encoding.UTF8.GetBytes(query));

    private static ReadOnlyMemory<byte> CopyQuery(ReadOnlySpan<byte> query, MarisaAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        agent.SetQuery(query);
        return agent.Query.Memory;
    }

    internal enum SearchKind
    {
        CommonPrefix,
        Predictive,
    }

    // Trie search results range.
    //
    // Each `GetEnumerator()` starts the search anew. If an agent was given,
    // all enumerators share it, so only one of them may be used at a time.
    public readonly struct SearchResults
    {
        private readonly Trie _trie;
        private readonly SearchKind _kind;
        private readonly ReadOnlyMemory<byte> _query;
        private readonly MarisaAgent? _agent;

        internal SearchResults(Trie trie, SearchKind kind, ReadOnlyMemory<byte> query, MarisaAgent? agent)
        {
            _trie = trie;
            _kind = kind;
            _query = query;
            _agent = agent;
        }

        public Enumerator GetEnumerator()
        {
            MarisaAgent agent = _agent ?? new MarisaAgent();
            agent.SetQuery(_query);
            return new Enumerator(_trie._marisaTrie, _kind, agent);
        }

        // Returns true if the search results are empty, and false otherwise.
        public bool Empty => !GetEnumerator().MoveNext();

        // Counts the number of search results in O(n) time.
        public int Count()
        {
            int count = 0;
            foreach (Value _ in this) ++count;
            return count;
        }
    }

    // Trie search results iterator.
    public struct Enumerator
    {
        private readonly MarisaTrie _marisaTrie;
        private readonly SearchKind _kind;
        private MarisaAgent _agent;
        private bool _atEnd;

        internal Enumerator(MarisaTrie marisaTrie, SearchKind kind, MarisaAgent agent)
        {
            _marisaTrie = marisaTrie;
            _kind = kind;
            _agent = agent;
            _atEnd = false;
        }

        public bool MoveNext()
        {
            if (_atEnd) return false;
            bool found = _kind == SearchKind.CommonPrefix
                ? _marisaTrie.CommonPrefixSearch(_agent)
                : _marisaTrie.PredictiveSearch(_agent);
            if (!found) _atEnd = true;
            return found;
        }

        public readonly Value Current => new(_agent.Key.Memory, (uint)_agent.Key.Id);

        // Whether the enumerator is past the last result.
        public readonly bool AtEnd => _atEnd;

        // Returns an independent copy of this enumerator (C++ iterator copy;
        // copies the agent).
        public readonly Enumerator Clone()
        {
            Enumerator copy = this;
            copy._agent = _agent.Clone();
            return copy;
        }
    }
}
