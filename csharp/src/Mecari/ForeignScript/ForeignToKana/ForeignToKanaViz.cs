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

// C# port of mecari/foreign_script/foreign_to_kana/foreign_to_kana_viz.h/.cc.

using System.Text;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Unicode;

namespace Mecari.ForeignScript.ForeignToKana;

public static class ForeignToKanaViz
{
    private static string DebugFeaturesAndScoresTooltip(List<DebugFeature> dfvec)
    {
        var result = new StringBuilder();
        if (dfvec.Count == 0) return "";

        var order = new List<int>(dfvec.Count);
        for (int i = 0; i < dfvec.Count; ++i)
        {
            if (dfvec[i].Index != IndexedFloatFeature.InvalidIndex) order.Add(i);
        }
        if (order.Count == 0) return "";
        // Stable sort by descending score (C++ ties are unspecified).
        order = [.. order.OrderByDescending(i => dfvec[i].Score)];

        void AppendDebugFeature(DebugFeature df)
        {
            result.Append(FormatUtil.Fixed(df.Score, 2)).Append('\t').Append(Encoding.UTF8.GetString(df.Key));
            if (df.Value != 1.0f) result.Append('\t').Append(FormatUtil.Fixed(df.Value, 2));
        }
        for (int i = 0; i < order.Count - 1; ++i)
        {
            AppendDebugFeature(dfvec[order[i]]);
            result.Append('\n');
        }
        AppendDebugFeature(dfvec[order[^1]]);
        return result.ToString();
    }

    private static string NodeTooltip(G2PNode node)
    {
        string header = Encoding.UTF8.GetString(node.Surface.Span) + " → " + Encoding.UTF8.GetString(node.Romaji);
        if (node.DebugFeatureVector != null && node.DebugFeatureVector.Count != 0)
        {
            string features = DebugFeaturesAndScoresTooltip(node.DebugFeatureVector);
            if (features.Length != 0)
            {
                return header + "\n" + features;
            }
        }
        return header;
    }

    // Returns the lattice in JSON format matching the <subako-nlp-text-lattice>
    // web component schema.
    public static string GetLatticeJson(ForeignToKanaConverter converter, ReadOnlySpan<byte> token)
    {
        byte[] normalizedToken = ForeignToKanaConverter.NormalizeSurface(token);
        List<ReadOnlyMemory<byte>> graphemeClusters = GraphemeClusters.SplitGraphemeClusters(normalizedToken);

        if (graphemeClusters.Count == 0) return "";

        var lattice = new G2PLattice();
        lattice.SetText(normalizedToken);

        converter.PopulateAndScoreLattice(lattice, normalizedToken, graphemeClusters, debug: true);

        List<G2PNode> path = converter.Decode(lattice);

        DirectEdgeScorer<G2PNode> edgeScorer = converter.EdgeScorer;

        var options = new LatticeToVizOptions<G2PNode>
        {
            ShowEdgeLabels = "hover",
            NodeLabel = static node => Encoding.UTF8.GetString(node.Romaji) + "\n" + FormatUtil.Fixed(node.Score, 2),
            NodeTooltip = NodeTooltip,
            NodePriority = static (a, b) => a.Score > b.Score,
            EdgeLabel = (lnode, rnode) =>
            {
                float edgeScore = edgeScorer.Score(lnode, rnode) - rnode.Score;
                return FormatUtil.Fixed(edgeScore, 2);
            },
        };

        return LatticeViz.LatticeToVizJson(lattice, path, options);
    }

    public static string GetLatticeJson(ForeignToKanaConverter converter, string token) =>
        GetLatticeJson(converter, Encoding.UTF8.GetBytes(token));
}
