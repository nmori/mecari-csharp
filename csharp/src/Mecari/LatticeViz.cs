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

// C# port of mecari/lattice_viz.h.
//
// The functions live in `JapaneseLatticeViz` (not `LatticeViz`, to avoid a
// clash with `Subako.Nlp.TextLattice.LatticeViz`). The C++ `if constexpr`
// detection of node members becomes type tests: `IMecabContextNode`
// (lid/score/rid), `IJapaneseNodeLinearScore` (float score, feature vector) and
// `BaseJapaneseLatticeMecari` (debug feature vectors).
// `LatticeToVizOptions<LatticeT>` is `Subako.Nlp.TextLattice.LatticeToVizOptions<TNode>`.

using System.Globalization;
using System.Text;
using Mecari.Internal;
using Mecari.MecabMozc;
using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;
using SubakoLatticeViz = Subako.Nlp.TextLattice.LatticeViz;

namespace Mecari;

public static class JapaneseLatticeViz
{
    private static readonly (string Class, string Style)[] DefaultNodeBoxStyles =
    [
        ("semiotic", "fill: #e8f5e9; stroke: #34a853;"),
        ("annotation-inserted", "fill: #ffebee; stroke: #ea4335;"),
        ("unk", "fill: #fffde7; stroke: #fbbc04;"),
    ];

    // C++ `lattice_viz_internal::DebugFeaturesAndScoresTooltip`.
    internal static string DebugFeaturesAndScoresTooltip(List<DebugFeature> dfvec)
    {
        var result = new StringBuilder();
        if (dfvec.Count == 0) return "";

        // Sort by score and skip unindexed features.
        var order = new List<int>(dfvec.Count);
        for (int i = 0; i < dfvec.Count; ++i)
        {
            if (dfvec[i].Index != IndexedFloatFeature.InvalidIndex)
            {
                order.Add(i);
            }
        }
        if (order.Count == 0) return "";
        int[] sorted = [.. order.OrderByDescending(i => dfvec[i].Score)];

        void AppendDebugFeature(DebugFeature df)
        {
            result.Append(((double)df.Score).ToString("F2", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(Encoding.UTF8.GetString(df.Key ?? [])).Append('\t')
                  .Append(AbslStrings.SixDigits(df.Value)).Append('\t')
                  .Append(unchecked((int)df.Index));
        }
        for (int i = 0; i < sorted.Length - 1; ++i)
        {
            AppendDebugFeature(dfvec[sorted[i]]);
            result.Append('\n');
        }
        AppendDebugFeature(dfvec[sorted[^1]]);
        return result.ToString();
    }

    // C++ `lattice_viz_internal::PrintSubNodePron`.
    internal static void PrintSubNodePron<TSubNode>(StringBuilder output, in TSubNode subnode)
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        BaseJapaneseNodes.PrintPron(output, subnode);
        JapaneseAccentLabel? accent = subnode.Accent;
        if (accent.HasValue) JapaneseAccentLabels.PrintAccentDebugString(output, accent.Value);
    }

    public static string DefaultNodeLabel<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        var pron = new StringBuilder();
        bool first = true;
        foreach (ref TSubNode subnode in node.SubNodes)
        {
            if (!first) pron.Append(' ');
            first = false;
            PrintSubNodePron(pron, subnode);
        }
        string result = pron.Length != 0 ? pron.ToString() : Encoding.UTF8.GetString(node.Surface.Span);

        bool anySpelling = false;
        foreach (ref TSubNode subnode in node.SubNodes)
        {
            if (!subnode.Spelling.IsEmpty)
            {
                anySpelling = true;
                break;
            }
        }
        if (anySpelling)
        {
            var spellings = new StringBuilder();
            first = true;
            foreach (ref TSubNode subnode in node.SubNodes)
            {
                if (!first) spellings.Append(' ');
                first = false;
                ReadOnlyMemory<byte> spelling =
                    !subnode.Spelling.IsEmpty ? subnode.Spelling
                    : !SpecialProns.IsSpecialPron(subnode.Pron.Span) ? subnode.Pron
                    : ReadOnlyMemory<byte>.Empty;
                spellings.Append(Encoding.UTF8.GetString(spelling.Span));
            }
            result += "\n" + spellings;
        }

        if (result.Length == 0)
        {
            result = $"[{node.Begin},{node.End})";
        }

        // Tags (semiotic type, ASWD, LSEQ, etc.)
        var tags = new List<string>();
        if (node.HasSemioticType)
        {
            tags.Add(node.SemioticTypeString);
        }
        if (node.HasAttribute(JapaneseNodeAttribute.Aswd)) tags.Add("ASWD");
        if (node.HasAttribute(JapaneseNodeAttribute.Lseq)) tags.Add("LSEQ");
        if (node.HasAttribute(JapaneseNodeAttribute.CounterSandhiSuf))
        {
            tags.Add("COUNTER_SANDHI_SUF");
        }
        if (node.HasAttribute(JapaneseNodeAttribute.CounterSandhiNum))
        {
            tags.Add("COUNTER_SANDHI_NUM");
        }
        if (tags.Count != 0)
        {
            result += "\n" + string.Join(" ", tags);
        }

        // Scores / IDs
        if (node is IMecabContextNode mecab)
        {
            result += $"\n{mecab.Lid} {mecab.Score} {mecab.Rid}";
        }
        else if (node is IJapaneseNodeLinearScore linear)
        {
            result += "\n" + ((double)linear.Score).ToString("F2", CultureInfo.InvariantCulture);
        }

        return result;
    }

