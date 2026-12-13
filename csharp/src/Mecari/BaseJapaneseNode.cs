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

// C# port of mecari/base_japanese_node.h.
//
// DESIGN (C++ templates -> C# generics)
// =====================================
// * Sub-nodes are structs implementing `IJapaneseSubNode` (pron, spelling,
//   lexical accent types). C++ composes concrete sub-nodes by multiple
//   inheritance (`BaseJapaneseSubNode` + an accent data mixin); in C# each
//   concrete sub-node struct embeds a `BaseJapaneseSubNode` and an accent data
//   struct and forwards to them. Sub-nodes that carry accents implement
//   `IJapaneseSubNodeWithAccent` (C++: the "concrete class must implement"
//   contract documented on `BaseJapaneseSubNode`). Generic code constrains
//   `TSubNode : struct, IJapaneseSubNode[WithAccent]`, so the JIT specializes
//   it per sub-node struct (no boxing, no virtual calls).
//
// * Nodes: `BaseJapaneseNode<TSubNode>` (C++ `BaseJapaneseNode<SubNodeT,
//   Base>`) is a class deriving from `TextLatticeViterbiDecoderNodeData`
//   (C++'s `Base` template parameter is always
//   `TextLatticeNodeWithPrevConstraints<TextLatticeViterbiDecoderNodeData<>>`
//   for real nodes; the prev-constraints storage lives in `TextLatticeNode`).
//   Concrete nodes (`JapaneseNodeMecari`, ...) derive from it, add plain fields
//   and override `Clear()`.
//
// * `subnodes` (`absl::InlinedVector<SubNodeT, 1>`) is a `SubNodeList<TSubNode>`
//   with by-reference element access: `ref var s = ref node.SubNodes[0];`.
//
// * The node attribute enum (C++ `Node::UNK_NODE`, ...) is the flags enum
//   `JapaneseNodeAttribute` (`JapaneseNodeAttribute.UnkNode`, ...).
//
// * Prons and spellings are `ReadOnlyMemory<byte>` (UTF-8) views, like C++'s
//   `absl::string_view`: the memory is owned elsewhere (lexicon data, the
//   lattice allocator via `lattice.MutableAllocator().AllocateString(...)`, or
//   a `byte[]`). The `string` overloads (`SetPron("あ")`) encode to a new
//   array and are meant for tests and non-hot code.

using System.Collections;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Mecari.Lexicon;
using Mecari.PitchAccent;
using Mecari.Semiotic;
using Subako.Nlp.TextLattice;

namespace Mecari;

/// <summary>An ordered list of lexical accent types ≤ 31 (a bit mask).</summary>
public readonly struct LexicalAccentTypes : IEquatable<LexicalAccentTypes>, IEnumerable<byte>
{
    public const uint MaxValue = sizeof(uint) * 8 - 1;

    private readonly uint _mask;

    public LexicalAccentTypes(uint mask)
    {
        _mask = mask;
    }

    public LexicalAccentTypes(ReadOnlySpan<byte> values)
    {
        uint result = 0;
        foreach (byte lexAccent in values) result = AddToMask(result, lexAccent);
        _mask = result;
    }

    // C++ converts each value to uint8_t first.
    public LexicalAccentTypes(ReadOnlySpan<uint> values)
    {
        uint result = 0;
        foreach (uint lexAccent in values) result = AddToMask(result, unchecked((byte)lexAccent));
        _mask = result;
    }

    /// <summary>The underlying bit mask.</summary>
    public uint Mask => _mask;

    /// <summary>C++ <c>size()</c>.</summary>
    public int Count => BitOperations.PopCount(_mask);

    /// <summary>C++ <c>empty()</c>.</summary>
    public bool IsEmpty => _mask == 0;

    public Enumerator GetEnumerator() => new(_mask);

    IEnumerator<byte> IEnumerable<byte>.GetEnumerator()
    {
        foreach (byte value in this) yield return value;
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<byte>)this).GetEnumerator();

    public bool Equals(LexicalAccentTypes other) => _mask == other._mask;

    public override bool Equals(object? obj) => obj is LexicalAccentTypes other && Equals(other);

    public override int GetHashCode() => (int)_mask;

    public static bool operator ==(LexicalAccentTypes a, LexicalAccentTypes b) => a._mask == b._mask;

    public static bool operator !=(LexicalAccentTypes a, LexicalAccentTypes b) => a._mask != b._mask;

    private static uint AddToMask(uint mask, byte lexAccent)
    {
        if (lexAccent > MaxValue)
        {
            Console.Error.WriteLine($"WARNING: Lexical accent out of range: {lexAccent}");
            return mask;
        }
        return mask | (1u << lexAccent);
    }

    /// <summary>Enumerates the accent types in increasing order.</summary>
    public struct Enumerator
    {
        private uint _next;
        private byte _current;

        internal Enumerator(uint mask)
        {
            _next = mask;
            _current = 0;
        }

        public readonly byte Current => _current;

        public bool MoveNext()
        {
            if (_next == 0) return false;
            _current = (byte)BitOperations.TrailingZeroCount(_next);
            _next &= _next - 1;
            return true;
        }
    }
}

