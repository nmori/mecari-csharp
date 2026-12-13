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

// Not in C++: the C# counterpart of the node's
// `absl::InlinedVector<SubNodeT, 1> subnodes` member (see base_japanese_node.h).
//
// Sub-nodes are structs stored inline in an array owned by the node. Elements
// are accessed by reference (`ref TSubNode`), so they can be mutated in place:
//
//   ref var subnode = ref node.SubNodes[0];
//   subnode.Pron = pron;
//   foreach (ref var s in node.SubNodes) { ... }
//
// Nodes are pooled by the lattice allocator: `Clear()` keeps the array (no
// reallocation when the node is reused for the next sentence).

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Mecari;

/// <summary>A growable list of sub-node structs with by-reference element access.</summary>
public sealed class SubNodeList<TSubNode>
    where TSubNode : struct
{
    private TSubNode[] _items = [];
    private int _count;

    /// <summary>The number of sub-nodes (C++ <c>size()</c>).</summary>
    public int Count
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _count;
    }

    /// <summary>C++ <c>empty()</c>.</summary>
    public bool IsEmpty => _count == 0;

    /// <summary>The sub-node at <paramref name="index"/>, by reference.</summary>
    public ref TSubNode this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if ((uint)index >= (uint)_count) ThrowIndexOutOfRange();
            return ref _items[index];
        }
    }

    /// <summary>C++ <c>front()</c>.</summary>
    public ref TSubNode First => ref this[0];

    /// <summary>C++ <c>back()</c>.</summary>
    public ref TSubNode Last => ref this[_count - 1];

    /// <summary>The sub-nodes as a span (invalidated by insertions).</summary>
    public Span<TSubNode> AsSpan() => _items.AsSpan(0, _count);

    /// <summary>Appends a default sub-node and returns it (C++ <c>emplace_back()</c>).</summary>
    public ref TSubNode Add()
    {
        EnsureCapacity(_count + 1);
        ref TSubNode result = ref _items[_count++];
        result = default;
        return ref result;
    }

    /// <summary>Appends a copy of <paramref name="subnode"/> (C++ <c>push_back</c>).</summary>
    public void Add(in TSubNode subnode)
    {
        EnsureCapacity(_count + 1);
        _items[_count++] = subnode;
    }

    /// <summary>Inserts a copy of <paramref name="subnode"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, in TSubNode subnode)
    {
        if ((uint)index > (uint)_count) ThrowIndexOutOfRange();
        EnsureCapacity(_count + 1);
        Array.Copy(_items, index, _items, index + 1, _count - index);
        _items[index] = subnode;
        ++_count;
    }

    /// <summary>Removes the sub-node at <paramref name="index"/> (C++ <c>erase</c>).</summary>
    public void RemoveAt(int index)
    {
        if ((uint)index >= (uint)_count) ThrowIndexOutOfRange();
        --_count;
        Array.Copy(_items, index + 1, _items, index, _count - index);
        _items[_count] = default;
    }

    /// <summary>C++ <c>pop_back()</c>.</summary>
    public void RemoveLast()
    {
        Debug.Assert(_count > 0);
        _items[--_count] = default;
    }

    /// <summary>C++ <c>resize(n)</c> (new elements are default-initialized).</summary>
    public void Resize(int count)
    {
        if (count < _count)
        {
            Array.Clear(_items, count, _count - count);
        }
        else
        {
            EnsureCapacity(count);
            Array.Clear(_items, _count, count - _count);
        }
        _count = count;
    }

    /// <summary>C++ <c>reserve(n)</c>.</summary>
    public void Reserve(int capacity) => EnsureCapacity(capacity);

    /// <summary>C++ <c>clear()</c>. Keeps the capacity.</summary>
    public void Clear()
    {
        if (_count != 0)
        {
            Array.Clear(_items, 0, _count);
            _count = 0;
        }
    }

    /// <summary>C++ copy assignment (<c>subnodes = other.subnodes</c>).</summary>
    public void CopyFrom(SubNodeList<TSubNode> other)
    {
        if (ReferenceEquals(this, other)) return;
        Clear();
        EnsureCapacity(other._count);
        Array.Copy(other._items, _items, other._count);
        _count = other._count;
    }

    /// <summary>Returns a copy of the sub-nodes.</summary>
    public TSubNode[] ToArray() => AsSpan().ToArray();

    public Enumerator GetEnumerator() => new(this);

    private void EnsureCapacity(int capacity)
    {
        if (_items.Length < capacity)
        {
            Array.Resize(ref _items, Math.Max(capacity, _items.Length * 2));
        }
    }

    private static void ThrowIndexOutOfRange() => throw new ArgumentOutOfRangeException("index");

    /// <summary>Enumerates the sub-nodes by reference (<c>foreach (ref var s in list)</c>).</summary>
    public struct Enumerator
    {
        private readonly SubNodeList<TSubNode> _list;
        private int _index;

        internal Enumerator(SubNodeList<TSubNode> list)
        {
            _list = list;
            _index = -1;
        }

        public readonly ref TSubNode Current => ref _list._items[_index];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext() => ++_index < _list._count;
    }
}
