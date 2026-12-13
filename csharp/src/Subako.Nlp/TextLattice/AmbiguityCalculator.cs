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

// C# port of subako_nlp/text_lattice/ambiguity_calculator.h.

using System.Collections;

namespace Subako.Nlp.TextLattice;

// Computes ambiguous spans based on cut points in the lattice.
// Yields pairs of [begin, end] where every index in the range has more than
// 1 allowed node.
// For a lattice with zero or 1 valid paths, the returned vector is empty.
public struct AmbiguousSpansIterator<TNode> : IEquatable<AmbiguousSpansIterator<TNode>>
    where TNode : TextLatticeNode
{
    private CutPointsIterator<TNode> _it;
    private (int Begin, int End) _value;

    private AmbiguousSpansIterator(CutPointsIterator<TNode> it)
    {
        _it = it;
        _value = default;
    }

    public static AmbiguousSpansIterator<TNode> Begin(CutPointsIterator<TNode> it)
    {
        var result = new AmbiguousSpansIterator<TNode>(it);
        result.InitBegin();
        return result;
    }

    public static AmbiguousSpansIterator<TNode> End(CutPointsIterator<TNode> it) => new(it);

    public readonly (int Begin, int End) Current => _value;

    public readonly bool Equals(AmbiguousSpansIterator<TNode> other) => _it == other._it;

    public override readonly bool Equals(object? obj) => obj is AmbiguousSpansIterator<TNode> other && Equals(other);

    public override readonly int GetHashCode() => _it.GetHashCode();

    public static bool operator ==(AmbiguousSpansIterator<TNode> lhs, AmbiguousSpansIterator<TNode> rhs) =>
        lhs.Equals(rhs);

    public static bool operator !=(AmbiguousSpansIterator<TNode> lhs, AmbiguousSpansIterator<TNode> rhs) =>
        !lhs.Equals(rhs);

    public void Increment()
    {
        do
        {
            _it.Increment();
            _value.Begin = _value.End;
            _value.End = _it.Current;
            if (IsAmbiguous())
            {
                break;
            }
        } while (!_it.AtEnd);
    }

    private void InitBegin()
    {
        _value.Begin = _it.Current;
        _it.Increment();
        if (_it.AtEnd)
        {
            return;
        }
        _value.End = _it.Current;
        if (!IsAmbiguous())
        {
            Increment();
        }
    }

    private readonly bool IsAmbiguous()
    {
        // Ambiguous if there are at least 2 reachable nodes starting at this index.
        if (_it.IgnoreNodes == null)
        {
            return _it.Lattice.BeginNodes(_value.Begin).Length > 1;
        }
        bool hasNode = false;
        foreach (TNode node in _it.Lattice.BeginNodes(_value.Begin))
        {
            if (_it.IgnoreNodes.Contains(node))
            {
                continue;
            }
            if (hasNode)
            {
                return true;
            }
            hasNode = true;
        }
        return false;
    }
}

