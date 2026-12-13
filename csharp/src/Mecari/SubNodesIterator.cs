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

// C# port of mecari/subnodes_iterator.h.
//
// C++ iterates over `absl::Span<NodePtrT>`; here the node sequence is a
// `ReadOnlyListSlice<BaseJapaneseNode<TSubNode>>` (an offset/count view over
// an `IReadOnlyList`). Because `IReadOnlyList<out T>` is covariant, a
// `List<JapaneseNodeMecari>` (e.g. an analyzer's best path) can be passed
// directly and `TSubNode` is inferred:
//
//   foreach (ref var subnode in SubNodesIterators.MakeSubNodesRange(path)) ...
//
// Iterators are copyable structs (like C++ iterators) with `Increment()` /
// `Decrement()` (C++ `++` / `--`), `==`, and `Current` returning the sub-node
// by reference (C++ `operator*`). Ranges support `foreach (ref var s in range)`.

using System.Collections;
using System.Diagnostics;

namespace Mecari;

/// <summary>A view of <c>Count</c> elements of a list starting at <c>Offset</c> (C++ <c>absl::Span</c>).</summary>
public readonly struct ReadOnlyListSlice<T> : IReadOnlyList<T>
{
    private readonly IReadOnlyList<T>? _list;
    private readonly int _offset;
    private readonly int _count;

    public ReadOnlyListSlice(IReadOnlyList<T> list)
        : this(list, 0, list.Count)
    {
    }

    public ReadOnlyListSlice(IReadOnlyList<T> list, int offset, int count)
    {
        if ((uint)offset > (uint)list.Count || (uint)count > (uint)(list.Count - offset))
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        _list = list;
        _offset = offset;
        _count = count;
    }

    /// <summary>The underlying list (null for a default slice).</summary>
    public IReadOnlyList<T>? List => _list;

    public int Offset => _offset;

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            return _list![_offset + index];
        }
    }

    /// <summary>C++ <c>back()</c>.</summary>
    public T Last => this[_count - 1];

    /// <summary>C++ <c>subspan(start, length)</c> (<paramref name="length"/> is clamped).</summary>
    public ReadOnlyListSlice<T> Slice(int start, int length)
    {
        if ((uint)start > (uint)_count) throw new ArgumentOutOfRangeException(nameof(start));
        length = Math.Min(length, _count - start);
        if (_list == null) return this;
        return new(_list, _offset + start, length);
    }

    /// <summary>C++ <c>subspan(start)</c>.</summary>
    public ReadOnlyListSlice<T> Slice(int start) => Slice(start, _count - start);

    /// <summary>C++ <c>remove_suffix(n)</c>.</summary>
    public ReadOnlyListSlice<T> RemoveSuffix(int n) => Slice(0, _count - n);

    public IEnumerator<T> GetEnumerator()
    {
        for (int i = 0; i < _count; ++i) yield return _list![_offset + i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public readonly struct SubNodeSpan<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    public SubNodeSpan(ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes, int subnodeBegin, int subnodeEnd)
    {
        Nodes = nodes;
        SubNodeBegin = subnodeBegin;
        SubNodeEnd = subnodeEnd;
        // Normalize representation of the end subnode.
        if (!nodes.IsEmpty && subnodeEnd == 0)
        {
            Nodes = nodes.RemoveSuffix(1);
            SubNodeEnd = SubNodesIterators.GetSubNodeEnd(Nodes);
        }
    }

    public SubNodeSpan(ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes)
        : this(nodes, 0, SubNodesIterators.GetSubNodeEnd(nodes))
    {
    }

    public ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> Nodes { get; }

    public int SubNodeBegin { get; }

    public int SubNodeEnd { get; }
}

// Iterator over SubNodes of a Node span.
public struct SubNodesIterator<TSubNode> : IEquatable<SubNodesIterator<TSubNode>>
    where TSubNode : struct, IJapaneseSubNode
{
    private readonly SubNodeSpan<TSubNode> _span;
    private int _nodeIndex;
    private int _subnodeIndex;

    public SubNodesIterator(SubNodeSpan<TSubNode> span, int nodeIndex, int subnodeIndex)
    {
        _span = span;
        _nodeIndex = nodeIndex;
        _subnodeIndex = subnodeIndex;
        Debug.Assert(nodeIndex <= span.Nodes.Count);
        Debug.Assert(nodeIndex != 0 || subnodeIndex >= span.SubNodeBegin);
        Debug.Assert(nodeIndex != span.Nodes.Count - 1 || subnodeIndex <= span.SubNodeEnd);
    }

    public static SubNodesIterator<TSubNode> Begin(SubNodeSpan<TSubNode> span) => new(span, 0, span.SubNodeBegin);

    public static SubNodesIterator<TSubNode> End(SubNodeSpan<TSubNode> span)
    {
        int nodeIndex, subnodeIndex;
        if (span.Nodes.IsEmpty)
        {
            nodeIndex = 0;
            subnodeIndex = 0;
        }
        else
        {
            nodeIndex = span.Nodes.Count - 1;
            subnodeIndex = span.SubNodeEnd;
        }
        return new(span, nodeIndex, subnodeIndex);
    }

    // C++ `operator*` / `operator->`.
    public readonly ref TSubNode Current
    {
        get
        {
            Debug.Assert(!AtEnd);
            return ref _span.Nodes[_nodeIndex].SubNodes[_subnodeIndex];
        }
    }

    // C++ `operator++`.
    public void Increment()
    {
        Debug.Assert(!AtEnd);
        SubNodesIterators.NextSubNode(_span.Nodes, ref _nodeIndex, ref _subnodeIndex);
    }

    // C++ `operator--`.
    public void Decrement()
    {
        Debug.Assert(!AtBegin);
        SubNodesIterators.PrevSubNode(_span.Nodes, ref _nodeIndex, ref _subnodeIndex);
    }

    public readonly bool Equals(SubNodesIterator<TSubNode> other) =>
        _nodeIndex == other._nodeIndex && _subnodeIndex == other._subnodeIndex;

    public override readonly bool Equals(object? obj) => obj is SubNodesIterator<TSubNode> other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(_nodeIndex, _subnodeIndex);

    public static bool operator ==(SubNodesIterator<TSubNode> lhs, SubNodesIterator<TSubNode> rhs) => lhs.Equals(rhs);

    public static bool operator !=(SubNodesIterator<TSubNode> lhs, SubNodesIterator<TSubNode> rhs) => !lhs.Equals(rhs);

    public readonly BaseJapaneseNode<TSubNode> Node => _span.Nodes[_nodeIndex];

    public readonly int NodeIndex => _nodeIndex;

    public readonly int SubNodeIndex => _subnodeIndex;

    public readonly SubNodeSpan<TSubNode> Span => _span;

    public readonly ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> NodeSpan => _span.Nodes;

    public readonly bool AtBegin => _nodeIndex == 0 && _subnodeIndex == _span.SubNodeBegin;

    internal readonly bool AtEnd =>
        _nodeIndex == _span.Nodes.Count ||
        (_nodeIndex == _span.Nodes.Count - 1 && _span.SubNodeEnd == _subnodeIndex);

    public override readonly string ToString() => $"SubNodesIterator {{ {_nodeIndex}, {_subnodeIndex} }}";
}

// C++ `std::reverse_iterator<SubNodesIterator>`: `Current` is the sub-node
// before `Base`.
public struct ReverseSubNodesIterator<TSubNode> : IEquatable<ReverseSubNodesIterator<TSubNode>>
    where TSubNode : struct, IJapaneseSubNode
{
    private SubNodesIterator<TSubNode> _current;

    public ReverseSubNodesIterator(SubNodesIterator<TSubNode> current)
    {
        _current = current;
    }

    // C++ `base()`.
    public readonly SubNodesIterator<TSubNode> Base => _current;

    public readonly ref TSubNode Current
    {
        get
        {
            SubNodesIterator<TSubNode> tmp = _current;
            tmp.Decrement();
            return ref tmp.Current;
        }
    }

    public void Increment() => _current.Decrement();

    public void Decrement() => _current.Increment();

    public readonly bool Equals(ReverseSubNodesIterator<TSubNode> other) => _current == other._current;

    public override readonly bool Equals(object? obj) => obj is ReverseSubNodesIterator<TSubNode> other && Equals(other);

    public override readonly int GetHashCode() => _current.GetHashCode();

    public static bool operator ==(ReverseSubNodesIterator<TSubNode> lhs, ReverseSubNodesIterator<TSubNode> rhs) =>
        lhs.Equals(rhs);

    public static bool operator !=(ReverseSubNodesIterator<TSubNode> lhs, ReverseSubNodesIterator<TSubNode> rhs) =>
        !lhs.Equals(rhs);

    // Like C++, these refer to the base iterator (not the sub-node `Current`
    // refers to).
    public readonly BaseJapaneseNode<TSubNode> Node => _current.Node;

    public readonly int NodeIndex => _current.NodeIndex;

    public readonly int SubNodeIndex => _current.SubNodeIndex;

    public readonly SubNodeSpan<TSubNode> Span => _current.Span;

    public readonly ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> NodeSpan => _current.NodeSpan;

    public override readonly string ToString() =>
        $"ReverseSubNodesIterator {{ {_current.NodeIndex}, {_current.SubNodeIndex} }}";
}

public readonly struct SubNodesRange<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    private readonly SubNodeSpan<TSubNode> _span;

    public SubNodesRange(SubNodeSpan<TSubNode> span)
    {
        _span = span;
    }

    public SubNodesIterator<TSubNode> Begin() => SubNodesIterator<TSubNode>.Begin(_span);

    public SubNodesIterator<TSubNode> End() => SubNodesIterator<TSubNode>.End(_span);

    public ReverseSubNodesIterator<TSubNode> RBegin() => new(End());

    public ReverseSubNodesIterator<TSubNode> REnd() => new(Begin());

    public Enumerator GetEnumerator() => new(Begin(), End());

    // `foreach (ref var subnode in range)`.
    public struct Enumerator
    {
        private SubNodesIterator<TSubNode> _it;
        private readonly SubNodesIterator<TSubNode> _end;
        private bool _started;

        internal Enumerator(SubNodesIterator<TSubNode> begin, SubNodesIterator<TSubNode> end)
        {
            _it = begin;
            _end = end;
            _started = false;
        }

        public readonly ref TSubNode Current => ref _it.Current;

        // The iterator at the current position.
        public readonly SubNodesIterator<TSubNode> Iterator => _it;

        public bool MoveNext()
        {
            if (_started)
            {
                _it.Increment();
            }
            else
            {
                _started = true;
            }
            return _it != _end;
        }
    }
}

