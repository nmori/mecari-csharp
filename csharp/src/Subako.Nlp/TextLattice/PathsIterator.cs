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

// C# port of subako_nlp/text_lattice/paths_iterator.h.
//
// `TextLatticePathsIterator<TNode>` is a class (the C++ iterator owns
// buffers); C++ copy construction is `Clone()`. `TextLatticePathsRange<TNode>`
// is enumerable with `foreach` (each enumeration starts from a clone of the
// begin iterator); the yielded path object is reused and mutated by the next
// step, like the C++ reference returned by `operator*`.

using System.Collections;
using System.Text;

namespace Subako.Nlp.TextLattice;

// Represents a node in the lattice via its `Begin` code point index and
// its index in the respective `BeginNodes` array.
public readonly record struct TextLatticePathNodePosition(int Begin, int Index);

public enum TextLatticePathOrdering
{
    DefaultOrdering,

    // Paths are ordered from the shortest (the one that contains the least number
    // of nodes), to the longest one.
    FromShortestToLongest,
}

// A single path in the lattice.
public sealed class TextLatticePath<TNode> : IEnumerable<TNode>, IEquatable<TextLatticePath<TNode>>
    where TNode : TextLatticeNode
{
    public TextLatticePath(ReadOnlyTextLattice<TNode> lattice)
    {
        Lattice = lattice;
    }

    public ReadOnlyTextLattice<TNode> Lattice { get; }

    public List<TextLatticePathNodePosition> Positions { get; } = [];

    public int Count => Positions.Count;

    public TNode this[int index] => GetNode(Lattice, Positions[index]);

    public static TNode GetNode(ReadOnlyTextLattice<TNode> lattice, TextLatticePathNodePosition pos) =>
        lattice.BeginNodes(pos.Begin)[pos.Index];

    public Iterator Begin() => new(this, 0);

    public Iterator End() => new(this, Positions.Count);

    public bool Equals(TextLatticePath<TNode>? other) =>
        other is not null && Positions.SequenceEqual(other.Positions);

    public override bool Equals(object? obj) => Equals(obj as TextLatticePath<TNode>);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (TextLatticePathNodePosition pos in Positions)
        {
            hash.Add(pos);
        }
        return hash.ToHashCode();
    }

    public static bool operator ==(TextLatticePath<TNode>? lhs, TextLatticePath<TNode>? rhs) =>
        lhs is null ? rhs is null : lhs.Equals(rhs);

    public static bool operator !=(TextLatticePath<TNode>? lhs, TextLatticePath<TNode>? rhs) => !(lhs == rhs);

    // C++: operator<<.
    public override string ToString()
    {
        var os = new StringBuilder();
        for (int i = 0; i < Positions.Count; ++i)
        {
            if (i > 0)
            {
                os.Append(" → ");
            }
            os.Append(this[i].DebugString());
        }
        return os.ToString();
    }

    public IEnumerator<TNode> GetEnumerator()
    {
        for (int i = 0; i < Positions.Count; ++i)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // A random-access iterator over the nodes of the path.
    public readonly struct Iterator : IEquatable<Iterator>, IComparable<Iterator>
    {
        private readonly TextLatticePath<TNode> _path;
        private readonly int _index;

        public Iterator(TextLatticePath<TNode> path, int index)
        {
            _path = path;
            _index = index;
        }

        public TNode Current => _path[_index];

        public TNode this[int d] => (this + d).Current;

        public static Iterator operator ++(Iterator it) => new(it._path, it._index + 1);

        public static Iterator operator --(Iterator it) => new(it._path, it._index - 1);

        public static Iterator operator +(Iterator it, int d) => new(it._path, it._index + d);

        public static Iterator operator +(int d, Iterator it) => new(it._path, it._index + d);

        public static Iterator operator -(Iterator it, int d) => new(it._path, it._index - d);

        public static int operator -(Iterator lhs, Iterator rhs) => lhs._index - rhs._index;

        public bool Equals(Iterator other) => _index == other._index;

        public override bool Equals(object? obj) => obj is Iterator other && Equals(other);

        public override int GetHashCode() => _index;

        public int CompareTo(Iterator other) => _index.CompareTo(other._index);

        public static bool operator ==(Iterator lhs, Iterator rhs) => lhs.Equals(rhs);

        public static bool operator !=(Iterator lhs, Iterator rhs) => !lhs.Equals(rhs);

        public static bool operator <(Iterator lhs, Iterator rhs) => lhs._index < rhs._index;

        public static bool operator >(Iterator lhs, Iterator rhs) => lhs._index > rhs._index;

        public static bool operator <=(Iterator lhs, Iterator rhs) => lhs._index <= rhs._index;

        public static bool operator >=(Iterator lhs, Iterator rhs) => lhs._index >= rhs._index;
    }
}

