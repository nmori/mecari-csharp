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

// C# port of subako_nlp/hamlex/builder/shrunk_array_builder.h/.cc.

using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Google.FlatBuffers;
using Subako.Nlp.Flatbuffers;
using ShrunkArrayFb = global::subako_nlp.hamlex.ShrunkArrayFb;
using ShrunkArrayFbKey = global::subako_nlp.hamlex.ShrunkArrayFbKey;

namespace Subako.Nlp.Hamlex.Builder;

// See gloop/util/coding/shrunk-array.h
public enum ShrunkArrayComplexity
{
    ZerosMsb = 1,
    ZeroSkewedWithRepeats = 2,
    RepeatsFrequency = 3,
    TryAll = 4,
}

public sealed class ShrunkArrayBuilderResult
{
    private readonly ulong[] _values;

    internal ShrunkArrayBuilderResult(ulong[] values)
    {
        _values = values;
    }

    public Offset<ShrunkArrayFb> ToFlatBuffer(FlatBufferBuilder fbb,
                                              ShrunkArrayComplexity complexity = ShrunkArrayComplexity.TryAll) =>
        ShrunkArrayBuilder.BuildShrunkArrayFlatBuffer(fbb, _values, complexity);
}

// Builder for `ShrunkArrayFb`.
public sealed class ShrunkArrayBuilder
{
    private readonly List<ulong> _values = new();

    public void Add(ulong value) => _values.Add(value);

    public void Reserve(int size) => _values.EnsureCapacity(size);

    public ShrunkArrayBuilderResult Build() => new(_values.ToArray());

    public static Offset<ShrunkArrayFb> BuildShrunkArrayFlatBuffer(
        FlatBufferBuilder fbb, ReadOnlySpan<ulong> values,
        ShrunkArrayComplexity complexity = ShrunkArrayComplexity.TryAll)
    {
        Span<ulong> decodeKey = stackalloc ulong[2];
        var shrunkVector = new List<ulong>();

        int bestComplexity = 0;
        if (complexity == ShrunkArrayComplexity.TryAll)
        {
            int smallestSize = int.MaxValue;
            for (int i = 1; i <= 3; ++i)
            {
                shrunkVector.Clear();
                ShrunkArray.Write(values, i, decodeKey, shrunkVector);
                int size = shrunkVector.Count;
                if (size < smallestSize)
                {
                    smallestSize = size;
                    bestComplexity = i;
                }
            }
        }
        else
        {
            bestComplexity = (int)complexity;
        }

        if (!(complexity == ShrunkArrayComplexity.TryAll && bestComplexity == 3))
        {
            shrunkVector.Clear();
            ShrunkArray.Write(values, bestComplexity, decodeKey, shrunkVector);
        }

        var key = new byte[2 * sizeof(ulong)];
        BinaryPrimitives.WriteUInt64LittleEndian(key, decodeKey[0]);
        BinaryPrimitives.WriteUInt64LittleEndian(key.AsSpan(sizeof(ulong)), decodeKey[1]);

        VectorOffset shrunkVectorFb = default;
        if (shrunkVector.Count != 0)
        {
            var shrunkVectorRaw = new byte[shrunkVector.Count * sizeof(ulong)];
            ReadOnlySpan<ulong> words = CollectionsMarshal.AsSpan(shrunkVector);
            for (int i = 0; i < words.Length; ++i)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(shrunkVectorRaw.AsSpan(i * sizeof(ulong)), words[i]);
            }
            shrunkVectorFb = FlatbuffersBuild.CreateVector<byte>(fbb, shrunkVectorRaw);
        }

        // C++ CreateShrunkArrayFb(fbb, &key, array): add_array, then add_key
        // (the struct is serialized inline right before it is added).
        ShrunkArrayFb.StartShrunkArrayFb(fbb);
        ShrunkArrayFb.AddArray(fbb, shrunkVectorFb);
        ShrunkArrayFb.AddKey(fbb, ShrunkArrayFbKey.CreateShrunkArrayFbKey(fbb, key));
        return ShrunkArrayFb.EndShrunkArrayFb(fbb);
    }
}
