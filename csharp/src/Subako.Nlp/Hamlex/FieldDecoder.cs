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

// C# port of subako_nlp/hamlex/field_decoder.h.
//
// C++ uses compile-time field IDs and variadic templates. In C#:
//   * A value decoder (C++ "DecoderType" with `value_type` and
//     `value_type Decode(absl::string_view& data) const`) implements
//     `IValueDecoder<T>`. Decoders are typically (readonly) structs so that
//     the generic code is specialized and calls are inlined.
//   * `FieldDecoder<TDecoder, T>` is the (ID, decoder) descriptor.
//   * `FieldsDecoder<TDecoder0, T0, ...>` (see FieldsDecoder.cs, arities
//     1..4) decodes to `FieldValue<T0, ...>` (the C++ `std::variant`).
//   * Any type implementing `IFieldsDecoder<TValue>` can be used by
//     `EntryDecoder`, `EntryListDecoder` and `EntryListTrie`.
//
// Data is passed as `ReadOnlyMemory<byte>` (C++ `absl::string_view&`) so that
// decoders can return slices of it (e.g. `FixedSizeInlineStringDecoder`)
// without copying.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex;

// A value decoder. `Decode` must consume the decoded prefix of `data`.
public interface IValueDecoder<out T>
{
    T Decode(ref ReadOnlyMemory<byte> data);
}

// Decodes fields by ID (C++ `FieldsDecoder<...>::Decode`).
public interface IFieldsDecoder<TValue>
{
    // Decodes a single field with the given ID from `data`, consuming it.
    // Returns false if the given `id` is not associated with any decoder
    // (C++ returns an InvalidArgument status).
    bool TryDecode(byte id, ref ReadOnlyMemory<byte> data, out TValue value);
}

// A descriptor containing the field ID and its decoder.
public readonly struct FieldDecoder<TDecoder, T>
    where TDecoder : IValueDecoder<T>
{
    public FieldDecoder(byte id, TDecoder decoder)
    {
        Status.Check(id <= FieldId.Max, "Field ID too large");
        Id = id;
        Decoder = decoder;
    }

    public byte Id { get; }

    public TDecoder Decoder { get; }
}

// A value type that wraps a single value (C++: a struct with a public `value`
// member, used with `DecoderTypeAlias` and `EncoderTypeAlias`).
public interface IValueWrapper<TSelf, T>
    where TSelf : IValueWrapper<TSelf, T>
{
    // Wraps `value` (C++ `WrappedValueType{value}`).
    static abstract TSelf Wrap(T value);

    // The wrapped value (C++ `value.value`).
    T Value { get; }
}

// Wraps a decoder to decode to the given wrapper value type.
public readonly struct DecoderTypeAlias<TUnderlyingDecoder, TUnderlying, TWrapped> : IValueDecoder<TWrapped>
    where TUnderlyingDecoder : IValueDecoder<TUnderlying>
    where TWrapped : IValueWrapper<TWrapped, TUnderlying>
{
    private readonly TUnderlyingDecoder _decoder;

    public DecoderTypeAlias(TUnderlyingDecoder decoder)
    {
        _decoder = decoder;
    }

    public TWrapped Decode(ref ReadOnlyMemory<byte> data)
    {
        TUnderlyingDecoder decoder = _decoder;
        return TWrapped.Wrap(decoder.Decode(ref data));
    }
}
