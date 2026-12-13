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

// C# port of the pitch accent Viterbi trellis part of
// mecari/pitch_accent/japanese_analyzer_with_linear_accent_scorer.h
// (`AdvanceToNextLabeledSubnode`, `SkipSubnodesWithoutAccentLabel`,
// `AccentViterbiState`, `AccentViterbiVizState`, `AccentTrellisColumn`,
// `AccentTrellisVizColumn`, `AccentViterbiTrellis`,
// `BuildAccentViterbiTrellis`). The analyzer class
// `JapaneseAnalyzerWithLinearAccentScorer` itself is not ported here.
//
// C++ -> C# mapping:
//   template <bool kForViz> -> a `forViz` argument. The C++ state/column types
//     for both modes are merged into `AccentViterbiState` and
//     `AccentTrellisColumn`; the viz-only fields are left at their defaults
//     when `forViz` is false (and `IsAllowedFlag` is true, so `IsAllowed`
//     matches C++'s constexpr `true`).
//   Pointers to sub-nodes -> (node, sub-node index) pairs.
//   Sub-nodes are `JapaneseSubNodeWithAccentLabel` (the only sub-node type
//     carrying an `AccentLabel`).

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;
using NodeT = Mecari.BaseJapaneseNode<Mecari.JapaneseSubNodeWithAccentLabel>;
using SubNodeT = Mecari.JapaneseSubNodeWithAccentLabel;

namespace Mecari.PitchAccent;

// A single node in the Viterbi trellis, representing one candidate
// `JapaneseAccentState` hypothesis for a labeled subnode and the best path
// leading to it.
public struct AccentViterbiState
{
    // Candidate accent state for this subnode.
    public JapaneseAccentState State;
    // Highest cumulative score of a valid state sequence ending in `State` at
    // this subnode (sum of node and edge scores along the path).
    public float Score;
    // Backpointer: index in the previous subnode's `AccentTrellisColumn`
    // (0-based, relative to that column's `Offset`) of the predecessor state that
    // achieved `Score`, or -1 for the first labeled subnode in the path.
    public int BestPrevStateIndex;

    // Visualization only (C++ `AccentViterbiVizState`): emission details,
    // oracle-allowance flags, and all valid incoming edges.
    public int FvIndex;
    public float EmissionScore;
    public bool IsAllowedFlag;
    public bool HasAllowedPrev;
    public List<int>? ValidPrevStateIndices;

    public readonly bool IsAllowed => IsAllowedFlag;
}

// Represents one column of the Viterbi trellis, corresponding to a single
// labeled subnode in the path.
//
// A subnode with M moras has `2 * (M + 1) + 1` candidate states in its
// column: `2 * (M + 1)` regular `(phrase_start, type)` states (for
// `phrase_start` in {false, true} and `type` in [0, M]) plus
// `JapaneseAccentState.AfterDownPitch()`.
//
// Because M varies per subnode, columns have variable sizes. To avoid
// per-subnode heap allocations, all columns are packed back-to-back into a
// single flat `States` buffer, and each `AccentTrellisColumn` records the
// `[Offset, Offset + Size)` slice for its subnode.
public struct AccentTrellisColumn
{
    // Start index of this column's states in `States`.
    public int Offset;
    // Number of candidate states in this column.
    public int Size;

    // Visualization only (C++ `AccentTrellisVizColumn`): the labeled subnode,
    // its parent node, and any preceding skipped null subnodes.
    public NodeT? Node;
    public int SubNodeIndex;
    public NodeT? FirstNullNode;
    public int FirstNullSubNodeIndex;
    public NodeT? LastNullNode;
    public int LastNullSubNodeIndex;

    public readonly ref SubNodeT SubNode => ref Node!.SubNodes[SubNodeIndex];

    public readonly bool HasNulls => FirstNullNode != null;

    public readonly ref SubNodeT FirstNull => ref FirstNullNode!.SubNodes[FirstNullSubNodeIndex];

