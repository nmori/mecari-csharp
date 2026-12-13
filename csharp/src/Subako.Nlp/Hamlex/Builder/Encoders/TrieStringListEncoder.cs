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

// C# port of subako_nlp/hamlex/builder/encoders/trie_string_list_encoder.h.

using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Hamlex.Builder.Encoders;

// Encodes a list of strings as their IDs in a trie.
public readonly struct TrieStringListEncoder : IValueEncoder<IReadOnlyList<ReadOnlyMemory<byte>>>
{
    private readonly Trie _trie;

    public TrieStringListEncoder(Trie trie)
    {
        _trie = trie;
    }

    // Throws a `StatusException` if `values` is empty or a value is not in
    // the trie.
    public void Encode(IReadOnlyList<ReadOnlyMemory<byte>> values, List<byte> output)
    {
        Status.RetCheck(values.Count != 0, "!values.empty()");
        Trie trie = _trie;
        IntEncode.EncodeUint32ArrayWithSentinelBit(output, values.Count, i =>
        {
            ReadOnlyMemory<byte> value = values[i];
            uint id = trie[value.Span];
            if (id == Trie.InvalidId)
            {
                throw Status.InvalidArgument("Value not in trie \"" + Encoding.UTF8.GetString(value.Span) + "\"");
            }
            return id;
        });
    }
}