/// <summary>
/// The data of a basic Japanese sub-node (C++ <c>BaseJapaneseSubNode</c>'s
/// interface): a pron, an optional spelling and lexical accent types.
/// </summary>
public interface IJapaneseSubNode
{
    /// <summary>The pronunciation (UTF-8).</summary>
    ReadOnlyMemory<byte> Pron { get; set; }

    /// <summary>The spelling (UTF-8), empty if unset.</summary>
    ReadOnlyMemory<byte> Spelling { get; set; }

    /// <summary>Default accent type (from the lexicon or verbalization output).</summary>
    LexicalAccentTypes LexAccentType { get; set; }
}

/// <summary>
/// A sub-node with accents (the methods C++ requires from concrete sub-node
/// classes for compatibility with accent markup).
///
/// Two implementations of the accent data are available:
/// 1. <see cref="JapaneseSubNodeInlineOracleAccentData"/>: stores only the
///    oracle accent, inline.
/// 2. <see cref="JapaneseSubNodeAccentLabelData"/>: stores oracle and
///    predicted accent in a separate object.
/// </summary>
public interface IJapaneseSubNodeWithAccent : IJapaneseSubNode
{
    /// <summary>The oracle accent (usually set via markup).</summary>
    JapaneseAccentLabel? OracleAccent { get; }

    /// <summary>Predicted accent, if available.</summary>
    JapaneseAccentLabel? PredictedAccent { get; }

    /// <summary>
    /// Model-predicted accent (incorporating valid oracle constraints), or
    /// <see cref="OracleAccent"/> if the model does not predict accents.
    /// </summary>
    JapaneseAccentLabel? Accent { get; }

    void SetOracleAccent(bool beginGroup, byte type);
}

/// <summary>A basic Japanese node stores a pron and lexical accent types.</summary>
public struct BaseJapaneseSubNode : IJapaneseSubNode
{
    private ReadOnlyMemory<byte> _pron;
    private ReadOnlyMemory<byte> _spelling;
    private LexicalAccentTypes _lexAccentType;

    public BaseJapaneseSubNode(ReadOnlyMemory<byte> pron)
    {
        Pron = pron;
    }

    public BaseJapaneseSubNode(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling)
    {
        Pron = pron;
        Spelling = spelling;
    }

    public BaseJapaneseSubNode(ReadOnlyMemory<byte> pron, ReadOnlySpan<byte> lexAccents)
    {
        Pron = pron;
        SetLexAccentType(lexAccents);
    }

    public BaseJapaneseSubNode(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling, ReadOnlySpan<byte> lexAccents)
    {
        Pron = pron;
        Spelling = spelling;
        SetLexAccentType(lexAccents);
    }

