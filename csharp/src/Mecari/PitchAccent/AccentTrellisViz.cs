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

// C# port of mecari/pitch_accent/accent_trellis_viz.h/.cc.

using System.Globalization;
using System.Text;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Unicode;
using NodeT = Mecari.BaseJapaneseNode<Mecari.JapaneseSubNodeWithAccentLabel>;
using SubNodeT = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.PitchAccent;

public static class AccentTrellisViz
{
    private sealed class AccentTrellisNode : TextLatticeNode
    {
        // C++ keeps sub-node pointers; here (node, sub-node index) pairs.
        public NodeT? SubNodeOwner;
        public int SubNodeIndex;
        public NodeT? FirstNullNode;
        public int FirstNullSubNodeIndex;
        public NodeT? LastNullNode;
        public int LastNullSubNodeIndex;
        public JapaneseAccentState State;
        public int FvIndex;
        public float EmissionScore;
        public float Score;
        public AccentTrellisNode? BestPrev;
        public bool IsAllowed = true;

        public ref SubNodeT SubNode => ref SubNodeOwner!.SubNodes[SubNodeIndex];

        public override void Clear()
        {
            base.Clear();
            SubNodeOwner = null;
            SubNodeIndex = 0;
            FirstNullNode = null;
            FirstNullSubNodeIndex = 0;
            LastNullNode = null;
            LastNullSubNodeIndex = 0;
            FvIndex = 0;
            EmissionScore = 0.0f;
            Score = 0.0f;
            BestPrev = null;
            IsAllowed = true;
        }
    }

    private sealed class AccentTrellisLattice : TextLatticeWithPrevConstraints<AccentTrellisNode>
    {
        public override bool IsNodeAllowed(AccentTrellisNode node) => node.IsAllowed;
    }

    // absl::StrFormat("%.2f", float): the float is promoted to double.
    private static string F2(float v) => ((double)v).ToString("F2", CultureInfo.InvariantCulture);

    private static string MakeNodeLabel(AccentTrellisNode n)
    {
        var label = new StringBuilder();
        JapaneseNodeDebug.AppendSubNodeAccentDebugString(
            n.SubNode, new JapaneseAccentLabel(n.State.PhraseStart, n.State.Type), label);
        label.Append(" (").Append(n.State.FormatDescription()).Append(')');
        if (n.BestPrev == null)
        {
            label.Append('\n').Append(F2(n.EmissionScore));
        }
        else
        {
            label.Append('\n').Append(F2(n.EmissionScore)).Append(" (Σ ").Append(F2(n.Score)).Append(')');
        }
        return label.ToString();
    }

    private static string MakeNodeTooltip(AccentTrellisNode n)
    {
        var tooltip = new StringBuilder();
        ref SubNodeT subnode = ref n.SubNode;
        BaseJapaneseNodes.PrintPron(tooltip, subnode);
        tooltip.Append(" [state ").Append(((int)n.State.Id).ToString(CultureInfo.InvariantCulture)).Append(" (")
            .Append(n.State.FormatDescription()).Append(")]\nemission: ").Append(F2(n.EmissionScore))
            .Append("\ncumulative: ").Append(F2(n.Score));
        JapaneseAccentLabel? oracle = subnode.OracleAccent;
        if (oracle.HasValue)
        {
            tooltip.Append("\noracle: ");
            JapaneseAccentLabels.PrintAccentDebugString(tooltip, oracle.Value);
        }
        IReadOnlyList<List<DebugFeature>> dfvecs = subnode.AccentLabel!.DebugFeatureVectors;
        if (n.FvIndex < dfvecs.Count)
        {
            string dfStr = JapaneseLinearAccentDiagnostics.AccentFeaturesAndScoresDiagnostics(dfvecs[n.FvIndex]);
            if (dfStr.Length != 0)
            {
                tooltip.Append("\n\n").Append(dfStr);
            }
        }
        return tooltip.ToString();
    }

