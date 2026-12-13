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

// C# port of subako_nlp/hamlex/builder/trie_builder.h/.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Marisa;
using Subako.Nlp.Flatbuffers;
using MarisaTrie = Mecari.Deps.Marisa.Trie;

namespace Subako.Nlp.Hamlex.Builder;

// Trie data (built by `TrieBuilder`).
public sealed class TrieBuilderResult
{
    private readonly AlignedData _trieData;
    private readonly Keyset _keyset;

    internal TrieBuilderResult(AlignedData trieData, Keyset keyset)
    {
        _trieData = trieData;
        _keyset = keyset;
    }

    // Encoded Marisa trie data.
    public ReadOnlyMemory<byte> Data => _trieData.Data;

    // Creates the 8-byte aligned vector of the trie data.
    public VectorOffset ToFlatBuffer(FlatBufferBuilder fbb) =>
        FlatbuffersBuild.CreateVectorFromVector(Data.Span, fbb, 8);

    // Index in the trie of the key that was added at the given position.
    public uint Id(int addedPosition) => (uint)_keyset[addedPosition].Id;

    // The key that was added at the given position.
    public ReadOnlyMemory<byte> Key(int addedPosition) => _keyset[addedPosition].Memory;

    // Number of (non-unique) keys in the trie.
    public int Size => _keyset.Size;

    // Number of unique keys in the trie.
    //
    // Like C++, this builds a trie with the default configuration from the
    // keyset, which overwrites the key IDs (`Id()`) with the IDs of that trie.
    public int UniqueSize()
    {
        var trie = new MarisaTrie();
        trie.Build(_keyset);
        return trie.Size;
    }
}

// Builds data for a `Hamlex.Trie` (a set of strings represented as a Trie).
public sealed class TrieBuilder
{
    public const int DefaultOptions = (int)NodeOrder.Label | (int)CacheLevel.Tiny;

    private readonly int _options;
    private readonly Keyset _keyset = new();

    public TrieBuilder(int options = DefaultOptions)
    {
        _options = options;
    }

    public void Add(ReadOnlySpan<byte> value) => _keyset.PushBack(value);

    public void Add(string value) => Add(Encoding.UTF8.GetBytes(value));

    public TrieBuilderResult Build()
    {
        var trie = new MarisaTrie();
        trie.Build(_keyset, _options);
        byte[] trieData = trie.ToArray();
        return new TrieBuilderResult(new AlignedData(trieData), _keyset);
    }

    // Tries to build a trie with each of the given option set and returns the
    // smallest result.
    public static TrieBuilderResult BuildWithSmallestsOptions(IReadOnlyList<ReadOnlyMemory<byte>> keys,
                                                              ReadOnlySpan<int> optionSets)
    {
        var results = new List<TrieBuilderResult>();
        int best = 0;
        int bestSize = int.MaxValue;
        for (int i = 0; i < optionSets.Length; ++i)
        {
            var builder = new TrieBuilder(optionSets[i]);
            foreach (ReadOnlyMemory<byte> key in keys) builder.Add(key.Span);
            results.Add(builder.Build());
            int size = results[^1].Data.Length;
            if (size < bestSize)
            {
                bestSize = size;
                best = i;
            }
        }
        return results[best];
    }

    public static TrieBuilderResult BuildWithSmallestsOptions(IReadOnlyList<byte[]> keys, ReadOnlySpan<int> optionSets) =>
        BuildWithSmallestsOptions(keys.Select(k => (ReadOnlyMemory<byte>)k).ToList(), optionSets);

    public static TrieBuilderResult BuildWithSmallestsOptions(IReadOnlyList<string> keys, ReadOnlySpan<int> optionSets) =>
        BuildWithSmallestsOptions(keys.Select(k => (ReadOnlyMemory<byte>)Encoding.UTF8.GetBytes(k)).ToList(),
                                  optionSets);
}
