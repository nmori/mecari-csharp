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

// C# port of subako_nlp/hamlex/builder/list_offsets_builder.h/.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Options = Mecari.Deps.EliasFano.Options;
using Subako.Nlp.Flatbuffers;

namespace Subako.Nlp.Hamlex.Builder;

public sealed class ListOffsetsBuilderResult
{
    private readonly byte[] _buffer;

    internal ListOffsetsBuilderResult(byte[] buffer)
    {
        _buffer = buffer;
    }

    // Creates the 8-byte aligned vector of the Elias-Fano encoded offsets.
    public VectorOffset ToFlatBuffer(FlatBufferBuilder fbb) =>
        FlatbuffersBuild.CreateVectorFromVector(_buffer, fbb, 8);

    public ReadOnlyMemory<byte> Data => _buffer;
}

public static class ListOffsetsBuilder
{
    public static ListOffsetsBuilderResult BuildListOffsets(ReadOnlySpan<ulong> offsets)
    {
        for (int i = 1; i < offsets.Length; ++i)
        {
            Status.Check(offsets[i - 1] <= offsets[i], "offsets must be sorted");
        }

        // Use index for fast IteratorAt.
        var efEncoder = new Encoder2(Options.Index.Ones);
        foreach (ulong offset in offsets) Status.Check(efEncoder.Append(offset));
        return new ListOffsetsBuilderResult(efEncoder.FinalizeToStr());
    }

    // Builds the offsets of the concatenation of `strings`.
    public static ListOffsetsBuilderResult BuildListOffsetsFromStrings(IEnumerable<int> stringSizes)
    {
        var offsets = new List<ulong>();
        ulong offset = 0;
        foreach (int size in stringSizes)
        {
            offsets.Add(offset);
            offset += (ulong)size;
        }
        offsets.Add(offset);
        return BuildListOffsets(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(offsets));
    }

    public static ListOffsetsBuilderResult BuildListOffsetsFromStrings(IEnumerable<byte[]> strings) =>
        BuildListOffsetsFromStrings(strings.Select(s => s.Length));

    public static ListOffsetsBuilderResult BuildListOffsetsFromStrings(IEnumerable<string> strings) =>
        BuildListOffsetsFromStrings(strings.Select(s => System.Text.Encoding.UTF8.GetByteCount(s)));
}