    // Converts the pitch accent Viterbi trellis for `nodes` (a path of nodes whose
    // accent label features have been populated) to compact JSON format matching
    // the <subako-nlp-text-lattice> component schema.
    //
    // Returns an empty string if `nodes` contains no accent-labeled subnodes.
    public static string AccentTrellisToVizJson(IReadOnlyList<NodeT> nodes,
                                                JapaneseAccentFeatureExtractor? accentFeatureExtractor)
    {
        AccentViterbiTrellis trellis =
            AccentViterbiTrellisBuilder.BuildAccentViterbiTrellis(nodes, accentFeatureExtractor, forViz: true);
        if (trellis.ColumnsSize == 0) return "";

        var latticeText = new List<byte>();
        var colSpans = new List<(int Begin, int End)>(trellis.ColumnsSize);
        int currentCp = 0;
        for (int colIdx = 0; colIdx < trellis.ColumnsSize; ++colIdx)
        {
            ref AccentTrellisColumn col = ref trellis.Columns[colIdx];
            NodeT node = col.Node!;
            ref SubNodeT subnode = ref col.SubNode;
            byte[] colHeader = BaseJapaneseNodes.GetJapaneseSubNodeSpellingOrPron(node, subnode).ToArray();
            if (colHeader.Length == 0)
            {
                colHeader = subnode.Pron.ToArray();
            }
            for (int i = 0; i < colHeader.Length; ++i)
            {
                if (colHeader[i] == (byte)'\n' || colHeader[i] == (byte)'\r') colHeader[i] = (byte)' ';
            }
            LexicalAccentTypes lex = subnode.LexAccentType;
            if (!lex.IsEmpty)
            {
                var sb = new StringBuilder("_");
                bool first = true;
                foreach (byte a in lex)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append((int)a);
                }
                colHeader = [.. colHeader, .. Encoding.UTF8.GetBytes(sb.ToString())];
            }
            if (colHeader.Length == 0) colHeader = "?"u8.ToArray();
            int cpLen = Utf8Decode.Utf8StrLen(colHeader);
            latticeText.AddRange(colHeader);
            colSpans.Add((currentCp, currentCp + cpLen));
            currentCp += cpLen;
        }

        var lattice = new AccentTrellisLattice();
        lattice.SetText(latticeText.ToArray());

        var columns = new List<List<AccentTrellisNode>>(trellis.ColumnsSize);
        for (int colIdx = 0; colIdx < trellis.ColumnsSize; ++colIdx)
        {
            ref AccentTrellisColumn col = ref trellis.Columns[colIdx];
            (int colBeginCp, int colEndCp) = colSpans[colIdx];
            var colNodes = new List<AccentTrellisNode>(col.Size);
            columns.Add(colNodes);
            for (int i = 0; i < col.Size; ++i)
            {
                ref AccentViterbiState vstate = ref trellis.States[col.Offset + i];
                AccentTrellisNode tnode = lattice.Insert(colBeginCp, colEndCp);
                tnode.SubNodeOwner = col.Node;
                tnode.SubNodeIndex = col.SubNodeIndex;
                tnode.FirstNullNode = col.FirstNullNode;
                tnode.FirstNullSubNodeIndex = col.FirstNullSubNodeIndex;
                tnode.LastNullNode = col.LastNullNode;
                tnode.LastNullSubNodeIndex = col.LastNullSubNodeIndex;
                tnode.State = vstate.State;
                tnode.FvIndex = vstate.FvIndex;
                tnode.EmissionScore = vstate.EmissionScore;
                tnode.Score = vstate.Score;
                tnode.IsAllowed = vstate.IsAllowed;
                if (colIdx > 0 && vstate.BestPrevStateIndex >= 0)
                {
                    tnode.BestPrev = columns[colIdx - 1][vstate.BestPrevStateIndex];
                }
                if (colIdx > 0 && vstate.ValidPrevStateIndices != null)
                {
                    List<AccentTrellisNode> prevNodes = columns[colIdx - 1];
                    foreach (int prevIdx in vstate.ValidPrevStateIndices)
                    {
                        lattice.AddConstraint(prevNodes[prevIdx], tnode);
                    }
                }
                colNodes.Add(tnode);
            }
        }

        var bestPath = new AccentTrellisNode?[columns.Count];
        if (trellis.BestFinalStateIndex >= 0)
        {
            AccentTrellisNode? curr = columns[^1][trellis.BestFinalStateIndex];
            for (int c = columns.Count - 1; c >= 0 && curr != null; --c)
            {
                bestPath[c] = curr;
                curr = curr.BestPrev;
            }
        }

        BaseFeatureIndexer? indexer = accentFeatureExtractor?.Indexer;
        bool hasIndexer = indexer != null;
        bool computeEdgeFeatures = hasIndexer && accentFeatureExtractor!.Config != null &&
                                   accentFeatureExtractor.Config.Value.Version >= 2;

