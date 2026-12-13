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

// C# port of the `FieldsEncoder` and `EntryEncoder` class templates of
// subako_nlp/hamlex/builder/field_encoder.h for 1..4 field encoders (the C++
// templates are variadic; this file provides arities 1..4).

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex.Builder;

// Encodes fields using the encoder types associated with the given IDs.
// The IDs of the field encoders must be unique.
public sealed class FieldsEncoder<TEncoder0, T0> : IFieldsEncoder<EntryEncoder<TEncoder0, T0>>
    where TEncoder0 : IValueEncoder<T0>
{
    private readonly byte _id0;
    private readonly TEncoder0 _encoder0;

    public FieldsEncoder(byte id0, TEncoder0 encoder0)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _encoder0 = encoder0;
    }

    public FieldsEncoder(FieldEncoder<TEncoder0, T0> field0)
        : this(field0.Id, field0.Encoder)
    {
    }

    // The ID of field 0.
    public byte Id0 => _id0;

    // Encodes a value of field 0 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode0(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id0);
        _encoder0.Encode(value, encodedValue);
    }

    public void Encode(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode0(value, ref maskEncoder, encodedValue);

    // Creates an `EntryEncoder` which appends the entry to `output` when
    // disposed.
    public EntryEncoder<TEncoder0, T0> CreateEntryEncoder(List<byte> output) => new(this, output);
}

// Encodes fields for a single entry. The data (the fields mask followed by
// the fields in declaration order) is appended to the output buffer on
// `Dispose()` (C++: on destruction).
public sealed class EntryEncoder<TEncoder0, T0> : IDisposable
    where TEncoder0 : IValueEncoder<T0>
{
    private readonly FieldsEncoder<TEncoder0, T0> _fieldsEncoder;
    private readonly List<byte> _out;
    private FieldsMaskEncoder _maskEncoder;
    private List<byte>? _encodedValue0;
    private bool _disposed;

    // `encoder` and `output` must outlive this `EntryEncoder`.
    public EntryEncoder(FieldsEncoder<TEncoder0, T0> encoder, List<byte> output)
    {
        _fieldsEncoder = encoder;
        _out = output;
    }

    // Encodes a value of field 0.
    public void Encode0(T0 value) =>
        _fieldsEncoder.Encode0(value, ref _maskEncoder, _encodedValue0 ??= new List<byte>());

    public void Encode(T0 value) => Encode0(value);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _maskEncoder.Encode(_out);
        if (_maskEncoder.IsSet(_fieldsEncoder.Id0) && _encodedValue0 is not null)
        {
            _out.AddRange(_encodedValue0);
        }
    }
}

// Encodes fields using the encoder types associated with the given IDs.
// The IDs of the field encoders must be unique.
public sealed class FieldsEncoder<TEncoder0, T0, TEncoder1, T1> : IFieldsEncoder<EntryEncoder<TEncoder0, T0, TEncoder1, T1>>
    where TEncoder0 : IValueEncoder<T0>
    where TEncoder1 : IValueEncoder<T1>
{
    private readonly byte _id0;
    private readonly TEncoder0 _encoder0;
    private readonly byte _id1;
    private readonly TEncoder1 _encoder1;

    public FieldsEncoder(byte id0, TEncoder0 encoder0, byte id1, TEncoder1 encoder1)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        Status.Check(id1 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _encoder0 = encoder0;
        _id1 = id1;
        _encoder1 = encoder1;
    }

    public FieldsEncoder(FieldEncoder<TEncoder0, T0> field0, FieldEncoder<TEncoder1, T1> field1)
        : this(field0.Id, field0.Encoder, field1.Id, field1.Encoder)
    {
    }

    // The ID of field 0.
    public byte Id0 => _id0;

    // Encodes a value of field 0 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode0(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id0);
        _encoder0.Encode(value, encodedValue);
    }

    public void Encode(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode0(value, ref maskEncoder, encodedValue);

    // The ID of field 1.
    public byte Id1 => _id1;

    // Encodes a value of field 1 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode1(T1 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id1);
        _encoder1.Encode(value, encodedValue);
    }

    public void Encode(T1 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode1(value, ref maskEncoder, encodedValue);

    // Creates an `EntryEncoder` which appends the entry to `output` when
    // disposed.
    public EntryEncoder<TEncoder0, T0, TEncoder1, T1> CreateEntryEncoder(List<byte> output) => new(this, output);
}

