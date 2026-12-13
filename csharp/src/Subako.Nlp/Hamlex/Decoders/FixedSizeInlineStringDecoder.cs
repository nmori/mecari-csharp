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

// C# port of subako_nlp/hamlex/decoders/fixed_size_inline_string_decoder.h.

namespace Subako.Nlp.Hamlex.Decoders;

// Decodes a string of a fixed size stored inline. The result is a slice of the
// data (no copy).
public readonly struct FixedSizeInlineStringDecoder : IValueDecoder<ReadOnlyMemory<byte>>
{
    private readonly int _len;

    public FixedSizeInlineStringDecoder(int len)
    {
        _len = len;
    }

    public ReadOnlyMemory<byte> Decode(ref ReadOnlyMemory<byte> data)
    {
        // absl::string_view::substr clamps the length.
        ReadOnlyMemory<byte> result = data[..Math.Min(_len, data.Length)];
        data = data[result.Length..];
        return result;
    }
}