// Iterates over paths in the given lattice that begin and end at the
// given text positions.
public sealed class TextLatticePathsIterator<TNode> : IEquatable<TextLatticePathsIterator<TNode>>
    where TNode : TextLatticeNode
{
    private readonly TextLatticePath<TNode> _path;
    private readonly int _begin;
    private readonly int _end;

    private int _searchRoot;
    private readonly List<TextLatticePathNodePosition> _searchStack;

    // Keeps track of which nodes we've visited.
    //
    // We take advantage of knowing the visitation order, so we only need to store
    // the exclusive visited index end for each begin position.
    private int[]? _visited;

    // Stores a mapping from nodes to all possible length of paths (in the
    // number of nodes in the path) that start at the node and end at the `_end`.
    // Read-only after initialization (shared by clones).
    private Dictionary<TNode, SortedSet<int>>? _viablePathLengths;

    // Maximal path length (in the number of nodes in the path) for nodes in the
    // span [`_begin`, `_end`).
    private int _maxPathLength = 1;

    // Current path length. Used only when enumerated paths are ordered by length.
    private int _pathLength = 1;

    public TextLatticePathsIterator(ReadOnlyTextLattice<TNode> lattice, int begin, int end, bool atEnd,
                                    TextLatticePathOrdering pathOrdering = TextLatticePathOrdering.DefaultOrdering)
    {
        _begin = begin;
        _end = end;
        _path = new TextLatticePath<TNode>(lattice);
        _searchStack = [];
        if (!atEnd)
        {
            FindInitialPath(pathOrdering);
        }
    }

    // Copy constructor.
    private TextLatticePathsIterator(TextLatticePathsIterator<TNode> other)
    {
        _path = new TextLatticePath<TNode>(other._path.Lattice);
        _path.Positions.AddRange(other._path.Positions);
        _begin = other._begin;
        _end = other._end;
        _searchRoot = other._searchRoot;
        _searchStack = [.. other._searchStack];
        _maxPathLength = other._maxPathLength;
        _pathLength = other._pathLength;
        _visited = other._visited is null ? null : (int[])other._visited.Clone();
        _viablePathLengths = other._viablePathLengths;
    }

    public TextLatticePathsIterator<TNode> Clone() => new(this);

    public int LatticeBegin => _begin;

    public int LatticeEnd => _end;

    // The current path (C++: operator*).
    public TextLatticePath<TNode> Current => _path;

    public void Increment() => NextPath();

    public bool Equals(TextLatticePathsIterator<TNode>? other) => other is not null && _path == other._path;

    public override bool Equals(object? obj) => Equals(obj as TextLatticePathsIterator<TNode>);

    public override int GetHashCode() => _path.GetHashCode();

    public static bool operator ==(TextLatticePathsIterator<TNode>? lhs, TextLatticePathsIterator<TNode>? rhs) =>
        lhs is null ? rhs is null : lhs.Equals(rhs);

    public static bool operator !=(TextLatticePathsIterator<TNode>? lhs, TextLatticePathsIterator<TNode>? rhs) =>
        !(lhs == rhs);

    private void FindInitialPath(TextLatticePathOrdering pathOrdering)
    {
        if (BeginNodes(_begin).IsEmpty)
        {
            return;
        }
        if (pathOrdering == TextLatticePathOrdering.FromShortestToLongest)
        {
            InitPathLength();
        }
        InitVisited();
        NextPath();
    }

    private void InitPathLength()
    {
        _viablePathLengths = new Dictionary<TNode, SortedSet<int>>(ReferenceEqualityComparer.Instance);
        Dictionary<TNode, SortedSet<int>> viablePathLengths = _viablePathLengths;
        for (int endIndex = _end; endIndex > _begin; --endIndex)
        {
            foreach (TNode node in EndNodes(endIndex))
            {
                if (node.End == _end)
                {
                    // Initialize number of paths for the nodes which end at the span's
                    // end.
                    GetOrAdd(viablePathLengths, node).Add(1);
                }
                foreach (TNode rnode in BeginNodes(endIndex))
                {
                    if (rnode.End > _end || !_path.Lattice.HasEdge(node, rnode))
                    {
                        continue;
                    }
                    if (!viablePathLengths.TryGetValue(rnode, out SortedSet<int>? rnodeLengths))
                    {
                        continue;
                    }
                    foreach (int rnodeLength in rnodeLengths)
                    {
                        int pathLength = rnodeLength + 1;
                        GetOrAdd(viablePathLengths, node).Add(pathLength);
                        _maxPathLength = Math.Max(_maxPathLength, pathLength);
                    }
                }
            }
        }
    }

    private static SortedSet<int> GetOrAdd(Dictionary<TNode, SortedSet<int>> map, TNode node)
    {
        if (!map.TryGetValue(node, out SortedSet<int>? set))
        {
            set = [];
            map.Add(node, set);
        }
        return set;
    }

    private bool HasViablePathLength(TNode node, long length) =>
        _viablePathLengths!.TryGetValue(node, out SortedSet<int>? lengths) &&
        length >= 0 && length <= int.MaxValue && lengths.Contains((int)length);

    private void NextPath()
    {
        for (; _pathLength <= _maxPathLength; ++_pathLength)
        {
            for (; _searchRoot < BeginNodes(_begin).Length; ++_searchRoot)
            {
                TNode root = GetNode(new TextLatticePathNodePosition(_begin, _searchRoot));
                if (root.End > _end)
                {
                    // out-of-range
                    continue;
                }
                if (_viablePathLengths != null && !HasViablePathLength(root, _pathLength))
                {
                    continue;
                }
                _searchStack.Add(new TextLatticePathNodePosition(_begin, _searchRoot));
                while (_searchStack.Count != 0)
                {
                    TextLatticePathNodePosition pos = _searchStack[^1];
                    _searchStack.RemoveAt(_searchStack.Count - 1);

                    if (IsVisited(pos))
                    {
                        continue;
                    }
                    TNode node = GetNode(pos);

                    // Maintain the current path.
                    bool backtracked = false;
                    List<TextLatticePathNodePosition> positions = _path.Positions;
                    while (positions.Count != 0 && positions[^1].Begin >= pos.Begin)
                    {
                        positions.RemoveAt(positions.Count - 1);
                        backtracked = true;
                    }
                    positions.Add(pos);

                    // Can re-visit all the nodes to the right after backtracking.
                    if (backtracked)
                    {
                        ClearVisited(pos.Begin);
                    }
                    MarkVisited(pos);

                    // Successfully reached the end.
                    if (node.End == _end)
                    {
                        return;
                    }

                    int endIndex = node.End;
                    for (int i = BeginNodes(endIndex).Length; i-- > 0;)
                    {
                        TNode rnode = GetNode(new TextLatticePathNodePosition(endIndex, i));
                        if (rnode.End > _end || !_path.Lattice.HasEdge(node, rnode))
                        {
                            continue;
                        }

                        // When paths length is considered, expand only to those nodes which
                        // have paths with the required length starting from them.
                        if (_viablePathLengths != null &&
                            !HasViablePathLength(rnode, (long)_pathLength - positions.Count))
                        {
                            continue;
                        }
                        _searchStack.Add(new TextLatticePathNodePosition(endIndex, i));
                    }
                }
            }
            _searchRoot = 0;
            _path.Positions.Clear();
            _searchStack.Clear();
            ClearVisited(_begin);
        }
    }

    private void InitVisited()
    {
        _visited = new int[_end - _begin];
    }

    private void MarkVisited(TextLatticePathNodePosition pos)
    {
        _visited![pos.Begin - _begin] = pos.Index + 1;
    }

    private bool IsVisited(TextLatticePathNodePosition pos) => _visited![pos.Begin - _begin] > pos.Index;

    private void ClearVisited(int from)
    {
        Array.Clear(_visited!, from - _begin, _end - from);
    }

    private TNode GetNode(TextLatticePathNodePosition pos) => TextLatticePath<TNode>.GetNode(_path.Lattice, pos);

    private ReadOnlySpan<TNode> BeginNodes(int index) => _path.Lattice.BeginNodes(index);

    private ReadOnlySpan<TNode> EndNodes(int index) => _path.Lattice.EndNodes(index);
}

