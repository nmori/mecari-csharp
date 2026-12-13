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

// C# port of subako_nlp/text_lattice/cut_points.h.

using System.Collections;

namespace Subako.Nlp.TextLattice;

// Yields positions in the lattice that are not inside of any nodes
// ("cut points", aka "articulation points") and are fully connected.
//
// Dividing the lattice on cut points yields non-overlapping spans.
//
// Always begins with `0` and ends with `lattice.Size`.
// For an empty lattice, yields a single `0`.
//
// If `ignoreNodes` set is provided, then nodes in that set are ignored when
// calculating cut points. Pass `UnreachableNodes(lattice)` to ignore
// unreachable nodes.
//
// Time complexity: O(node count) + O(code point count).
// This algorithm uses constant memory.
public struct CutPointsIterator<TNode> : IEquatable<CutPointsIterator<TNode>>
    where TNode : TextLatticeNode
{
    private readonly ReadOnlyTextLattice<TNode>? _lattice;
    private readonly HashSet<TNode>? _ignoreNodes;
    private readonly int _latticeSize;

    // The current cut point (code point index).
    private int _position;

    // The maximum number of internal code points to the right of the current
    // position (based on the length of nodes in previous positions).
    private int _internalFromPreceding;

    // The number of code points from the current position to the end of the
    // lattice that are internal to some node.
    private int _internalFromHere;

    public CutPointsIterator(ReadOnlyTextLattice<TNode> lattice, HashSet<TNode>? ignoreNodes = null)
    {
        _lattice = lattice;
        _ignoreNodes = ignoreNodes;
        _latticeSize = lattice.Size;
        _position = 0;
        _internalFromPreceding = 0;
        _internalFromHere = 0;
        if (_position < _latticeSize && !VerifyCutPointAndAdvance())
        {
            Increment();
        }
    }

    // End iterator.
    public CutPointsIterator(int latticeSize)
    {
        _lattice = null;
        _ignoreNodes = null;
        _latticeSize = 0;
        _position = latticeSize + 1;
        _internalFromPreceding = 0;
        _internalFromHere = 0;
    }

    public readonly int Current => _position;

    public readonly bool Equals(CutPointsIterator<TNode> other) => _position == other._position;

    public override readonly bool Equals(object? obj) => obj is CutPointsIterator<TNode> other && Equals(other);

    public override readonly int GetHashCode() => _position;

    public static bool operator ==(CutPointsIterator<TNode> lhs, CutPointsIterator<TNode> rhs) => lhs.Equals(rhs);

    public static bool operator !=(CutPointsIterator<TNode> lhs, CutPointsIterator<TNode> rhs) => !lhs.Equals(rhs);

    public void Increment()
    {
        // An equivalent definition of a cut point is any position `i` that is not
        // internal to any node (`i: ∄ node: node.Begin < i < node.End`).
        //
        // This algorithm goes from left to right and keeps track of the currently
        // known maximum count of internal positions to the right of the current
        // position. When the count drops to 0, we have found a cut point.
        //
        // For non-fully-connected lattices, we impose an additional constraint
        // that a cut point must not be at the start of a node that is not fully
        // connected to the left.
        while (true)
        {
            ++_position;
            if (_position >= _latticeSize)
            {
                return;
            }
            if (IsPotentialCutPoint())
            {
                if (VerifyCutPointAndAdvance())
                {
                    return;
                }
            }
            else
            {
                AdvanceNonCutPoint();
            }
        }
    }

    public readonly bool AtEnd => _position == _latticeSize + 1;

    public readonly ReadOnlyTextLattice<TNode> Lattice => _lattice!;

    public readonly HashSet<TNode>? IgnoreNodes => _ignoreNodes;

    private readonly bool IsPotentialCutPoint()
    {
        // If there are no more internal code points to the right of the previous
        // position and no internal code points from the current position,
        // then the current position is a potential cut point.
        return _internalFromPreceding == 0 && _internalFromHere == 0;
    }

    private void AdvanceNonCutPoint()
    {
        if (_internalFromHere > _internalFromPreceding)
        {
            // The previous position is followed by more internal code points than
            // we knew about. Update the currently known maximum.
            // -1 because we've advanced a code point.
            _internalFromPreceding = _internalFromHere - 1;
        }
        else
        {
            // We know about at least as many internal code points from this
            // position based on the nodes in the preceding positions.
            // Decrement the count because we've advanced a code point.
            --_internalFromPreceding;
        }
        int maxEnd = _position + 1;
        foreach (TNode node in _lattice!.BeginNodes(_position))
        {
            if (_ignoreNodes != null && _ignoreNodes.Contains(node))
            {
                continue;
            }
            if (node.End > maxEnd)
            {
                maxEnd = node.End;
            }
        }
        _internalFromHere = maxEnd - (_position + 1);
    }

    private bool VerifyCutPointAndAdvance()
    {
        bool isCutpoint = true;
        int maxEnd = _position + 1;
        foreach (TNode node in _lattice!.BeginNodes(_position))
        {
            if (_ignoreNodes != null && _ignoreNodes.Contains(node))
            {
                continue;
            }
            if (node.End > maxEnd)
            {
                maxEnd = node.End;
            }
            isCutpoint = isCutpoint && _lattice.IsFullyConnectedLeft(node);
        }
        _internalFromHere = maxEnd - (_position + 1);
        return isCutpoint;
    }
}

// See `CutPointsIterator`. (C++: `gtl::iterator_range<CutPointsIterator>`.)
public readonly struct CutPointsRange<TNode> : IEnumerable<int>
    where TNode : TextLatticeNode
{
    public CutPointsRange(ReadOnlyTextLattice<TNode> lattice, HashSet<TNode>? ignoreNodes = null)
    {
        Begin = new CutPointsIterator<TNode>(lattice, ignoreNodes);
        End = new CutPointsIterator<TNode>(lattice.Size);
    }

    public CutPointsIterator<TNode> Begin { get; }

    public CutPointsIterator<TNode> End { get; }

    public Enumerator GetEnumerator() => new(Begin, End);

    IEnumerator<int> IEnumerable<int>.GetEnumerator()
    {
        for (CutPointsIterator<TNode> it = Begin; it != End; it.Increment())
        {
            yield return it.Current;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<int>)this).GetEnumerator();

    public struct Enumerator
    {
        private CutPointsIterator<TNode> _it;
        private readonly CutPointsIterator<TNode> _end;
        private bool _started;

        internal Enumerator(CutPointsIterator<TNode> begin, CutPointsIterator<TNode> end)
        {
            _it = begin;
            _end = end;
            _started = false;
        }

        public readonly int Current => _it.Current;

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

public static class CutPoints
{
    // See `CutPointsIterator`.
    public static CutPointsRange<TNode> CutPointsRange<TNode>(ReadOnlyTextLattice<TNode> lattice,
                                                              HashSet<TNode>? ignoreNodes = null)
        where TNode : TextLatticeNode => new(lattice, ignoreNodes);

    // See `CutPointsIterator`.
    public static List<int> FindCutPoints<TNode>(ReadOnlyTextLattice<TNode> lattice)
        where TNode : TextLatticeNode
    {
        // For non-empty lattices, always begins with 0 and ends with lattice.Size.
        var result = new List<int>(2);
        foreach (int cutPoint in CutPointsRange(lattice))
        {
            result.Add(cutPoint);
        }
        return result;
    }
}