    public readonly ref SubNodeT LastNull => ref LastNullNode!.SubNodes[LastNullSubNodeIndex];
}

public sealed class AccentViterbiTrellis
{
    public int ColumnsSize;
    public AccentTrellisColumn[] Columns = [];
    public AccentViterbiState[] States = [];
    public int BestFinalStateIndex = -1;
}

public static class AccentViterbiTrellisBuilder
{
    private static bool IsNullSubnode(in SubNodeT subnode) =>
        subnode.AccentLabel == null || subnode.AccentLabel.FeatureVectorsSize == 0;

    // Advances `it` past any subnodes with AccentLabel == null or those
    // with an empty feature vectors list (null/transparent subnodes).
    //
    // If any null subnodes were skipped, `firstNull` and `lastNull` are set to
    // the iterators for the first and last skipped null subnode respectively.
    // Otherwise they are left unchanged.
    //
    // Returns true if any null subnodes were skipped.
    public static bool AdvanceToNextLabeledSubnode(ref SubNodesIterator<SubNodeT> it, SubNodesIterator<SubNodeT> end,
                                                   ref SubNodesIterator<SubNodeT> firstNull,
                                                   ref SubNodesIterator<SubNodeT> lastNull)
    {
        bool skipped = false;
        while (it != end && IsNullSubnode(it.Current))
        {
            if (!skipped) firstNull = it;
            lastNull = it;
            skipped = true;
            it.Increment();
        }
        return skipped;
    }

    // Convenience overload that discards null iterator positions.
    public static void SkipSubnodesWithoutAccentLabel(ref SubNodesIterator<SubNodeT> it,
                                                      SubNodesIterator<SubNodeT> end)
    {
        while (it != end && IsNullSubnode(it.Current)) it.Increment();
    }

    public static void SkipSubnodesWithoutAccentLabel(ref ReverseSubNodesIterator<SubNodeT> it,
                                                      ReverseSubNodesIterator<SubNodeT> end)
    {
        while (it != end && IsNullSubnode(it.Current)) it.Increment();
    }

    // Builds the pitch accent Viterbi trellis over the labeled subnodes of `nodes`.
    //
    // When `forViz` is false (inference and training), only states on
    // valid/oracle-allowed paths are materialized. When `forViz` is true
    // (visualization), subnode/null-subnode references, emission scores,
    // oracle-disallowed states, and all valid incoming edges are retained.
    public static AccentViterbiTrellis BuildAccentViterbiTrellis(
        IReadOnlyList<NodeT> nodes, JapaneseAccentFeatureExtractor? accentFeatureExtractor, bool forViz = false,
        bool useOracleConstraints = true, bool applyMarginBonus = false, float marginBonus = 0.0f)
    {
        const float kBeamWidth = 20.0f;

        var trellis = new AccentViterbiTrellis();
        SubNodesRange<SubNodeT> subnodes = SubNodesIterators.MakeSubNodesRange(nodes);
        int subnodesSize = 0;
        int maxStates = 0;
        foreach (ref SubNodeT subnode in subnodes)
        {
            if (subnode.AccentLabel != null && subnode.AccentLabel.FeatureVectorsSize > 0)
            {
                ++subnodesSize;
                AccentLabel label = subnode.AccentLabel;
                int numFvs = label.FeatureVectorsSize;
                for (int i = 0; i < numFvs; ++i)
                {
                    if (label.IsAllowed(i))
                    {
                        if (JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i) ||
                            JapaneseAccentLabels.DecodeAccentDownPitch((byte)i) > 0)
                        {
                            maxStates += 1;
                        }
                        else
                        {
                            maxStates += 2;
                        }
                    }
                }
            }
        }
        if (subnodesSize == 0) return trellis;

        BaseFeatureIndexer? indexer = accentFeatureExtractor?.Indexer;
        bool hasIndexer = indexer != null;
        bool computeEdgeFeatures = hasIndexer && accentFeatureExtractor!.Config != null &&
                                   accentFeatureExtractor.Config.Value.Version >= 2;

