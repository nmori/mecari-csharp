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

// C# port of subako_nlp/hamlex/builder/encoders/small_string_set_element_encoder.h.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex.Builder.Encoders;

// Encodes a small string set element as a single-byte index.
public readonly struct SmallStringSetElementEncoder : IValueEncoder<ReadOnlyMemory<byte>>
{
    private readonly SmallStringSetData _data;

    private SmallStringSetElementEncoder(SmallStringSetData data)
    {
        _data = data;
    }

    // `data` must outlive the encoder. Throws a `StatusException` if the set
    // has more than 256 elements.
    public static SmallStringSetElementEncoder From(SmallStringSetData data)
    {
        Status.RetCheck(data.Size <= 256, "Set too large: cannot use single-byte index encoding");
        return new SmallStringSetElementEncoder(data);
    }

    // Throws an InvalidArgument `StatusException` if `value` is not in the
    // set.
    public void Encode(ReadOnlyMemory<byte> value, List<byte> output)
    {
        int index = _data.Get(value.Span);
        output.Add(unchecked((byte)index));
    }
}
