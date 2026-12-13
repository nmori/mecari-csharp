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

// C# port of subako_nlp/hamlex/list_offsets.h/.cc.

using Mecari.Deps.EliasFano;

namespace Subako.Nlp.Hamlex;

// Provides pairs of `{begin, size}` based on an Elias-Fano encoded list of
// offsets.
//
// The list of offsets must contain an offset for each element plus an
// additional offset after the last element.
//
// Example:
//   offsets: {0, 3, 10}
//   Get(1) => {3, 7}
public sealed class ListOffsets
{
    public readonly record struct Span(int Begin, int Size);

    private readonly Decoder _decoder;

    // Requires: The underlying data of the decoder must outlive this array.
    public ListOffsets(Decoder decoder)
    {
        _decoder = decoder;
    }

    // `eliasFanoData` must outlive the result. Throws a `StatusException` on
    // invalid data.
    public static ListOffsets From(ReadOnlyMemory<byte> eliasFanoData) => new(Decoder.Make(eliasFanoData));

    // Given an element index, returns its corresponding span.
    public Span Get(uint id)
    {
        Decoder.Iterator it = _decoder.IteratorAt(id);
        // ++it is guaranteed to exist because there is an extra element for the
        // final offset.
        ulong begin = it.Value;
        it.Increment();
        return new Span((int)begin, (int)(it.Value - begin));
    }
}
