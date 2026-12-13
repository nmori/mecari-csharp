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

// C# port of subako_nlp/text_lattice/text_lattice.h.
//
// DESIGN (C++ templates -> C# generics)
// =====================================
// * Positions are Unicode code point indices (as in C++; `int` instead of
//   `uint32_t`). Byte offsets are available through `Text`
//   (`UnicodeString.CodePointToUtf8Index`) and `TextLatticeNode.Surface`
//   (a UTF-8 slice of the lattice text) / `SurfaceUtf8Offset`.
//
// * Nodes: `TNode : TextLatticeNode` (a class). C++ mixins become a single
//   inheritance chain: `TextLatticeNode` already carries the (optional)
//   prev-constraints reference, `TextLatticeViterbiDecoderNodeData` adds
//   `BacktraceScore`/`Prev`. A client node derives from either, adds plain
//   fields and overrides `Clear()` (calling `base.Clear()`). Hot-path node
//   accessors (`Begin`, `End`, `BacktraceScore`, `Prev`) are non-virtual.
//
// * Allocation: nodes come from the lattice's `MAllocator` (default
//   `AllocT<TNode>(64)` + `AllocT<byte>(16384 * 16)`, plus
//   `AllocT<TextLatticeNodePrevConstraintsVector>(8)` for prev-constraint
//   lattices). In `Reuse` mode node objects are kept in the allocator's free
//   list and re-handed out (after `Clear()`) for the next sentence, so a lattice
//   reused across sentences does not allocate nodes. Per-position node lists
//   are also kept and reused across `SetText` calls.
//
// * Lattice hierarchy (C++ CRTP `TextLattice<Self, NodeT, Alloc, ReadOnly>`):
//     TextLatticeData                                 text only
//     ReadOnlyTextLattice<TNode>                      read API (+ edge model)
//     TextLattice<TNode>                              mutation, allocator
//     TextLatticeWithPrevConstraints<TNode>           AddConstraint, RemoveEdges
//     TextLatticeWithCustomEdgeConstraint<TNode>      abstract HasCustomEdge
//   The C++ read-only variants (`ReadOnlyTextLatticeWithPrevConstraints`,
//   `ReadOnlyTextLatticeWithCustomEdgeConstraint`) are folded into
//   `ReadOnlyTextLattice<TNode>`, which switches on a readonly
//   `EdgeConstraints` field (fully connected / prev constraints / custom) in
//   the non-virtual `PrevNodes`, `HasEdge`, `IsFullyConnectedLeft`, ... so the
//   decoder needs no lattice type parameter and no virtual call for edges
//   (except `HasCustomEdge` in custom-edge lattices, which is virtual like
//   C++'s CRTP call into the concrete lattice).
//   C++ CRTP "overrides" become virtual methods: `Insert(begin, surfaceBegin,
//   end)`, `CloneNode`, `ClearData`, `ClearSettings`, `DeleteFromBegin`,
//   `DeleteFromEnd`, `IsNodeAllowed`, `DebugString`, `SetText`.
//   `IsNodeAllowed` is the only virtual call on the Viterbi hot path (C++ also
//   calls the scorer through a FunctionRef, i.e. indirectly).
//
// * Node sets (`absl::flat_hash_set<const NodeT*>`) are
//   `HashSet<TNode>(ReferenceEqualityComparer.Instance)`; spans of node
//   pointers are `ReadOnlySpan<TNode>` (invalidated by insertions, as in C++).
//
// * Decoding: `TextLatticeViterbiDecoder<TNode>` (TNode :
//   TextLatticeViterbiDecoderNodeData). Scorers are either a
//   `TextLatticeScorer<TNode>` delegate or, for zero-overhead inlined scoring,
//   any struct implementing `ITextLatticeScorer<TNode>` (generic overloads).
//   Float accumulation order, strict `>` in FindBestPredecessor and the
//   libc++ `std::priority_queue` heap algorithm (tie order) are reproduced.
//
// Example:
//   sealed class MyNode : TextLatticeViterbiDecoderNodeData {
//     public float Score;
//     public override void Clear() { base.Clear(); Score = 0; }
//   }
//   sealed class MyLattice : TextLatticeWithPrevConstraints<MyNode> {
//     public override bool IsNodeAllowed(MyNode node) => ...;
//   }
//   var lattice = new MyLattice();
//   lattice.SetText(utf8Bytes);
//   lattice.Insert(0, 2).Score = 1f;
//   List<MyNode> best = TextLatticeViterbiDecoder<MyNode>.Decode(
//       lattice, static (l, r) => r.Score);

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Subako.Nlp.Mallocator;
using Subako.Nlp.Unicode;