    public static string DefaultNodeLabel<TNode, TSubNode>(ReadOnlyTextLattice<TNode> lattice, TNode node)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        if (ReferenceEquals(node, lattice.BosNode)) return "BOS";
        if (ReferenceEquals(node, lattice.EosNode)) return "EOS";
        return DefaultNodeLabel(node);
    }

    public static string DefaultNodeTooltip<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        string result = SubakoLatticeViz.DefaultNodeTooltip(node);
        if (node is IJapaneseNodeLinearScore linear)
        {
            if (linear.FeatureVector.Count != 0)
            {
                result += "\nFeatures:\n" + FeatureOps.ToString(linear.FeatureVector.AsSpan());
            }
        }
        else if (node is IMecabContextNode mecab)
        {
            if (mecab.Lid != 0) result += "\nlid: " + mecab.Lid;
            if (mecab.Rid != 0) result += "\nrid: " + mecab.Rid;
        }
        return result;
    }

    public static string DefaultNodeTooltip<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        if (lattice is BaseJapaneseLatticeMecari<TNode, TSubNode> mecariLattice &&
            mecariLattice.DebugFeatureVector(node) is { } dfvec)
        {
            string features = DebugFeaturesAndScoresTooltip(dfvec);
            if (features.Length != 0)
            {
                return SubakoLatticeViz.DefaultNodeTooltip(node) + "\nFeatures:\n" + features;
            }
        }
        return DefaultNodeTooltip(node);
    }

    // C++ `IsNodeDisplayedAsAllowedForAlignmentFailure` (a function object);
    // assignable to `LatticeToVizOptions<TNode>.IsNodeAllowed`.
    public static bool IsNodeDisplayedAsAllowedForAlignmentFailure<TNode>(ReadOnlyTextLattice<TNode> lattice, TNode node)
        where TNode : TextLatticeNode, IJapaneseNode
    {
        // Display partially aligned nodes as allowed, to ease debugging.
        if (node.HasAttribute(JapaneseNodeAttribute.PartiallyAlignedNode)) return true;

        // Display passthrough nodes as disallowed if they are not connected to any
        // allowed node on the left, to ease debugging.
        bool allowedByDefault = lattice.IsNodeAllowed(node);
        if (allowedByDefault && node.HasAttribute(JapaneseNodeAttribute.PassthroughNode))
        {
            bool allPrevDisallowed = true;
            foreach (TNode prev in lattice.PrevNodes(node))
            {
                if (!(prev.HasAttribute(JapaneseNodeAttribute.InvalidNode) || !lattice.IsNodeAllowed(prev)))
                {
                    allPrevDisallowed = false;
                    break;
                }
            }
            if (allPrevDisallowed) return false;
        }
        return allowedByDefault;
    }

    public static List<string> DefaultNodeCssClasses<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        var cssClasses = new List<string>();
        if (node.HasSemioticType)
        {
            cssClasses.Add("semiotic");
        }
        if (node.HasAttribute(JapaneseNodeAttribute.AnnotationInserted))
        {
            cssClasses.Add("annotation-inserted");
        }
        if (node.HasAttribute(JapaneseNodeAttribute.UnkNode))
        {
            cssClasses.Add("unk");
        }
        return cssClasses;
    }

    // Converts a TextLattice and its best path to compact JSON format with
    // Mecari-specific defaults for node labels, tooltips, CSS classes, and node
    // box styles.
    //
    // `options` is not modified (C++ takes it by value).
    public static string LatticeToVizJson<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                           IReadOnlyList<TNode?> bestPath,
                                                           LatticeToVizOptions<TNode>? options = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        LatticeToVizOptions<TNode> opts = CopyOptions(options);

        foreach ((string cls, string style) in DefaultNodeBoxStyles)
        {
            opts.NodeBoxStyles.TryAdd(cls, style);
        }

        opts.NodeLabel ??= static node => DefaultNodeLabel(node);
        opts.NodeTooltip ??= node => DefaultNodeTooltip(lattice, node);
        if (opts.NodeCssClasses == null)
        {
            opts.NodeCssClasses = static node => DefaultNodeCssClasses(node);
        }
        else
        {
            Func<TNode, IEnumerable<string>> userCss = opts.NodeCssClasses;
            opts.NodeCssClasses = node =>
            {
                List<string> classes = DefaultNodeCssClasses(node);
                classes.AddRange(userCss(node));
                return classes;
            };
        }

        return SubakoLatticeViz.LatticeToVizJson(lattice, bestPath, opts);
    }

    public static string LatticeToVizJson<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                           LatticeToVizOptions<TNode>? options = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent =>
        LatticeToVizJson(lattice, Array.Empty<TNode?>(), options);

    private static LatticeToVizOptions<TNode> CopyOptions<TNode>(LatticeToVizOptions<TNode>? options)
        where TNode : TextLatticeNode
    {
        if (options == null) return new LatticeToVizOptions<TNode>();
        return new LatticeToVizOptions<TNode>
        {
            Text = options.Text,
            ShowEdgeLabels = options.ShowEdgeLabels,
            NodeLabel = options.NodeLabel,
            NodeTooltip = options.NodeTooltip,
            EdgeLabel = options.EdgeLabel,
            EdgeTooltip = options.EdgeTooltip,
            NodeCssClasses = options.NodeCssClasses,
            EdgeCssClasses = options.EdgeCssClasses,
            NodeBoxStyles = new Dictionary<string, string>(options.NodeBoxStyles),
            NodePriority = options.NodePriority,
            IsNodeAllowed = options.IsNodeAllowed,
        };
    }
}