        float GetEmission(AccentLabel label, int i)
        {
            if (!label.IsAllowed(i)) return -1e9f;
            if (hasIndexer)
            {
                float s = indexer!.Dot(label.FeatureVector(i).AsSpan());
                if (!forViz)
                {
                    if (applyMarginBonus && label.HasOracleAccent && i != label.OracleIndex - 1)
                    {
                        s += marginBonus;
                    }
                }
                return s;
            }
            if (forViz)
            {
                IReadOnlyList<List<DebugFeature>> dfvecs = label.DebugFeatureVectors;
                if (i < dfvecs.Count)
                {
                    float s = 0.0f;
                    foreach (DebugFeature df in dfvecs[i])
                    {
                        if (df.Index != IndexedFloatFeature.InvalidIndex)
                        {
                            s += df.Score;
                        }
                    }
                    return s;
                }
            }
            return 0.0f;
        }

        trellis.ColumnsSize = subnodesSize;
        trellis.Columns = new AccentTrellisColumn[subnodesSize];
        trellis.States = new AccentViterbiState[maxStates];
        AccentViterbiState[] states = trellis.States;
        int nextStateIdx = 0;

        SubNodesIterator<SubNodeT> it = subnodes.Begin();
        SubNodesIterator<SubNodeT> end = subnodes.End();
        // firstNull/lastNull track the boundary null subnodes between the
        // previous and current labeled subnode (from the most recent skip).
        SubNodesIterator<SubNodeT> firstNull = end;
        SubNodesIterator<SubNodeT> lastNull = end;
        bool prevHadNulls = AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);

        SubNodesIterator<SubNodeT> prevIt = end;
        int prevMoraCount = 0;
        float?[] toNullScores = [];
        for (int subnodeIdx = 0; it != end; ++subnodeIdx)
        {
            ref SubNodeT subnode = ref it.Current;
            AccentLabel accentLabel = subnode.AccentLabel!;
            if (forViz)
            {
                if (hasIndexer && accentLabel.HasDebug)
                {
                    accentLabel.PopulateDebugFeatureScores(indexer!);
                }
            }
            int currMoraCount = JapaneseMoras.LengthInMora(subnode.Pron.Span);
            int numFvs = accentLabel.FeatureVectorsSize;

            int colOffset = nextStateIdx;
            bool hasOracleConstraint = useOracleConstraints && accentLabel.HasOracleAccent;
            int oracleFvIndex = hasOracleConstraint ? accentLabel.OracleIndex - 1 : 0;
            bool MatchesOracle(int i) => !hasOracleConstraint || i == oracleFvIndex;
            bool IsCandidateAllowed(int i, bool restrictToOracle)
            {
                if (!accentLabel.IsAllowed(i)) return false;
                if (restrictToOracle)
                {
                    return i == oracleFvIndex;
                }
                return true;
            }

            if (prevIt == end)
            {
                void AppendInitialState(JapaneseAccentState state, int fvIndex, float em)
                {
                    if (!forViz)
                    {
                        states[nextStateIdx++] = new AccentViterbiState
                        {
                            State = state, Score = em, BestPrevStateIndex = -1, IsAllowedFlag = true,
                        };
                    }
                    else
                    {
                        states[nextStateIdx++] = new AccentViterbiState
                        {
                            State = state,
                            Score = em,
                            BestPrevStateIndex = -1,
                            FvIndex = fvIndex,
                            EmissionScore = em,
                            IsAllowedFlag = MatchesOracle(fvIndex),
                            HasAllowedPrev = true,
                            ValidPrevStateIndices = [],
                        };
                    }
                }

                void PopulateFirstCol(bool restrictToOracle)
                {
                    for (int i = 0; i < numFvs; ++i)
                    {
                        if (IsCandidateAllowed(i, restrictToOracle) &&
                            JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i))
                        {
                            float em = GetEmission(accentLabel, i);
                            var state = new JapaneseAccentState(true, JapaneseAccentLabels.DecodeAccentDownPitch((byte)i),
                                                                false);
                            AppendInitialState(state, i, em);
                        }
                    }
                    bool needNonPhraseStart =
                        nextStateIdx == colOffset ||
                        (forViz && hasOracleConstraint &&
                         !JapaneseAccentLabels.DecodeAccentPhraseStart((byte)oracleFvIndex) &&
                         oracleFvIndex < numFvs && accentLabel.IsAllowed(oracleFvIndex));
                    if (needNonPhraseStart)
                    {
                        bool colWasEmpty = nextStateIdx == colOffset;
                        for (int i = 0; i < numFvs; ++i)
                        {
                            if (IsCandidateAllowed(i, restrictToOracle) &&
                                (colWasEmpty || !JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i)))
                            {
                                float em = GetEmission(accentLabel, i);
                                var state = new JapaneseAccentState(JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i),
                                                                    JapaneseAccentLabels.DecodeAccentDownPitch((byte)i),
                                                                    false);
                                AppendInitialState(state, i, em);
                            }
                        }
                    }
                }

                if (!forViz)
                {
                    PopulateFirstCol(hasOracleConstraint);
                    if (nextStateIdx == colOffset && hasOracleConstraint)
                    {
                        PopulateFirstCol(restrictToOracle: false);
                    }
                }
                else
                {
                    PopulateFirstCol(restrictToOracle: false);
                    bool anyAllowed = false;
                    for (int s = colOffset; s < nextStateIdx; ++s)
                    {
                        if (states[s].IsAllowed) anyAllowed = true;
                    }
                    if (!anyAllowed)
                    {
                        for (int s = colOffset; s < nextStateIdx; ++s)
                        {
                            states[s].IsAllowedFlag = true;
                        }
                    }
                }
            }
            else
            {
                int prevColOffset = trellis.Columns[subnodeIdx - 1].Offset;
                int prevColSize = trellis.Columns[subnodeIdx - 1].Size;

                float maxAllowedPrevScore = forViz ? -1e9f : states[prevColOffset].Score;
                float maxAnyPrevScore = states[prevColOffset].Score;
                for (int prevIdx = 0; prevIdx < prevColSize; ++prevIdx)
                {
                    ref AccentViterbiState prevState = ref states[prevColOffset + prevIdx];
                    if (forViz)
                    {
                        if (prevState.Score > maxAnyPrevScore)
                        {
                            maxAnyPrevScore = prevState.Score;
                        }
                    }
                    if (prevState.IsAllowed && prevState.Score > maxAllowedPrevScore)
                    {
                        maxAllowedPrevScore = prevState.Score;
                    }
                }

                int firstNullMoraCount = 0;
                int lastNullMoraCount = 0;
                if (computeEdgeFeatures && prevHadNulls)
                {
                    firstNullMoraCount = JapaneseMoras.LengthInMora(firstNull.Current.Pron.Span);
                    lastNullMoraCount = firstNull == lastNull
                        ? firstNullMoraCount
                        : JapaneseMoras.LengthInMora(lastNull.Current.Pron.Span);
                    if (toNullScores.Length < prevColSize) toNullScores = new float?[prevColSize];
                    Array.Clear(toNullScores, 0, prevColSize);
                }

                // Captured copies of iterators (lambdas cannot capture by ref).
                SubNodesIterator<SubNodeT> prevItCopy = prevIt;
                SubNodesIterator<SubNodeT> currIt = it;
                SubNodesIterator<SubNodeT> firstNullCopy = firstNull;
                SubNodesIterator<SubNodeT> lastNullCopy = lastNull;
                bool prevHadNullsCopy = prevHadNulls;
                int prevMoraCountCopy = prevMoraCount;
                float?[] toNullScoresCopy = toNullScores;

                void PopulateNextCol(bool restrictToOracle)
                {
                    for (int i = 0; i < numFvs; ++i)
                    {
                        if (!IsCandidateAllowed(i, restrictToOracle)) continue;
                        bool phraseStart = JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i);
                        byte type = JapaneseAccentLabels.DecodeAccentDownPitch((byte)i);
                        float em = GetEmission(accentLabel, i);

                        void AddState(bool isAfter)
                        {
                            var state = new JapaneseAccentState(phraseStart, type, isAfter);
                            float bestAllowedScore = -1e9f;
                            int bestAllowedPrevIdx = -1;
                            float bestAnyScore = -1e9f;
                            int bestAnyPrevIdx = -1;
                            List<int>? validPrevIndices = forViz ? [] : null;
                            float? fromNullScore = null;

                            for (int prevIdx = 0; prevIdx < prevColSize; ++prevIdx)
                            {
                                ref AccentViterbiState prevState = ref states[prevColOffset + prevIdx];
                                if (!prevState.State.CanTransitionTo(state))
                                {
                                    continue;
                                }
                                bool inAllowedBeam =
                                    prevState.IsAllowed &&
                                    ((hasOracleConstraint && i == oracleFvIndex) ||
                                     prevState.Score >= maxAllowedPrevScore - kBeamWidth);
                                if (!forViz)
                                {
                                    if (!inAllowedBeam) continue;
                                }
                                else
                                {
                                    bool inAnyBeam = prevState.Score >= maxAnyPrevScore - kBeamWidth;
                                    if (!inAllowedBeam && !inAnyBeam) continue;
                                }

                                float edgeFeatureScores = 0.0f;
                                if (computeEdgeFeatures)
                                {
                                    if (!prevHadNullsCopy)
                                    {
                                        // Adjacent labeled subnodes: compute a→b edge features.
                                        edgeFeatureScores = accentFeatureExtractor!.ScoreEdge(
                                            prevItCopy.Current, prevMoraCountCopy, prevState.State, currIt.Current,
                                            currMoraCount, state);
                                    }
                                    else
                                    {
                                        // Null subnodes intervene: compute a→null[0] and
                                        // null[-1]→b edge features instead.
                                        if (!toNullScoresCopy[prevIdx].HasValue)
                                        {
                                            toNullScoresCopy[prevIdx] = accentFeatureExtractor!.ScoreEdge(
                                                prevItCopy.Current, prevMoraCountCopy, prevState.State,
                                                firstNullCopy.Current, firstNullMoraCount,
                                                JapaneseAccentState.Null());
                                        }
                                        if (!fromNullScore.HasValue)
                                        {
                                            fromNullScore = accentFeatureExtractor!.ScoreEdge(
                                                lastNullCopy.Current, lastNullMoraCount, JapaneseAccentState.Null(),
                                                currIt.Current, currMoraCount, state);
                                        }
                                        edgeFeatureScores = toNullScoresCopy[prevIdx]!.Value + fromNullScore.Value;
                                    }
                                }

                                float cand = prevState.Score + edgeFeatureScores + em;
                                if (inAllowedBeam && (bestAllowedPrevIdx == -1 || cand > bestAllowedScore))
                                {
                                    bestAllowedScore = cand;
                                    bestAllowedPrevIdx = prevIdx;
                                }
                                if (forViz)
                                {
                                    if (bestAnyPrevIdx == -1 || cand > bestAnyScore)
                                    {
                                        bestAnyScore = cand;
                                        bestAnyPrevIdx = prevIdx;
                                    }
                                    validPrevIndices!.Add(prevIdx);
                                }
                            }

                            if (!forViz)
                            {
                                if (bestAllowedPrevIdx != -1)
                                {
                                    states[nextStateIdx++] = new AccentViterbiState
                                    {
                                        State = state,
                                        Score = bestAllowedScore,
                                        BestPrevStateIndex = bestAllowedPrevIdx,
                                        IsAllowedFlag = true,
                                    };
                                }
                            }
                            else
                            {
                                if (bestAnyPrevIdx != -1)
                                {
                                    bool hasAllowedPrev = bestAllowedPrevIdx != -1;
                                    states[nextStateIdx++] = new AccentViterbiState
                                    {
                                        State = state,
                                        Score = hasAllowedPrev ? bestAllowedScore : bestAnyScore,
                                        BestPrevStateIndex = hasAllowedPrev ? bestAllowedPrevIdx : bestAnyPrevIdx,
                                        FvIndex = i,
                                        EmissionScore = em,
                                        IsAllowedFlag = hasAllowedPrev && MatchesOracle(i),
                                        HasAllowedPrev = hasAllowedPrev,
                                        ValidPrevStateIndices = validPrevIndices,
                                    };
                                }
                            }
                        }

                        if (phraseStart || type > 0)
                        {
                            AddState(false);
                        }
                        else
                        {
                            AddState(false);
                            AddState(true);
                        }
                    }
                }

                if (!forViz)
                {
                    PopulateNextCol(hasOracleConstraint);
                    if (nextStateIdx == colOffset && hasOracleConstraint)
                    {
                        PopulateNextCol(restrictToOracle: false);
                    }
                }
                else
                {
                    PopulateNextCol(restrictToOracle: false);
                    bool anyAllowed = false;
                    for (int s = colOffset; s < nextStateIdx; ++s)
                    {
                        if (states[s].IsAllowed) anyAllowed = true;
                    }
                    if (!anyAllowed)
                    {
                        for (int s = colOffset; s < nextStateIdx; ++s)
                        {
                            if (states[s].HasAllowedPrev)
                            {
                                states[s].IsAllowedFlag = true;
                            }
                        }
                    }
                }
            }

            if (forViz)
            {
                if (nextStateIdx == colOffset)
                {
                    trellis.ColumnsSize = 0;
                    return trellis;
                }
                bool withNulls = prevIt != end && prevHadNulls;
                trellis.Columns[subnodeIdx] = new AccentTrellisColumn
                {
                    Offset = colOffset,
                    Size = nextStateIdx - colOffset,
                    Node = it.Node,
                    SubNodeIndex = it.SubNodeIndex,
                    FirstNullNode = withNulls ? firstNull.Node : null,
                    FirstNullSubNodeIndex = withNulls ? firstNull.SubNodeIndex : 0,
                    LastNullNode = withNulls ? lastNull.Node : null,
                    LastNullSubNodeIndex = withNulls ? lastNull.SubNodeIndex : 0,
                };
            }
            else
            {
                // Every subnode has (phrase_start=false, type=0) as a valid label,
                // which is reachable from any predecessor state, so the trellis
                // should never be empty here.
                Status.RetCheck(nextStateIdx > colOffset);
                trellis.Columns[subnodeIdx] = new AccentTrellisColumn
                {
                    Offset = colOffset, Size = nextStateIdx - colOffset,
                };
            }
            prevIt = it;
            prevMoraCount = currMoraCount;
            firstNull = lastNull = end;
            it.Increment();
            prevHadNulls = AdvanceToNextLabeledSubnode(ref it, end, ref firstNull, ref lastNull);
        }

        float bestFinalScore = -1e9f;
        int bestFinalIdx = -1;
        int lastIdx = subnodesSize - 1;
        int lastColOffset = trellis.Columns[lastIdx].Offset;
        int lastColSize = trellis.Columns[lastIdx].Size;
        for (int i = 0; i < lastColSize; ++i)
        {
            ref AccentViterbiState state = ref states[lastColOffset + i];
            if (!state.IsAllowed) continue;
            if (bestFinalIdx == -1 || state.Score > bestFinalScore)
            {
                bestFinalScore = state.Score;
                bestFinalIdx = i;
            }
        }
        trellis.BestFinalStateIndex = bestFinalIdx;
        return trellis;
    }
}
