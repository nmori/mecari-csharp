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

// C# port of mecari/semiotic/japanese_semiotic_populator.h.
//
// C++ `SemioticLatticePopulator<LatticeT>` becomes
// `SemioticLatticePopulator<TNode, TSubNode>` over a
// `BaseJapaneseLattice<TNode, TSubNode>` (both type arguments are inferred when
// a concrete lattice is passed to `Create`).

using System.Runtime.InteropServices;

namespace Mecari.Semiotic;

// Most semiotic populators do not need to know about the particular Lattice
// type. They can use this interface to avoid generifying over the Lattice type.
public abstract class SemioticPopulator
{
    protected SemioticPopulator(PronType pronType)
    {
        PronType = pronType;
    }

    public abstract void AddOrUpdate(JapaneseSemioticType type, Span span, ReadOnlySpan<PronAndLexAccent> parts);

    public void AddOrUpdate(JapaneseSemioticType type, Span span, List<PronAndLexAccent> parts) =>
        AddOrUpdate(type, span, CollectionsMarshal.AsSpan(parts));

    public abstract Text Text { get; }

    public abstract JapaneseTextAnalysis TextAnalysis { get; }

    public PronType PronType { get; }
}

public static class SemioticLatticePopulator
{
    /// <summary>Creates a populator for <paramref name="lattice"/> (infers the node types).</summary>
    public static SemioticLatticePopulator<TNode, TSubNode> Create<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, PronType pronType)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode => new(lattice, pronType);
}

public sealed class SemioticLatticePopulator<TNode, TSubNode> : SemioticPopulator
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    private static readonly byte[] StarPron = "*"u8.ToArray();

    private readonly BaseJapaneseLattice<TNode, TSubNode> _lattice;

    // C++ `absl::flat_hash_set<std::pair<int, int>>`; a HashSet without removals
    // enumerates in insertion order.
    private readonly HashSet<(int Begin, int End)> _semioticSpans = [];

    public SemioticLatticePopulator(BaseJapaneseLattice<TNode, TSubNode> lattice, PronType pronType)
        : base(pronType)
    {
        _lattice = lattice;
    }

    public override void AddOrUpdate(JapaneseSemioticType type, Span span, ReadOnlySpan<PronAndLexAccent> parts)
    {
        bool found = false;
        foreach (TNode n in _lattice.BeginNodes((int)span.BeginWs))
        {
            if (n.End == span.End && PronsEqIgnoreSegmentation(n, parts) && !n.HasSemioticType)
            {
                n.SubNodes.Clear();
                SetSemiotic(n, type, parts);
                found = true;
                // There may be multiple nodes with the same pron and surface (e.g. in
                // Mecab/Mozc compatibility mode), so we continue instead of breaking.
            }
        }
        if (!found)
        {
            TNode node = _lattice.Insert(span);
            SetSemiotic(node, type, parts);
            node.AddAttribute(JapaneseNodeAttribute.UnkNode);
        }
    }

    private void SetSemiotic(TNode node, JapaneseSemioticType type, ReadOnlySpan<PronAndLexAccent> parts)
    {
        node.SemioticType = type;
        node.SubNodes.Reserve(parts.Length);
        foreach (ref readonly PronAndLexAccent part in parts)
        {
            if (part.HasAccent)
            {
                node.AddPron(part.Pron, part.Spelling, part.Accent);
            }
            else
            {
                node.AddPron(part.Pron, part.Spelling);
            }
        }
        _semioticSpans.Add((node.Begin, node.End));
    }

    public override Text Text => _lattice.Text;

    public void MarkForDeletion(TNode node) => node.SetPron(StarPron);

    public void Finish()
    {
        var starNodes = new HashSet<TNode>(ReferenceEqualityComparer.Instance);
        foreach ((int begin, int end) in _semioticSpans)
        {
            FindStarNodes(_lattice, begin, end, starNodes);
        }
        _lattice.DeleteNodes(starNodes);
        foreach ((int begin, int end) in _semioticSpans)
        {
            DeleteIncompleteNodes(begin, end, _lattice);
        }
    }

    public override JapaneseTextAnalysis TextAnalysis => _lattice.TextAnalysis;

    /// <summary>C++ <c>mutable_lattice()</c>.</summary>
    public BaseJapaneseLattice<TNode, TSubNode> MutableLattice => _lattice;

    // Finds all star nodes contained within [begin, end).
    private static void FindStarNodes(BaseJapaneseLattice<TNode, TSubNode> lattice, int begin, int end,
                                      HashSet<TNode> starNodes)
    {
        foreach (TNode node in lattice.EachBeginNodeIn(begin, end))
        {
            if (node.End <= end && node.SubNodes.Count == 1 &&
                node.SubNodes[0].Pron.Span.SequenceEqual("*"u8))
            {
                starNodes.Add(node);
            }
        }
    }

    // Delete all nodes in the span that do not have an adjacent node.
    private static void DeleteIncompleteNodes(int begin, int end, BaseJapaneseLattice<TNode, TSubNode> lattice)
    {
        var toDelete = new List<TNode>();
        void DeleteIncomplete(int beginPos)
        {
            foreach (TNode node in lattice.BeginNodes(beginPos))
            {
                if (!(node.Begin == begin && node.End == end) && node.End <= end &&
                    (!lattice.HasPrevNode(node) || !lattice.HasNextNode(node)))
                {
                    toDelete.Add(node);
                }
            }
            if (toDelete.Count != 0)
            {
                lattice.DeleteNodes(toDelete);
                toDelete.Clear();
            }
        }
        for (int i = begin; i < end; ++i) DeleteIncomplete(i);
        for (int i = end - 1; i >= begin; --i) DeleteIncomplete(i);
    }

    private static bool PronsEqIgnoreSegmentation(TNode node, ReadOnlySpan<PronAndLexAccent> parts)
    {
        int partsLen = 0;
        foreach (ref readonly PronAndLexAccent part in parts) partsLen += part.Pron.Length;
        if (partsLen != node.PronsSize()) return false;
        if (node.SubNodes.Count == 0 && parts.IsEmpty) return true;
        // (C++ indexes out of bounds when exactly one of them is empty.)
        if (node.SubNodes.Count == 0 || parts.IsEmpty) return false;

        int lastSubnode = node.SubNodes.Count - 1;
        int lastPart = parts.Length - 1;
        ReadOnlySpan<byte> subnodePron = node.SubNodes[0].Pron.Span;
        ReadOnlySpan<byte> partPron = parts[0].Pron.Span;
        int curSubnode = 0;
        int curPart = 0;
        while (true)
        {
            if (subnodePron.Length == partPron.Length)
            {
                if (!subnodePron.SequenceEqual(partPron)) return false;
                if (curPart == lastPart || curSubnode == lastSubnode)
                {
                    return curPart == lastPart && curSubnode == lastSubnode;
                }
                partPron = parts[++curPart].Pron.Span;
                subnodePron = node.SubNodes[++curSubnode].Pron.Span;
            }
            else if (subnodePron.Length > partPron.Length)
            {
                if (!subnodePron.StartsWith(partPron)) return false;
                subnodePron = subnodePron[partPron.Length..];
                if (curPart == lastPart) return false;
                partPron = parts[++curPart].Pron.Span;
            }
            else
            {
                if (!partPron.StartsWith(subnodePron)) return false;
                partPron = partPron[subnodePron.Length..];
                if (curSubnode == lastSubnode) return false;
                subnodePron = node.SubNodes[++curSubnode].Pron.Span;
            }
        }
    }
}