// Encodes fields for a single entry. The data (the fields mask followed by
// the fields in declaration order) is appended to the output buffer on
// `Dispose()` (C++: on destruction).
public sealed class EntryEncoder<TEncoder0, T0, TEncoder1, T1> : IDisposable
    where TEncoder0 : IValueEncoder<T0>
    where TEncoder1 : IValueEncoder<T1>
{
    private readonly FieldsEncoder<TEncoder0, T0, TEncoder1, T1> _fieldsEncoder;
    private readonly List<byte> _out;
    private FieldsMaskEncoder _maskEncoder;
    private List<byte>? _encodedValue0;
    private List<byte>? _encodedValue1;
    private bool _disposed;

    // `encoder` and `output` must outlive this `EntryEncoder`.
    public EntryEncoder(FieldsEncoder<TEncoder0, T0, TEncoder1, T1> encoder, List<byte> output)
    {
        _fieldsEncoder = encoder;
        _out = output;
    }

    // Encodes a value of field 0.
    public void Encode0(T0 value) =>
        _fieldsEncoder.Encode0(value, ref _maskEncoder, _encodedValue0 ??= new List<byte>());

    public void Encode(T0 value) => Encode0(value);

    // Encodes a value of field 1.
    public void Encode1(T1 value) =>
        _fieldsEncoder.Encode1(value, ref _maskEncoder, _encodedValue1 ??= new List<byte>());

    public void Encode(T1 value) => Encode1(value);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _maskEncoder.Encode(_out);
        if (_maskEncoder.IsSet(_fieldsEncoder.Id0) && _encodedValue0 is not null)
        {
            _out.AddRange(_encodedValue0);
        }
        if (_maskEncoder.IsSet(_fieldsEncoder.Id1) && _encodedValue1 is not null)
        {
            _out.AddRange(_encodedValue1);
        }
    }
}

// Encodes fields using the encoder types associated with the given IDs.
// The IDs of the field encoders must be unique.
public sealed class FieldsEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2> : IFieldsEncoder<EntryEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2>>
    where TEncoder0 : IValueEncoder<T0>
    where TEncoder1 : IValueEncoder<T1>
    where TEncoder2 : IValueEncoder<T2>
{
    private readonly byte _id0;
    private readonly TEncoder0 _encoder0;
    private readonly byte _id1;
    private readonly TEncoder1 _encoder1;
    private readonly byte _id2;
    private readonly TEncoder2 _encoder2;

    public FieldsEncoder(byte id0, TEncoder0 encoder0, byte id1, TEncoder1 encoder1, byte id2, TEncoder2 encoder2)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        Status.Check(id1 <= FieldId.Max, "Field ID too large");
        Status.Check(id2 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _encoder0 = encoder0;
        _id1 = id1;
        _encoder1 = encoder1;
        _id2 = id2;
        _encoder2 = encoder2;
    }

    public FieldsEncoder(FieldEncoder<TEncoder0, T0> field0, FieldEncoder<TEncoder1, T1> field1, FieldEncoder<TEncoder2, T2> field2)
        : this(field0.Id, field0.Encoder, field1.Id, field1.Encoder, field2.Id, field2.Encoder)
    {
    }

    // The ID of field 0.
    public byte Id0 => _id0;

    // Encodes a value of field 0 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode0(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id0);
        _encoder0.Encode(value, encodedValue);
    }

    public void Encode(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode0(value, ref maskEncoder, encodedValue);

    // The ID of field 1.
    public byte Id1 => _id1;

    // Encodes a value of field 1 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode1(T1 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id1);
        _encoder1.Encode(value, encodedValue);
    }

    public void Encode(T1 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode1(value, ref maskEncoder, encodedValue);

    // The ID of field 2.
    public byte Id2 => _id2;

    // Encodes a value of field 2 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode2(T2 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id2);
        _encoder2.Encode(value, encodedValue);
    }

    public void Encode(T2 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode2(value, ref maskEncoder, encodedValue);

    // Creates an `EntryEncoder` which appends the entry to `output` when
    // disposed.
    public EntryEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2> CreateEntryEncoder(List<byte> output) => new(this, output);
}

