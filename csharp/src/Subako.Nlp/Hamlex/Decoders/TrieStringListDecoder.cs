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

// C# port of subako_nlp/hamlex/decoders/trie_string_list_decoder.h.

using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Hamlex.Decoders;

// Decodes a list of strings as their IDs in a trie.
public readonly struct TrieStringListDecoder : IValueDecoder<TrieStringListDecoder.DecoderIteratorRange>
{
    private readonly Trie _trie;

    public TrieStringListDecoder(Trie trie)
    {
        _trie = trie;
    }

    public DecoderIteratorRange Decode(ref ReadOnlyMemory<byte> data)
    {
        (int size, int end) = IntDecode.FindUint32ArrayWithSentinelBitSizeAndEnd(data.Span);
        var result = new DecoderIteratorRange(_trie, data, size);
        data = data[end..];
        return result;
    }

    // The decoded list of strings (each string is looked up in the trie, as a
    // new byte array, when iterating).
    public readonly struct DecoderIteratorRange
    {
        private readonly Trie _trie;
        private readonly ReadOnlyMemory<byte> _data;

        public DecoderIteratorRange(Trie trie, ReadOnlyMemory<byte> data, int size)
        {
            _trie = trie;
            _data = data;
            Size = size;
        }

        public int Size { get; }

        public Enumerator GetEnumerator() => new(_trie, _data);

        public List<byte[]> ToList()
        {
            var result = new List<byte[]>(Size);
            foreach (byte[] value in this) result.Add(value);
            return result;
        }

        public struct Enumerator
        {
            private readonly Trie _trie;
            private readonly ReadOnlyMemory<byte> _data;
            private int _pos;
            private bool _done;

            public Enumerator(Trie trie, ReadOnlyMemory<byte> data)
            {
                _trie = trie;
                _data = data;
                _pos = 0;
                _done = false;
                Current = [];
            }

            public byte[] Current { get; private set; }

            public bool MoveNext()
            {
                if (_done) return false;
                ReadOnlySpan<byte> rest = _data.Span[_pos..];
                int length = rest.Length;
                IntDecode.DecodeVarint32(ref rest, out uint value);
                _pos += length - rest.Length;
                // The last element has the sentinel bit.
                if ((value & 1) != 0) _done = true;
                Current = _trie[value >> 1];
                return true;
            }
        }
    }
}
