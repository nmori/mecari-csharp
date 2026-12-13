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

// C# port of subako_nlp/text_lattice/text_lattice_node.h.
//
// C++ uses mixin templates (`TextLatticeNodeWithPrevConstraints<Base>`) to add
// the inbound-edge constraint storage to a node. C# cannot inherit from a type
// parameter, so the (8-byte) constraint reference lives directly in
// `TextLatticeNode`: every node can be used in a `TextLatticeWithPrevConstraints`
// lattice. See TextLattice.cs for the overall design.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Subako.Nlp.Mallocator;
using Subako.Nlp.Unicode;

namespace Subako.Nlp.TextLattice;

/// <summary>
/// Basic node data for a node in a TextLattice.
/// Contains positional information (the span of the node).
///
/// Nodes are allocated by the lattice's <see cref="MAllocator"/> and reused
/// across sentences, so derived classes must have a public parameterless
/// constructor and must reset their own fields in an override of
/// <see cref="Clear"/> (calling <c>base.Clear()</c>).
/// </summary>
public class TextLatticeNode : IClearable
{
    // Node surface (text). Points into the lattice text and is populated by the
    // lattice.
    private ReadOnlyMemory<byte> _surface;

    // UTF-8 byte offset of the surface in the lattice text (C++: computed from
    // `surface_ptr_ - lattice_text.str().data()`).
    private int _surfaceUtf8Offset;

    // Unicode code point begin index of the node span.
    private int _begin;

    // Unicode code point end index of the node span (exclusive).
    private int _end;

    // By default, adjacent nodes are fully connected.
    // Setting `PrevConstraints` limits the node's inbound edges to these.
    // Only used by `TextLatticeWithPrevConstraints` lattices.
    internal TextLatticeNodePrevConstraintsVector? PrevConstraints;

    public TextLatticeNode()
    {
    }

    // Test-only.
    public TextLatticeNode(ReadOnlyMemory<byte> surface, int begin = 0, int end = 0)
    {
        _surface = surface;
        _begin = begin;
        _end = end;
    }

    // Test-only. `surfaceUtf8Offset` is the byte offset of `surface` in the
    // text it was sliced from (C++ derives it from the surface pointer).
    public TextLatticeNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin, int end)
    {
        _surface = surface;
        _surfaceUtf8Offset = surfaceUtf8Offset;
        _begin = begin;
        _end = end;
    }

    /// <summary>Unicode code point begin index of the node span.</summary>
    public int Begin
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _begin;
    }

    /// <summary>Unicode code point end index of the node span (exclusive).</summary>
    public int End
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _end;
    }

    /// <summary>Size of the surface (# of bytes).</summary>
    public int SurfaceSize => _surface.Length;

    /// <summary>Node surface (UTF-8), a slice of the lattice text.</summary>
    public ReadOnlyMemory<byte> Surface => _surface;

    /// <summary>The UTF-8 byte offset of <see cref="Surface"/> in the lattice text.</summary>
    public int SurfaceUtf8Offset => _surfaceUtf8Offset;

    // Returns the whitespace prefix of the node.
    // This is only different from `Begin` in lattices where whitespace is
    // represented implicitly (e.g. Mecari),
    public ReadOnlyMemory<byte> LeadingWhitespace(UnicodeString latticeText) =>
        latticeText.Utf8Slice(_begin, SurfaceBegin(latticeText));

    // Returns the begin code point index of the node's surface.
    // This is only different from `Begin` in lattices where whitespace is
    // represented implicitly (e.g. Mecari),
    public int SurfaceBegin(UnicodeString latticeText) =>
        latticeText.Utf8ToCodePointIndex(_surfaceUtf8Offset);

    /// <summary>
    /// Resets the node data. Called by the allocator before the node is
    /// (re)used. Overrides must call <c>base.Clear()</c>.
    /// </summary>
    public virtual void Clear()
    {
        // Does not clear the surface, `Begin`, and `End`
        // because the lattice is guaranteed to initialize them.
        // (C++: done by TextLatticeNodeWithPrevConstraints::Clear.)
        PrevConstraints = null;
    }

    public virtual string DebugString() =>
        $"{_begin}, {_end}, {Encoding.UTF8.GetString(_surface.Span)}";

    /// <summary>
    /// Appends debug attributes (used by the lattice visualization's default
    /// tooltip; C++: the optional <c>DebugAttributes(std::string*)</c> method).
    /// No-op by default.
    /// </summary>
    public virtual void DebugAttributes(StringBuilder output)
    {
    }

    internal void SetSurface(ReadOnlyMemory<byte> surface, int utf8Offset)
    {
        _surface = surface;
        _surfaceUtf8Offset = utf8Offset;
    }

    internal void SetSpan(int begin, int end)
    {
        _begin = begin;
        _end = end;
    }
}

/// <summary>
/// The inbound-edge constraints of a node (C++:
/// <c>TextLatticeNodePrevConstraintsVector</c>, an
/// <c>absl::InlinedVector&lt;TextLatticeNode*, 8&gt;</c>).
/// Allocated by the lattice's allocator and reused.
/// </summary>
public sealed class TextLatticeNodePrevConstraintsVector : IClearable
{
    private const int InitialCapacity = 8;

    private TextLatticeNode[] _items = [];
    private int _count;

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    public TextLatticeNode this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return _items[index];
        }
    }

    public void Add(TextLatticeNode node)
    {
        if (_count == _items.Length)
        {
            Array.Resize(ref _items, _items.Length == 0 ? InitialCapacity : _items.Length * 2);
        }
        _items[_count++] = node;
    }

    public bool Contains(TextLatticeNode node)
    {
        for (int i = 0; i < _count; ++i)
        {
            if (ReferenceEquals(_items[i], node))
            {
                return true;
            }
        }
        return false;
    }

    // std::remove_if + erase: keeps the order of the remaining elements.
    public void RemoveAll(Func<TextLatticeNode, bool> predicate)
    {
        int j = 0;
        for (int i = 0; i < _count; ++i)
        {
            TextLatticeNode node = _items[i];
            if (!predicate(node))
            {
                _items[j++] = node;
            }
        }
        Array.Clear(_items, j, _count - j);
        _count = j;
    }

    public void Clear()
    {
        Array.Clear(_items, 0, _count);
        _count = 0;
    }

    public void ShrinkToFit()
    {
        if (_count == 0)
        {
            _items = [];
        }
        else if (_count < _items.Length)
        {
            Array.Resize(ref _items, _count);
        }
    }

    // Typed view (C++: reinterpret_cast<NodeT* const*>). All the stored nodes
    // are `TNode`s because the lattice only stores its own nodes.
    internal ReadOnlySpan<TNode> AsSpan<TNode>()
        where TNode : TextLatticeNode
    {
        if (_count == 0)
        {
            return default;
        }
        return MemoryMarshal.CreateReadOnlySpan(
            ref Unsafe.As<TextLatticeNode, TNode>(ref MemoryMarshal.GetArrayDataReference(_items)), _count);
    }
}