// Encodes fields for a single entry. The data (the fields mask followed by
// the fields in declaration order) is appended to the output buffer on
// `Dispose()` (C++: on destruction).
public sealed class EntryEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2> : IDisposable
    where TEncoder0 : IValueEncoder<T0>
    where TEncoder1 : IValueEncoder<T1>
    where TEncoder2 : IValueEncoder<T2>
{
    private readonly FieldsEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2> _fieldsEncoder;
    private readonly List<byte> _out;
    private FieldsMaskEncoder _maskEncoder;
    private List<byte>? _encodedValue0;
    private List<byte>? _encodedValue1;
    private List<byte>? _encodedValue2;
    private bool _disposed;

    // `encoder` and `output` must outlive this `EntryEncoder`.
    public EntryEncoder(FieldsEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2> encoder, List<byte> output)
    {
        _fieldsEncoder = encoder;
        _out = output;
    }

    // Encodes a value of field 0.
    public void Encode0(T0 value) =>
        _fieldsEncoder.Encode0(value, ref _maskEncoder, _encodedValue0 ??= new List<byte>());

    public void Encode(T0 value) => Encode0(value);

    // Encodes a value of field 1.
    public void Encode1(T1 value) =>
        _fieldsEncoder.Encode1(value, ref _maskEncoder, _encodedValue1 ??= new List<byte>());

    public void Encode(T1 value) => Encode1(value);

    // Encodes a value of field 2.
    public void Encode2(T2 value) =>
        _fieldsEncoder.Encode2(value, ref _maskEncoder, _encodedValue2 ??= new List<byte>());

    public void Encode(T2 value) => Encode2(value);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _maskEncoder.Encode(_out);
        if (_maskEncoder.IsSet(_fieldsEncoder.Id0) && _encodedValue0 is not null)
        {
            _out.AddRange(_encodedValue0);
        }
        if (_maskEncoder.IsSet(_fieldsEncoder.Id1) && _encodedValue1 is not null)
        {
            _out.AddRange(_encodedValue1);
        }
        if (_maskEncoder.IsSet(_fieldsEncoder.Id2) && _encodedValue2 is not null)
        {
            _out.AddRange(_encodedValue2);
        }
    }
}

// Encodes fields using the encoder types associated with the given IDs.
// The IDs of the field encoders must be unique.
public sealed class FieldsEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2, TEncoder3, T3> : IFieldsEncoder<EntryEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2, TEncoder3, T3>>
    where TEncoder0 : IValueEncoder<T0>
    where TEncoder1 : IValueEncoder<T1>
    where TEncoder2 : IValueEncoder<T2>
    where TEncoder3 : IValueEncoder<T3>
{
    private readonly byte _id0;
    private readonly TEncoder0 _encoder0;
    private readonly byte _id1;
    private readonly TEncoder1 _encoder1;
    private readonly byte _id2;
    private readonly TEncoder2 _encoder2;
    private readonly byte _id3;
    private readonly TEncoder3 _encoder3;

    public FieldsEncoder(byte id0, TEncoder0 encoder0, byte id1, TEncoder1 encoder1, byte id2, TEncoder2 encoder2, byte id3, TEncoder3 encoder3)
    {
        Status.Check(id0 <= FieldId.Max, "Field ID too large");
        Status.Check(id1 <= FieldId.Max, "Field ID too large");
        Status.Check(id2 <= FieldId.Max, "Field ID too large");
        Status.Check(id3 <= FieldId.Max, "Field ID too large");
        _id0 = id0;
        _encoder0 = encoder0;
        _id1 = id1;
        _encoder1 = encoder1;
        _id2 = id2;
        _encoder2 = encoder2;
        _id3 = id3;
        _encoder3 = encoder3;
    }

    public FieldsEncoder(FieldEncoder<TEncoder0, T0> field0, FieldEncoder<TEncoder1, T1> field1, FieldEncoder<TEncoder2, T2> field2, FieldEncoder<TEncoder3, T3> field3)
        : this(field0.Id, field0.Encoder, field1.Id, field1.Encoder, field2.Id, field2.Encoder, field3.Id, field3.Encoder)
    {
    }

    // The ID of field 0.
    public byte Id0 => _id0;

    // Encodes a value of field 0 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode0(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id0);
        _encoder0.Encode(value, encodedValue);
    }

    public void Encode(T0 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode0(value, ref maskEncoder, encodedValue);

    // The ID of field 1.
    public byte Id1 => _id1;

    // Encodes a value of field 1 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode1(T1 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id1);
        _encoder1.Encode(value, encodedValue);
    }

    public void Encode(T1 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode1(value, ref maskEncoder, encodedValue);

    // The ID of field 2.
    public byte Id2 => _id2;

    // Encodes a value of field 2 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode2(T2 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id2);
        _encoder2.Encode(value, encodedValue);
    }

    public void Encode(T2 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode2(value, ref maskEncoder, encodedValue);

    // The ID of field 3.
    public byte Id3 => _id3;

    // Encodes a value of field 3 into `encodedValue` and sets its ID in
    // `maskEncoder`. Throws a `StatusException` on encoding errors.
    public void Encode3(T3 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue)
    {
        maskEncoder.Set(_id3);
        _encoder3.Encode(value, encodedValue);
    }

    public void Encode(T3 value, ref FieldsMaskEncoder maskEncoder, List<byte> encodedValue) =>
        Encode3(value, ref maskEncoder, encodedValue);

    // Creates an `EntryEncoder` which appends the entry to `output` when
    // disposed.
    public EntryEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2, TEncoder3, T3> CreateEntryEncoder(List<byte> output) => new(this, output);
}

