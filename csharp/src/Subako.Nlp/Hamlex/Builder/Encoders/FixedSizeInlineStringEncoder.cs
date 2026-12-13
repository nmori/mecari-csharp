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

// C# port of subako_nlp/hamlex/builder/encoders/fixed_size_inline_string_encoder.h.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex.Builder.Encoders;

// Encodes a string of a fixed size directly.
public readonly struct FixedSizeInlineStringEncoder : IValueEncoder<ReadOnlyMemory<byte>>
{
    private readonly int _len;

    public FixedSizeInlineStringEncoder(int len)
    {
        _len = len;
    }

    public void Encode(ReadOnlyMemory<byte> str, List<byte> output)
    {
        Status.RetCheck(str.Length == _len, "str.size() == len_");
        output.AddRange(str.Span);
    }
}
