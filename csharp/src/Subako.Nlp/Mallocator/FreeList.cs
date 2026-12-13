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

// C# port of subako_nlp/mallocator/freelist.h.
//
// C++ returns raw `T*` pointers into chunks allocated with `new T[]`. In C#
// the chunks are `T[]` arrays and allocations are returned as
// `ArraySegment<T>` (for n elements) or `ref T` (for one element). For
// reference types, the chunk slots are populated with instances created by
// the factory (default: the parameterless constructor) the first time they are
// handed out, mirroring C++ default construction; these instances are then
// re-used after Clear().

namespace Subako.Nlp.Mallocator;

// Allocates objects of type `T` in chunks of the given `chunk_size`.
public sealed class FreeList<T>
{
    private static readonly bool IsReferenceType = !typeof(T).IsValueType;

    private readonly List<T[]> _freelist = [];
    private readonly Func<T>? _factory;
    private int _elementIndex;
    private int _chunkIndex;

    // `factory` creates the objects for reference types `T` (defaults to the
    // parameterless constructor). It is ignored for value types.
    public FreeList(int chunkSize, Func<T>? factory = null)
    {
        ChunkSize = chunkSize;
        _factory = factory;
    }

    public int ChunkSize { get; }

    public void Clear()
    {
        _chunkIndex = 0;
        _elementIndex = 0;
    }

    // Returns the number of allocated elements in-use.
    public int Size => ChunkSize * _chunkIndex + _elementIndex;

    // Returns the total number of elements that this allocator can hold without
    // growing.
    public int Capacity => ChunkSize * _freelist.Count;

    // Returns the element at the given (global) index.
    public ref T this[int index] => ref _freelist[index / ChunkSize][index % ChunkSize];

    // Allocates `size` consecutive elements (within a single chunk).
    public ArraySegment<T> Allocate(int size)
    {
        // Same (unsigned) arithmetic as C++.
        if (unchecked((uint)(_elementIndex + size - 1)) >= (uint)ChunkSize)
        {
            ++_chunkIndex;
            _elementIndex = 0;
        }

        if (_chunkIndex == _freelist.Count)
        {
            _freelist.Add(new T[ChunkSize]);
        }

        T[] chunk = _freelist[_chunkIndex];
        var result = new ArraySegment<T>(chunk, _elementIndex, size);
        if (IsReferenceType)
        {
            for (int i = _elementIndex; i < _elementIndex + size; ++i)
            {
                chunk[i] ??= CreateInstance();
            }
        }
        _elementIndex += size;
        return result;
    }

    // Allocates one element and returns a reference to it.
    public ref T Allocate()
    {
        ArraySegment<T> segment = Allocate(1);
        return ref segment.Array![segment.Offset];
    }

    private T CreateInstance() => _factory is not null ? _factory() : Activator.CreateInstance<T>();
}