namespace Subako.Nlp.TextLattice;

/// <summary>Text lattice data storage (the text).</summary>
public abstract class TextLatticeData
{
    private protected readonly UnicodeString _text = new();

    public UnicodeString Text => _text;

    // Unicode code point length.
    public int Size => _text.Size;

    // UTF-8 length.
    public int Utf8Size => _text.Utf8Size;

    // Text as UTF-8.
    public ReadOnlyMemory<byte> Utf8Text => _text.Str;

    // The code point value at the given code point index.
    public int CodePoint(int index) => _text.CodePoint(index);

    // The code point at `index` in UTF-8.
    // index is the code point index (not a UTF-8 byte index).
    public ReadOnlyMemory<byte> Utf8CodePoint(int index) => _text.Utf8CodePoint(index);
}

/// <summary>How the edges between adjacent nodes are determined.</summary>
public enum TextLatticeEdgeConstraints
{
    // All pairs of nodes where `lnode.End == rnode.Begin` are connected.
    FullyConnected,

    // Fully connected, except for nodes with explicit prev constraints
    // (TextLatticeWithPrevConstraints).
    PrevConstraints,

    // Edges are determined by the lattice's `HasCustomEdge` method
    // (TextLatticeWithCustomEdgeConstraint).
    Custom,
}

