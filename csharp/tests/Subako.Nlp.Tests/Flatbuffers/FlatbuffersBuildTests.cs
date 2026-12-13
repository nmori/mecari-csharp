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

// Tests for the C# port of subako_nlp/flatbuffers/flatbuffers_build.h (the
// C++ library has no tests).

using Google.FlatBuffers;
using Subako.Nlp.Flatbuffers;

namespace Subako.Nlp.Tests.Flatbuffers;

public class FlatbuffersBuildTest
{
    // Returns the absolute offset of the data of the vector at `vectorOffset`
    // in the finished buffer whose root is the vector.
    private static (byte[] Buffer, int DataStart, int Length) FinishWithVector(FlatBufferBuilder fbb,
        VectorOffset vector)
    {
        fbb.Finish(vector.Value);
        byte[] buffer = fbb.SizedByteArray();
        var bb = new ByteBuffer(buffer);
        int vectorPos = bb.GetInt(0);  // Root offset points at the vector length.
        int length = bb.GetInt(vectorPos);
        return (buffer, vectorPos + sizeof(int), length);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    public void CreateVectorFromVectorAlignsBytes(int alignment)
    {
        var fbb = new FlatBufferBuilder(16);
        fbb.AddByte(1);  // Misalign the builder.
        byte[] data = [1, 2, 3, 4, 5];
        VectorOffset vector = FlatbuffersBuild.CreateVectorFromVector(data, fbb, alignment);
        (byte[] buffer, int dataStart, int length) = FinishWithVector(fbb, vector);
        Assert.Equal(data.Length, length);
        Assert.Equal(data, buffer[dataStart..(dataStart + length)]);
        // The data is aligned relative to the end of the buffer, which is
        // where alignment is defined in FlatBuffers.
        Assert.Equal(0, (buffer.Length - dataStart) % alignment);
    }

    [Fact]
    public void CreateVectorFromVectorScalars()
    {
        var fbb = new FlatBufferBuilder(16);
        ushort[] data = [1, 0xffff, 3];
        (byte[] buffer, int dataStart, int length) = FinishWithVector(fbb, FlatbuffersBuild.CreateVectorFromVector(data, fbb));
        Assert.Equal(3, length);
        var bb = new ByteBuffer(buffer);
        Assert.Equal(0xffff, bb.GetUshort(dataStart + 2));

        var fbb2 = new FlatBufferBuilder(16);
        float[] floats = [1.5f, -2f];
        (buffer, dataStart, length) = FinishWithVector(fbb2, FlatbuffersBuild.CreateVectorFromVector(floats, fbb2));
        bb = new ByteBuffer(buffer);
        Assert.Equal(2, length);
        Assert.Equal(-2f, bb.GetFloat(dataStart + 4));
    }

    [Fact]
    public void CreateVectorFromFlatBufferBuilder()
    {
        var nested = new FlatBufferBuilder(16);
        nested.StartTable(1);
        nested.AddLong(0, 42, 0);
        int table = nested.EndTable();
        nested.Finish(table);
        byte[] nestedBytes = nested.SizedByteArray();
        Assert.Equal(8, FlatbuffersBuild.GetBufferMinAlignment(nested));

        var fbb = new FlatBufferBuilder(16);
        fbb.AddByte(1);
        VectorOffset vector = FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(nested, fbb);
        (byte[] buffer, int dataStart, int length) = FinishWithVector(fbb, vector);
        Assert.Equal(nestedBytes, buffer[dataStart..(dataStart + length)]);
        Assert.Equal(0, (buffer.Length - dataStart) % 8);
    }

    [Fact]
    public void EmptyVector()
    {
        var fbb = new FlatBufferBuilder(16);
        (_, _, int length) = FinishWithVector(fbb, FlatbuffersBuild.CreateVectorFromVector(ReadOnlySpan<byte>.Empty, fbb));
        Assert.Equal(0, length);
    }
}
