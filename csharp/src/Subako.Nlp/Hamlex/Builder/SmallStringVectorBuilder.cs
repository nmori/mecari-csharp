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

// C# port of subako_nlp/hamlex/builder/small_string_vector_builder.h.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Collections;
using Subako.Nlp.Flatbuffers;
using SmallStringVectorFb = global::subako_nlp.hamlex.SmallStringVectorFb;

namespace Subako.Nlp.Hamlex.Builder;

// `SmallStringVectorData` contains the data for serializing a
// `SmallStringVectorFb`.
public sealed class SmallStringVectorData
{
    private readonly ushort[] _offsets;
    private readonly byte[] _concatenatedElements;

    internal SmallStringVectorData(ushort[] offsets, byte[] concatenatedElements)
    {
        _offsets = offsets;
        _concatenatedElements = concatenatedElements;
    }

    // The number of elements in this vector.
    public int Size => _offsets.Length - 1;

    public Offset<SmallStringVectorFb> ToFlatBuffer(FlatBufferBuilder fbb)
    {
        VectorOffset offsets = FlatbuffersBuild.CreateVector<ushort>(fbb, _offsets);
        VectorOffset strings = FlatbuffersBuild.CreateVector<byte>(fbb, _concatenatedElements);
        return SmallStringVectorFb.CreateSmallStringVectorFb(fbb, offsets, strings);
    }
}

// Builds `SmallStringVectorData`.
public sealed class SmallStringVectorBuilder
{
    private readonly List<byte[]> _elements;

    public SmallStringVectorBuilder()
    {
        _elements = new List<byte[]>();
    }

    public SmallStringVectorBuilder(IEnumerable<byte[]> elements)
    {
        _elements = new List<byte[]>(elements);
    }

    public SmallStringVectorBuilder(IEnumerable<string> elements)
    {
        _elements = elements.Select(Encoding.UTF8.GetBytes).ToList();
    }

    public void Add(ReadOnlySpan<byte> value) => _elements.Add(value.ToArray());

    public void Add(string value) => _elements.Add(Encoding.UTF8.GetBytes(value));

    // Throws a `StatusException` if the concatenated data is too large.
    public SmallStringVectorData Build()
    {
        var offsets = new List<ushort>(_elements.Count + 1);
        int currentOffset = 0;
        foreach (byte[] element in _elements)
        {
            offsets.Add(unchecked((ushort)currentOffset));
            currentOffset += element.Length;
        }
        Status.RetCheck(currentOffset <= 65535, "Maximum data size exceeded");
        offsets.Add((ushort)currentOffset);
        var concatenated = new byte[currentOffset];
        int pos = 0;
        foreach (byte[] element in _elements)
        {
            element.CopyTo(concatenated, pos);
            pos += element.Length;
        }
        return new SmallStringVectorData(offsets.ToArray(), concatenated);
    }
}

// `SmallStringSetData` contains the data for serializing a
// `SmallStringVectorFb` and for looking up the value's index.
public sealed class SmallStringSetData
{
    private readonly SmallStringVectorData _data;
    private readonly Dictionary<byte[], int> _elementToIndex;

    internal SmallStringSetData(SmallStringVectorData data, Dictionary<byte[], int> elementToIndex)
    {
        _data = data;
        _elementToIndex = elementToIndex;
    }

    // Returns the index of `element`. Throws an InvalidArgument
    // `StatusException` if it is not in the set.
    public int Get(ReadOnlySpan<byte> element)
    {
        if (!_elementToIndex.TryGetValue(element.ToArray(), out int index))
        {
            throw Status.InvalidArgument("String [" + CHexEscape(element) +
                                         "] not found. Did you call SmallStringSetData::Add for it?");
        }
        return index;
    }

    public int Get(string element) => Get(Encoding.UTF8.GetBytes(element));

    // The number of elements in this set.
    public int Size => _data.Size;

    public Offset<SmallStringVectorFb> ToFlatBuffer(FlatBufferBuilder fbb) => _data.ToFlatBuffer(fbb);

    // absl::CHexEscape.
    private static string CHexEscape(ReadOnlySpan<byte> src)
    {
        var sb = new StringBuilder();
        foreach (byte c in src)
        {
            switch (c)
            {
                case (byte)'\n': sb.Append("\\n"); break;
                case (byte)'\r': sb.Append("\\r"); break;
                case (byte)'\t': sb.Append("\\t"); break;
                case (byte)'"': sb.Append("\\\""); break;
                case (byte)'\'': sb.Append("\\'"); break;
                case (byte)'\\': sb.Append("\\\\"); break;
                default:
                    if (c < 0x20 || c >= 0x7F)
                    {
                        sb.Append("\\x").Append(c.ToString("x2"));
                    }
                    else
                    {
                        sb.Append((char)c);
                    }
                    break;
            }
        }
        return sb.ToString();
    }
}

// A `SmallStringVector`-backed set builder.
public sealed class SmallStringSetBuilder
{
    private readonly List<byte[]> _elements = new();

    public void Add(ReadOnlySpan<byte> value) => _elements.Add(value.ToArray());

    public void Add(string value) => _elements.Add(Encoding.UTF8.GetBytes(value));

    // Throws a `StatusException` if the concatenated data is too large.
    public SmallStringSetData Build()
    {
        _elements.Sort(ByteArrayComparer.Instance);
        var unique = new List<byte[]>(_elements.Count);
        foreach (byte[] element in _elements)
        {
            if (unique.Count == 0 || !unique[^1].AsSpan().SequenceEqual(element)) unique.Add(element);
        }
        var elementToIndex = new Dictionary<byte[], int>(unique.Count, ByteArrayComparer.Instance);
        int index = 0;
        foreach (byte[] element in unique)
        {
            elementToIndex.Add(element, index++);
        }
        SmallStringVectorData ssvData = new SmallStringVectorBuilder(unique).Build();
        return new SmallStringSetData(ssvData, elementToIndex);
    }
}
