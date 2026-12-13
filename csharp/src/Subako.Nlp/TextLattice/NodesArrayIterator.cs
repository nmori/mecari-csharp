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

// C# port of subako_nlp/text_lattice/nodes_array_iterator.h.
//
// C++ `gtl::iterator_range<TextLatticeNodesArrayIterator<NodeT>>` (a
// random-access range of per-position node vectors) becomes the value type
// `TextLatticeNodesArray<TNode>`: a slice `[offset, offset + count)` of an
// array of per-position node lists. Indexing yields the nodes at a position
// as a `ReadOnlySpan<TNode>`.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Subako.Nlp.TextLattice;

/// <summary>
/// A typed random-access range over per-position node lists
/// (C++: <c>iterator_range&lt;TextLatticeNodesArrayIterator&lt;NodeT&gt;&gt;</c>).
/// </summary>
public readonly struct TextLatticeNodesArray<TNode>
    where TNode : class
{
    private readonly List<TNode>[]? _lists;
    private readonly int _offset;
    private readonly int _count;

    public TextLatticeNodesArray(List<TNode>[] lists)
        : this(lists, 0, lists.Length)
    {
    }

    public TextLatticeNodesArray(List<TNode>[] lists, int offset, int count)
    {
        if ((uint)offset > (uint)lists.Length || (uint)count > (uint)(lists.Length - offset))
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        _lists = lists;
        _offset = offset;
        _count = count;
    }

    /// <summary>The number of positions (C++: <c>span.size()</c>).</summary>
    public int Count => _count;

    public bool IsEmpty => _count == 0;

    /// <summary>The nodes at the given (relative) position.</summary>
    public ReadOnlySpan<TNode> this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return CollectionsMarshal.AsSpan(_lists![_offset + index]);
        }
    }

    /// <summary>A sub-range of positions <c>[start, start + count)</c>.</summary>
    public TextLatticeNodesArray<TNode> Slice(int start, int count)
    {
        if ((uint)start > (uint)_count || (uint)count > (uint)(_count - start))
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        return _lists is null ? default : new TextLatticeNodesArray<TNode>(_lists, _offset + start, count);
    }

    public Enumerator GetEnumerator() => new(this);

    /// <summary>Enumerates the per-position node spans.</summary>
    public ref struct Enumerator
    {
        private readonly TextLatticeNodesArray<TNode> _array;
        private int _index;

        internal Enumerator(TextLatticeNodesArray<TNode> array)
        {
            _array = array;
            _index = -1;
        }

        public readonly ReadOnlySpan<TNode> Current => _array[_index];

        public bool MoveNext() => ++_index < _array._count;
    }
}