/// <summary>
/// Text lattice methods that do not modify the text or insert/delete nodes.
/// </summary>
public abstract class ReadOnlyTextLattice<TNode> : TextLatticeData
    where TNode : TextLatticeNode
{
    // Per-position node lists. Only the first `_numPositions` are in use; the
    // rest are kept (empty) for reuse.
    private protected List<TNode>[] _beginNodes = [];
    private protected List<TNode>[] _endNodes = [];
    private protected int _numPositions;

    private protected ReadOnlyTextLattice(TextLatticeEdgeConstraints edgeConstraints)
    {
        EdgeConstraints = edgeConstraints;
    }

    /// <summary>The edge model of this lattice.</summary>
    public TextLatticeEdgeConstraints EdgeConstraints { get; }

    // Returns bos node.
    public TNode BosNode => _endNodes[0][0];

    // Returns eos node.
    public TNode EosNode => _beginNodes[Size][0];

    /// <summary>The number of positions (<c>Size + 1</c> once the text is set, 0 if cleared).</summary>
    protected int PositionCount => _numPositions;

    /// <summary>The node list starting at `index` (for subclasses).</summary>
    protected List<TNode> BeginNodeList(int index) => _beginNodes[index];

    /// <summary>The node list ending at `index` (for subclasses).</summary>
    protected List<TNode> EndNodeList(int index) => _endNodes[index];

    // All the per-position begin node lists.
    public TextLatticeNodesArray<TNode> BeginNodes() => new(_beginNodes, 0, _numPositions);

    // All the per-position end node lists.
    public TextLatticeNodesArray<TNode> EndNodes() => new(_endNodes, 0, _numPositions);

    // Returns nodes starting at `index`.
    public ReadOnlySpan<TNode> BeginNodes(int index)
    {
        Debug.Assert(index < _numPositions);
        return CollectionsMarshal.AsSpan(_beginNodes[index]);
    }

    // Returns nodes ending at `index`.
    public ReadOnlySpan<TNode> EndNodes(int index)
    {
        Debug.Assert(index < _numPositions);
        return CollectionsMarshal.AsSpan(_endNodes[index]);
    }

    // Returns the nodes that have an edge into the given node.
    public TextLatticePrevNodes<TNode> PrevNodes(TNode node)
    {
        switch (EdgeConstraints)
        {
            case TextLatticeEdgeConstraints.PrevConstraints:
                if (IsFullyConnectedLeft(node))
                {
                    return new TextLatticePrevNodes<TNode>(EndNodes(node.Begin), null, node);
                }
                return new TextLatticePrevNodes<TNode>(node.PrevConstraints!.AsSpan<TNode>(), null, node);
            case TextLatticeEdgeConstraints.Custom:
                return new TextLatticePrevNodes<TNode>(EndNodes(node.Begin), this, node);
            default:
                return new TextLatticePrevNodes<TNode>(EndNodes(node.Begin), null, node);
        }
    }

    // Whether there is an edge from `lnode` to `rnode`.
    // Requires: lnode.End == rnode.Begin
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool HasEdge(TNode lnode, TNode rnode)
    {
        switch (EdgeConstraints)
        {
            case TextLatticeEdgeConstraints.FullyConnected:
                Debug.Assert(lnode.End == rnode.Begin);
                return true;
            case TextLatticeEdgeConstraints.PrevConstraints:
                Debug.Assert(lnode.End == rnode.Begin);
                if (IsFullyConnectedLeft(rnode))
                {
                    return true;
                }
                return rnode.PrevConstraints!.Contains(lnode);
            default:
                return HasCustomEdge(lnode, rnode);
        }
    }

    // Returns whether there is an edge from `lnode` to `rnode` in lattices
    // with `TextLatticeEdgeConstraints.Custom`.
    // Requires: lnode.End == rnode.Begin
    protected virtual bool HasCustomEdge(TNode lnode, TNode rnode) =>
        throw new NotSupportedException("HasCustomEdge must be overridden in custom-edge lattices");

    // Whether there is at least one node that has an edge into the given node.
    public bool HasPrevNode(TNode node)
    {
        switch (EdgeConstraints)
        {
            case TextLatticeEdgeConstraints.PrevConstraints:
                if (node.PrevConstraints != null && !node.PrevConstraints.IsEmpty)
                {
                    return true;
                }
                return !EndNodes(node.Begin).IsEmpty;
            case TextLatticeEdgeConstraints.Custom:
                return !PrevNodes(node).IsEmpty;
            default:
                return !EndNodes(node.Begin).IsEmpty;
        }
    }

    // Whether the given node has at least one outbound edge.
    public bool HasNextNode(TNode node)
    {
        if (EdgeConstraints == TextLatticeEdgeConstraints.FullyConnected)
        {
            return !BeginNodes(node.End).IsEmpty;
        }
        foreach (TNode rnode in BeginNodes(node.End))
        {
            if (HasEdge(node, rnode))
            {
                return true;
            }
        }
        return false;
    }

    // Whether the node has inbound edges from all adjacent nodes to the left.
    public bool IsFullyConnectedLeft(TNode node)
    {
        switch (EdgeConstraints)
        {
            case TextLatticeEdgeConstraints.PrevConstraints:
                {
                    TextLatticeNodePrevConstraintsVector? constraints = node.PrevConstraints;
                    return constraints == null || constraints.IsEmpty ||
                           constraints.Count == EndNodes(node.Begin).Length;
                }
            case TextLatticeEdgeConstraints.Custom:
                foreach (TNode leftNode in EndNodes(node.Begin))
                {
                    if (!HasEdge(leftNode, node))
                    {
                        return false;
                    }
                }
                return true;
            default:
                return true;
        }
    }

    // A range of nodes in BeginNodes().
    //
    // This includes all the nodes with `node.Begin` in `[begin, end)`.
    public TextLatticeNodesRange<TNode> EachBeginNodeIn(int begin, int end) =>
        new(new TextLatticeNodesArray<TNode>(_beginNodes, begin, end - begin));

    // A range of nodes in BeginNodes().
    //
    // This includes all the nodes with `node.Begin` in `[begin, end)`, where
    // `begin` and `end` are byte indices.
    public TextLatticeNodesRange<TNode> EachBeginNodeInByteRange(int byteBegin, int byteEnd)
    {
        int begin = _text.Utf8ToCodePointIndex(byteBegin);
        int end = _text.Utf8ToCodePointIndex(byteEnd);
        return EachBeginNodeIn(begin, end);
    }

    // A range of nodes in BeginNodes().
    public TextLatticeNodesRange<TNode> EachBeginNode(bool includeEos = false)
    {
        if (includeEos)
        {
            return new TextLatticeNodesRange<TNode>(BeginNodes());
        }
        return EachBeginNodeIn(0, _numPositions - 1);
    }

    // A range of nodes in EndNodes().
    public TextLatticeNodesRange<TNode> EachEndNode(bool includeBos = false) =>
        new(EndNodes(), skipFirst: !includeBos);

    // A range of nodes in EndNodes() in reverse order.
    public ReverseTextLatticeNodesRange<TNode> ReverseEachEndNode(bool includeBos = false) =>
        new(EndNodes(), skipLast: !includeBos);

    // Whether the node is allowed to appear in the decoded path (see
    // TextLatticeViterbiDecoder).
    public virtual bool IsNodeAllowed(TNode node) => true;

    public virtual string DebugString()
    {
        var result = new StringBuilder();
        for (int i = 0, len = Size; i < len; ++i)
        {
            foreach (TNode node in BeginNodes(i))
            {
                result.Append(node.DebugString());
                if (EdgeConstraints != TextLatticeEdgeConstraints.FullyConnected &&
                    !IsFullyConnectedLeft(node))
                {
                    result.Append(" <- ");
                    bool first = true;
                    foreach (TNode prev in PrevNodes(node))
                    {
                        if (!first)
                        {
                            result.Append(" | ");
                        }
                        first = false;
                        result.Append(prev.DebugString());
                    }
                }
                result.Append('\n');
            }
        }
        return result.ToString();
    }
}