// TextLatticePathsIterator pair.
public sealed class TextLatticePathsRange<TNode> : IEnumerable<TextLatticePath<TNode>>
    where TNode : TextLatticeNode
{
    private readonly TextLatticePathsIterator<TNode> _begin;
    private readonly TextLatticePathsIterator<TNode> _end;

    public TextLatticePathsRange(ReadOnlyTextLattice<TNode> lattice, int begin, int end,
                                 TextLatticePathOrdering pathOrdering = TextLatticePathOrdering.DefaultOrdering)
    {
        _begin = new TextLatticePathsIterator<TNode>(lattice, begin, end, atEnd: false, pathOrdering);
        _end = new TextLatticePathsIterator<TNode>(lattice, begin, end, atEnd: true, pathOrdering);
    }

    public TextLatticePathsRange(ReadOnlyTextLattice<TNode> lattice,
                                 TextLatticePathOrdering pathOrdering = TextLatticePathOrdering.DefaultOrdering)
        : this(lattice, 0, lattice.Size, pathOrdering)
    {
    }

    // Returns a copy of the begin iterator.
    public TextLatticePathsIterator<TNode> Begin() => _begin.Clone();

    // Returns a copy of the end iterator.
    public TextLatticePathsIterator<TNode> End() => _end.Clone();

    public bool IsEmpty => _begin == _end;

    public int Count
    {
        get
        {
            int n = 0;
            for (TextLatticePathsIterator<TNode> it = Begin(); it != _end; it.Increment())
            {
                ++n;
            }
            return n;
        }
    }

    public IEnumerator<TextLatticePath<TNode>> GetEnumerator()
    {
        for (TextLatticePathsIterator<TNode> it = Begin(); it != _end; it.Increment())
        {
            yield return it.Current;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