        float ComputeEdgeScore(AccentTrellisNode a, AccentTrellisNode b, List<DebugFeature>? edgeDfvec)
        {
            if (!computeEdgeFeatures) return 0.0f;
            ref SubNodeT prevSubnode = ref a.SubNode;
            ref SubNodeT currSubnode = ref b.SubNode;
            JapaneseAccentState prevState = a.State;
            JapaneseAccentState currState = b.State;
            if (edgeDfvec == null)
            {
                if (b.FirstNullNode == null)
                {
                    return accentFeatureExtractor!.ScoreEdge(
                        prevSubnode, JapaneseMoras.LengthInMora(prevSubnode.Pron.Span), prevState, currSubnode,
                        JapaneseMoras.LengthInMora(currSubnode.Pron.Span), currState);
                }
                ref SubNodeT firstNullSubnode = ref b.FirstNullNode.SubNodes[b.FirstNullSubNodeIndex];
                ref SubNodeT lastNullSubnode = ref b.LastNullNode!.SubNodes[b.LastNullSubNodeIndex];
                return accentFeatureExtractor!.ScoreEdge(
                           prevSubnode, JapaneseMoras.LengthInMora(prevSubnode.Pron.Span), prevState,
                           firstNullSubnode, JapaneseMoras.LengthInMora(firstNullSubnode.Pron.Span),
                           JapaneseAccentState.Null()) +
                       accentFeatureExtractor.ScoreEdge(
                           lastNullSubnode, JapaneseMoras.LengthInMora(lastNullSubnode.Pron.Span),
                           JapaneseAccentState.Null(), currSubnode, JapaneseMoras.LengthInMora(currSubnode.Pron.Span),
                           currState);
            }
            var edgeFeatures = new List<byte[]>();
            if (b.FirstNullNode == null)
            {
                JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(prevSubnode, prevState, currSubnode, currState,
                                                                   edgeFeatures);
            }
            else
            {
                var temp = new List<byte[]>();
                JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(
                    prevSubnode, prevState, b.FirstNullNode.SubNodes[b.FirstNullSubNodeIndex],
                    JapaneseAccentState.Null(), temp);
                edgeFeatures.AddRange(temp);
                JapaneseAccentFeatureExtractor.ExtractEdgeFeatures(
                    b.LastNullNode!.SubNodes[b.LastNullSubNodeIndex], JapaneseAccentState.Null(), currSubnode,
                    currState, temp);
                edgeFeatures.AddRange(temp);
            }
            edgeDfvec.Capacity = Math.Max(edgeDfvec.Capacity, edgeFeatures.Count);
            float edgeScore = 0.0f;
            foreach (byte[] feature in edgeFeatures)
            {
                uint tid = indexer!.Id(feature);
                float weight = 0.0f;
                if (tid != IndexedFloatFeature.InvalidIndex)
                {
                    weight = indexer.GetWeight(tid);
                }
                edgeScore += weight;
                edgeDfvec.Add(new DebugFeature { Key = feature, Value = 1.0f, Index = tid, Score = weight });
            }
            return edgeScore;
        }

        var options = new LatticeToVizOptions<AccentTrellisNode>
        {
            NodeLabel = MakeNodeLabel,
            NodeTooltip = MakeNodeTooltip,
            EdgeLabel = (a, b) =>
            {
                if (!computeEdgeFeatures) return "";
                float edgeScore = ComputeEdgeScore(a, b, edgeDfvec: null);
                return F2(edgeScore);
            },
            EdgeTooltip = (a, b) =>
            {
                var edgeDfvec = new List<DebugFeature>();
                float edgeScore = ComputeEdgeScore(a, b, edgeDfvec);
                float cand = a.Score + edgeScore + b.EmissionScore;
                var edgeTooltip = new StringBuilder();
                edgeTooltip.Append("edge transition [state ")
                    .Append(((int)a.State.Id).ToString(CultureInfo.InvariantCulture)).Append(" (")
                    .Append(a.State.FormatDescription()).Append(") -> state ")
                    .Append(((int)b.State.Id).ToString(CultureInfo.InvariantCulture)).Append(" (")
                    .Append(b.State.FormatDescription()).Append(")]: ").Append(F2(edgeScore))
                    .Append(" (cumulative: ").Append(F2(cand)).Append(')');
                string edgeDfStr = JapaneseLinearAccentDiagnostics.AccentFeaturesAndScoresDiagnostics(edgeDfvec);
                if (edgeDfStr.Length != 0)
                {
                    edgeTooltip.Append('\n').Append(edgeDfStr);
                }
                return edgeTooltip.ToString();
            },
        };
        return LatticeViz.LatticeToVizJson(lattice, bestPath, options);
    }
}