    public ReadOnlyMemory<byte> Pron
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => _pron;
        set
        {
            Debug.Assert(value.Length <= ushort.MaxValue);
            _pron = value;
        }
    }

    public ReadOnlyMemory<byte> Spelling
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => _spelling;
        set
        {
            Debug.Assert(value.Length <= ushort.MaxValue);
            _spelling = value;
        }
    }

    public LexicalAccentTypes LexAccentType
    {
        readonly get => _lexAccentType;
        set => _lexAccentType = value;
    }

    public void SetLexAccentType(ReadOnlySpan<byte> lexAccentType) => _lexAccentType = new LexicalAccentTypes(lexAccentType);

    public void SetLexAccentType(ReadOnlySpan<uint> lexAccentType) => _lexAccentType = new LexicalAccentTypes(lexAccentType);

    public void CopyLexAccentTypeFrom(in BaseJapaneseSubNode other) => _lexAccentType = other._lexAccentType;

    public override readonly string ToString()
    {
        var result = new StringBuilder();
        BaseJapaneseNodes.PrintPron(result, this);
        return result.ToString();
    }
}

/// <summary>Node attributes (C++: the unnamed enum in <c>BaseJapaneseNode</c>).</summary>
[Flags]
public enum JapaneseNodeAttribute : ushort
{
    None = 0,

    // Node that does not come from the lexicon.
    UnkNode = 1,

    // Node which should be removed from the search graph.
    InvalidNode = 1 << 1,

    // Compound node which are not correctly handled by partial decoding.
    CompoundNode = 1 << 2,

    // Has a special bonus score in training.
    MarginBonusNode = 1 << 3,

    // Partially annotated node.
    //
    // When multiple oracle paths exist during training,
    // all nodes on this path are marked as PartialNode.
    // LiteralNodes are always also marked as PartialNode.
    //
    // We do not populate gradient from such nodes during training.
    PartialNode = 1 << 4,

    // Node that derived from a LITERAL token.
    //
    // These nodes are used in training and indicate unannotated input.
    // All LiteralNodes are also marked as PartialNode.
    // We do not populate gradient from such nodes during training.
    LiteralNode = 1 << 5,

    // A node derived from a passthrough token.
    //
    // For a passthrough token, we insert a single passthrough node,
    // and remove all other nodes contained in this node's span
    //
    // All passthrough nodes are also marked as PartialNode and LiteralNode.
    // Passthrough nodes are never marked as AnnotationInserted.
    //
    // We do not populate gradient from this node during training.
    PassthroughNode = 1 << 13,

    // Node derived from a "sil" token.
    AnySilNode = 1 << 6,

    // Nodes that participate in counter suffix sandhi.
    // Only nodes that are inserted by sandhi have this attribute (or nodes that
    // match the would-be inserted nodes).
    CounterSandhiNum = 1 << 7,
    CounterSandhiSuf = 1 << 8,

    // Generated prons
    Aswd = 1 << 10,  // Read as word (ASWD = as word)
    Lseq = 1 << 11,  // Read letter-by-letter (LSEQ = letter sequence)

    // Node derived from an AnnotatedSentence token (as opposed to matched).
    // Note that LiteralNodes do not have this attribute.
    AnnotationInserted = 1 << 9,

    // Node that matched a non-* pron constraint or a semiotic type constraint.
    AnnotationMatch = 1 << 12,

    // Node that was partially aligned in `japanese_annotation_populator.
    // This is intended to ease debugging of alignment failures.
    PartiallyAlignedNode = 1 << 14,
}

/// <summary>
/// The sub-node-independent part of <see cref="BaseJapaneseNode{TSubNode}"/>,
/// for generic code that only has the node type (e.g. delegates over
/// <c>TNode</c> where <c>TSubNode</c> cannot be inferred). Prefer the fields of
/// <see cref="BaseJapaneseNode{TSubNode}"/> on hot paths.
/// </summary>
public interface IJapaneseNode
{
    JapaneseNodeAttribute Attribute { get; }

    byte TagsMask { get; }

    JapaneseSemioticType SemioticType { get; }

    bool HasAttribute(JapaneseNodeAttribute attr);

    bool HasSemioticType { get; }

    int SubNodeCount { get; }

    ReadOnlyMemory<byte> SubNodePron(int index);
}

