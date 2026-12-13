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

// C# port of subako_nlp/hamlex/decoders/small_string_vector_element_decoder.h.

using System.Buffers.Binary;
using SmallStringVectorFb = global::subako_nlp.hamlex.SmallStringVectorFb;

namespace Subako.Nlp.Hamlex.Decoders;

// Decodes an element in a `SmallStringVectorFb` from its index.
//
// Expects the value to be encoded as a single-byte index into the strings
// vector.
//
// See ./small_string_vector.fbs for format information.
public readonly struct SmallStringVectorUint8ElementDecoder : IValueDecoder<ReadOnlyMemory<byte>>
{
    private readonly ReadOnlyMemory<byte> _offsets;  // little-endian uint16s
    private readonly ReadOnlyMemory<byte> _data;

    // `fb` must outlive this decoder.
    public SmallStringVectorUint8ElementDecoder(SmallStringVectorFb fb)
    {
        _offsets = FbBytes.GetScalars<ushort>(fb.GetOffsetsBytes(), fb.OffsetsLength);
        _data = FbBytes.Get(fb.GetStringsBytes());
    }

    // Decodes the string encoded as a single byte index from `data`.
    public ReadOnlyMemory<byte> Decode(ref ReadOnlyMemory<byte> data) => Decode(ref data, 0);

    // Decodes the string encoded as a single byte index from `data`.
    //
    // If `offset` is given, adds the `offset` to the index before lookup.
    public ReadOnlyMemory<byte> Decode(ref ReadOnlyMemory<byte> data, int offset)
    {
        int index = data.Span[0] + offset;
        data = data[1..];
        return GetSymbol(unchecked((byte)index));
    }

    public ReadOnlyMemory<byte> GetSymbol(byte index)
    {
        ReadOnlySpan<byte> offsets = _offsets.Span;
        ushort offset = BinaryPrimitives.ReadUInt16LittleEndian(offsets[(index * 2)..]);
        ushort nextOffset = BinaryPrimitives.ReadUInt16LittleEndian(offsets[((index + 1) * 2)..]);
        return _data.Slice(offset, nextOffset - offset);
    }
}

// Decodes an element in a `SmallStringVectorFb` from its index.
//
// Expects the value to be encoded as a varint32 index into the strings vector.
//
// See ./small_string_vector.fbs for format information.
public readonly struct SmallStringVectorVarint32ElementDecoder : IValueDecoder<ReadOnlyMemory<byte>>
{
    private readonly ReadOnlyMemory<byte> _offsets;  // little-endian uint16s
    private readonly ReadOnlyMemory<byte> _data;

    // `fb` must outlive this decoder.
    public SmallStringVectorVarint32ElementDecoder(SmallStringVectorFb fb)
    {
        _offsets = FbBytes.GetScalars<ushort>(fb.GetOffsetsBytes(), fb.OffsetsLength);
        _data = FbBytes.Get(fb.GetStringsBytes());
    }

    // Decodes the string encoded as a varint index from `data`.
    public ReadOnlyMemory<byte> Decode(ref ReadOnlyMemory<byte> data) => Decode(ref data, 0);

    // Decodes the string encoded as a varint index from `data`.
    //
    // If `offset` is given, adds the `offset` to the index before lookup.
    public ReadOnlyMemory<byte> Decode(ref ReadOnlyMemory<byte> data, int offset) =>
        GetSymbol(unchecked(new Varint32Decoder().Decode(ref data) + (uint)offset));

    public ReadOnlyMemory<byte> GetSymbol(uint index)
    {
        ReadOnlySpan<byte> offsets = _offsets.Span;
        ushort offset = BinaryPrimitives.ReadUInt16LittleEndian(offsets[checked((int)index * 2)..]);
        ushort nextOffset = BinaryPrimitives.ReadUInt16LittleEndian(offsets[checked(((int)index + 1) * 2)..]);
        return _data.Slice(offset, nextOffset - offset);
    }
}
