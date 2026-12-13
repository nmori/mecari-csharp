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

using System.Runtime.InteropServices;

namespace Subako.Nlp.Flatbuffers;

/// <summary>
/// Zero-copy typed views of FlatBuffers scalar vectors. Works around flatc
/// 25.2.10's C# <c>GetXBytes()</c>, whose segment Count is the element count
/// (not the byte count) for multi-byte element types.
/// </summary>
public static class FbVector
{
    /// <summary>
    /// Returns the vector's elements as a span. <paramref name="segment"/> is
    /// the generated <c>GetXBytes()</c> result and <paramref name="length"/>
    /// the generated <c>XLength</c>.
    /// </summary>
    public static ReadOnlySpan<T> AsSpan<T>(ArraySegment<byte>? segment, int length)
        where T : unmanaged
    {
        if (segment is not { Array: { } array } seg || length == 0) return ReadOnlySpan<T>.Empty;
        return MemoryMarshal.Cast<byte, T>(array.AsSpan(seg.Offset, length * System.Runtime.CompilerServices.Unsafe.SizeOf<T>()));
    }

    /// <summary>Like <see cref="AsSpan{T}"/> but as raw bytes (length * sizeof(T)).</summary>
    public static ReadOnlyMemory<byte> AsBytes<T>(ArraySegment<byte>? segment, int length)
        where T : unmanaged
    {
        if (segment is not { Array: { } array } seg || length == 0) return ReadOnlyMemory<byte>.Empty;
        return array.AsMemory(seg.Offset, length * System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
    }
}
