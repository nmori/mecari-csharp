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

// C# port of subako_nlp/hamlex/builder/field_encoder.h (the non-variadic
// parts; see FieldsEncoder.cs for `FieldsEncoder` and `EntryEncoder`).
//
// C++ encoders return `absl::Status`; C# encoders throw a `StatusException`.
// Encoded data is appended to a `List<byte>` (C++ `std::string`).

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex.Builder;

// A value encoder (C++ "EncoderType" with `value_type` and
// `absl::Status Encode(const value_type&, std::string& out) const`).
public interface IValueEncoder<in T>
{
    // Appends the encoding of `value` to `output`. Throws a
    // `StatusException` if the value cannot be encoded.
    void Encode(T value, List<byte> output);
}

// Creates entry encoders appending to an output buffer (implemented by
// `FieldsEncoder<...>`).
public interface IFieldsEncoder<out TEntryEncoder>
    where TEntryEncoder : IDisposable
{
    TEntryEncoder CreateEntryEncoder(List<byte> output);
}

// A descriptor containing the field ID and its encoder.
public readonly struct FieldEncoder<TEncoder, T>
    where TEncoder : IValueEncoder<T>
{
    public FieldEncoder(byte id, TEncoder encoder)
    {
        Status.Check(id <= FieldId.Max, "Field ID too large");
        Id = id;
        Encoder = encoder;
    }

    public byte Id { get; }

    public TEncoder Encoder { get; }
}

// Wraps an encoder to encode the given wrapper value type.
//
// `TWrapped` exposes the underlying value as `IValueWrapper.Value` (C++: a
// public `UnderlyingEncoder::value_type value;` member).
public readonly struct EncoderTypeAlias<TUnderlyingEncoder, TUnderlying, TWrapped> : IValueEncoder<TWrapped>
    where TUnderlyingEncoder : IValueEncoder<TUnderlying>
    where TWrapped : IValueWrapper<TWrapped, TUnderlying>
{
    private readonly TUnderlyingEncoder _encoder;

    public EncoderTypeAlias(TUnderlyingEncoder encoder)
    {
        _encoder = encoder;
    }

    public void Encode(TWrapped value, List<byte> output) => _encoder.Encode(value.Value, output);
}
