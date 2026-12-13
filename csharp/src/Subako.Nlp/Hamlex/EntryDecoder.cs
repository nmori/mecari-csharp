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

// C# port of subako_nlp/hamlex/entry_decoder.h.
//
// The C++ `EntryDecoder` is iterated with an input iterator that points back
// to the decoder; in C# the (mutable) struct is its own enumerator:
//
//     while (entry.MoveNext()) { TValue field = entry.Current; ... }
//
// `foreach (var field in entry)` also works, but enumerates a copy (so the
// original `entry` is not advanced).
//
// C++ yields `absl::StatusOr<value_type>` for each field, an error for an
// unknown field ID. Here `Current` throws an InvalidArgument
// `StatusException` for such a field (check `CurrentOk` to avoid it), and
// `Skip()` ignores it like C++.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex;

// Decodes all fields in an entry. Can only be used once.
// `default(EntryDecoder<...>)` is an empty decoder (no fields).
//
// Requires: `TFieldsDecoder` is a fields decoder (e.g. `FieldsDecoder<...>`).
public struct EntryDecoder<TFieldsDecoder, TValue>
    where TFieldsDecoder : IFieldsDecoder<TValue>
{
    private TFieldsDecoder _fieldsDecoder;
    private ReadOnlyMemory<byte> _data;
    private FieldsMask _fieldsMask;
    private TValue _value;
    private bool _ok;
    private bool _started;

    public EntryDecoder(TFieldsDecoder fieldsDecoder, FieldsMask fieldsMask, ReadOnlyMemory<byte> data)
    {
        _fieldsDecoder = fieldsDecoder;
        _data = data;
        _fieldsMask = fieldsMask;
        _value = default!;
        _ok = false;
        _started = false;
        if (!AtEnd)
        {
            _ok = _fieldsDecoder.TryDecode(_fieldsMask.CurrentId, ref _data, out _value);
        }
    }

    // Decodes the fields mask from the front of `data`.
    public EntryDecoder(TFieldsDecoder fieldsDecoder, ReadOnlyMemory<byte> data)
        : this(fieldsDecoder, FieldsMask.Decode(ref data), data)
    {
    }

    // Whether the entry has no fields (C++ `begin() == end()`).
    public readonly bool IsEmpty => AtEnd;

    // Whether this entry has a field with the given ID.
    // Only valid before decoding.
    public readonly bool HasField(byte id) => _fieldsMask.HasId(id);

    // Decodes (and discards) the remaining fields.
    public void Skip()
    {
        if (AtEnd) return;
        while (DecodeNext())
        {
        }
    }

    public readonly TFieldsDecoder FieldsDecoder => _fieldsDecoder;

    // Returns the remaining yet-to-be-decoded data.
    public readonly ReadOnlyMemory<byte> Data => _data;

    // Advances to the next field (the first call moves to the first field).
    public bool MoveNext()
    {
        if (!_started)
        {
            _started = true;
            return !AtEnd;
        }
        if (AtEnd) return false;
        return DecodeNext();
    }

    // The current field value. Throws an InvalidArgument `StatusException` if
    // the field ID is unknown to the fields decoder.
    public readonly TValue Current
    {
        get
        {
            if (!_ok) throw Status.InvalidArgument("Unknown field ID " + _fieldsMask.CurrentId);
            return _value;
        }
    }

    // Whether the current field was decoded successfully (C++ `status().ok()`).
    public readonly bool CurrentOk => _ok;

    // The ID of the current field.
    public readonly byte CurrentId => _fieldsMask.CurrentId;

    // Returns a copy of this decoder for `foreach`.
    public readonly EntryDecoder<TFieldsDecoder, TValue> GetEnumerator() => this;

    private bool DecodeNext()
    {
        byte nextId = _fieldsMask.NextId();
        if (nextId == FieldId.Invalid) return false;
        _ok = _fieldsDecoder.TryDecode(nextId, ref _data, out _value);
        return true;
    }

    private readonly bool AtEnd => _fieldsMask.CurrentId == FieldId.Invalid;
}