/// <summary>
/// The nodes that have an edge into a node (C++: a span, or the
/// <c>PrevNodesIterator</c> range of custom-edge lattices).
/// Allocation-free; enumerate with <c>foreach</c>.
/// </summary>
public readonly ref struct TextLatticePrevNodes<TNode>
    where TNode : TextLatticeNode
{
    private readonly ReadOnlySpan<TNode> _candidates;
    // Non-null for custom-edge lattices: candidates are filtered by HasEdge.
    private readonly ReadOnlyTextLattice<TNode>? _filter;
    private readonly TNode _node;

    internal TextLatticePrevNodes(ReadOnlySpan<TNode> candidates, ReadOnlyTextLattice<TNode>? filter, TNode node)
    {
        _candidates = candidates;
        _filter = filter;
        _node = node;
    }

    public bool IsEmpty
    {
        get
        {
            Enumerator e = GetEnumerator();
            return !e.MoveNext();
        }
    }

    public List<TNode> ToList()
    {
        var result = new List<TNode>();
        foreach (TNode node in this)
        {
            result.Add(node);
        }
        return result;
    }

    public Enumerator GetEnumerator() => new(_candidates, _filter, _node);

    public ref struct Enumerator
    {
        private readonly ReadOnlySpan<TNode> _candidates;
        private readonly ReadOnlyTextLattice<TNode>? _filter;
        private readonly TNode _node;
        private int _index;

        internal Enumerator(ReadOnlySpan<TNode> candidates, ReadOnlyTextLattice<TNode>? filter, TNode node)
        {
            _candidates = candidates;
            _filter = filter;
            _node = node;
            _index = -1;
        }

        public readonly TNode Current => _candidates[_index];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            int len = _candidates.Length;
            while (++_index < len)
            {
                if (_filter == null || _filter.HasEdge(_candidates[_index], _node))
                {
                    return true;
                }
            }
            return false;
        }
    }
}

