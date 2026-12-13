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

// C# port of subako_nlp/hamlex/testing/trie_data.h/.cc.

using System.Text;
using Mecari.Deps.Marisa;
using MarisaTrie = Mecari.Deps.Marisa.Trie;

namespace Subako.Nlp.Hamlex.Testing;

public class TrieData
{
    private readonly byte[] _data;

    public TrieData(ReadOnlySpan<byte> str)
    {
        _data = str.ToArray();
    }

    public ReadOnlyMemory<byte> Data => _data;
}

public sealed class TrieDataWithIdMapping : TrieData
{
    private readonly Dictionary<string, uint> _keyToId;

    public TrieDataWithIdMapping(ReadOnlySpan<byte> str, Dictionary<string, uint> keyToId)
        : base(str)
    {
        _keyToId = keyToId;
    }

    // The ID of a (UTF-8) key. Throws if the key is not in the trie.
    public uint Id(string key) => _keyToId[key];
}

public static class TrieDataBuilder
{
    // Builds a marisa trie with the default configuration.
    public static TrieData BuildTrieData(params string[] keys)
    {
        var keyset = new Keyset();
        foreach (string key in keys) keyset.PushBack(Encoding.UTF8.GetBytes(key));
        var trie = new MarisaTrie();
        trie.Build(keyset);
        return new TrieData(trie.ToArray());
    }

    // Builds a marisa trie with the default configuration and returns it with
    // the mapping from keys to IDs.
    public static TrieDataWithIdMapping BuildTrieDataWithIdMapping(params string[] keys)
    {
        var keyset = new Keyset();
        foreach (string key in keys) keyset.PushBack(Encoding.UTF8.GetBytes(key));
        var trie = new MarisaTrie();
        trie.Build(keyset);
        var idMapping = new Dictionary<string, uint>();
        for (int i = 0; i < keyset.Size; ++i)
        {
            idMapping.TryAdd(keyset[i].ToString(), (uint)keyset[i].Id);
        }
        return new TrieDataWithIdMapping(trie.ToArray(), idMapping);
    }
}
