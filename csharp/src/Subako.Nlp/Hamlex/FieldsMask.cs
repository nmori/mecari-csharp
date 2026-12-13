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

// C# port of subako_nlp/hamlex/fields_mask.h.

using System.Diagnostics;
using System.Numerics;
using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Hamlex;

// A bitset of field IDs.
//
// `default(FieldsMask)` is the C++ default-constructed mask: no fields and an
// invalid current ID.
public struct FieldsMask
{
    private uint _value;

    // The current ID plus one (so that `default` has an invalid current ID).
    private byte _currentIdPlusOne;

    public FieldsMask(uint value)
    {
        _value = value;
        _currentIdPlusOne = unchecked((byte)(CalculateCurrentId(value) + 1));
    }

    // Creates an empty FieldsMask (without any fields).
    public static FieldsMask Empty() => new(0);

    // Decodes a varint32-encoded mask from the front of `data` and consumes it.
    public static FieldsMask Decode(ref ReadOnlySpan<byte> data)
    {
        bool varint32Decoded = IntDecode.DecodeVarint32(ref data, out uint value);
        Debug.Assert(varint32Decoded);
        return new FieldsMask(value);
    }

    // Decodes a varint32-encoded mask from the front of `data` and consumes it.
    public static FieldsMask Decode(ref ReadOnlyMemory<byte> data)
    {
        ReadOnlySpan<byte> span = data.Span;
        int length = span.Length;
        FieldsMask mask = Decode(ref span);
        data = data[(length - span.Length)..];
        return mask;
    }

    // Whether the `FieldsMask` is empty (does not contain any fields).
    public readonly bool IsEmpty => _value == 0;

    // Whether the `FieldsMask` has the given field ID.
    public readonly bool HasId(byte id) => (_value & (1u << id)) != 0;

    // Returns the current (smallest) field ID.
    public readonly byte CurrentId => unchecked((byte)(_currentIdPlusOne - 1));

    // Updates the current ID to the next ID.
    // Returns the new current ID.
    // Requires: CurrentId != FieldId.Invalid
    public byte NextId()
    {
        _value &= ~(1u << CurrentId);
        byte currentId = CalculateCurrentId(_value);
        _currentIdPlusOne = unchecked((byte)(currentId + 1));
        return currentId;
    }

    // The raw bits of the mask.
    public readonly uint Value => _value;

    private static byte CalculateCurrentId(uint value) =>
        value == 0 ? FieldId.Invalid : (byte)BitOperations.TrailingZeroCount(value);
}
