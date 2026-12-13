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

// C# port of subako_nlp/hamlex/decoders/varint32_decoder.h.

using System.Diagnostics;
using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Hamlex.Decoders;

// Decodes a varint32-encoded `uint`.
public readonly struct Varint32Decoder : IValueDecoder<uint>
{
    public uint Decode(ref ReadOnlyMemory<byte> data)
    {
        ReadOnlySpan<byte> span = data.Span;
        uint result = Decode(ref span);
        data = data[(data.Length - span.Length)..];
        return result;
    }

    // Span variant of `Decode`.
    public uint Decode(ref ReadOnlySpan<byte> data)
    {
        if (!IntDecode.DecodeVarint32(ref data, out uint result))
        {
            Debug.Fail("varint32 decoding failed for 0x" + Convert.ToHexString(data));
        }
        return result;
    }
}