/// <summary>
/// A Japanese lattice node (C++ <c>BaseJapaneseNode&lt;SubNodeT, Base&gt;</c>).
/// See the design notes at the top of this file.
/// </summary>
public class BaseJapaneseNode<TSubNode> : TextLatticeViterbiDecoderNodeData, IJapaneseNode
    where TSubNode : struct, IJapaneseSubNode
{
    // Currently, most nodes have exactly 1 subnode.
    // Only semiotic classes, such as numbers, have multiple subnodes.
    public readonly SubNodeList<TSubNode> SubNodes = new();

    public JapaneseNodeAttribute Attribute;

    // C++ `JapaneseDictionaryTagMaskType`.
    public byte TagsMask;

    public JapaneseSemioticType SemioticType = JapaneseSemioticType.NONE;

    public BaseJapaneseNode()
    {
    }

    // Test-only.
    public BaseJapaneseNode(ReadOnlyMemory<byte> surface, int begin = 0, int end = 0)
        : base(surface, begin, end)
    {
    }

    // Test-only.
    public BaseJapaneseNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin, int end)
        : base(surface, surfaceUtf8Offset, begin, end)
    {
    }

    JapaneseNodeAttribute IJapaneseNode.Attribute => Attribute;

    byte IJapaneseNode.TagsMask => TagsMask;

    JapaneseSemioticType IJapaneseNode.SemioticType => SemioticType;

    int IJapaneseNode.SubNodeCount => SubNodes.Count;

    ReadOnlyMemory<byte> IJapaneseNode.SubNodePron(int index) => SubNodes[index].Pron;

    public void SetPron(ReadOnlyMemory<byte> pron, params ReadOnlySpan<byte> lexAccentType)
    {
        SubNodes.Clear();
        ref TSubNode subnode = ref SubNodes.Add();
        subnode.Pron = pron;
        subnode.LexAccentType = new LexicalAccentTypes(lexAccentType);
    }

    public void SetPron(string pron, params ReadOnlySpan<byte> lexAccentType) =>
        SetPron(Encoding.UTF8.GetBytes(pron), lexAccentType);

    public void SetProns(params ReadOnlySpan<ReadOnlyMemory<byte>> prons)
    {
        SubNodes.Clear();
        SubNodes.Reserve(prons.Length);
        foreach (ReadOnlyMemory<byte> pron in prons) SubNodes.Add().Pron = pron;
    }

    public void SetProns(params ReadOnlySpan<string> prons)
    {
        SubNodes.Clear();
        SubNodes.Reserve(prons.Length);
        foreach (string pron in prons) SubNodes.Add().Pron = Encoding.UTF8.GetBytes(pron);
    }

    public void AddPron(ReadOnlyMemory<byte> pron, ReadOnlyMemory<byte> spelling,
                        params ReadOnlySpan<byte> lexAccentType)
    {
        ref TSubNode subnode = ref SubNodes.Add();
        subnode.Pron = pron;
        subnode.Spelling = spelling;
        subnode.LexAccentType = new LexicalAccentTypes(lexAccentType);
    }

    public void AddPron(ReadOnlyMemory<byte> pron, params ReadOnlySpan<byte> lexAccentType) =>
        AddPron(pron, ReadOnlyMemory<byte>.Empty, lexAccentType);

    public void AddPron(string pron, string spelling, params ReadOnlySpan<byte> lexAccentType) =>
        AddPron(Encoding.UTF8.GetBytes(pron), Encoding.UTF8.GetBytes(spelling), lexAccentType);

    public void AddPron(string pron, params ReadOnlySpan<byte> lexAccentType) =>
        AddPron(Encoding.UTF8.GetBytes(pron), ReadOnlyMemory<byte>.Empty, lexAccentType);

    // Concatenation of all prons in the subnodes.
    public byte[] ConcatPron()
    {
        var result = new byte[PronsSize()];
        int offset = 0;
        foreach (ref TSubNode n in SubNodes)
        {
            ReadOnlySpan<byte> pron = n.Pron.Span;
            pron.CopyTo(result.AsSpan(offset));
            offset += pron.Length;
        }
        return result;
    }

    // Byte size of the concated of all prons in the subnodes.
    public int PronsSize()
    {
        int result = 0;
        foreach (ref TSubNode n in SubNodes) result += n.Pron.Length;
        return result;
    }

    // Whether the concatenation of all prons in the subnodes is equal to the
    // given pron.
    public bool PronsEq(ReadOnlySpan<byte> pron)
    {
        foreach (ref TSubNode n in SubNodes)
        {
            ReadOnlySpan<byte> p = n.Pron.Span;
            if (!pron.StartsWith(p)) return false;
            pron = pron[p.Length..];
        }
        return pron.IsEmpty;
    }

    public bool IsAnnotationMismatch => HasAttribute(JapaneseNodeAttribute.InvalidNode);

    public bool IsAnnotationInserted => HasAttribute(JapaneseNodeAttribute.AnnotationInserted);

    public override void Clear()
    {
        base.Clear();
        SubNodes.Clear();
        Attribute = 0;
        TagsMask = 0;
        SemioticType = JapaneseSemioticType.NONE;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool HasAttribute(JapaneseNodeAttribute attr) => (Attribute & attr) != 0;

    public void AddAttribute(JapaneseNodeAttribute attr) => Attribute |= attr;

    public void RemoveAttribute(JapaneseNodeAttribute attr) => Attribute &= ~attr;

    public void ClearAttribute() => Attribute = 0;

    public bool HasTag(JapaneseDictionaryTag tag) => (TagsMask & (byte)tag) != 0;

    public bool HasAnyTag(byte tag) => (TagsMask & tag) != 0;

    public void AddTag(JapaneseDictionaryTag tag) => TagsMask |= (byte)tag;

    public void SetTags(byte mask) => TagsMask = mask;

    public bool HasSemioticType => SemioticType != JapaneseSemioticType.NONE;

    public string SemioticTypeString => JapaneseSemioticTypes.JapaneseSemioticTypeString(SemioticType);

    public override void DebugAttributes(StringBuilder output)
    {
        if (HasAttribute(JapaneseNodeAttribute.UnkNode)) output.Append(" UNK");
        if (HasAttribute(JapaneseNodeAttribute.InvalidNode)) output.Append(" INVALID");
        if (HasAttribute(JapaneseNodeAttribute.CompoundNode)) output.Append(" COMPOUND");
        if (HasAttribute(JapaneseNodeAttribute.MarginBonusNode)) output.Append(" MARGIN_BONUS");
        if (HasAttribute(JapaneseNodeAttribute.PassthroughNode)) output.Append(" PASSTHROUGH");
        if (HasAttribute(JapaneseNodeAttribute.PartialNode)) output.Append(" PARTIAL");
        if (HasAttribute(JapaneseNodeAttribute.LiteralNode)) output.Append(" LITERAL");
        if (HasAttribute(JapaneseNodeAttribute.AnySilNode)) output.Append(" ANY_SIL");
        if (HasAttribute(JapaneseNodeAttribute.CounterSandhiSuf)) output.Append(" COUNTER_SANDHI_SUF");
        if (HasAttribute(JapaneseNodeAttribute.CounterSandhiNum)) output.Append(" COUNTER_SANDHI_NUM");
        if (HasAttribute(JapaneseNodeAttribute.Aswd)) output.Append(" ASWD");
        if (HasAttribute(JapaneseNodeAttribute.Lseq)) output.Append(" LSEQ");
        if (HasAttribute(JapaneseNodeAttribute.AnnotationInserted)) output.Append(" ANNOTATION_INSERTED");
        if (HasAttribute(JapaneseNodeAttribute.AnnotationMatch)) output.Append(" ANNOTATION_MATCH");
        if (HasAttribute(JapaneseNodeAttribute.PartiallyAlignedNode))
        {
            output.Append(" PARTIALLY_ALIGNED");
        }
        if (SemioticType != JapaneseSemioticType.NONE)
        {
            output.Append(' ').Append(JapaneseSemioticTypes.JapaneseSemioticTypeString(SemioticType));
        }
    }

    public void DebugSurfaceAndPron(StringBuilder output)
    {
        output.Append(Encoding.UTF8.GetString(Surface.Span)).Append(' ');
        bool first = true;
        foreach (ref TSubNode subnode in SubNodes)
        {
            if (!first) output.Append(' ');
            first = false;
            BaseJapaneseNodes.PrintPron(output, subnode);
        }
    }

    public override string DebugString()
    {
        var result = new StringBuilder();
        DebugSurfaceAndPron(result);
        result.Append(' ').Append(Begin).Append(' ').Append(End);
        DebugAttributes(result);
        return result.ToString();
    }

    public override string ToString() => DebugString();
}

