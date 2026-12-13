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

// C# port of subako_nlp/text_lattice/nodes_iterator.h.
//
// The C++ bidirectional iterator is a mutable struct with `Increment()` /
// `Decrement()` (and `++` / `--` operators). Ranges are value types with
// allocation-free struct enumerators for `foreach`; they also implement
// `IEnumerable<TNode>` for LINQ / test convenience (that path allocates).

using System.Collections;
using System.Diagnostics;

namespace Subako.Nlp.TextLattice;

/// <summary>
/// A bidirectional iterator over all the nodes in a range of per-position
/// node lists, skipping empty positions.
/// The end iterator is always <c>{span.Count - 1, span[^1].Length}</c>.
/// </summary>
public struct TextLatticeNodesIterator<TNode> : IEquatable<TextLatticeNodesIterator<TNode>>
    where TNode : class
{
    private readonly TextLatticeNodesArray<TNode> _span;
    private int _spanIndex;
    private int _nodeIndex;

    public TextLatticeNodesIterator(TextLatticeNodesArray<TNode> span, int spanIndex, int nodeIndex)
    {
        Debug.Assert(spanIndex <= span.Count);
#if DEBUG
        if (spanIndex == span.Count - 1)
        {
            Debug.Assert(nodeIndex <= span[spanIndex].Length);
        }
#endif
        _span = span;
        _spanIndex = spanIndex;
        _nodeIndex = nodeIndex;
    }

    public static TextLatticeNodesIterator<TNode> Begin(TextLatticeNodesArray<TNode> span)
    {
        // Skip empty spans.
        int spanIndex = 0;
        while (spanIndex + 1 < span.Count && span[spanIndex].IsEmpty)
        {
            ++spanIndex;
        }
        return new(span, spanIndex, 0);
    }

    public static TextLatticeNodesIterator<TNode> End(TextLatticeNodesArray<TNode> span)
    {
        int spanIndex, nodeIndex;
        if (span.IsEmpty)
        {
            spanIndex = 0;
            nodeIndex = 0;
        }
        else
        {
            spanIndex = span.Count - 1;
            nodeIndex = span[spanIndex].Length;
        }
        return new(span, spanIndex, nodeIndex);
    }

    /// <summary>The current node (C++: <c>operator*</c>).</summary>
    public readonly TNode Current
    {
        get
        {
            Debug.Assert(_nodeIndex < At(_spanIndex).Length);
            return At(_spanIndex)[_nodeIndex];
        }
    }

    public readonly int SpanIndex => _spanIndex;

    public readonly int NodeIndex => _nodeIndex;

    public void Increment()
    {
        Debug.Assert(_spanIndex < _span.Count);
        Debug.Assert(_nodeIndex < At(_spanIndex).Length);
        if (_nodeIndex + 1 != At(_spanIndex).Length || _spanIndex + 1 == _span.Count)
        {
            ++_nodeIndex;
        }
        else
        {
            do
            {
                ++_spanIndex;
            } while (_spanIndex != _span.Count && At(_spanIndex).IsEmpty);
            if (_spanIndex == _span.Count)
            {
                // end iterator is always {span.Count - 1, span.back().size()}.
                _spanIndex = _span.Count - 1;
                _nodeIndex = _span[_span.Count - 1].Length;
            }
            else
            {
                Debug.Assert(!At(_spanIndex).IsEmpty);
                _nodeIndex = 0;
            }
        }
    }

    public void Decrement()
    {
        Debug.Assert(!(_spanIndex == 0 && _nodeIndex == 0));
        if (_nodeIndex != 0)
        {
            --_nodeIndex;
        }
        else
        {
            do
            {
                Debug.Assert(_spanIndex > 0);
                --_spanIndex;
            } while (_spanIndex != 0 && At(_spanIndex).IsEmpty);
            if (At(_spanIndex).IsEmpty)
            {
                _nodeIndex = 0;
            }
            else
            {
                _nodeIndex = At(_spanIndex).Length - 1;
            }
        }
    }

    public static TextLatticeNodesIterator<TNode> operator ++(TextLatticeNodesIterator<TNode> it)
    {
        it.Increment();
        return it;
    }

    public static TextLatticeNodesIterator<TNode> operator --(TextLatticeNodesIterator<TNode> it)
    {
        it.Decrement();
        return it;
    }

    public readonly bool Equals(TextLatticeNodesIterator<TNode> other) =>
        _spanIndex == other._spanIndex && _nodeIndex == other._nodeIndex;

    public override readonly bool Equals(object? obj) =>
        obj is TextLatticeNodesIterator<TNode> other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(_spanIndex, _nodeIndex);

    public static bool operator ==(TextLatticeNodesIterator<TNode> lhs, TextLatticeNodesIterator<TNode> rhs) =>
        lhs.Equals(rhs);

    public static bool operator !=(TextLatticeNodesIterator<TNode> lhs, TextLatticeNodesIterator<TNode> rhs) =>
        !lhs.Equals(rhs);

    private readonly ReadOnlySpan<TNode> At(int index) => _span[index];
}