/// <summary>
/// A text lattice with a fully connected edge model (unless constructed by a
/// subclass with another model). See the design notes at the top of this file.
/// </summary>
public class TextLattice<TNode> : ReadOnlyTextLattice<TNode>
    where TNode : TextLatticeNode
{
    // Reserve memory for this many nodes for every position in the input text.
    protected int NodesToReservePerPosition = 8;

    private MAllocator? _allocator;
    private bool _ownsAllocator;
    private MAllocatorOf<TNode>? _nodeAllocator;

    public TextLattice()
        : base(TextLatticeEdgeConstraints.FullyConnected)
    {
    }

    protected TextLattice(TextLatticeEdgeConstraints edgeConstraints)
        : base(edgeConstraints)
    {
    }

    // Sets lattice's text.
    //
    // When `copyText` is true, makes a copy of the text internally,
    // otherwise the `text` must not be modified while the lattice uses it.
    //
    // This clears the lattice's data but preserves the decoding settings.
    // Throws a StatusException if the text is not valid UTF-8.
    public virtual void SetText(ReadOnlyMemory<byte> text, bool copyText = false)
    {
        ClearData();

        if (copyText)
        {
            text = MutableAllocator().AllocateString(text.Span);
        }

        _text.Set(text);

        int len = Size;
        EnsurePositions(len + 1);
        _numPositions = len + 1;

        TNode bos = NewNode();
        bos.SetSurface(_text.Str[..0], 0);
        bos.SetSpan(0, 0);
        _endNodes[0].Add(bos);

        TNode eos = NewNode();
        eos.SetSurface(_text.Str[_text.Utf8Size..], _text.Utf8Size);
        eos.SetSpan(len, len);
        _beginNodes[len].Add(eos);
    }

    /// <summary>Sets the lattice's text from a .NET string (encoded as UTF-8).</summary>
    public void SetText(string text) => SetText(Encoding.UTF8.GetBytes(text));

    // Node manipulation and inspection:

    // Returns a new node allocated by the lattice's allocator.
    public TNode NewNode()
    {
        _nodeAllocator ??= MutableAllocator().Of<TNode>();
        return _nodeAllocator.New();
    }

    // Inserts a new node at the span of [begin, end).
    // The surface is set to the [surfaceBegin, end) slice.
    //
    // This allows for excluding things like leading whitespace from the
    // node's surface prefix.
    //
    // `begin`, `surfaceBegin`, and `end` are Unicode code point indices (not
    // UTF-8 byte indices).
    //
    // Requires: 0 <= begin <= surfaceBegin < end < Size
    public virtual TNode Insert(int begin, int surfaceBegin, int end)
    {
        TNode node = NewNode();
        node.SetSurface(_text.Utf8Slice(surfaceBegin, end), _text.CodePointToUtf8Index(surfaceBegin));
        node.SetSpan(begin, end);
        _beginNodes[begin].Add(node);
        _endNodes[end].Add(node);
        return node;
    }

    // Inserts a new node at the span of [begin, end).
    //
    // `begin` and `end` are Unicode code point indices (not UTF-8 byte indices).
    //
    // Requires: 0 <= begin < end < Size
    public TNode Insert(int begin, int end) => Insert(begin, begin, end);

    // Inserts a copy of the given node into the lattice and returns it.
    public virtual TNode CloneNode(TNode node)
    {
        TNode result = Insert(node.Begin, node.End);
        result.SetSurface(node.Surface, node.SurfaceUtf8Offset);
        return result;
    }

    // Clear the lattice's data and settings.
    public void Clear()
    {
        ClearData();
        ClearSettings();
    }

    // Clears sentence data and nodes.
    public virtual void ClearData()
    {
        for (int i = 0; i < _numPositions; ++i)
        {
            _beginNodes[i].Clear();
            _endNodes[i].Clear();
        }
        _numPositions = 0;
        _text.Clear();

        // Clears the allocator only if this lattice owns it.
        if (_ownsAllocator)
        {
            _allocator!.Clear();
        }
    }

    // Clears settings.
    public virtual void ClearSettings()
    {
    }

    // Allocator:

    // Sets an allocator. The allocator will not be owned by the lattice.
    public void SetAllocator(MAllocator allocator)
    {
        _allocator = allocator;
        _ownsAllocator = false;
        _nodeAllocator = null;
    }

    // If `SetAllocator` has not been called, returns an Allocator owned by the
    // lattice, creating it if necessary. Otherwise, returns the previously set
    // allocator.
    public MAllocator MutableAllocator()
    {
        if (_allocator == null)
        {
            _allocator = CreateDefaultAllocator();
            _ownsAllocator = true;
            _nodeAllocator = null;
        }
        return _allocator;
    }

    // The allocator created by `MutableAllocator` when none has been set.
    // It must be able to allocate `TNode` and `byte` (and
    // `TextLatticeNodePrevConstraintsVector` for prev-constraint lattices).
    protected virtual MAllocator CreateDefaultAllocator() =>
        new(MAllocator.AllocT<TNode>(64), MAllocator.AllocT<byte>(16384 * 16));

    // Deletes all the given nodes from the lattice.
    public void DeleteNodes(IEnumerable<TNode> nodes)
    {
        TNode[] array = nodes.ToArray();
        if (array.Length == 0)
        {
            return;
        }

        // C++ sorts by (begin, address); only the grouping by begin matters
        // (the deletion is by set membership).
        Array.Sort(array, static (a, b) => a.Begin.CompareTo(b.Begin));
        {
            int spanBegin = 0;
            int curBegin = array[0].Begin;
            for (int i = 0; i < array.Length; ++i)
            {
                if (array[i].Begin != curBegin)
                {
                    DeleteFromBegin(array.AsSpan(spanBegin, i - spanBegin));
                    curBegin = array[i].Begin;
                    spanBegin = i;
                }
            }
            DeleteFromBegin(array.AsSpan(spanBegin));
        }

        Array.Sort(array, static (a, b) => a.End.CompareTo(b.End));
        {
            int spanBegin = 0;
            int curEnd = array[0].End;
            for (int i = 0; i < array.Length; ++i)
            {
                if (array[i].End != curEnd)
                {
                    DeleteFromEnd(array.AsSpan(spanBegin, i - spanBegin));
                    curEnd = array[i].End;
                    spanBegin = i;
                }
            }
            DeleteFromEnd(array.AsSpan(spanBegin));
        }
    }

    // Deletes nodes from the begin node lists.
    // `nodes` must all have the same `Begin`.
    // Child classes can override this method to customize `DeleteNodes` behavior.
    protected virtual void DeleteFromBegin(ReadOnlySpan<TNode> nodes)
    {
        if (nodes.IsEmpty)
        {
            return;
        }
        RemoveNodes(_beginNodes[nodes[0].Begin], nodes);
    }

    // Deletes nodes from the end node lists.
    // `nodes` must all have the same `End`.
    // Child classes can override this method to customize `DeleteNodes` behavior.
    protected virtual void DeleteFromEnd(ReadOnlySpan<TNode> nodes)
    {
        if (nodes.IsEmpty)
        {
            return;
        }
        RemoveNodes(_endNodes[nodes[0].End], nodes);
    }

    // std::remove_if + erase (keeps the order of the remaining nodes).
    private static void RemoveNodes(List<TNode> target, ReadOnlySpan<TNode> nodes)
    {
        Span<TNode> items = CollectionsMarshal.AsSpan(target);
        int j = 0;
        for (int i = 0; i < items.Length; ++i)
        {
            TNode node = items[i];
            if (!ContainsReference(nodes, node))
            {
                items[j++] = node;
            }
        }
        target.RemoveRange(j, items.Length - j);
    }

    private static bool ContainsReference(ReadOnlySpan<TNode> nodes, TNode node)
    {
        foreach (TNode n in nodes)
        {
            if (ReferenceEquals(n, node))
            {
                return true;
            }
        }
        return false;
    }

    private void EnsurePositions(int count)
    {
        if (_beginNodes.Length < count)
        {
            int oldLength = _beginNodes.Length;
            int newLength = Math.Max(count, oldLength * 2);
            Array.Resize(ref _beginNodes, newLength);
            Array.Resize(ref _endNodes, newLength);
            for (int i = oldLength; i < newLength; ++i)
            {
                _beginNodes[i] = new List<TNode>(NodesToReservePerPosition);
                _endNodes[i] = new List<TNode>(NodesToReservePerPosition);
            }
        }
    }
}