// Encodes fields for a single entry. The data (the fields mask followed by
// the fields in declaration order) is appended to the output buffer on
// `Dispose()` (C++: on destruction).
public sealed class EntryEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2, TEncoder3, T3> : IDisposable
    where TEncoder0 : IValueEncoder<T0>
    where TEncoder1 : IValueEncoder<T1>
    where TEncoder2 : IValueEncoder<T2>
    where TEncoder3 : IValueEncoder<T3>
{
    private readonly FieldsEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2, TEncoder3, T3> _fieldsEncoder;
    private readonly List<byte> _out;
    private FieldsMaskEncoder _maskEncoder;
    private List<byte>? _encodedValue0;
    private List<byte>? _encodedValue1;
    private List<byte>? _encodedValue2;
    private List<byte>? _encodedValue3;
    private bool _disposed;

    // `encoder` and `output` must outlive this `EntryEncoder`.
    public EntryEncoder(FieldsEncoder<TEncoder0, T0, TEncoder1, T1, TEncoder2, T2, TEncoder3, T3> encoder, List<byte> output)
    {
        _fieldsEncoder = encoder;
        _out = output;
    }

    // Encodes a value of field 0.
    public void Encode0(T0 value) =>
        _fieldsEncoder.Encode0(value, ref _maskEncoder, _encodedValue0 ??= new List<byte>());

    public void Encode(T0 value) => Encode0(value);

    // Encodes a value of field 1.
    public void Encode1(T1 value) =>
        _fieldsEncoder.Encode1(value, ref _maskEncoder, _encodedValue1 ??= new List<byte>());

    public void Encode(T1 value) => Encode1(value);

    // Encodes a value of field 2.
    public void Encode2(T2 value) =>
        _fieldsEncoder.Encode2(value, ref _maskEncoder, _encodedValue2 ??= new List<byte>());

    public void Encode(T2 value) => Encode2(value);

    // Encodes a value of field 3.
    public void Encode3(T3 value) =>
        _fieldsEncoder.Encode3(value, ref _maskEncoder, _encodedValue3 ??= new List<byte>());

    public void Encode(T3 value) => Encode3(value);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _maskEncoder.Encode(_out);
        if (_maskEncoder.IsSet(_fieldsEncoder.Id0) && _encodedValue0 is not null)
        {
            _out.AddRange(_encodedValue0);
        }
        if (_maskEncoder.IsSet(_fieldsEncoder.Id1) && _encodedValue1 is not null)
        {
            _out.AddRange(_encodedValue1);
        }
        if (_maskEncoder.IsSet(_fieldsEncoder.Id2) && _encodedValue2 is not null)
        {
            _out.AddRange(_encodedValue2);
        }
        if (_maskEncoder.IsSet(_fieldsEncoder.Id3) && _encodedValue3 is not null)
        {
            _out.AddRange(_encodedValue3);
        }
    }
}
