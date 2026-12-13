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

// C# port of subako_nlp/text_lattice/lattice_viz.h/.cc.
//
// The JSON is returned as a .NET string; its UTF-8 encoding is byte-identical
// to the C++ output (labels/tooltips are produced from valid UTF-8 and escaped
// with the ported `JsonEscape`).

using System.Globalization;
using System.Text;
using Subako.Nlp.Json;

namespace Subako.Nlp.TextLattice;

public sealed class LatticeToVizOptions<TNode>
    where TNode : TextLatticeNode
{
    // Optional text override. If not set, extracted directly from
    // lattice.Utf8Text.
    public string? Text { get; set; }

    // Optional showEdgeLabels: "hover", "always", or "never".
    public string? ShowEdgeLabels { get; set; }

    // Custom node label extractor.
    public Func<TNode, string>? NodeLabel { get; set; }

    // Custom node tooltip extractor.
    public Func<TNode, string>? NodeTooltip { get; set; }

    // Custom edge label extractor.
    public Func<TNode, TNode, string>? EdgeLabel { get; set; }

    // Custom edge tooltip extractor.
    public Func<TNode, TNode, string>? EdgeTooltip { get; set; }

    // Custom node CSS classes (in addition to default classes and "selected").
    public Func<TNode, IEnumerable<string>>? NodeCssClasses { get; set; }

    // Custom edge CSS classes (in addition to "selected" if on best_path).
    public Func<TNode, TNode, IEnumerable<string>>? EdgeCssClasses { get; set; }

    // Custom node box styles (CSS styles mapped by class name for rect.node-box).
    public Dictionary<string, string> NodeBoxStyles { get; set; } = [];

    // Optional node priority comparator for ordering candidate nodes starting at
    // the same position. Returns true if `a` has higher priority than `b`.
    public Func<TNode, TNode, bool>? NodePriority { get; set; }

    // Optional predicate to determine if a node is allowed. If not set,
    // lattice.IsNodeAllowed(node) is used.
    public Func<ReadOnlyTextLattice<TNode>, TNode, bool>? IsNodeAllowed { get; set; }
}

public static class LatticeViz
{
    public static string DefaultNodeLabel(TextLatticeNode node) => Encoding.UTF8.GetString(node.Surface.Span);

    public static string DefaultNodeTooltip(TextLatticeNode node)
    {
        var result = new StringBuilder();
        result.Append("begin: ").Append(node.Begin.ToString(CultureInfo.InvariantCulture))
              .Append(" end: ").Append(node.End.ToString(CultureInfo.InvariantCulture));
        node.DebugAttributes(result);
        return result.ToString();
    }

    public static string DefaultNodeTooltip<TNode>(ReadOnlyTextLattice<TNode> lattice, TNode node)
        where TNode : TextLatticeNode => DefaultNodeTooltip(node);