public readonly struct ReverseSubNodesRange<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    private readonly SubNodeSpan<TSubNode> _span;

    public ReverseSubNodesRange(SubNodeSpan<TSubNode> span)
    {
        _span = span;
    }

    public ReverseSubNodesIterator<TSubNode> Begin() => new(SubNodesIterator<TSubNode>.End(_span));

    public ReverseSubNodesIterator<TSubNode> End() => new(SubNodesIterator<TSubNode>.Begin(_span));

    public SubNodesIterator<TSubNode> RBegin() => SubNodesIterator<TSubNode>.Begin(_span);

    public SubNodesIterator<TSubNode> REnd() => SubNodesIterator<TSubNode>.End(_span);

    public Enumerator GetEnumerator() => new(Begin(), End());

    // `foreach (ref var subnode in range)`.
    public struct Enumerator
    {
        private ReverseSubNodesIterator<TSubNode> _it;
        private readonly ReverseSubNodesIterator<TSubNode> _end;
        private bool _started;

        internal Enumerator(ReverseSubNodesIterator<TSubNode> begin, ReverseSubNodesIterator<TSubNode> end)
        {
            _it = begin;
            _end = end;
            _started = false;
        }

        public readonly ref TSubNode Current => ref _it.Current;

        // The iterator at the current position.
        public readonly ReverseSubNodesIterator<TSubNode> Iterator => _it;

        public bool MoveNext()
        {
            if (_started)
            {
                _it.Increment();
            }
            else
            {
                _started = true;
            }
            return _it != _end;
        }
    }
}