/// <summary>
/// A <see cref="TextLattice{TNode}"/> that allows for storing constraints on
/// the incoming edges of the nodes.
/// </summary>
public class TextLatticeWithPrevConstraints<TNode> : TextLattice<TNode>
    where TNode : TextLatticeNode
{
    private MAllocatorOf<TextLatticeNodePrevConstraintsVector>? _prevConstraintsAllocator;
    private MAllocator? _prevConstraintsAllocatorOwner;

    public TextLatticeWithPrevConstraints()
        : base(TextLatticeEdgeConstraints.PrevConstraints)
    {
    }

    protected override MAllocator CreateDefaultAllocator() =>
        new(MAllocator.AllocT<TNode>(64), MAllocator.AllocT<byte>(16384 * 16),
            MAllocator.AllocT<TextLatticeNodePrevConstraintsVector>(8));

    // By default, the lattice is fully connected.
    // For each `rnode` that this method is called for, the edges into `rnode` are
    // limited to the `lnode`s passed here.
    // Requires: lnode.End == rnode.Begin
    public void AddConstraint(TNode lnode, TNode rnode)
    {
        Debug.Assert(lnode.End == rnode.Begin);
        // Linear scan to check for duplicates is OK because we don't expect more
        // than a few constraints (< 10).
        rnode.PrevConstraints ??= NewPrevConstraints();
        if (!rnode.PrevConstraints.Contains(lnode))
        {
            rnode.PrevConstraints.Add(lnode);
        }
    }

    // Removes all edges between all lnodes and all rnodes.
    //
    // If after the removal an rnode has no incoming edges, then it gets deleted
    // from the lattice.
    //
    // Pre-requisite: `lnode.End == rnode.Begin` for all nodes.
    public void RemoveEdges(IReadOnlySet<TNode> lnodes, ReadOnlySpan<TNode> rnodes)
    {
        if (lnodes.Count == 0 || rnodes.IsEmpty)
        {
            return;
        }
        ReadOnlySpan<TNode> allLnodes = EndNodes(rnodes[0].Begin);
        var toDelete = new List<TNode>();
        foreach (TNode rnode in rnodes)
        {
            if (rnode.PrevConstraints == null || rnode.PrevConstraints.IsEmpty)
            {
                if (allLnodes.Length == lnodes.Count)
                {
                    toDelete.Add(rnode);
                    continue;
                }
                foreach (TNode lnode in allLnodes)
                {
                    if (!lnodes.Contains(lnode))
                    {
                        rnode.PrevConstraints ??= NewPrevConstraints();
                        rnode.PrevConstraints.Add(lnode);
                    }
                }
            }
            else
            {
                rnode.PrevConstraints.RemoveAll(node => lnodes.Contains(Unsafe.As<TNode>(node)));
                if (rnode.PrevConstraints.IsEmpty)
                {
                    toDelete.Add(rnode);
                }
            }
        }
        DeleteNodes(toDelete);
    }

    // Removes constraints if fully connected.
    public void OptimizePrevConstraints(TNode node)
    {
        if (node.PrevConstraints == null)
        {
            return;
        }
        if (node.PrevConstraints.Count == EndNodes(node.Begin).Length)
        {
            node.PrevConstraints.Clear();
            node.PrevConstraints.ShrinkToFit();
        }
    }

    private TextLatticeNodePrevConstraintsVector NewPrevConstraints()
    {
        MAllocator allocator = MutableAllocator();
        if (_prevConstraintsAllocator == null || !ReferenceEquals(_prevConstraintsAllocatorOwner, allocator))
        {
            _prevConstraintsAllocator = allocator.Of<TextLatticeNodePrevConstraintsVector>();
            _prevConstraintsAllocatorOwner = allocator;
        }
        return _prevConstraintsAllocator.New();
    }
}

