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

// C# port of mecari/counter_suffix/japanese_apply_number_suffix.h.
//
// C++ `apply_number_suffix_internal` is `JapaneseApplyNumberSuffix.Internal`.
// The C++ `StringAllocator` over the lattice's `MAllocatorOf<char>` allocates
// from the lattice allocator (`lattice.MutableAllocator().AllocateString`).

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Collections;
using Mecari.Semiotic;
using Subako.Nlp.Mallocator;
using Subako.Nlp.Unicode;
using static Mecari.Semiotic.JapaneseNumberFactorization;
using static Mecari.Semiotic.JapaneseNumberVerbalization;

namespace Mecari.CounterSuffix;

public static class JapaneseApplyNumberSuffix
{
    // Applies number and counter suffix sandhi to all numeric nodes starting at
    // `num_begin`, using the rules from
    // mecari/counter_suffix.
    //
    // Number suffixes are a bit tricky as we turn a fully connected boundary
    // to a fully restricted one by cloning the nodes, setting `prev_constraint` on
    // all of them, and removing now unreachable nodes.
    //
    // An alternative would be to keep a vector of prev constraints for every node
    // instead.
    //
    // Throws StatusException on errors.
    public static void ApplyNumberSuffix<TNode, TSubNode>(SuffixWordVerbalizer verbalizer, PronType pronType,
                                                          BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                          List<string>? diagnostics = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        var stringAllocator = new Internal.StringAllocator(lattice.MutableAllocator());
        var sandhiResults = new Internal.SandhiResults<TNode>();
        int len = lattice.Size;
        for (int boundary = 1; boundary < len; ++boundary)
        {
            Internal.FindAllSandhiAtBoundary(verbalizer, pronType, lattice, boundary, stringAllocator,
                                             sandhiResults, diagnostics);
            if (!sandhiResults.IsEmpty)
            {
                Internal.ApplySandhiAtBoundary(lattice, boundary, sandhiResults, stringAllocator);
            }
        }
    }

    public static class Internal
    {
        public struct SandhiInfo<TNode>
            where TNode : class
        {
            public TNode? ExistingLnode;
            public TNode? ExistingRnode;
            public ReadOnlyMemory<byte> NumPron;
            public ReadOnlyMemory<byte> SufPron;
        }

        public sealed class SandhiResults<TNode>
            where TNode : class
        {
            public Dictionary<TNode, List<(TNode RNode, SandhiInfo<TNode> Info)>> LR { get; } =
                new(ReferenceEqualityComparer.Instance);

            public Dictionary<TNode, HashSet<TNode>> RL { get; } = new(ReferenceEqualityComparer.Instance);

            // The keys of `LR` in the insertion order.
            public List<TNode> NumNodes { get; } = [];

            public bool IsEmpty => NumNodes.Count == 0;

            public void Clear()
            {
                LR.Clear();
                RL.Clear();
                NumNodes.Clear();
            }

            internal void AddRL(TNode rnode, TNode lnode)
            {
                if (!RL.TryGetValue(rnode, out HashSet<TNode>? set))
                {
                    set = new HashSet<TNode>(ReferenceEqualityComparer.Instance);
                    RL[rnode] = set;
                }
                set.Add(lnode);
            }
        }

        public sealed class StringAllocator
        {
            private readonly Dictionary<byte[], ReadOnlyMemory<byte>> _allocated = new(ByteArrayComparer.Instance);
            private readonly MAllocator _allocator;

            public StringAllocator(MAllocator allocator)
            {
                _allocator = allocator;
            }

            public ReadOnlyMemory<byte> GetOrAdd(byte[] str)
            {
                if (!_allocated.TryGetValue(str, out ReadOnlyMemory<byte> result))
                {
                    result = _allocator.AllocateString(str);
                    _allocated.Add(str, result);
                }
                return result;
            }
        }

        private static bool Eq(in ReadOnlyMemory<byte> a, ReadOnlySpan<byte> b) => a.Span.SequenceEqual(b);

