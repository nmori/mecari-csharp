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

// C# port of subako_nlp/hamlex/entry_list_trie.h.

using Subako.Nlp.IntEncoding;
using EntryListTrieFb = global::subako_nlp.hamlex.EntryListTrieFb;

namespace Subako.Nlp.Hamlex;

// Returns an `EntryListDecoder` for a given trie key ID.
//
// The entry lists are stored in a contiguous span.
//
// The offsets to an entry list for a particular ID are stored in an Elias-Fano
// array.
//
// If a particular entry list data contains only a single varint32, it is
// interpreted as an index of another entry list in the data array. This allows
// for de-duplicating identical entry lists.
//
// Requires: `TFieldsDecoder` is a fields decoder (e.g. `FieldsDecoder<...>`).
public readonly struct EntryListMapValueDecoder<TFieldsDecoder, TValue>
    : ITrieValueDecoder<EntryListDecoder<TFieldsDecoder, TValue>>
    where TFieldsDecoder : IFieldsDecoder<TValue>
{
    private readonly TFieldsDecoder _fieldsDecoder;
    private readonly ReadOnlyMemory<byte> _data;
    private readonly ListOffsets _offsets;

    private EntryListMapValueDecoder(TFieldsDecoder fieldsDecoder, ReadOnlyMemory<byte> data, ListOffsets offsets)
    {
        _fieldsDecoder = fieldsDecoder;
        _data = data;
        _offsets = offsets;
    }

    public EntryListDecoder<TFieldsDecoder, TValue> Decode(uint id)
    {
        ListOffsets.Span span = _offsets.Get(id);
        ReadOnlyMemory<byte> data = _data.Slice(span.Begin, span.Size);

        uint firstValue;
        if (data.IsEmpty)
        {
            // Empty entry => field mask is zero.
            firstValue = 0;
        }
        else
        {
            // Check if this is a de-duplicating reference.
            // References are encoded as a single varint32.
            ReadOnlySpan<byte> bytes = data.Span;
            IntDecode.DecodeVarint32(ref bytes, out firstValue);
            if (bytes.IsEmpty)
            {
                span = _offsets.Get(firstValue);
                data = _data.Slice(span.Begin, span.Size);
                bytes = data.Span;
                IntDecode.DecodeVarint32(ref bytes, out firstValue);
            }
            data = data[(data.Length - bytes.Length)..];
        }

        return new EntryListDecoder<TFieldsDecoder, TValue>(id, _fieldsDecoder, new FieldsMask(firstValue), data);
    }

    // Requires: All memory arguments outlive this decoder. Throws a
    // `StatusException` on invalid offsets data.
    public static EntryListMapValueDecoder<TFieldsDecoder, TValue> From(
        TFieldsDecoder fieldsDecoder, ReadOnlyMemory<byte> data, ReadOnlyMemory<byte> eliasFanoDataOffsets)
    {
        ListOffsets offsets = ListOffsets.From(eliasFanoDataOffsets);
        return new EntryListMapValueDecoder<TFieldsDecoder, TValue>(fieldsDecoder, data, offsets);
    }

    public static EntryListMapValueDecoder<TFieldsDecoder, TValue> From(EntryListTrieFb fb,
                                                                       TFieldsDecoder fieldsDecoder) =>
        From(fieldsDecoder, FbBytes.Get(fb.GetEntryListDataBytes()), FbBytes.Get(fb.GetEntryListOffsetsBytes()));
}

// A trie map with string keys and EntryList values.
public sealed class EntryListTrie<TFieldsDecoder, TValue>
    : TrieMap<EntryListMapValueDecoder<TFieldsDecoder, TValue>, EntryListDecoder<TFieldsDecoder, TValue>>
    where TFieldsDecoder : IFieldsDecoder<TValue>
{
    public EntryListTrie(Trie trie, EntryListMapValueDecoder<TFieldsDecoder, TValue> valueDecoder)
        : base(trie, valueDecoder)
    {
    }

    // The underlying storage of `trieData`, `entryListData`, and
    // `entryListOffsetsData` must outlive the resulting `EntryListTrie`.
    // Throws a `StatusException` on invalid data.
    public static EntryListTrie<TFieldsDecoder, TValue> From(
        ReadOnlyMemory<byte> trieData, TFieldsDecoder fieldsDecoder, ReadOnlyMemory<byte> entryListData,
        ReadOnlyMemory<byte> entryListOffsetsData)
    {
        var trie = new Trie(trieData);
        var valueDecoder = EntryListMapValueDecoder<TFieldsDecoder, TValue>.From(
            fieldsDecoder, entryListData, entryListOffsetsData);
        return new EntryListTrie<TFieldsDecoder, TValue>(trie, valueDecoder);
    }

    // The underlying storage of `fb` must outlive the resulting `EntryListTrie`.
    public static EntryListTrie<TFieldsDecoder, TValue> From(EntryListTrieFb fb, TFieldsDecoder fieldsDecoder) =>
        From(FbBytes.Get(fb.GetTrieDataBytes()), fieldsDecoder, FbBytes.Get(fb.GetEntryListDataBytes()),
             FbBytes.Get(fb.GetEntryListOffsetsBytes()));
}

// Helpers to view flatbuffer byte vectors as memory without copying.
internal static class FbBytes
{
    public static ReadOnlyMemory<byte> Get(ArraySegment<byte>? segment) =>
        segment is { } s ? s.AsMemory() : ReadOnlyMemory<byte>.Empty;

    // Returns the bytes of a vector of `length` multi-byte scalars of type
    // `T`. Needed because the flatc 25.2.10 C# `GetXBytes()` returns a segment
    // whose Count is the element count, not the byte count, for such vectors.
    public static ReadOnlyMemory<byte> GetScalars<T>(ArraySegment<byte>? segment, int length)
        where T : unmanaged =>
        segment is { Array: { } array } s && length > 0
            ? array.AsMemory(s.Offset, length * System.Runtime.CompilerServices.Unsafe.SizeOf<T>())
            : ReadOnlyMemory<byte>.Empty;
}