/// <summary>
/// A <see cref="TextLattice{TNode}"/> whose edges are determined by the
/// concrete lattice's <see cref="HasCustomEdge"/> method.
/// </summary>
public abstract class TextLatticeWithCustomEdgeConstraint<TNode> : TextLattice<TNode>
    where TNode : TextLatticeNode
{
    protected TextLatticeWithCustomEdgeConstraint()
        : base(TextLatticeEdgeConstraints.Custom)
    {
    }

    // Returns whether there is an edge from `lnode` to `rnode`.
    // Requires: lnode.End == rnode.Begin
    protected abstract override bool HasCustomEdge(TNode lnode, TNode rnode);
}

/// <summary>Free functions of text_lattice.h.</summary>
public static class TextLatticeAlgorithms
{
    /// <summary>Creates an empty node set (C++: <c>absl::flat_hash_set&lt;const NodeT*&gt;</c>).</summary>
    public static HashSet<TNode> NewNodeSet<TNode>()
        where TNode : class => new(ReferenceEqualityComparer.Instance);

    // Computes the set of nodes which aren't part of any full path from BOS to EOS.
    public static HashSet<TNode> UnreachableNodes<TNode>(ReadOnlyTextLattice<TNode> lattice)
        where TNode : TextLatticeNode
    {
        HashSet<TNode> unreachableNodes = NewNodeSet<TNode>();

        // Iterate forward through the lattice and identify nodes that aren't
        // connected to BOS.
        foreach (TNode rnode in lattice.EachEndNode())
        {
            if (!AnyReachable(lattice.PrevNodes(rnode), unreachableNodes))
            {
                unreachableNodes.Add(rnode);
            }
        }

        if (!AnyReachable(lattice.PrevNodes(lattice.EosNode), unreachableNodes))
        {
            unreachableNodes.Add(lattice.EosNode);
        }

        // Do the same thing going backwards to find nodes not connected to EOS.
        foreach (TNode lnode in lattice.ReverseEachEndNode(includeBos: true))
        {
            bool hasForwardEdgeToReachable = false;
            foreach (TNode rnode in lattice.BeginNodes(lnode.End))
            {
                if (!unreachableNodes.Contains(rnode) && lattice.HasEdge(lnode, rnode))
                {
                    hasForwardEdgeToReachable = true;
                    break;
                }
            }
            if (!hasForwardEdgeToReachable)
            {
                unreachableNodes.Add(lnode);
            }
        }

        return unreachableNodes;
    }

    private static bool AnyReachable<TNode>(TextLatticePrevNodes<TNode> nodes, HashSet<TNode> unreachableNodes)
        where TNode : TextLatticeNode
    {
        foreach (TNode node in nodes)
        {
            if (!unreachableNodes.Contains(node))
            {
                return true;
            }
        }
        return false;
    }
}