    // Converts a TextLattice and its best path to compact JSON format matching the
    // <subako-nlp-text-lattice> component schema.
    public static string LatticeToVizJson<TNode>(ReadOnlyTextLattice<TNode> lattice,
                                                 IReadOnlyList<TNode?> bestPath,
                                                 LatticeToVizOptions<TNode>? options = null)
        where TNode : TextLatticeNode
    {
        options ??= new LatticeToVizOptions<TNode>();

        var nodeList = new List<TNode>();
        TNode bos = lattice.BosNode;
        TNode eos = lattice.EosNode;
        foreach (TNode node in lattice.EachBeginNode(includeEos: false))
        {
            if (ReferenceEquals(node, bos) || ReferenceEquals(node, eos))
            {
                continue;
            }
            nodeList.Add(node);
        }

        Func<TNode, TNode, bool>? nodePriority = options.NodePriority;
        StableSort(nodeList, (a, b) =>
        {
            if (a.Begin != b.Begin)
            {
                return a.Begin < b.Begin;
            }
            int lenA = a.End - a.Begin;
            int lenB = b.End - b.Begin;
            if (lenA != lenB)
            {
                return lenA > lenB;  // longer first
            }
            if (nodePriority != null)
            {
                return nodePriority(a, b);
            }
            return false;
        });

        var nodeIndexMap = new Dictionary<TNode, int>(ReferenceEqualityComparer.Instance);
        for (int idx = 0; idx < nodeList.Count; ++idx)
        {
            nodeIndexMap[nodeList[idx]] = idx;
        }

        HashSet<TNode> selectedNodes = TextLatticeAlgorithms.NewNodeSet<TNode>();
        foreach (TNode? node in bestPath)
        {
            if (node != null)
            {
                selectedNodes.Add(node);
            }
        }

        var selectedEdges = new HashSet<(TNode, TNode)>(NodePairComparer<TNode>.Instance);
        for (int i = 0; i + 1 < bestPath.Count; ++i)
        {
            TNode? l = bestPath[i];
            TNode? r = bestPath[i + 1];
            if (l != null && r != null)
            {
                selectedEdges.Add((l, r));
            }
        }

        bool isFullyConnected = IsLatticeFullyConnected(lattice);

        bool IsAllowed(TNode n)
        {
            if (options.IsNodeAllowed != null)
            {
                return options.IsNodeAllowed(lattice, n);
            }
            return lattice.IsNodeAllowed(n);
        }

        var output = new StringBuilder(4096);
        string text = options.Text ?? Encoding.UTF8.GetString(lattice.Utf8Text.Span);
        AppendPreamble(text, isFullyConnected, options.ShowEdgeLabels, options.NodeBoxStyles, output);

        output.Append(",\"nodes\":[");
        for (int i = 0; i < nodeList.Count; ++i)
        {
            TNode node = nodeList[i];
            if (i > 0)
            {
                output.Append(',');
            }

            var cssClasses = new List<string>();
            if (!IsAllowed(node))
            {
                cssClasses.Add("disallowed");
            }
            if (selectedNodes.Contains(node))
            {
                cssClasses.Add("selected");
            }
            if (options.NodeCssClasses != null)
            {
                foreach (string c in options.NodeCssClasses(node))
                {
                    if (!cssClasses.Contains(c))
                    {
                        cssClasses.Add(c);
                    }
                }
            }
            AppendNode(
                node.Begin, node.End,
                options.NodeLabel != null ? options.NodeLabel(node) : DefaultNodeLabel(node),
                options.NodeTooltip != null ? options.NodeTooltip(node) : DefaultNodeTooltip(node),
                cssClasses, output);
        }
        output.Append("],\"edges\":[");

        bool firstEdge = true;
        foreach (TNode lnode in nodeList)
        {
            int fromIdx = nodeIndexMap[lnode];
            foreach (TNode rnode in lattice.BeginNodes(lnode.End))
            {
                if (ReferenceEquals(rnode, bos) || ReferenceEquals(rnode, eos))
                {
                    continue;
                }
                if (ReferenceEquals(lnode, rnode))
                {
                    continue;
                }
                if (!lattice.HasEdge(lnode, rnode))
                {
                    continue;
                }
                if (!nodeIndexMap.TryGetValue(rnode, out int toIdx))
                {
                    continue;
                }

                var edgeClasses = new List<string>();
                if (!IsAllowed(lnode) || !IsAllowed(rnode))
                {
                    edgeClasses.Add("disallowed");
                }
                if (selectedEdges.Contains((lnode, rnode)))
                {
                    edgeClasses.Add("selected");
                }
                if (options.EdgeCssClasses != null)
                {
                    foreach (string c in options.EdgeCssClasses(lnode, rnode))
                    {
                        if (!edgeClasses.Contains(c))
                        {
                            edgeClasses.Add(c);
                        }
                    }
                }

                string label = string.Empty;
                if (options.EdgeLabel != null)
                {
                    label = options.EdgeLabel(lnode, rnode);
                }

                string tooltip = string.Empty;
                if (options.EdgeTooltip != null)
                {
                    tooltip = options.EdgeTooltip(lnode, rnode);
                }

                if (isFullyConnected && edgeClasses.Count == 0 && label.Length == 0 && tooltip.Length == 0)
                {
                    continue;
                }

                if (!firstEdge)
                {
                    output.Append(',');
                }
                firstEdge = false;

                AppendEdge(fromIdx, toIdx, label, tooltip, edgeClasses, output);
            }
        }
        output.Append("]}");
        return output.ToString();
    }

    public static string LatticeToVizJson<TNode>(ReadOnlyTextLattice<TNode> lattice,
                                                 LatticeToVizOptions<TNode>? options = null)
        where TNode : TextLatticeNode => LatticeToVizJson(lattice, Array.Empty<TNode?>(), options);

    internal static bool IsLatticeFullyConnected<TNode>(ReadOnlyTextLattice<TNode> lattice)
        where TNode : TextLatticeNode
    {
        foreach (TNode node in lattice.EachBeginNode(includeEos: true))
        {
            if (!lattice.IsFullyConnectedLeft(node))
            {
                return false;
            }
        }
        return true;
    }

