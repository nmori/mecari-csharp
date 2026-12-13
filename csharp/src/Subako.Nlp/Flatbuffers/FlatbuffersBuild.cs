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

// C# port of subako_nlp/flatbuffers/flatbuffers_build.h/.cc.
//
// Adapted to Google.FlatBuffers (C#). The C++ functions take a
// `const flatbuffers::Vector<T>*`; here they take the vector contents as a
// span (generated C# accessors expose byte vectors as
// `GetXBytes()` -> ArraySegment<byte>?). The produced bytes, alignment and
// padding are identical to the C++ FlatBufferBuilder.

using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Google.FlatBuffers;

namespace Subako.Nlp.Flatbuffers;

public static class FlatbuffersBuild
{
    // Copies a uint8 vector into `fbb`, forcing the given alignment of the
    // vector data (like C++ FlatBufferBuilder::ForceVectorAlignment).
    public static VectorOffset CreateVectorFromVector(ReadOnlySpan<byte> vec, FlatBufferBuilder fbb, int alignment = 8)
    {
        ForceVectorAlignment(fbb, vec.Length, sizeof(byte), alignment);
        return CreateVector(fbb, vec);
    }

    public static VectorOffset CreateVectorFromVector(ReadOnlySpan<ushort> vec, FlatBufferBuilder fbb) =>
        CreateVector(fbb, vec);

    public static VectorOffset CreateVectorFromVector(ReadOnlySpan<float> vec, FlatBufferBuilder fbb) =>
        CreateVector(fbb, vec);

    // Copies the (finished) buffer of `nestedFbb` as a uint8 vector into `fbb`,
    // aligned to the minimum alignment of the nested buffer.
    public static VectorOffset CreateVectorFromFlatBufferBuilder(FlatBufferBuilder nestedFbb, FlatBufferBuilder fbb)
    {
        ArraySegment<byte> nested = GetFinishedBytes(nestedFbb);
        ForceVectorAlignment(fbb, nested.Count, sizeof(byte), GetBufferMinAlignment(nestedFbb));
        return CreateVector(fbb, (ReadOnlySpan<byte>)nested);
    }

    // Equivalent of C++ FlatBufferBuilder::ForceVectorAlignment(): pads so that
    // the next vector of `len` elements of `elemSize` bytes starts at a
    // multiple of `alignment`.
    public static void ForceVectorAlignment(FlatBufferBuilder fbb, int len, int elemSize, int alignment)
    {
        if (len == 0)
        {
            return;
        }
        Debug.Assert(BitOperations.IsPow2(alignment), "alignment must be a power of 2");
        // C# Prep(size, additionalBytes) == C++ PreAlign(additionalBytes, size).
        fbb.Prep(alignment, len * elemSize);
    }

    // Equivalent of C++ FlatBufferBuilder::CreateVector(const T*, size_t) for
    // scalar element types.
    public static unsafe VectorOffset CreateVector<T>(FlatBufferBuilder fbb, ReadOnlySpan<T> data)
        where T : unmanaged
    {
        int elemSize = sizeof(T);
        fbb.StartVector(elemSize, data.Length, elemSize);
        if (data.Length > 0)
        {
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(data);
            fixed (byte* p = bytes)
            {
                fbb.Add<T>((IntPtr)p, bytes.Length);
            }
        }
        return fbb.EndVector();
    }

    // Returns the bytes of the buffer built so far (the finished buffer once
    // Finish() has been called), like C++ GetBufferPointer()/GetSize().
    public static ArraySegment<byte> GetFinishedBytes(FlatBufferBuilder fbb)
    {
        ByteBuffer bb = fbb.DataBuffer;
        int size = fbb.Offset;
        return bb.ToArraySegment(bb.Length - size, size);
    }

    // Equivalent of C++ FlatBufferBuilder::GetBufferMinAlignment().
    public static int GetBufferMinAlignment(FlatBufferBuilder fbb) => MinAlign(fbb);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_minAlign")]
    private static extern ref int MinAlign(FlatBufferBuilder fbb);
}