/// <summary>Free functions of subnodes_iterator.h.</summary>
public static class SubNodesIterators
{
    /// <summary>C++ <c>absl::MakeSpan(nodes)</c>.</summary>
    public static ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> MakeSpan<TSubNode>(
        IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode => new(nodes);

    /// <summary>C++ <c>absl::MakeSpan(nodes).subspan(offset, count)</c>.</summary>
    public static ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> MakeSpan<TSubNode>(
        IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes, int offset, int count)
        where TSubNode : struct, IJapaneseSubNode => new(nodes, offset, count);

    // Advances nodeIndex and subnodeIndex to point to the next subnode.
    public static void NextSubNode<TSubNode>(ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes, ref int nodeIndex,
                                             ref int subnodeIndex)
        where TSubNode : struct, IJapaneseSubNode
    {
        Debug.Assert(nodeIndex < nodes.Count);
        Debug.Assert(subnodeIndex < nodes[nodeIndex].SubNodes.Count);
        if (subnodeIndex + 1 != nodes[nodeIndex].SubNodes.Count || nodeIndex + 1 == nodes.Count)
        {
            ++subnodeIndex;
        }
        else
        {
            ++nodeIndex;
            subnodeIndex = 0;
        }
    }

    public static void NextSubNode<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes, ref int nodeIndex,
                                             ref int subnodeIndex)
        where TSubNode : struct, IJapaneseSubNode =>
        NextSubNode(new ReadOnlyListSlice<BaseJapaneseNode<TSubNode>>(nodes), ref nodeIndex, ref subnodeIndex);