/// <summary>Free functions of base_japanese_node.h.</summary>
public static class BaseJapaneseNodes
{
    /// <summary>C++ <c>absl::string_view::npos</c> as returned by <see cref="FindProns"/>.</summary>
    public const int NPos = -1;

    // The spelling of the subnode, or the node surface for single-subnode
    // nodes, or the (non-special) pron. Empty otherwise.
    public static ReadOnlyMemory<byte> GetJapaneseSubNodeSpellingOrPron<TSubNode>(
        BaseJapaneseNode<TSubNode> node, in TSubNode subnode)
        where TSubNode : struct, IJapaneseSubNode
    {
        if (!subnode.Spelling.IsEmpty) return subnode.Spelling;
        if (node.SubNodes.Count == 1) return node.Surface;
        if (!SpecialProns.IsSpecialPron(subnode.Pron.Span)) return subnode.Pron;
        return ReadOnlyMemory<byte>.Empty;
    }

    // Appends "<pron>[_<lex accents joined by ,>]" (also C++ `operator<<`).
    public static void PrintPron<TSubNode>(StringBuilder output, in TSubNode subnode)
        where TSubNode : struct, IJapaneseSubNode
    {
        output.Append(Encoding.UTF8.GetString(subnode.Pron.Span));
        LexicalAccentTypes lexAccentType = subnode.LexAccentType;
        if (!lexAccentType.IsEmpty)
        {
            output.Append('_');
            bool first = true;
            foreach (byte accent in lexAccentType)
            {
                if (!first) output.Append(',');
                first = false;
                output.Append((int)accent);
            }
        }
    }

