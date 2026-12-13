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

// C# port of subako_nlp/hamlex/builder/sparse_int_to_int_map_builder.h/.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Options = Mecari.Deps.EliasFano.Options;
using Subako.Nlp.Flatbuffers;
using SparseIntToIntMapFb = global::subako_nlp.hamlex.SparseIntToIntMapFb;

namespace Subako.Nlp.Hamlex.Builder;

public sealed class SparseIntToIntMapBuilderResult
{
    private readonly byte[] _keysBuffer;
    private readonly ShrunkArrayBuilderResult _values;

    internal SparseIntToIntMapBuilderResult(byte[] keysBuffer, ShrunkArrayBuilderResult values)
    {
        _keysBuffer = keysBuffer;
        _values = values;
    }

    public Offset<SparseIntToIntMapFb> ToFlatBuffer(FlatBufferBuilder fbb)
    {
        VectorOffset keysFb = FlatbuffersBuild.CreateVectorFromVector(_keysBuffer, fbb, 8);
        return SparseIntToIntMapFb.CreateSparseIntToIntMapFb(fbb, keysFb, _values.ToFlatBuffer(fbb));
    }
}

public static class SparseIntToIntMapBuilder
{
    // Builds a `SparseIntToIntMap` from a span of unique key-value pairs
    // ordered by the key (smallest first).
    public static SparseIntToIntMapBuilderResult BuildSparseIntToIntMapFromSorted(
        ReadOnlySpan<(ulong Key, ulong Value)> sortedPairs)
    {
        // Index both `IteratorAt` (ONES) and `LowerBound` (ZEROS).
        var keysEncoder = new Encoder2(Options.Index.Ones | Options.Index.Zeros);

        var valuesBuilder = new ShrunkArrayBuilder();
        valuesBuilder.Reserve(sortedPairs.Length);

        foreach ((ulong key, ulong value) in sortedPairs)
        {
            Status.Check(keysEncoder.Append(key));
            valuesBuilder.Add(value);
        }
        byte[] encodedKeys = keysEncoder.Finalize();

        return new SparseIntToIntMapBuilderResult(encodedKeys, valuesBuilder.Build());
    }

    public static SparseIntToIntMapBuilderResult BuildSparseIntToIntMap(
        IEnumerable<(ulong Key, ulong Value)> keyValuePairs)
    {
        var sortedPairs = keyValuePairs.ToArray();
        Array.Sort(sortedPairs);
        return BuildSparseIntToIntMapFromSorted(sortedPairs);
    }
}
