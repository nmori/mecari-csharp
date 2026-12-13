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

// C# port of subako_nlp/hamlex/entry_list_decoder.h.
//
// Iterate the entries with the struct enumerator. Its `Current` returns the
// current `EntryDecoder` by reference so that decoding the fields of an entry
// in place lets `MoveNext()` continue from where the field decoding stopped
// (like C++, where the iterator owns the `EntryDecoder`):
//
//     var entries = entryListDecoder.GetEnumerator();
//     while (entries.MoveNext())
//     {
//         ref var entry = ref entries.Current;
//         while (entry.MoveNext()) { var field = entry.Current; ... }
//     }
//
// `foreach (var entry in entryListDecoder)` works too (each `entry` is then a
// copy; advancing re-decodes the fields of the entry to skip them).

using System.Diagnostics.CodeAnalysis;

namespace Subako.Nlp.Hamlex;

// Decodes a list of entries.
//
// Requires: `TFieldsDecoder` is a fields decoder (e.g. `FieldsDecoder<...>`).
//
// `default(EntryListDecoder<...>)` is the empty decoder (no entries).
public readonly struct EntryListDecoder<TFieldsDecoder, TValue>
    where TFieldsDecoder : IFieldsDecoder<TValue>
{
    private readonly uint _id;
    private readonly TFieldsDecoder _fieldsDecoder;
    private readonly ReadOnlyMemory<byte> _data;
    private readonly FieldsMask _fieldsMask;

    // Whether this is not the empty (default) decoder; C++ tells the empty
    // decoder from an empty entry list by a null data pointer.
    private readonly bool _valid;

    // Decodes the fields mask of the first entry from `data`.
    public EntryListDecoder(uint id, TFieldsDecoder fieldsDecoder, ReadOnlyMemory<byte> data)
    {
        _id = id;
        _fieldsDecoder = fieldsDecoder;
        _data = data;
        _fieldsMask = FieldsMask.Decode(ref _data);
        _valid = true;
    }

    // `fieldsMask` is the fields mask of the first entry.
    public EntryListDecoder(uint id, TFieldsDecoder fieldsDecoder, FieldsMask fieldsMask, ReadOnlyMemory<byte> data)
    {
        _id = id;
        _fieldsDecoder = fieldsDecoder;
        _data = data;
        _fieldsMask = fieldsMask;
        _valid = true;
    }

    // The trie ID of the entry list (`Trie.InvalidId` for the empty decoder).
    public uint Id => _valid ? _id : Trie.InvalidId;

    // Whether there are no entries (C++ `begin() == end()`).
    public bool IsEmpty => !_valid;

    public Enumerator GetEnumerator() => new(_valid, new EntryDecoder<TFieldsDecoder, TValue>(_fieldsDecoder, _fieldsMask, _data));

    // Iterates over the entries. Can only be used once.
    public struct Enumerator
    {
        private EntryDecoder<TFieldsDecoder, TValue> _entryDecoder;
        private bool _atEnd;
        private bool _started;

        internal Enumerator(bool valid, EntryDecoder<TFieldsDecoder, TValue> entryDecoder)
        {
            _entryDecoder = valid ? entryDecoder : default;
            _atEnd = !valid;
            _started = false;
        }

        // Moving to the next entry invalidates the previous `Current`.
        [UnscopedRef]
        public ref EntryDecoder<TFieldsDecoder, TValue> Current => ref _entryDecoder;

        // Whether the enumerator is past the last entry.
        public readonly bool AtEnd => _atEnd;

        public bool MoveNext()
        {
            if (!_started)
            {
                _started = true;
                return !_atEnd;
            }
            if (_atEnd) return false;
            _entryDecoder.Skip();
            if (_entryDecoder.Data.IsEmpty)
            {
                _entryDecoder = default;
                _atEnd = true;
                return false;
            }
            _entryDecoder = new EntryDecoder<TFieldsDecoder, TValue>(_entryDecoder.FieldsDecoder, _entryDecoder.Data);
            return true;
        }
    }
}
