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

// C# port of mecari/base_japanese_lattice.h.
//
// DESIGN
// ======
// C++ `BaseJapaneseLattice<SelfT, NodeT, AllocatorT>` (CRTP over
// `TextLatticeWithPrevConstraints`) becomes
// `BaseJapaneseLattice<TNode, TSubNode>` deriving from
// `Subako.Nlp.TextLattice.TextLatticeWithPrevConstraints<TNode>`; the CRTP
// "overrides" (`Insert`, `CloneNode`, `ClearData`, `ClearSettings`,
// `DeleteFromBegin/End`, `IsNodeAllowed`, `DebugString`, `SetText`) are
// virtual overrides. `TSubNode` is the node's sub-node struct (C++
// `NodeT::value_type`); C# infers both type arguments when a concrete lattice
// (e.g. `JapaneseLatticeMecari`) is passed to a generic method taking a
// `BaseJapaneseLattice<TNode, TSubNode>`.
//
// The C++ allocator type parameter becomes the lattice's default `MAllocator`
// (`CreateDefaultAllocator`, see `BaseJapaneseLatticeAllocator`), which can be
// replaced with `SetAllocator`.
//
// Positions are code point indices (see TextLattice.cs).

using System.Diagnostics;
using System.Text;
using Subako.Nlp.Mallocator;
using Subako.Nlp.TextLattice;

namespace Mecari;

/// <summary>
/// C++ <c>BaseJapaneseLatticeAllocator&lt;NodeT&gt;</c>: an allocator for
/// nodes (chunks of 512), strings (16384 * 16 bytes) and prev constraints.
/// </summary>
public static class BaseJapaneseLatticeAllocator
{
    /// <summary>The allocator specs of <see cref="Create{TNode}"/>.</summary>
    public static AllocSpec[] Specs<TNode>() =>
    [
        MAllocator.AllocT<TNode>(512),
        MAllocator.AllocT<byte>(16384 * 16),
        MAllocator.AllocT<TextLatticeNodePrevConstraintsVector>(8),
    ];

    /// <summary>Creates the allocator, with optional additional element allocators.</summary>
    public static MAllocator Create<TNode>(params AllocSpec[] extra) => new([.. Specs<TNode>(), .. extra]);

    /// <summary>Creates the allocator in the given mode (C++ <c>AllocatorT(mode)</c>, e.g. NEVER_DELETE).</summary>
    public static MAllocator Create<TNode>(MAllocatorMode mode, params AllocSpec[] extra) =>
        new(mode, [.. Specs<TNode>(), .. extra]);
}

// Stores the boundary constraints, which are used
// to annotate invalid nodes in the lattice.
// (C++: `BaseJapaneseLattice<...>::BoundaryConstraintType`.)
public enum BoundaryConstraintType : byte
{
    BoundaryAny = 0,
    BoundarySplit = 1,
    BoundaryJoin = 2,
}

