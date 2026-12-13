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

// C# port of subako_nlp/hamlex/builder/entry_list_trie_builder.h/.cc.

using Google.FlatBuffers;
using Mecari.Deps.Collections;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.IntEncoding;
using EntryListTrieFb = global::subako_nlp.hamlex.EntryListTrieFb;

namespace Subako.Nlp.Hamlex.Builder;

// Entry list trie data (built by `EntryListTrieBuilder`).
public sealed class EntryListTrieBuilderResult
{
    private readonly TrieBuilderResult _trieBuilderResult;
    private readonly byte[] _entryListData;
    private readonly ListOffsetsBuilderResult _entryListOffsets;

    internal EntryListTrieBuilderResult(TrieBuilderResult trieBuilderResult, byte[] entryListData,
                                        ListOffsetsBuilderResult entryListOffsets)
    {
        _trieBuilderResult = trieBuilderResult;
        _entryListData = entryListData;
        _entryListOffsets = entryListOffsets;
    }

    public TrieBuilderResult Trie => _trieBuilderResult;

    // Encoded entry list data.
    public ReadOnlyMemory<byte> EntryListData => _entryListData;

    // Elias-Fano encoded offsets into the entry list data.
    public ReadOnlyMemory<byte> EntryListOffsets => _entryListOffsets.Data;

    public Offset<EntryListTrieFb> ToFlatBuffer(FlatBufferBuilder fbb)
    {
        VectorOffset trieDataFb = _trieBuilderResult.ToFlatBuffer(fbb);
        VectorOffset entryListDataFb = FlatbuffersBuild.CreateVector<byte>(fbb, _entryListData);
        return EntryListTrieFb.CreateEntryListTrieFb(fbb, trieDataFb, entryListDataFb,
                                                     _entryListOffsets.ToFlatBuffer(fbb));
    }
}

// Encodes the entries of one entry list. Dispose it after the last entry.
public sealed class EntryListEncoder<TEntryEncoder> : IDisposable
    where TEntryEncoder : IDisposable
{
    private readonly IFieldsEncoder<TEntryEncoder> _fieldsEncoder;
    private readonly List<byte> _out;
    private readonly int _originalLen;
    private bool _disposed;

    // `fieldsEncoder` and `output` must outlive this `EntryListEncoder`.
    internal EntryListEncoder(IFieldsEncoder<TEntryEncoder> fieldsEncoder, List<byte> output)
    {
        _fieldsEncoder = fieldsEncoder;
        _out = output;
        _originalLen = output.Count;
    }

    // Starts a new entry; the entry is appended when the returned encoder is
    // disposed (which must happen before the next `AddEntry()`).
    public TEntryEncoder AddEntry() => _fieldsEncoder.CreateEntryEncoder(_out);

    public bool IsSingleEmptyEntry() => _out.Count == _originalLen + 1 && _out[^1] == 0;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // Encode a single empty entry as an empty string.
        // Otherwise it would be encoded as \0, which is interpreted as
        // a reference to the first entry list.
        if (IsSingleEmptyEntry())
        {
            _out.RemoveAt(_out.Count - 1);
        }
    }
}

public static class EntryListTrieBuilder
{
    // Creates a builder, inferring the entry encoder type from
    // `fieldsEncoder` (e.g. a `FieldsEncoder<...>`).
    public static EntryListTrieBuilder<TEntryEncoder> Create<TEntryEncoder>(
        TrieBuilderResult trieBuilderResult, IFieldsEncoder<TEntryEncoder> fieldsEncoder)
        where TEntryEncoder : IDisposable =>
        new(trieBuilderResult, fieldsEncoder);
}

// Builds an `EntryListTrie`: call `Add()` once per key of the trie, in the
// order in which the keys were added to the `TrieBuilder`.
public sealed class EntryListTrieBuilder<TEntryEncoder>
    where TEntryEncoder : IDisposable
{
    private readonly TrieBuilderResult _trieBuilderResult;
    private readonly IFieldsEncoder<TEntryEncoder> _fieldsEncoder;
    private readonly List<List<byte>> _entryLists = new();

    // `trieBuilderResult` must outlive this class.
    public EntryListTrieBuilder(TrieBuilderResult trieBuilderResult, IFieldsEncoder<TEntryEncoder> fieldsEncoder)
    {
        _trieBuilderResult = trieBuilderResult;
        _fieldsEncoder = fieldsEncoder;
    }

    public EntryListEncoder<TEntryEncoder> Add()
    {
        var entryList = new List<byte>();
        _entryLists.Add(entryList);
        return new EntryListEncoder<TEntryEncoder>(_fieldsEncoder, entryList);
    }

    public EntryListTrieBuilderResult Build() => Build(out _);

    public EntryListTrieBuilderResult Build(out int numDuplicates)
    {
        // Re-order the entry lists according to the constructed trie IDs.
        var entryLists = new byte[_entryLists.Count][];
        for (int i = 0; i < entryLists.Length; ++i) entryLists[i] = [];
        for (int i = 0; i < _trieBuilderResult.Size; ++i)
        {
            entryLists[_trieBuilderResult.Id(i)] = _entryLists[i].ToArray();
        }

        // Replace duplicate entry lists with references.
        numDuplicates = 0;
        var seen = new Dictionary<byte[], int>(ByteArrayComparer.Instance);
        var varint = new List<byte>(IntEncode.MaxVarint32Bytes);
        for (int i = 0; i < entryLists.Length; ++i)
        {
            byte[] entryList = entryLists[i];
            if (entryList.Length == 0) continue;
            if (seen.TryGetValue(entryList, out int index))
            {
                varint.Clear();
                IntEncode.EncodeVarint32(varint, unchecked((uint)index));
                if (varint.Count < entryList.Length)
                {
                    entryLists[i] = varint.ToArray();
                }
                ++numDuplicates;
            }
            else
            {
                seen.Add(entryList, i);
            }
        }

        int totalLength = 0;
        foreach (byte[] entryList in entryLists) totalLength += entryList.Length;
        var data = new byte[totalLength];
        int pos = 0;
        foreach (byte[] entryList in entryLists)
        {
            entryList.CopyTo(data, pos);
            pos += entryList.Length;
        }

        return new EntryListTrieBuilderResult(_trieBuilderResult, data,
                                              ListOffsetsBuilder.BuildListOffsetsFromStrings(entryLists));
    }
}
