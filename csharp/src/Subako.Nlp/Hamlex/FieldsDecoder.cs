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

// C# port of the `FieldsDecoder` class template of
// subako_nlp/hamlex/field_decoder.h for 1..4 field decoders (the C++ template
// is variadic; C# generics are not, so this file provides arities
// 1..4). Each field is given as a (field ID, decoder) pair; the decoded value
// type is `FieldValue<T0, ...>`. For more fields, or to avoid the
// `FieldValue` union, implement `IFieldsDecoder<TValue>` directly.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex;

// Decodes fields using the decoder types associated with the given IDs.
// The IDs of the field decoders must be unique.
public readonly struct FieldsDecoder<TDecoder0, T0> : IFieldsDecoder<FieldValue<T0>>
    where TDecoder0 : IValueDecoder<T0>
{
    private readonly byte _id0;
    private readonly TDecoder0 _decoder0;

    public FieldsDecoder(byte id0, TDecoder0 decoder0)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _decoder0 = decoder0;
    }

    public FieldsDecoder(FieldDecoder<TDecoder0, T0> field0)
        : this(field0.Id, field0.Decoder)
    {
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Returns false (without consuming `data`) if the given `id` is not
    // associated with any decoder.
    public bool TryDecode(byte id, ref ReadOnlyMemory<byte> data, out FieldValue<T0> value)
    {
        if (id == _id0)
        {
            TDecoder0 decoder = _decoder0;
            value = FieldValue<T0>.From0(decoder.Decode(ref data));
            return true;
        }
        value = default;
        return false;
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Throws an InvalidArgument `StatusException` if the given `id` is not
    // associated with any decoder.
    public FieldValue<T0> Decode(byte id, ref ReadOnlyMemory<byte> data)
    {
        if (!TryDecode(id, ref data, out FieldValue<T0> value))
        {
            throw Status.InvalidArgument("Unknown field ID " + id);
        }
        return value;
    }
}

// Decodes fields using the decoder types associated with the given IDs.
// The IDs of the field decoders must be unique.
public readonly struct FieldsDecoder<TDecoder0, T0, TDecoder1, T1> : IFieldsDecoder<FieldValue<T0, T1>>
    where TDecoder0 : IValueDecoder<T0>
    where TDecoder1 : IValueDecoder<T1>
{
    private readonly byte _id0;
    private readonly TDecoder0 _decoder0;
    private readonly byte _id1;
    private readonly TDecoder1 _decoder1;

    public FieldsDecoder(byte id0, TDecoder0 decoder0, byte id1, TDecoder1 decoder1)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        Status.Check(id1 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _decoder0 = decoder0;
        _id1 = id1;
        _decoder1 = decoder1;
    }

    public FieldsDecoder(FieldDecoder<TDecoder0, T0> field0, FieldDecoder<TDecoder1, T1> field1)
        : this(field0.Id, field0.Decoder, field1.Id, field1.Decoder)
    {
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Returns false (without consuming `data`) if the given `id` is not
    // associated with any decoder.
    public bool TryDecode(byte id, ref ReadOnlyMemory<byte> data, out FieldValue<T0, T1> value)
    {
        if (id == _id0)
        {
            TDecoder0 decoder = _decoder0;
            value = FieldValue<T0, T1>.From0(decoder.Decode(ref data));
            return true;
        }
        if (id == _id1)
        {
            TDecoder1 decoder = _decoder1;
            value = FieldValue<T0, T1>.From1(decoder.Decode(ref data));
            return true;
        }
        value = default;
        return false;
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Throws an InvalidArgument `StatusException` if the given `id` is not
    // associated with any decoder.
    public FieldValue<T0, T1> Decode(byte id, ref ReadOnlyMemory<byte> data)
    {
        if (!TryDecode(id, ref data, out FieldValue<T0, T1> value))
        {
            throw Status.InvalidArgument("Unknown field ID " + id);
        }
        return value;
    }
}

// Decodes fields using the decoder types associated with the given IDs.
// The IDs of the field decoders must be unique.
public readonly struct FieldsDecoder<TDecoder0, T0, TDecoder1, T1, TDecoder2, T2> : IFieldsDecoder<FieldValue<T0, T1, T2>>
    where TDecoder0 : IValueDecoder<T0>
    where TDecoder1 : IValueDecoder<T1>
    where TDecoder2 : IValueDecoder<T2>
{
    private readonly byte _id0;
    private readonly TDecoder0 _decoder0;
    private readonly byte _id1;
    private readonly TDecoder1 _decoder1;
    private readonly byte _id2;
    private readonly TDecoder2 _decoder2;

    public FieldsDecoder(byte id0, TDecoder0 decoder0, byte id1, TDecoder1 decoder1, byte id2, TDecoder2 decoder2)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        Status.Check(id1 <= FieldId.Max, "Field ID too large");
        Status.Check(id2 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _decoder0 = decoder0;
        _id1 = id1;
        _decoder1 = decoder1;
        _id2 = id2;
        _decoder2 = decoder2;
    }

    public FieldsDecoder(FieldDecoder<TDecoder0, T0> field0, FieldDecoder<TDecoder1, T1> field1, FieldDecoder<TDecoder2, T2> field2)
        : this(field0.Id, field0.Decoder, field1.Id, field1.Decoder, field2.Id, field2.Decoder)
    {
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Returns false (without consuming `data`) if the given `id` is not
    // associated with any decoder.
    public bool TryDecode(byte id, ref ReadOnlyMemory<byte> data, out FieldValue<T0, T1, T2> value)
    {
        if (id == _id0)
        {
            TDecoder0 decoder = _decoder0;
            value = FieldValue<T0, T1, T2>.From0(decoder.Decode(ref data));
            return true;
        }
        if (id == _id1)
        {
            TDecoder1 decoder = _decoder1;
            value = FieldValue<T0, T1, T2>.From1(decoder.Decode(ref data));
            return true;
        }
        if (id == _id2)
        {
            TDecoder2 decoder = _decoder2;
            value = FieldValue<T0, T1, T2>.From2(decoder.Decode(ref data));
            return true;
        }
        value = default;
        return false;
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Throws an InvalidArgument `StatusException` if the given `id` is not
    // associated with any decoder.
    public FieldValue<T0, T1, T2> Decode(byte id, ref ReadOnlyMemory<byte> data)
    {
        if (!TryDecode(id, ref data, out FieldValue<T0, T1, T2> value))
        {
            throw Status.InvalidArgument("Unknown field ID " + id);
        }
        return value;
    }
}

// Decodes fields using the decoder types associated with the given IDs.
// The IDs of the field decoders must be unique.
public readonly struct FieldsDecoder<TDecoder0, T0, TDecoder1, T1, TDecoder2, T2, TDecoder3, T3> : IFieldsDecoder<FieldValue<T0, T1, T2, T3>>
    where TDecoder0 : IValueDecoder<T0>
    where TDecoder1 : IValueDecoder<T1>
    where TDecoder2 : IValueDecoder<T2>
    where TDecoder3 : IValueDecoder<T3>
{
    private readonly byte _id0;
    private readonly TDecoder0 _decoder0;
    private readonly byte _id1;
    private readonly TDecoder1 _decoder1;
    private readonly byte _id2;
    private readonly TDecoder2 _decoder2;
    private readonly byte _id3;
    private readonly TDecoder3 _decoder3;

    public FieldsDecoder(byte id0, TDecoder0 decoder0, byte id1, TDecoder1 decoder1, byte id2, TDecoder2 decoder2, byte id3, TDecoder3 decoder3)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        Status.Check(id1 <= FieldId.Max, "Field ID too large");
        Status.Check(id2 <= FieldId.Max, "Field ID too large");
        Status.Check(id3 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _decoder0 = decoder0;
        _id1 = id1;
        _decoder1 = decoder1;
        _id2 = id2;
        _decoder2 = decoder2;
        _id3 = id3;
        _decoder3 = decoder3;
    }

    public FieldsDecoder(FieldDecoder<TDecoder0, T0> field0, FieldDecoder<TDecoder1, T1> field1, FieldDecoder<TDecoder2, T2> field2, FieldDecoder<TDecoder3, T3> field3)
        : this(field0.Id, field0.Decoder, field1.Id, field1.Decoder, field2.Id, field2.Decoder, field3.Id, field3.Decoder)
    {
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Returns false (without consuming `data`) if the given `id` is not
    // associated with any decoder.
    public bool TryDecode(byte id, ref ReadOnlyMemory<byte> data, out FieldValue<T0, T1, T2, T3> value)
    {
        if (id == _id0)
        {
            TDecoder0 decoder = _decoder0;
            value = FieldValue<T0, T1, T2, T3>.From0(decoder.Decode(ref data));
            return true;
        }
        if (id == _id1)
        {
            TDecoder1 decoder = _decoder1;
            value = FieldValue<T0, T1, T2, T3>.From1(decoder.Decode(ref data));
            return true;
        }
        if (id == _id2)
        {
            TDecoder2 decoder = _decoder2;
            value = FieldValue<T0, T1, T2, T3>.From2(decoder.Decode(ref data));
            return true;
        }
        if (id == _id3)
        {
            TDecoder3 decoder = _decoder3;
            value = FieldValue<T0, T1, T2, T3>.From3(decoder.Decode(ref data));
            return true;
        }
        value = default;
        return false;
    }

    // Decodes a single field with the given ID from `data` (consuming it).
    // Throws an InvalidArgument `StatusException` if the given `id` is not
    // associated with any decoder.
    public FieldValue<T0, T1, T2, T3> Decode(byte id, ref ReadOnlyMemory<byte> data)
    {
        if (!TryDecode(id, ref data, out FieldValue<T0, T1, T2, T3> value))
        {
            throw Status.InvalidArgument("Unknown field ID " + id);
        }
        return value;
    }
}