// Japanese lattice implementation extending TextLatticeWithPrevConstraints
// with:
// * O(1) access to longest begin/end nodes at a position.
// * Support for boundary and path constraints.
// * White-space handling: no whitespace nodes, node whitespace is leading.
// * Semiotic node helper methods (`HasSemioticNodeEndAt` etc).
// * More methods delegating to Text.
public class BaseJapaneseLattice<TNode, TSubNode> : TextLatticeWithPrevConstraints<TNode>, IAnalyzerLattice
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    private readonly bool _debug;
    private TNode?[] _longestBeginNode = [];
    private TNode?[] _longestEndNode = [];
    private int _longestCount;
    private BoundaryConstraintType[] _boundaryConstraints = [];
    private int _boundaryConstraintsCount;
    private readonly JapaneseTextAnalysis _textAnalysis = new();

    protected bool _annotationMismatchAllowed;
    protected bool _annotationInsertedAllowed = true;
    protected SentencePathConstraint _sentencePathConstraint = new();

    public BaseJapaneseLattice(bool debug = false)
    {
        _debug = debug;
    }

    // Whether the node is allowed to appear in the path under the current
    // decoding constraints: `AnnotationMismatchAllowed` and
    // `AnnotationInsertedAllowed`.
    public override bool IsNodeAllowed(TNode node) =>
        !((!_annotationMismatchAllowed && node.IsAnnotationMismatch) ||
          (!_annotationInsertedAllowed && node.IsAnnotationInserted));

    public override void ClearSettings()
    {
        base.ClearSettings();
        _annotationMismatchAllowed = false;
        _annotationInsertedAllowed = true;
        _sentencePathConstraint = new SentencePathConstraint();
    }

    // Decoding settings:

    // Whether `Decode` is allowed to match nodes that do not match input
    // constraints.
    public bool AnnotationMismatchAllowed
    {
        get => _annotationMismatchAllowed;
        set => _annotationMismatchAllowed = value;
    }

    // Whether to allow annotation-inserted nodes when decoding.
    public bool AnnotationInsertedAllowed
    {
        get => _annotationInsertedAllowed;
        set => _annotationInsertedAllowed = value;
    }

    public SentencePathConstraint SentencePathConstraint
    {
        get => _sentencePathConstraint;
        set => _sentencePathConstraint = value;
    }

    // Throws a StatusException if the text is not valid UTF-8.
    public override void SetText(ReadOnlyMemory<byte> text, bool copyText = false) => SetText(text, copyText, null);

    public void SetText(ReadOnlyMemory<byte> text, bool copyText, AnalyzerDiagnostics? diagnostics)
    {
        Debug.Assert(text.IsEmpty || text.Length == Util.StripTrailingWhitespace(text.Span).Length,
                     "Lattice text must not contain trailing spaces: [" + Encoding.UTF8.GetString(text.Span) + "]");
        base.SetText(text, copyText);
        int len = Size;
        EnsureLongest(len + 1);
        _longestCount = len + 1;
        _longestEndNode[0] = BosNode;
        _longestBeginNode[len] = EosNode;
        JapaneseTextAnalysis.AnalyzeJapaneseText(Text, _textAnalysis, diagnostics);
    }

    // Returns true if sentence is set.
    public bool IsAvailable => PositionCount != 0;

    // Returns the longest (surface) starting at `index`.
    // Uses as a contextual feature of the node at `index`.
    public TNode? LongestBeginNode(int index) => _longestBeginNode[index];

    // Returns the longest (surface) ending at `index`.
    // Uses as a contextual feature of the node at `index`.
    public TNode? LongestEndNode(int index) => _longestEndNode[index];

    // Whether the character at index is Unicode whitespace.
    public bool IsWhitespace(int index) => _textAnalysis.CharCategories.IsWhitespace(index);

    // Returns true if the node covers a span that begins with whitespace.
    public bool HasLeadingWhitespace(TNode node) => _textAnalysis.CharCategories.IsWhitespace(node.Begin);

    // Returns the substring at the span of [begin, end) in UTF-8.
    // `begin` is a code point index (not a UTF-8 byte index).
    public ReadOnlyMemory<byte> Slice(int begin, int end) => Text.Utf8Slice(begin, end);

    // Returns the substring starting at `begin` in UTF-8.
    // `begin` is a code point index (not a UTF-8 byte index).
    public ReadOnlyMemory<byte> Slice(int begin) => Text.Utf8Slice(begin);

    public int Utf8ToCodePointIndex(int utf8Index) => Text.Utf8ToCodePointIndex(utf8Index);

    // Returns the character category at `index`.
    public byte CharacterCategory(int index) => _textAnalysis.CharCategories[index];

    // Returns the beginning utf8 byte offset of `node`.
    // Note that `node.Begin` stores Unicode code point position.
    public int Utf8OffsetBegin(TNode node) => Text.CodePointToUtf8Index(node.Begin);

    // Returns the beginning utf8 byte offset of `node`, excluding leading
    // whitespace. Note that `node.Begin` stores Unicode code point position.
    public int Utf8OffsetBeginExcludingLeadingWhitespace(TNode node) =>
        Text.CodePointToUtf8Index(SkipWhitespaces(node.Begin));

    // Returns the code point index of the node's surface begin.
    public int NodeSurfaceBegin(TNode node) => Text.Utf8ToCodePointIndex(node.SurfaceUtf8Offset);

    // Returns the end utf8 byte offset of `node`.
    // Note that `node.Begin` stores Unicode code point position.
    public int Utf8OffsetEnd(TNode node) => Text.CodePointToUtf8Index(node.End);

    // Skip whitespaces and returns the valid index.
    public int SkipWhitespaces(int pos) => _textAnalysis.CharCategories.SkipWhitespaces(pos);

    // Skip whitespaces backward and returns the index of the first non-space code
    // point.
    public int SkipWhitespacesBackward(int pos) => _textAnalysis.CharCategories.SkipWhitespacesBackward(pos);

    // Returns the index of the last preceding space,
    // or pos if there are none.
    public int FindLastPrecedingSpace(int pos) => _textAnalysis.CharCategories.FindLastPrecedingSpace(pos);

    // Inserts a new node at the span of [begin, end).
    // The surface is set to the [surfaceBegin, end) slice.
    public override TNode Insert(int begin, int surfaceBegin, int end)
    {
        TNode node = base.Insert(begin, surfaceBegin, end);

        // Keeps the longest node starting/ending at begin/end.
        TNode? longestBegin = _longestBeginNode[begin];
        if (longestBegin == null || longestBegin.End < end)
        {
            _longestBeginNode[begin] = node;
        }

        TNode? longestEnd = _longestEndNode[end];
        if (longestEnd == null || longestEnd.Begin > begin)
        {
            _longestEndNode[end] = node;
        }

        return node;
    }

    public TNode Insert(Span span) => Insert((int)span.BeginWs, (int)span.Begin, (int)span.End);

    // Inserts a copy of the given node into the lattice and returns it.
    public override TNode CloneNode(TNode node)
    {
        TNode result = base.CloneNode(node);
        result.Attribute = node.Attribute;
        result.TagsMask = node.TagsMask;
        result.SemioticType = node.SemioticType;
        result.SubNodes.CopyFrom(node.SubNodes);
        return result;
    }

    // Returns true if there is at least one node at [begin, end).
    public bool HasNode(int begin, int end)
    {
        foreach (TNode node in BeginNodes(begin))
        {
            if (node.End == end) return true;
        }
        return false;
    }

    // Returns a node if there is a semiotic node starting at the given position.
    public TNode? FindLongestSemioticNodeBeginAt(int begin)
    {
        TNode? result = null;
        foreach (TNode node in BeginNodes(begin))
        {
            if (node.HasSemioticType && (result == null || result.End < node.End))
            {
                result = node;
            }
        }
        return result;
    }

    // Whether the lattice has a semiotic node ending at the given position.
    public bool HasSemioticNodeEndAt(int end)
    {
        foreach (TNode node in EndNodes(end))
        {
            if (node.HasSemioticType) return true;
        }
        return false;
    }

    public override string DebugString()
    {
        var result = new StringBuilder();
        for (int i = 0, len = Size; i < len; ++i)
        {
            foreach (TNode node in BeginNodes(i))
            {
                result.Append(node.DebugString());
                if (!IsFullyConnectedLeft(node))
                {
                    result.Append(" <- ");
                    bool first = true;
                    foreach (TNode prev in PrevNodes(node))
                    {
                        if (!first) result.Append(" | ");
                        first = false;
                        prev.DebugSurfaceAndPron(result);
                    }
                }
                result.Append('\n');
            }
        }
        return result.ToString();
    }

    public void SetBoundaryConstraint(int begin, BoundaryConstraintType type)
    {
        if (_boundaryConstraintsCount == 0)
        {
            int count = Size + 1;
            if (_boundaryConstraints.Length < count) _boundaryConstraints = new BoundaryConstraintType[count];
            Array.Fill(_boundaryConstraints, BoundaryConstraintType.BoundaryAny, 0, count);
            _boundaryConstraintsCount = count;
            _boundaryConstraints[0] = BoundaryConstraintType.BoundarySplit;
            _boundaryConstraints[Size] = BoundaryConstraintType.BoundarySplit;
        }
        _boundaryConstraints[begin] = type;
    }

    public BoundaryConstraintType GetBoundaryConstraint(int begin)
    {
        if (_boundaryConstraintsCount == 0)
        {
            return (begin == 0 || begin == Size) ? BoundaryConstraintType.BoundarySplit
                                                 : BoundaryConstraintType.BoundaryAny;
        }
        return _boundaryConstraints[begin];
    }

    // Remove nodes that violate boundary constraints.
    public void RemoveNodesWithInvalidBoundary()
    {
        if (_boundaryConstraintsCount == 0) return;
        foreach (TNode node in EachBeginNode())
        {
            if (_boundaryConstraints[node.Begin] == BoundaryConstraintType.BoundaryJoin ||
                _boundaryConstraints[node.End] == BoundaryConstraintType.BoundaryJoin)
            {
                node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            }
            for (int n = node.Begin + 1; n < node.End; ++n)
            {
                if (_boundaryConstraints[n] == BoundaryConstraintType.BoundarySplit)
                {
                    node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
                    break;
                }
            }
        }
    }

    // Releases unused memory of the per-position lists (C++: calls
    // shrink_to_fit over all vector members).
    public void ShrinkToFit()
    {
        int len = PositionCount;
        for (int index = 0; index < len; ++index)
        {
            BeginNodeList(index).TrimExcess();
            EndNodeList(index).TrimExcess();
        }
        if (_longestBeginNode.Length > _longestCount)
        {
            Array.Resize(ref _longestBeginNode, _longestCount);
            Array.Resize(ref _longestEndNode, _longestCount);
        }
        if (_boundaryConstraints.Length > _boundaryConstraintsCount)
        {
            Array.Resize(ref _boundaryConstraints, _boundaryConstraintsCount);
        }
    }

    public bool IsDebug => _debug;

    public override void ClearData()
    {
        base.ClearData();
        Array.Clear(_longestBeginNode, 0, _longestCount);
        Array.Clear(_longestEndNode, 0, _longestCount);
        _longestCount = 0;
        _boundaryConstraintsCount = 0;
        _textAnalysis.Clear();
    }

    public JapaneseTextAnalysis TextAnalysis => _textAnalysis;

    protected override MAllocator CreateDefaultAllocator() => BaseJapaneseLatticeAllocator.Create<TNode>();

    protected override void DeleteFromBegin(ReadOnlySpan<TNode> nodes)
    {
        base.DeleteFromBegin(nodes);
        if (nodes.IsEmpty) return;

        // Update _longestBeginNode
        int index = nodes[0].Begin;
        TNode? longest = null;
        foreach (TNode node in BeginNodes(index))
        {
            if (longest == null || longest.End < node.End) longest = node;
        }
        _longestBeginNode[index] = longest;
    }

    protected override void DeleteFromEnd(ReadOnlySpan<TNode> nodes)
    {
        base.DeleteFromEnd(nodes);
        if (nodes.IsEmpty) return;

        // Update _longestEndNode
        // (Like C++, this keeps the node with the largest `Begin`.)
        int index = nodes[0].End;
        TNode? longest = null;
        foreach (TNode node in EndNodes(index))
        {
            if (longest == null || longest.Begin < node.Begin) longest = node;
        }
        _longestEndNode[index] = longest;
    }

    private void EnsureLongest(int count)
    {
        if (_longestBeginNode.Length < count)
        {
            int newLength = Math.Max(count, _longestBeginNode.Length * 2);
            Array.Resize(ref _longestBeginNode, newLength);
            Array.Resize(ref _longestEndNode, newLength);
        }
    }
}