// See `AmbiguousSpansIterator`. (C++: `gtl::iterator_range<AmbiguousSpansIterator>`.)
public readonly struct AmbiguousSpansRange<TNode> : IEnumerable<(int Begin, int End)>
    where TNode : TextLatticeNode
{
    public AmbiguousSpansRange(ReadOnlyTextLattice<TNode> lattice, HashSet<TNode>? unreachableNodes)
    {
        CutPointsRange<TNode> cutPoints = CutPoints.CutPointsRange(lattice, unreachableNodes);
        Begin = AmbiguousSpansIterator<TNode>.Begin(cutPoints.Begin);
        End = AmbiguousSpansIterator<TNode>.End(cutPoints.End);
    }

    public AmbiguousSpansIterator<TNode> Begin { get; }

    public AmbiguousSpansIterator<TNode> End { get; }

    public Enumerator GetEnumerator() => new(Begin, End);

    IEnumerator<(int Begin, int End)> IEnumerable<(int Begin, int End)>.GetEnumerator()
    {
        for (AmbiguousSpansIterator<TNode> it = Begin; it != End; it.Increment())
        {
            yield return it.Current;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<(int Begin, int End)>)this).GetEnumerator();

    public struct Enumerator
    {
        private AmbiguousSpansIterator<TNode> _it;
        private readonly AmbiguousSpansIterator<TNode> _end;
        private bool _started;

        internal Enumerator(AmbiguousSpansIterator<TNode> begin, AmbiguousSpansIterator<TNode> end)
        {
            _it = begin;
            _end = end;
            _started = false;
        }

        public readonly (int Begin, int End) Current => _it.Current;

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

public static class AmbiguityCalculator
{
    // Calculates the ambiguity at each index in the lattice.
    // An ambiguity value of 0 means there are no valid paths through this point.
    // An ambiguity value of 1 means this index is unambiguous.
    public static List<int> Ambiguity<TNode>(ReadOnlyTextLattice<TNode> lattice)
        where TNode : TextLatticeNode
    {
        // Figure out which nodes to exclude from this count.
        HashSet<TNode> unreachableNodes = TextLatticeAlgorithms.UnreachableNodes(lattice);

        int instantaneousAmbiguity = 0;
        var perCharacterAmbiguity = new List<int>(lattice.Size);

        TNode bos = lattice.BosNode;
        TNode eos = lattice.EosNode;
        for (int i = 0; i < lattice.Size; i++)
        {
            // Add 1 for each node that starts at this index
            foreach (TNode node in lattice.BeginNodes(i))
            {
                if (!unreachableNodes.Contains(node) && !ReferenceEquals(node, eos))
                {
                    ++instantaneousAmbiguity;
                }
            }

            // Subtract 1 for each node that ends at this index
            foreach (TNode node in lattice.EndNodes(i))
            {
                if (!unreachableNodes.Contains(node) && !ReferenceEquals(node, bos))
                {
                    --instantaneousAmbiguity;
                }
            }

            perCharacterAmbiguity.Add(instantaneousAmbiguity);
        }
        return perCharacterAmbiguity;
    }

    // See `AmbiguousSpansIterator`.
    public static AmbiguousSpansRange<TNode> AmbiguousSpansRange<TNode>(ReadOnlyTextLattice<TNode> lattice,
                                                                        HashSet<TNode>? unreachableNodes)
        where TNode : TextLatticeNode => new(lattice, unreachableNodes);

    // See `AmbiguousSpansIterator`.
    public static List<(int Begin, int End)> AmbiguousSpans<TNode>(ReadOnlyTextLattice<TNode> lattice)
        where TNode : TextLatticeNode
    {
        HashSet<TNode> unreachableNodes = TextLatticeAlgorithms.UnreachableNodes(lattice);
        var result = new List<(int Begin, int End)>();
        foreach ((int Begin, int End) pair in AmbiguousSpansRange(lattice, unreachableNodes))
        {
            result.Add(pair);
        }
        return result;
    }

    // Computes the set of spans which aren't populated by any node.
    // This is different from being unreachable, because we count covering from all
    // nodes even if they aren't part of a path.
    public static List<(int Begin, int End)> UncoveredSpans<TNode>(ReadOnlyTextLattice<TNode> lattice)
        where TNode : TextLatticeNode
    {
        var covered = new bool[lattice.Size];
        for (int begin = 0, n = lattice.Size; begin < n; ++begin)
        {
            int maxEnd = begin;
            foreach (TNode node in lattice.BeginNodes(begin))
            {
                if (node.End > maxEnd)
                {
                    maxEnd = node.End;
                }
            }
            Array.Fill(covered, true, begin, maxEnd - begin);
        }

        var unreachableSpans = new List<(int Begin, int End)>();
        bool inUnreachableSpan = false;
        int currentSpanBegin = 0;
        for (int i = 0, n = covered.Length; i < n; ++i)
        {
            if (!covered[i] && !inUnreachableSpan)
            {
                inUnreachableSpan = true;
                currentSpanBegin = i;
            }
            else if (covered[i] && inUnreachableSpan)
            {
                inUnreachableSpan = false;
                unreachableSpans.Add((currentSpanBegin, i));
            }
        }

        if (inUnreachableSpan)
        {
            unreachableSpans.Add((currentSpanBegin, covered.Length));
        }

        return unreachableSpans;
    }
}