        public static bool IsKanjiNumberNode<TSubNode>(BaseJapaneseNode<TSubNode> node, PronType pronType)
            where TSubNode : struct, IJapaneseSubNode
        {
            if (node.Surface.IsEmpty || node.SubNodes.Count != 1) return false;
            ReadOnlySpan<byte> surface = node.Surface.Span;
            ReadOnlySpan<byte> pron = node.SubNodes[0].Pron.Span;
            if (((surface.SequenceEqual("十"u8) && (pron.SequenceEqual("じゅー"u8) || pron.SequenceEqual("じゅっ"u8))) ||
                 (surface.SequenceEqual("百"u8) &&
                  (pron.SequenceEqual("ひゃく"u8) || pron.SequenceEqual("びゃく"u8) || pron.SequenceEqual("ぴゃく"u8) ||
                   pron.SequenceEqual("ひゃっ"u8) || pron.SequenceEqual("びゃっ"u8) ||
                   pron.SequenceEqual("ぴゃっ"u8)))) ||
                (surface.SequenceEqual("千"u8) && (pron.SequenceEqual("せん"u8) || pron.SequenceEqual("ぜん"u8))) ||
                (surface.SequenceEqual("万"u8) && (pron.SequenceEqual("まん"u8) || pron.SequenceEqual("まん"u8))))
            {
                return true;
            }
            int cp = Utf8Decode.UnsafeConsumeFirstUtf8CodePoint(ref surface);
            if (!surface.IsEmpty) return false;
            int digit = ToDigitArabicOrKanji(cp);
            if (digit == -1) return false;
            if (digit == 0) return pron.SequenceEqual("ぜろ"u8);
            return GetNativeDigitPron(digit, pronType).Pron.Span.SequenceEqual(pron);
        }

        public static bool IsNumberNodeForSandhi<TSubNode>(BaseJapaneseNode<TSubNode> node, PronType pronType)
            where TSubNode : struct, IJapaneseSubNode =>
            node.SemioticType == JapaneseSemioticType.INTEGER ||
            node.SemioticType == JapaneseSemioticType.FRACTION ||
            node.SemioticType == JapaneseSemioticType.DECIMAL ||
            (node.Surface.Span.SequenceEqual("何"u8) && node.SubNodes.Count == 1 &&
             (Eq(node.SubNodes[0].Pron, "なに"u8) || Eq(node.SubNodes[0].Pron, "なん"u8))) ||
            node.Surface.Span.IndexOf("数"u8) >= 0 ||
            node.Surface.Span.IndexOf("いく"u8) >= 0 ||
            // In Tenji mode, we do not parse Kanji numbers (e.g. 三) as semiotics,
            // but we still want to apply sandhi to them.
            (pronType == PronType.Tenji && IsKanjiNumberNode(node, pronType));

        public static bool IsSuffixNodeForSandhi<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                                  TNode node, SuffixWordVerbalizer verbalizer)
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNode =>
            node.SemioticType == JapaneseSemioticType.NONE &&
            node.SubNodes.Count == 1 && lattice.IsFullyConnectedLeft(node) &&
            verbalizer.IsCounterSuffix(node.Surface.Span, node.SubNodes[0].Pron.Span);