    // Advances nodeIndex and subnodeIndex to point to the previous subnode.
    // Subnode must not be the first one.
    public static void PrevSubNode<TSubNode>(ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes, ref int nodeIndex,
                                             ref int subnodeIndex)
        where TSubNode : struct, IJapaneseSubNode
    {
        Debug.Assert(!(nodeIndex == 0 && subnodeIndex == 0));
        if (subnodeIndex != 0)
        {
            --subnodeIndex;
        }
        else
        {
            --nodeIndex;
            subnodeIndex = nodes[nodeIndex].SubNodes.Count - 1;
        }
    }

    public static void PrevSubNode<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes, ref int nodeIndex,
                                             ref int subnodeIndex)
        where TSubNode : struct, IJapaneseSubNode =>
        PrevSubNode(new ReadOnlyListSlice<BaseJapaneseNode<TSubNode>>(nodes), ref nodeIndex, ref subnodeIndex);

    // Returns the index of the last subnode of the last node + 1.
    // Returns 0 if the nodes are empty.
    public static int GetSubNodeEnd<TSubNode>(ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode =>
        nodes.IsEmpty ? 0 : nodes.Last.SubNodes.Count;

    public static int GetSubNodeEnd<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode =>
        nodes.Count == 0 ? 0 : nodes[^1].SubNodes.Count;

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(SubNodeSpan<TSubNode> span)
        where TSubNode : struct, IJapaneseSubNode => new(span);

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode => new(new SubNodeSpan<TSubNode>(nodes));

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode => MakeSubNodesRange(MakeSpan(nodes));

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes, int subnodeBegin, int subnodeEnd)
        where TSubNode : struct, IJapaneseSubNode => new(new SubNodeSpan<TSubNode>(nodes, subnodeBegin, subnodeEnd));

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                                      int subnodeBegin, int subnodeEnd)
        where TSubNode : struct, IJapaneseSubNode => MakeSubNodesRange(MakeSpan(nodes), subnodeBegin, subnodeEnd);

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(SubNodesIterator<TSubNode> begin,
                                                                      SubNodesIterator<TSubNode> end)
        where TSubNode : struct, IJapaneseSubNode
    {
        Debug.Assert(ReferenceEquals(begin.Span.Nodes.List, end.Span.Nodes.List) &&
                     begin.Span.Nodes.Offset == end.Span.Nodes.Offset);
        return new(new SubNodeSpan<TSubNode>(
            begin.NodeSpan.Slice(begin.NodeIndex, end.NodeIndex - begin.NodeIndex + 1), begin.SubNodeIndex,
            end.SubNodeIndex));
    }

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes, int subnodeBegin)
        where TSubNode : struct, IJapaneseSubNode => MakeSubNodesRange(nodes, subnodeBegin, GetSubNodeEnd(nodes));

    public static SubNodesRange<TSubNode> MakeSubNodesRange<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                                      int subnodeBegin)
        where TSubNode : struct, IJapaneseSubNode => MakeSubNodesRange(MakeSpan(nodes), subnodeBegin);

    public static ReverseSubNodesRange<TSubNode> MakeReverseSubNodesRange<TSubNode>(SubNodeSpan<TSubNode> span)
        where TSubNode : struct, IJapaneseSubNode => new(span);

    public static ReverseSubNodesRange<TSubNode> MakeReverseSubNodesRange<TSubNode>(
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode => new(new SubNodeSpan<TSubNode>(nodes));

    public static ReverseSubNodesRange<TSubNode> MakeReverseSubNodesRange<TSubNode>(
        IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes)
        where TSubNode : struct, IJapaneseSubNode => MakeReverseSubNodesRange(MakeSpan(nodes));

    public static ReverseSubNodesRange<TSubNode> MakeReverseSubNodesRange<TSubNode>(
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> nodes, int subnodeBegin, int subnodeEnd)
        where TSubNode : struct, IJapaneseSubNode => new(new SubNodeSpan<TSubNode>(nodes, subnodeBegin, subnodeEnd));

    public static ReverseSubNodesRange<TSubNode> MakeReverseSubNodesRange<TSubNode>(
        IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes, int subnodeBegin, int subnodeEnd)
        where TSubNode : struct, IJapaneseSubNode =>
        MakeReverseSubNodesRange(MakeSpan(nodes), subnodeBegin, subnodeEnd);
}