/// <summary>A forward range of nodes over per-position node lists.</summary>
public readonly struct TextLatticeNodesRange<TNode> : IEnumerable<TNode>
    where TNode : class
{
    private readonly TextLatticeNodesIterator<TNode> _begin;
    private readonly TextLatticeNodesIterator<TNode> _end;

    public TextLatticeNodesRange(TextLatticeNodesArray<TNode> span, bool skipFirst = false)
    {
        _begin = TextLatticeNodesIterator<TNode>.Begin(span);
        _end = TextLatticeNodesIterator<TNode>.End(span);
        if (skipFirst && _begin != _end)
        {
            _begin.Increment();
        }
    }

    public TextLatticeNodesIterator<TNode> Begin => _begin;

    public TextLatticeNodesIterator<TNode> End => _end;

    public bool IsEmpty => _begin == _end;

    /// <summary>The number of nodes (C++: <c>std::distance(begin, end)</c>).</summary>
    public int Count
    {
        get
        {
            int n = 0;
            for (TextLatticeNodesIterator<TNode> it = _begin; it != _end; it.Increment())
            {
                ++n;
            }
            return n;
        }
    }

    /// <summary>The nodes in reverse order (C++: <c>rbegin()</c>/<c>rend()</c>).</summary>
    public ReverseTextLatticeNodesRange<TNode> Reverse() => new(this);

    public Enumerator GetEnumerator() => new(_begin, _end);

    IEnumerator<TNode> IEnumerable<TNode>.GetEnumerator()
    {
        for (TextLatticeNodesIterator<TNode> it = _begin; it != _end; it.Increment())
        {
            yield return it.Current;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<TNode>)this).GetEnumerator();

    public struct Enumerator
    {
        private TextLatticeNodesIterator<TNode> _it;
        private readonly TextLatticeNodesIterator<TNode> _end;
        private bool _started;

        internal Enumerator(TextLatticeNodesIterator<TNode> begin, TextLatticeNodesIterator<TNode> end)
        {
            _it = begin;
            _end = end;
            _started = false;
        }

        public readonly TNode Current => _it.Current;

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

/// <summary>A range of nodes over per-position node lists, in reverse order.</summary>
public readonly struct ReverseTextLatticeNodesRange<TNode> : IEnumerable<TNode>
    where TNode : class
{
    private readonly TextLatticeNodesRange<TNode> _range;

    public ReverseTextLatticeNodesRange(TextLatticeNodesArray<TNode> span, bool skipLast = false)
    {
        _range = new TextLatticeNodesRange<TNode>(span, skipFirst: skipLast);
    }

    internal ReverseTextLatticeNodesRange(TextLatticeNodesRange<TNode> range)
    {
        _range = range;
    }

    public bool IsEmpty => _range.IsEmpty;

    public int Count => _range.Count;

    /// <summary>The underlying forward range (C++: <c>rbegin()</c>/<c>rend()</c>).</summary>
    public TextLatticeNodesRange<TNode> Forward => _range;

    public Enumerator GetEnumerator() => new(_range.Begin, _range.End);

    IEnumerator<TNode> IEnumerable<TNode>.GetEnumerator()
    {
        TextLatticeNodesIterator<TNode> begin = _range.Begin;
        TextLatticeNodesIterator<TNode> it = _range.End;
        while (it != begin)
        {
            it.Decrement();
            yield return it.Current;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<TNode>)this).GetEnumerator();

    public struct Enumerator
    {
        private readonly TextLatticeNodesIterator<TNode> _begin;
        private TextLatticeNodesIterator<TNode> _it;

        internal Enumerator(TextLatticeNodesIterator<TNode> begin, TextLatticeNodesIterator<TNode> end)
        {
            _begin = begin;
            _it = end;
        }

        public readonly TNode Current => _it.Current;

        public bool MoveNext()
        {
            if (_it == _begin)
            {
                return false;
            }
            _it.Decrement();
            return true;
        }
    }
}
