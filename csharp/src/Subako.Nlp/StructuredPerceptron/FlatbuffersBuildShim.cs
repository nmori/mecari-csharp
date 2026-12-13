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

// Adapts byte-oriented vector copies used by structured_perceptron to
// Subako.Nlp.Flatbuffers.FlatbuffersBuild (port of
// subako_nlp/flatbuffers/flatbuffers_build.h).

using System.Runtime.InteropServices;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.Flatbuffers;

namespace Subako.Nlp.StructuredPerceptron;

internal static class FlatbuffersBuildShim
{
    // Copies the raw little-endian bytes of a flatbuffers vector (`bytes`, as
    // returned by the generated GetXBytes()) holding elements of `elemSize`
    // bytes into `fbb`. For uint8 vectors the data is aligned to `alignment`
    // (C++ CreateVectorFromVector / ForceVectorAlignment + CreateVector).
    public static VectorOffset CreateVectorFromVector(ArraySegment<byte>? bytes, FlatBufferBuilder fbb, int elemSize,
        int alignment)
    {
        var data = bytes ?? throw new ArgumentNullException(nameof(bytes));
        return CreateVectorFromBytes(data, fbb, elemSize, alignment);
    }

    public static VectorOffset CreateVectorFromBytes(ArraySegment<byte> data, FlatBufferBuilder fbb, int elemSize,
        int alignment)
    {
        ReadOnlySpan<byte> span = data;
        switch (elemSize)
        {
            case sizeof(byte):
                return FlatbuffersBuild.CreateVectorFromVector(span, fbb, alignment);
            case sizeof(ushort):
                Status.Check(alignment == sizeof(ushort));
                return FlatbuffersBuild.CreateVectorFromVector(MemoryMarshal.Cast<byte, ushort>(span), fbb);
            case sizeof(float):
                Status.Check(alignment == sizeof(float));
                return FlatbuffersBuild.CreateVectorFromVector(MemoryMarshal.Cast<byte, float>(span), fbb);
            default:
                throw new ArgumentOutOfRangeException(nameof(elemSize));
        }
    }
}