    // Finds the concatenation of all node's prons in the given `haystack` string.
    // Returns the byte offset in `haystack`, or `NPos` (-1) if not found.
    public static int FindProns<TSubNode>(ReadOnlySpan<byte> haystack, BaseJapaneseNode<TSubNode> needleNode,
                                          int pos = 0)
        where TSubNode : struct, IJapaneseSubNode
    {
        SubNodeList<TSubNode> subnodes = needleNode.SubNodes;
        if (subnodes.IsEmpty || haystack.IsEmpty) return NPos;
        haystack = haystack[pos..];
        int needleLen = needleNode.PronsSize();
        while (true)
        {
            ReadOnlySpan<byte> first = subnodes[0].Pron.Span;
            int begin = haystack.IndexOf(first);
            if (begin < 0 || haystack.Length - begin < needleLen)
            {
                return NPos;
            }
            int consumed = begin + first.Length;
            haystack = haystack[consumed..];
            bool restMatched = true;
            for (int i = 1; i < subnodes.Count; ++i)
            {
                ReadOnlySpan<byte> pron = subnodes[i].Pron.Span;
                consumed += pron.Length;
                if (haystack.StartsWith(pron))
                {
                    haystack = haystack[pron.Length..];
                }
                else
                {
                    haystack = haystack[pron.Length..];
                    restMatched = false;
                    break;
                }
            }
            if (restMatched)
            {
                return pos + begin;
            }
            pos += consumed;
        }
    }
}

/// <summary>Oracle accent stored inline.</summary>
public struct JapaneseSubNodeInlineOracleAccentData
{
    public byte EncodedOracleAccent;

    public readonly JapaneseAccentLabel? OracleAccent => JapaneseAccentLabels.DecodeOptionalAccentLabel(EncodedOracleAccent);

    public readonly JapaneseAccentLabel? PredictedAccent => null;

    public readonly JapaneseAccentLabel? Accent => OracleAccent;

    public void SetOracleAccent(bool beginGroup, byte type) =>
        EncodedOracleAccent = (byte)(1 + JapaneseAccentLabels.EncodeAccentLabel(beginGroup, type));
}
