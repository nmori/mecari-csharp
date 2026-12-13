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

// C# port of subako_nlp/hamlex/decoders/shrunk_array_element_decoder.h.

using ShrunkArrayFb = global::subako_nlp.hamlex.ShrunkArrayFb;

namespace Subako.Nlp.Hamlex.Decoders;

// Decodes an element of a `ShrunkArray` from its varint32-encoded index.
// Thread-safe.
public readonly struct ShrunkArrayElementDecoder : IValueDecoder<ulong>
{
    private readonly ShrunkArray.UnalignedLittleEndianReader _reader;

    // `data` must outlive this decoder.
    public ShrunkArrayElementDecoder(ShrunkArrayFb data)
    {
        _reader = new ShrunkArray.UnalignedLittleEndianReader();
        Span<byte> key = stackalloc byte[16];
        var fbKey = data.Key!.Value;
        for (int i = 0; i < key.Length; ++i)
        {
            key[i] = fbKey.Data(i);
        }
        _reader.Bind(FbBytes.Get(data.GetArrayBytes()), key);
    }

    public ulong Decode(ref ReadOnlyMemory<byte> data) => this[(int)new Varint32Decoder().Decode(ref data)];

    public ulong this[long index] => _reader.SharedGet(index);
}