        public static TNode? FindExistingSandhiNode<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                                     TNode target, ReadOnlySpan<byte> lastPron)
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNode
        {
            // Try to find a node that already has the desired pron.
            foreach (TNode node in lattice.BeginNodes(target.Begin))
            {
                if (node.End == target.End && lattice.IsFullyConnectedLeft(node) &&
                    node.SubNodes.Count != 0 && node.SubNodes.Last.Pron.Span.SequenceEqual(lastPron) &&
                    node.SubNodes.Count == target.SubNodes.Count)
                {
                    bool pronMatches = true;
                    for (int i = 0; i < target.SubNodes.Count - 1; ++i)
                    {
                        if (!target.SubNodes[i].Pron.Span.SequenceEqual(node.SubNodes[i].Pron.Span))
                        {
                            pronMatches = false;
                            break;
                        }
                    }
                    if (pronMatches) return node;
                }
            }
            return null;
        }

        public static int GetNumDecimalFractionDigits<TSubNode>(Text text, BaseJapaneseNode<TSubNode> numNode,
                                                                PronType pronType)
            where TSubNode : struct, IJapaneseSubNode
        {
            if (numNode.SemioticType != JapaneseSemioticType.DECIMAL) return 0;

            int surfaceEnd = numNode.End;

            // The subsequent character can sometimes affect the pronunciation.
            // For example, "10・2" is only parsed as decimal if followed by "%".
            if (numNode.End < text.Size) ++surfaceEnd;

            List<NumericSpan> spans = JapaneseNumericSpans.FindNumericSpans(
                text.Slice(numNode.Begin, surfaceEnd), allowKanjiNumbers: pronType != PronType.Tenji);
            foreach (NumericSpan span in spans)
            {
                if (span.IsDecimalFrac && span.Span.End <= numNode.End - numNode.Begin)
                {
                    return span.Digits.Count;
                }
            }
            throw Status.InvalidArgument(
                $"Failed to analyze as decimal: [{Encoding.UTF8.GetString(numNode.Surface.Span)}] in {text}");
        }

        public static void FindAllSandhiAtBoundary<TNode, TSubNode>(
            SuffixWordVerbalizer verbalizer, PronType pronType, BaseJapaneseLattice<TNode, TSubNode> lattice,
            int boundary, StringAllocator stringAllocator, SandhiResults<TNode> result, List<string>? diagnostics)
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNode
        {
            result.Clear();
            foreach (TNode numNode in lattice.EndNodes(boundary))
            {
                if (!IsNumberNodeForSandhi(numNode, pronType)) continue;
                foreach (TNode sufNode in lattice.BeginNodes(boundary))
                {
                    if (!IsSuffixNodeForSandhi(lattice, sufNode, verbalizer)) continue;
                    StringBuilder? diagnosticsStr = diagnostics != null ? new StringBuilder() : null;
                    int numDecimalFractionDigits = GetNumDecimalFractionDigits(lattice.Text, numNode, pronType);
                    bool found = verbalizer.Verbalize(
                        numNode.Surface.Span, sufNode.Surface.Span, numNode.SubNodes.Last.Pron.Span,
                        sufNode.SubNodes.First.Pron.Span, numDecimalFractionDigits,
                        codePointBefore: numNode.Begin == 0
                            ? ReadOnlySpan<byte>.Empty
                            : lattice.Utf8CodePoint(numNode.Begin - 1).Span,
                        out byte[] lastNumWordOut, out byte[] counterSuffixOut, diagnosticsStr);
                    if (diagnostics != null && diagnosticsStr!.Length != 0)
                    {
                        diagnostics.Add($"{numNode.DebugString()}\n{sufNode.DebugString()}\n{diagnosticsStr}");
                    }
                    if (!found) continue;

                    var sandhi = new SandhiInfo<TNode>();
                    if (!numNode.SubNodes.Last.Pron.Span.SequenceEqual(lastNumWordOut))
                    {
                        sandhi.ExistingLnode = FindExistingSandhiNode(lattice, numNode, lastNumWordOut);
                        if (sandhi.ExistingLnode != null)
                        {
                            sandhi.ExistingLnode.AddAttribute(JapaneseNodeAttribute.CounterSandhiNum);
                            // Do not set semiotic type yet to avoid interfering with
                            // other matches at this location.
                        }
                        sandhi.NumPron = stringAllocator.GetOrAdd(lastNumWordOut);
                    }
                    else
                    {
                        sandhi.ExistingLnode = numNode;
                        sandhi.NumPron = numNode.SubNodes.Last.Pron;
                    }
                    if (!sufNode.SubNodes.First.Pron.Span.SequenceEqual(counterSuffixOut))
                    {
                        sandhi.ExistingRnode = FindExistingSandhiNode(lattice, sufNode, counterSuffixOut);
                        sandhi.SufPron = stringAllocator.GetOrAdd(counterSuffixOut);
                        if (sandhi.ExistingRnode != null)
                        {
                            sandhi.ExistingRnode.AddAttribute(JapaneseNodeAttribute.CounterSandhiSuf);
                            sandhi.ExistingRnode.SemioticType = sufNode.SemioticType;
                            result.AddRL(sandhi.ExistingRnode, numNode);
                        }
                    }
                    else
                    {
                        sandhi.ExistingRnode = sufNode;
                        sandhi.SufPron = sufNode.SubNodes.Last.Pron;
                    }
                    if (!result.LR.TryGetValue(numNode, out List<(TNode, SandhiInfo<TNode>)>? lr))
                    {
                        lr = [];
                        result.LR[numNode] = lr;
                    }
                    lr.Add((sufNode, sandhi));
                    result.AddRL(sufNode, numNode);
                }
                if (result.LR.ContainsKey(numNode)) result.NumNodes.Add(numNode);
            }
        }

        // C++ `FullPron`: all but the last sub-node prons joined with " ", then
        // `last` appended (without a separator).
        public static string FullPron<TSubNode>(BaseJapaneseNode<TSubNode> node, ReadOnlySpan<byte> last)
            where TSubNode : struct, IJapaneseSubNode
        {
            var result = new StringBuilder();
            for (int i = 0; i < node.SubNodes.Count - 1; ++i)
            {
                if (i > 0) result.Append(' ');
                result.Append(Encoding.UTF8.GetString(node.SubNodes[i].Pron.Span));
            }
            result.Append(Encoding.UTF8.GetString(last));
            return result.ToString();
        }

        public static void ApplySandhiAtBoundary<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                                  int boundary, SandhiResults<TNode> sandhis,
                                                                  StringAllocator stringAllocator)
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNode
        {
            int lnodesOriginalSize = lattice.EndNodes(boundary).Length;
            int rnodesOriginalSize = lattice.BeginNodes(boundary).Length;

            // 1. Add all new left (num) prons.
            // 2. Add/update right nodes and their constraints.
            var insertedLnodes = new Dictionary<string, TNode>(StringComparer.Ordinal);
            var insertedRnodes = new Dictionary<string, TNode>(StringComparer.Ordinal);
            var insertedPronPairs = new HashSet<(string, string)>();
            foreach (TNode lnode in sandhis.NumNodes)
            {
                foreach ((TNode rnode, SandhiInfo<TNode> info) in sandhis.LR[lnode])
                {
                    if (lnode.HasSemioticType && info.ExistingLnode != null)
                        info.ExistingLnode.SemioticType = lnode.SemioticType;

                    // It is possible for different nodes to be modified to the same pron
                    // values, so we de-duplicate by the full pronunciation.
                    string fullLPron = FullPron(lnode, info.NumPron.Span);
                    string fullRPron = FullPron(rnode, info.SufPron.Span);
                    if (!insertedPronPairs.Add((fullLPron, fullRPron)))
                    {
                        continue;
                    }

                    TNode? lTarget = info.ExistingLnode;
                    if (lTarget == null && insertedLnodes.TryGetValue(fullLPron, out TNode? lFound))
                    {
                        lTarget = lFound;
                    }
                    if (lTarget == null)
                    {
                        lTarget = lattice.CloneNode(lnode);
                        lTarget.SubNodes.Last.Pron = info.NumPron;
                        insertedLnodes[fullLPron] = lTarget;
                    }
                    TNode? rTarget = info.ExistingRnode;
                    if (rTarget == null && insertedRnodes.TryGetValue(fullRPron, out TNode? rFound))
                    {
                        rTarget = rFound;
                    }
                    if (rTarget == null)
                    {
                        rTarget = lattice.CloneNode(rnode);
                        rTarget.SetPron(info.SufPron);
                        insertedRnodes[fullRPron] = rTarget;
                    }
                    lattice.AddConstraint(lTarget, rTarget);
                }
            }

            ReadOnlySpan<TNode> lnodes = lattice.EndNodes(boundary);
            ReadOnlySpan<TNode> rnodes = lattice.BeginNodes(boundary);
            for (int rnodeI = 0; rnodeI < rnodesOriginalSize; ++rnodeI)
            {
                TNode rnode = rnodes[rnodeI];
                // Allow every unmodified left node.
                for (int i = 0; i < lnodesOriginalSize; ++i)
                {
                    lattice.AddConstraint(lnodes[i], rnode);
                }
                lattice.OptimizePrevConstraints(rnode);
            }
            for (int i = lnodesOriginalSize; i < lnodes.Length; ++i)
                lnodes[i].AddAttribute(JapaneseNodeAttribute.CounterSandhiNum);
            for (int i = rnodesOriginalSize; i < rnodes.Length; ++i)
                rnodes[i].AddAttribute(JapaneseNodeAttribute.CounterSandhiSuf);
        }
    }
}