    internal static void AppendPreamble(string text, bool isFullyConnected, string? showEdgeLabels,
                                        IReadOnlyDictionary<string, string> nodeBoxStyles, StringBuilder output)
    {
        output.Append("{\"lattice\":{\"text\":\"").Append(JsonEscaping.JsonEscape(text)).Append('"');
        if (isFullyConnected)
        {
            output.Append(",\"fullyConnected\":true");
        }
        if (showEdgeLabels != null)
        {
            output.Append(",\"showEdgeLabels\":\"").Append(JsonEscaping.JsonEscape(showEdgeLabels)).Append('"');
        }
        if (nodeBoxStyles.Count != 0)
        {
            output.Append(",\"nodeBoxStyles\":{");
            // std::sort of std::string keys: bytewise (UTF-8) order.
            byte[][] keys = [.. nodeBoxStyles.Keys.Select(Encoding.UTF8.GetBytes)];
            Array.Sort(keys, (a, b) => a.AsSpan().SequenceCompareTo(b));
            for (int i = 0; i < keys.Length; ++i)
            {
                if (i > 0)
                {
                    output.Append(',');
                }
                string k = Encoding.UTF8.GetString(keys[i]);
                string v = nodeBoxStyles[k];
                output.Append('"').Append(JsonEscaping.JsonEscape(k)).Append("\":\"")
                      .Append(JsonEscaping.JsonEscape(v)).Append('"');
            }
            output.Append('}');
        }
        output.Append('}');
    }

    internal static void AppendNode(int begin, int end, string label, string tooltip,
                                    IReadOnlyList<string> cssClasses, StringBuilder output)
    {
        output.Append("{\"begin\":").Append(begin.ToString(CultureInfo.InvariantCulture))
              .Append(",\"end\":").Append(end.ToString(CultureInfo.InvariantCulture));
        output.Append(",\"label\":\"").Append(JsonEscaping.JsonEscape(label)).Append('"');
        if (tooltip.Length != 0)
        {
            output.Append(",\"tooltip\":\"").Append(JsonEscaping.JsonEscape(tooltip)).Append('"');
        }
        AppendCssClasses(cssClasses, output);
        output.Append('}');
    }

    internal static void AppendEdge(int from, int to, string label, string tooltip,
                                    IReadOnlyList<string> cssClasses, StringBuilder output)
    {
        output.Append("{\"from\":").Append(from.ToString(CultureInfo.InvariantCulture))
              .Append(",\"to\":").Append(to.ToString(CultureInfo.InvariantCulture));
        if (label.Length != 0)
        {
            output.Append(",\"label\":\"").Append(JsonEscaping.JsonEscape(label)).Append('"');
        }
        if (tooltip.Length != 0)
        {
            output.Append(",\"tooltip\":\"").Append(JsonEscaping.JsonEscape(tooltip)).Append('"');
        }
        AppendCssClasses(cssClasses, output);
        output.Append('}');
    }

    private static void AppendCssClasses(IReadOnlyList<string> cssClasses, StringBuilder output)
    {
        if (cssClasses.Count != 0)
        {
            output.Append(",\"cssClasses\":[");
            for (int cIdx = 0; cIdx < cssClasses.Count; ++cIdx)
            {
                if (cIdx > 0)
                {
                    output.Append(',');
                }
                output.Append('"').Append(JsonEscaping.JsonEscape(cssClasses[cIdx])).Append('"');
            }
            output.Append(']');
        }
    }

    // std::stable_sort with a "less" comparator (merge sort).
    private static void StableSort<T>(List<T> list, Func<T, T, bool> less)
    {
        if (list.Count < 2)
        {
            return;
        }
        T[] items = [.. list];
        var buffer = new T[items.Length];
        MergeSort(items, buffer, 0, items.Length, less);
        for (int i = 0; i < items.Length; ++i)
        {
            list[i] = items[i];
        }
    }

    private static void MergeSort<T>(T[] items, T[] buffer, int lo, int hi, Func<T, T, bool> less)
    {
        if (hi - lo < 2)
        {
            return;
        }
        int mid = lo + (hi - lo) / 2;
        MergeSort(items, buffer, lo, mid, less);
        MergeSort(items, buffer, mid, hi, less);
        int i = lo, j = mid, k = lo;
        while (i < mid && j < hi)
        {
            // Take from the right only if strictly less (stability).
            buffer[k++] = less(items[j], items[i]) ? items[j++] : items[i++];
        }
        while (i < mid)
        {
            buffer[k++] = items[i++];
        }
        while (j < hi)
        {
            buffer[k++] = items[j++];
        }
        Array.Copy(buffer, lo, items, lo, hi - lo);
    }

    private sealed class NodePairComparer<TNode> : IEqualityComparer<(TNode, TNode)>
        where TNode : class
    {
        public static readonly NodePairComparer<TNode> Instance = new();

        public bool Equals((TNode, TNode) x, (TNode, TNode) y) =>
            ReferenceEquals(x.Item1, y.Item1) && ReferenceEquals(x.Item2, y.Item2);

        public int GetHashCode((TNode, TNode) obj) =>
            HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Item1),
                             System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Item2));
    }
}
