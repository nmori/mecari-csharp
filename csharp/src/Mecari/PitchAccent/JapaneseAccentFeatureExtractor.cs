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

// C# port of mecari/pitch_accent/japanese_accent_feature_extractor.h/.cc.
//
// C++ -> C# mapping:
//   const std::vector<JapaneseNodeMecari*>& -> IReadOnlyList<JapaneseNodeMecari>
//   std::string features / EdgeFeatures     -> List<byte[]> (UTF-8 keys; the
//     feature ids are fingerprints of exactly the C++ key bytes).
//   std::array<absl::string_view, N> (templated N) -> ReadOnlyMemory<byte>[]
//     with N as a parameter.
//   ExtractEdgeFeatures / ScoreEdge (const BaseJapaneseSubNode&) -> generic
//     over the sub-node struct.

using System.Text;
using Mecari.CounterSuffix;
using Mecari.Deps.Abseil;
using Mecari.Deps.Re2;
using Subako.Nlp.StructuredPerceptron;
using Fbs = global::mecari;

namespace Mecari.PitchAccent;

public class JapaneseAccentFeatureExtractor
{
    public const uint LatestVersion = 2;

    private FeatureIndexer? _ownedFeatureIndexer;
    private BaseFeatureIndexer? _featureIndexer;
    private readonly Fbs.JapaneseAccentFeatureExtractorConfig? _config;
    private readonly SuffixWordVerbalizer? _suffixWordVerbalizer;
    private EdgeWeightCache? _edgeWeightCache;

    public JapaneseAccentFeatureExtractor()
    {
    }

    // `data` (its ByteBuffer) must stay alive while the extractor is used.
    public JapaneseAccentFeatureExtractor(Fbs.JapaneseAccentFeatureExtractorData data,
                                          SuffixWordVerbalizer? suffixWordVerbalizer)
    {
        _ownedFeatureIndexer = FeatureIndexer.New(data.Indexer);
        _featureIndexer = _ownedFeatureIndexer;
        _config = data.Config;
        _suffixWordVerbalizer = suffixWordVerbalizer;
        _edgeWeightCache = BuildEdgeWeightCache();
    }

    public JapaneseAccentFeatureExtractor(BaseFeatureIndexer? featureIndexer,
                                          Fbs.JapaneseAccentFeatureExtractorConfig? config,
                                          SuffixWordVerbalizer? suffixWordVerbalizer)
    {
        _featureIndexer = featureIndexer;
        _config = config;
        _suffixWordVerbalizer = suffixWordVerbalizer;
    }

    public virtual void PopulateAccentLabelFeatures(JapaneseLatticeMecari lattice,
                                                    IReadOnlyList<JapaneseNodeMecari> nodes)
    {
        var beginRuleIterator = new JapaneseAccentPhraseBeginRuleIterator();
        var keyBuf = new ByteStringBuilder(128);
        var fvecBuf = new List<IndexedFloatFeature>(128);
        int questionNodeIndex = QuestionNodeIndex(nodes);
        for (int i = 0; i < nodes.Count; ++i)
        {
            PopulateNodeAccentLabelFeatures(lattice, nodes, i, questionNodeIndex, ref beginRuleIterator, keyBuf,
                                            fvecBuf);
        }
    }

    public BaseFeatureIndexer? Indexer => _featureIndexer;

    // C++ `EdgeFeatures` (`absl::InlinedVector<std::string, 8>`).
    public static void ExtractEdgeFeatures<TSubNode>(in TSubNode fromSubnode, JapaneseAccentState fromState,
                                                     in TSubNode toSubnode, JapaneseAccentState toState,
                                                     List<byte[]> edgeFeatures)
        where TSubNode : struct, IJapaneseSubNode
    {
        edgeFeatures.Clear();

        int fromMoraCount = JapaneseMoras.LengthInMora(fromSubnode.Pron.Span);
        int toMoraCount = JapaneseMoras.LengthInMora(toSubnode.Pron.Span);

        Span<byte> buf = stackalloc byte[64];
        // 1. State transition feature.
        edgeFeatures.Add(buf[..FormatStateTransitionFeature(buf, fromState, toState)].ToArray());

        // 2. Mora length + state transition feature.
        edgeFeatures.Add(
            buf[..FormatMoraStateTransitionFeature(buf, fromMoraCount, fromState, toMoraCount, toState)].ToArray());

        // 3. Dictionary lexical accent compatibility feature.
        foreach (byte lexAccentFrom in fromSubnode.LexAccentType)
        {
            foreach (byte lexAccentTo in toSubnode.LexAccentType)
            {
                edgeFeatures.Add(buf[..FormatLexAccentTransitionFeature(buf, fromMoraCount, lexAccentFrom, fromState,
                                                                         toMoraCount, lexAccentTo, toState)]
                                     .ToArray());
            }
        }
    }

    public static void ExtractEdgeFeatures<TSubNode>(SubNodesIterator<TSubNode> fromIt, JapaneseAccentState fromState,
                                                     SubNodesIterator<TSubNode> toIt, JapaneseAccentState toState,
                                                     List<byte[]> edgeFeatures)
        where TSubNode : struct, IJapaneseSubNode =>
        ExtractEdgeFeatures(fromIt.Current, fromState, toIt.Current, toState, edgeFeatures);

    // Computes the total linear model score for an edge transition without
    // allocating intermediate feature strings.
    public float ScoreEdge<TSubNode>(in TSubNode fromSubnode, int fromMoraCount, JapaneseAccentState fromState,
                                     in TSubNode toSubnode, int toMoraCount, JapaneseAccentState toState)
        where TSubNode : struct, IJapaneseSubNode
    {
        Span<byte> buf = stackalloc byte[64];
        float score;
        EdgeWeightCache? cache = _edgeWeightCache;
        int fromIdx = cache != null ? GetCachedMoraStateIndex(fromMoraCount, fromState) : -1;
        int toIdx = fromIdx >= 0 ? GetCachedMoraStateIndex(toMoraCount, toState) : -1;
        if (fromIdx >= 0 && toIdx >= 0)
        {
            score = cache!.MoraStateWeights[fromIdx * NumCachedMoraStates + toIdx];
        }
        else
        {
            score = ScoreFeature(buf[..FormatStateTransitionFeature(buf, fromState, toState)]) +
                    ScoreFeature(buf[..FormatMoraStateTransitionFeature(buf, fromMoraCount, fromState, toMoraCount,
                                                                         toState)]);
        }

        LexicalAccentTypes fromLex = fromSubnode.LexAccentType;
        LexicalAccentTypes toLex = toSubnode.LexAccentType;
        if (fromLex.IsEmpty || toLex.IsEmpty)
        {
            return score;
        }

        foreach (byte lexAccentFrom in fromLex)
        {
            int lexFromIdx = cache != null ? GetCachedLexMoraStateIndex(fromMoraCount, lexAccentFrom, fromState) : -1;
            foreach (byte lexAccentTo in toLex)
            {
                int lexToIdx = lexFromIdx >= 0 ? GetCachedLexMoraStateIndex(toMoraCount, lexAccentTo, toState) : -1;
                if (lexFromIdx >= 0 && lexToIdx >= 0)
                {
                    score += cache!.LexMoraStateWeights[lexFromIdx * NumCachedLexMoraStates + lexToIdx];
                }
                else
                {
                    score += ScoreFeature(buf[..FormatLexAccentTransitionFeature(
                        buf, fromMoraCount, lexAccentFrom, fromState, toMoraCount, lexAccentTo, toState)]);
                }
            }
        }

        return score;
    }

    public Fbs.JapaneseAccentFeatureExtractorConfig? Config => _config;

    // C++ `status()`: null when OK.
    public virtual StatusException? StatusError => _featureIndexer!.StatusError;

    // Throws the current status if it is not OK.
    public void CheckStatus()
    {
        if (StatusError is { } e) throw new StatusException(e.Code, e.Message, e);
    }

    public void SetFeatureIndexer(BaseFeatureIndexer? indexer)
    {
        _featureIndexer = indexer;
        _ownedFeatureIndexer = null;
        _edgeWeightCache = null;
    }

    public bool CollectOnly { get; set; }

    // NOTE: Private, exposed for `JapaneseAnalyzerWithLinearAccentScorerForTrain`
    // only.
    //
    // Allocates `2 * (num_moras + 1)` feature vectors for the subnode.
    //
    // There are `num_moras + 1` possible pitch accent positions in Tokyo
    // Japanese, where position `0` indicates no pitch rise.
    //
    // For each pitch accent position, there are 2 feature vectors,
    // indicating `phrase_start` true and false respectively.
    public static void InitFeatureVectors(IReadOnlyList<ReadOnlyMemory<byte>> moras,
                                          JapaneseAccentPhraseBeginRule beginRule, JapaneseLatticeMecari lattice,
                                          ref JapaneseSubNodeWithAccentLabel subnode)
    {
        int numMoras = moras.Count;
        if (subnode.AccentLabel == null)
        {
            subnode.AccentLabel = lattice.MutableAllocator().New<AccentLabel>();
        }
        else if (subnode.AccentLabel.HasOracleAccent)
        {
            if (subnode.AccentLabel.OracleType > numMoras)
            {
                throw Status.InvalidArgument(
                    $"oracle accent type ({subnode.AccentLabel.OracleType}) is greater than the number of moras ({numMoras})");
            }
        }

        AccentLabel accentLabel = subnode.AccentLabel;
        List<ArraySegment<IndexedFloatFeature>> featureVectors = accentLabel.MutableFeatureVectors;
        int newSize = 2 * (numMoras + 1);

        bool IsAllowed(byte i)
        {
            switch (beginRule)
            {
                case JapaneseAccentPhraseBeginRule.Any:
                    break;
                case JapaneseAccentPhraseBeginRule.Required:
                    if (!JapaneseAccentLabels.DecodeAccentPhraseStart(i)) return false;
                    break;
                case JapaneseAccentPhraseBeginRule.Forbidden:
                    if (JapaneseAccentLabels.DecodeAccentPhraseStart(i)) return false;
                    break;
            }
            byte downPitch = JapaneseAccentLabels.DecodeAccentDownPitch(i);
            return downPitch == 0 || JapaneseAllowedAccentLabels.IsPossibleDownPitchMora(moras[downPitch - 1].Span);
        }

        featureVectors.Clear();
        for (int i = 0; i < newSize; ++i)
        {
            featureVectors.Add(IsAllowed((byte)i) ? AccentLabelSentinels.AllowedSentinelSpan() : default);
        }

        if (!lattice.IsDebug) return;
        SubNodeLinearAccentLabelDebug debug = accentLabel.AllocateDebug();
        List<List<DebugFeature>> dfeatureVectors = debug.DebugFeatureVectors;
        int prevDsize = dfeatureVectors.Count;
        int remDsize = Math.Min(prevDsize, newSize);
        if (prevDsize > newSize)
        {
            dfeatureVectors.RemoveRange(newSize, prevDsize - newSize);
        }
        else
        {
            for (int i = prevDsize; i < newSize; ++i) dfeatureVectors.Add([]);
        }
        for (int i = 0; i < remDsize; ++i)
        {
            dfeatureVectors[i].Clear();
        }
    }

    private float ScoreFeature(ReadOnlySpan<byte> key)
    {
        uint tid = _featureIndexer!.Id(key);
        if (tid != IndexedFloatFeature.InvalidIndex)
        {
            return _featureIndexer.GetWeight(tid);
        }
        return 0.0f;
    }

    private void PopulateNodeAccentLabelFeatures(JapaneseLatticeMecari lattice, IReadOnlyList<JapaneseNodeMecari> nodes,
                                                 int index, int questionNodeIndex,
                                                 ref JapaneseAccentPhraseBeginRuleIterator beginRuleIterator,
                                                 ByteStringBuilder key, List<IndexedFloatFeature> fvecBuf)
    {
        // We re-use a key string buffer for all nodes for performance.
        JapaneseNodeMecari node = nodes[index];
        var allocator = lattice.MutableAllocator();

        for (int subnodeIndex = 0; subnodeIndex < node.SubNodes.Count; ++subnodeIndex)
        {
            ref JapaneseSubNodeWithAccentLabel subnode = ref node.SubNodes[subnodeIndex];
            JapaneseAccentPhraseBeginRule beginRule = beginRuleIterator.Advance(subnode.Pron.Span);
            if (!JapaneseAllowedAccentLabels.ShouldConsiderPitchAccent(subnode.Pron.Span)) continue;

            List<ReadOnlyMemory<byte>> moras = JapaneseMoras.SplitIntoMoras(subnode.Pron);
            if (moras.Count == 0) continue;
            int numMoras = moras.Count;

            try
            {
                InitFeatureVectors(moras, beginRule, lattice, ref subnode);
            }
            catch (StatusException e)
            {
                // absl::StatusBuilder `<<` annotation.
                throw new StatusException(
                    e.Code, $"{e.Message}; \nin [{node.DebugString()}] (subnode {subnodeIndex})", e);
            }
            AccentLabel accentLabel = subnode.AccentLabel!;
            if (!accentLabel.HasNonnullFeatureVectors()) continue;

            List<byte[]> features = GetAccentLabelFeatures(_config!.Value.Version, _suffixWordVerbalizer, lattice,
                                                           nodes, index, subnodeIndex, moras, questionNodeIndex);
            List<DebugFeature>? dfvec = null;

            int numFeatureVectors = accentLabel.FeatureVectorsSize;
            for (int i = 0; i < numFeatureVectors; ++i)
            {
                if (!accentLabel.IsAllowed(i)) continue;  // Illegal accent
                if (lattice.IsDebug && accentLabel.HasDebug)
                {
                    dfvec = accentLabel.MutableDebug!.DebugFeatureVectors[i];
                }
                fvecBuf.Clear();

                bool accentPhraseBegin = JapaneseAccentLabels.DecodeAccentPhraseStart((byte)i);
                int downPitchPos = JapaneseAccentLabels.DecodeAccentDownPitch((byte)i);
                foreach (byte[] feature in features)
                {
                    key.Clear();
                    key.Append("AL:"u8);
                    if (accentPhraseBegin) key.Append("^"u8);
                    key.Append(downPitchPos == 0 ? downPitchPos : downPitchPos - numMoras - 1);
                    key.Append(":"u8).Append(feature);
                    uint id = _featureIndexer!.Id(key.Span);
                    if (id != IndexedFloatFeature.InvalidIndex)
                    {
                        const float w = 1.0f;
                        if (!CollectOnly)
                        {
                            fvecBuf.Add(new IndexedFloatFeature(id, w));
                        }
                        dfvec?.Add(new DebugFeature { Key = key.ToArray(), Value = w, Index = id, Score = 0 });
                    }
                }

                if (!CollectOnly)
                {
                    int n = fvecBuf.Count;
                    if (n == 0)
                    {
                        accentLabel.SetFeatureVector(i, AccentLabelSentinels.AllowedSentinelSpan());
                    }
                    else
                    {
                        ArraySegment<IndexedFloatFeature> featuresAlloc = allocator.New<IndexedFloatFeature>(n);
                        for (int k = 0; k < n; ++k) featuresAlloc[k] = fvecBuf[k];
                        accentLabel.SetFeatureVector(i, featuresAlloc);
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------------
    // Feature extraction helpers (C++ anonymous namespace).

    private static readonly Lazy<Re2Regex> PunctRe = new(() => new Re2Regex(@"\pP"));

    // Returns the node index denoting the question marker (e.g. the question mark
    // or "<xx>か"). Returns 0 if it's not a question.
    internal static int QuestionNodeIndex(IReadOnlyList<JapaneseNodeMecari> nodes)
    {
        int index = nodes.Count - 1, questionNodeIndex = 0;
        for (; index >= 0; --index)
        {
            ReadOnlySpan<byte> surface = nodes[index].Surface.Span;
            if (!Re2Regex.FullMatch(surface, PunctRe.Value))
            {
                break;
            }
            else if (questionNodeIndex > 0 || surface.SequenceEqual("?"u8) || surface.SequenceEqual("？"u8))
            {
                questionNodeIndex = index;
            }
        }
        if (questionNodeIndex > 0) return questionNodeIndex;
        if (index < 0) return 0;
        if (nodes[index].Surface.Span.SequenceEqual("か"u8) && index >= 1 &&
            (nodes[index - 1].Surface.Span.SequenceEqual("ます"u8) ||
             nodes[index - 1].Surface.Span.SequenceEqual("です"u8)))
        {
            return index;
        }
        return 0;
    }

    private static void AddQuestionFeatures(IReadOnlyList<JapaneseNodeMecari> nodes, int nodeIndex,
                                            int questionNodeIndex, List<byte[]> features, ByteStringBuilder b)
    {
        JapaneseNodeMecari node = nodes[nodeIndex];

        void AddFeature(ReadOnlySpan<byte> feature, int questionIndex)
        {
            const int kContextSize = 6;
            if (nodeIndex < kContextSize)
            {
                features.Add(b.Clear().Append(feature).Append(nodeIndex).Append("_W:"u8).Append(node.Surface.Span)
                              .Append("_P:"u8).Append(node.ConcatPron()).ToArray());
            }
            // C++ compares `size_t node_index >= int (question_index - 6)`: a
            // negative right-hand side converts to a huge unsigned value.
            int threshold = questionIndex - kContextSize;
            if (threshold >= 0 && nodeIndex >= threshold)
            {
                features.Add(b.Clear().Append(feature).Append(nodeIndex - questionIndex).Append("_W:"u8)
                              .Append(node.Surface.Span).Append("_P:"u8).Append(node.ConcatPron()).ToArray());
            }
        }

        ReadOnlySpan<byte> questionSurface = nodes[questionNodeIndex].Surface.Span;
        if (questionSurface.SequenceEqual("?"u8) || questionSurface.SequenceEqual("？"u8))
        {
            AddFeature("Q"u8, questionNodeIndex);
            if (questionNodeIndex >= 1 && questionNodeIndex - 1 < nodes.Count)
            {
                byte[] f = Concat("Q("u8, nodes[questionNodeIndex - 1].Surface.Span, ")"u8);
                AddFeature(f, questionNodeIndex);
            }
        }
        else
        {
            // Count from the unwritten question mark.
            AddFeature("Q"u8, questionNodeIndex + 1);
            byte[] f = Concat("Q("u8, questionSurface, ")"u8);
            AddFeature(f, questionNodeIndex + 1);
        }
    }

    internal static List<byte[]> GetAccentLabelFeatures(uint version, SuffixWordVerbalizer? suffixWordVerbalizer,
                                                        JapaneseLatticeMecari lattice,
                                                        IReadOnlyList<JapaneseNodeMecari> nodes, int index,
                                                        int subnodeIndex, IReadOnlyList<ReadOnlyMemory<byte>> moras,
                                                        int questionNodeIndex)
    {
        JapaneseNodeMecari node = nodes[index];
        ref JapaneseSubNodeWithAccentLabel subnode = ref node.SubNodes[subnodeIndex];
        var features = new List<byte[]>(128);
        var b = new ByteStringBuilder(128);
        int numMoras = moras.Count;
        ReadOnlySpan<byte> surface = node.Surface.Span;
        ReadOnlySpan<byte> pron = subnode.Pron.Span;
        LexicalAccentTypes lexAccentTypes = subnode.LexAccentType;

        if (questionNodeIndex > 0)
        {
            AddQuestionFeatures(nodes, index, questionNodeIndex, features, b);
        }

        if (JapaneseUtil.IsNumber(surface))
        {
            features.Add("N"u8.ToArray());
        }

        if (suffixWordVerbalizer != null && node.SubNodes.Count == 1)
        {
            if (suffixWordVerbalizer.TryGetCounterSuffixType(surface, node.SubNodes[0].Pron.Span,
                                                             out ReadOnlySpan<byte> counterSuffixType))
            {
                features.Add("C"u8.ToArray());
                features.Add(Concat("C:"u8, counterSuffixType));
            }
        }

        if (JapaneseUtil.IsSpecialSound(pron))
        {
            features.Add("SP"u8.ToArray());
        }

        // First / last / penultimate / antepenultimate lexical accent type
        foreach (byte lexAccentType in lexAccentTypes)
        {
            if (lexAccentType == 0)
            {
                features.Add("LA:0"u8.ToArray());
            }
            else if (lexAccentType == numMoras)
            {
                features.Add("LA:-1"u8.ToArray());
            }
            else if (lexAccentType == numMoras - 1 && numMoras >= 2)
            {
                features.Add(Concat("LA:-2_"u8, moras[numMoras - 2].Span, moras[numMoras - 1].Span));
            }
            else if (lexAccentType == numMoras - 2 && numMoras >= 3)
            {
                features.Add(Concat("LA:-3_"u8, moras[numMoras - 3].Span, moras[numMoras - 2].Span));
            }
        }

        // Each mora
        for (int i = 0; i < numMoras; ++i)
        {
            features.Add(b.Clear().Append("M-"u8).Append(numMoras - i).Append(":"u8).Append(moras[i].Span).ToArray());
        }

        // Last 2 moras
        if (moras.Count > 2)
        {
            features.Add(Concat("M-2..-1:"u8, moras[numMoras - 2].Span, moras[numMoras - 1].Span));
        }

        // Number of moras × each mora
        byte[] nmFeature = b.Clear().Append("NM:"u8).Append(numMoras).ToArray();
        for (int i = 0; i < moras.Count; ++i)
        {
            features.Add(b.Clear().Append(nmFeature).Append("_M"u8).Append(i + 1).Append(":"u8).Append(moras[i].Span)
                          .ToArray());
        }
        foreach (byte lexAccentType in lexAccentTypes)
        {
            if (lexAccentType > moras.Count) continue;
            features.Add(b.Clear().Append(nmFeature).Append("_LEX"u8).Append(":"u8).Append(lexAccentType).ToArray());
        }
        features.Add(nmFeature);

        // Contextual features
        //
        // Feature engineering evals:
        // http://sheets/18RGTj1TbU9EIcmgiMcRTUe6qIZotSDTiSKSBVnQIBZ4

        // Surface features:
        //
        // W - node's surface
        // WLn - surface of the n'th left node
        //
        // The features are:
        // WL1 W

        byte[] nodeSurfaceFeature = Concat("W:"u8, surface);

        const int kNumLeftSurfaces = 1;
        var leftSurfaceFeatures = new byte[kNumLeftSurfaces][];
        {
            ReadOnlyMemory<byte>[] leftSurfaces = GetLeftSurfaces(nodes, index, kNumLeftSurfaces);
            for (int i = 0; i < kNumLeftSurfaces; ++i)
            {
                leftSurfaceFeatures[i] =
                    b.Clear().Append("WL"u8).Append(i + 1).Append(":"u8).Append(leftSurfaces[i].Span).ToArray();
            }
        }

        const int kNumRightSurfaces = 1;
        var rightSurfaceFeatures = new byte[kNumRightSurfaces][];
        ReadOnlyMemory<byte>[] rightSurfaces = GetRightSurfaces(nodes, index, kNumRightSurfaces);
        {
            for (int i = 0; i < kNumRightSurfaces; ++i)
            {
                rightSurfaceFeatures[i] =
                    b.Clear().Append("WR"u8).Append(i + 1).Append(":"u8).Append(rightSurfaces[i].Span).ToArray();
            }
        }

        // WL1
        features.Add(leftSurfaceFeatures[0]);

        // W
        features.Add(nodeSurfaceFeature);

        // WR1
        features.Add(rightSurfaceFeatures[0]);

        // Subnode pron and spelling features:
        //
        // P - subnode prone
        // PLn - pron of the n'th left subnode
        // PRn - pron of the n'th left subnode
        //
        // Similarly, S[LR]n are the corresponding subnode spelling features (using
        // `GetJapaneseSubNodeSpellingOrPron`).
        //
        // The features are:
        // PL2 PL1 PL2_PL1 PL1_P P P_PR1 PR1 PR2 PR1_PR2 PL1_P_PR1
        // SL2_PL2_SL1_PL1_S_P S_P_SR1_PR1_SR2_PR2 SL2_PL2_SL1_PL1_S_P_SR1_PR1
        // SL2_PL2_SL1_PL1_S_P_SR1_PR1_SR2_PR2

        byte[] subnodePronFeature = Concat("P:"u8, pron);
        byte[] subnodeSpellingFeature =
            Concat("S:"u8, BaseJapaneseNodes.GetJapaneseSubNodeSpellingOrPron(node, subnode).Span);

        const int kNumLeftProns = 2;
        var leftPronFeatures = new byte[kNumLeftProns][];
        var leftNmFeatures = new byte[kNumLeftProns][];
        var leftSpellingFeatures = new byte[kNumLeftProns][];
        {
            ReadOnlyMemory<byte>[] leftProns = GetLeftProns(nodes, index, subnodeIndex, kNumLeftProns);
            for (int i = 0; i < kNumLeftProns; ++i)
            {
                leftPronFeatures[i] = b.Clear().Append("PL"u8).Append(i + 1).Append(":"u8).Append(leftProns[i].Span)
                                       .ToArray();
                leftNmFeatures[i] =
                    b.Clear().Append("PL"u8).Append(i + 1).Append(":"u8).Append(leftProns[i].Length).ToArray();
            }
        }
        {
            ReadOnlyMemory<byte>[] leftSpellings = GetLeftSubnodeSpellings(nodes, index, subnodeIndex, kNumLeftProns);
            for (int i = 0; i < kNumLeftProns; ++i)
            {
                leftSpellingFeatures[i] =
                    b.Clear().Append("SL"u8).Append(i + 1).Append(":"u8).Append(leftSpellings[i].Span).ToArray();
            }
        }

        const int kNumRightProns = 2;
        var rightPronFeatures = new byte[kNumRightProns][];
        var rightNmFeatures = new byte[kNumRightProns][];
        var rightSpellingFeatures = new byte[kNumRightProns][];
        {
            ReadOnlyMemory<byte>[] rightProns = GetRightProns(nodes, index, subnodeIndex, kNumRightProns);
            for (int i = 0; i < kNumRightProns; ++i)
            {
                rightPronFeatures[i] = b.Clear().Append("PR"u8).Append(i + 1).Append(":"u8)
                                        .Append(rightProns[i].Span).ToArray();
                rightNmFeatures[i] =
                    b.Clear().Append("PR"u8).Append(i + 1).Append("NM:"u8).Append(rightProns[i].Length).ToArray();
            }
        }
        {
            ReadOnlyMemory<byte>[] rightSpellings =
                GetRightSubnodeSpellings(nodes, index, subnodeIndex, kNumRightProns);
            for (int i = 0; i < kNumRightProns; ++i)
            {
                rightSpellingFeatures[i] =
                    b.Clear().Append("SR"u8).Append(i + 1).Append(":"u8).Append(rightSpellings[i].Span).ToArray();
            }
        }

        // LEX x Pron
        foreach (byte lexAccentType in lexAccentTypes)
        {
            if (lexAccentType > moras.Count) continue;
            features.Add(b.Clear().Append(nmFeature).Append("_LEX"u8).Append(":"u8).Append(lexAccentType)
                          .Append("_"u8).Append(leftPronFeatures[0]).ToArray());
            features.Add(b.Clear().Append(nmFeature).Append("_LEX"u8).Append(":"u8).Append(lexAccentType)
                          .Append("_"u8).Append(rightPronFeatures[0]).ToArray());
        }

        // W x Pron
        features.Add(Concat(nodeSurfaceFeature, "_"u8, subnodePronFeature));
        features.Add(Concat(rightSurfaceFeatures[0], "_"u8, rightPronFeatures[0]));

        // PNMR1 for compound noun accent rule
        features.Add(leftNmFeatures[0]);
        features.Add(rightNmFeatures[0]);

        // PL1_P_PR1
        features.Add(b.Clear().Append(leftPronFeatures[0]).Append("_"u8).Append(subnodePronFeature).Append("_"u8)
                      .Append(rightPronFeatures[0]).ToArray());

        // PL2_PL1, (PL3_PL2_PL1, ...) (excluding all "sil"s)
        for (int len = 2; len <= kNumLeftProns; ++len)
        {
            bool allSil = true;
            for (int k = 0; k < len; ++k)
            {
                if (!leftPronFeatures[k].AsSpan().EndsWith("sil"u8))
                {
                    allSil = false;
                    break;
                }
            }
            if (allSil) continue;
            b.Clear();
            for (int k = len - 1; k >= 0; --k)
            {
                b.Append(leftPronFeatures[k]);
                if (k != 0) b.Append("_"u8);
            }
            features.Add(b.ToArray());
        }

        // PL1_P
        features.Add(Concat(leftPronFeatures[0], "_"u8, subnodePronFeature));

        if (version >= 1)
        {
            // SL2_PL2_SL1_PL1_S_P
            features.Add(b.Clear().Append(leftSpellingFeatures[1]).Append("_"u8).Append(leftPronFeatures[1])
                          .Append("_"u8).Append(leftSpellingFeatures[0]).Append("_"u8).Append(leftPronFeatures[0])
                          .Append("_"u8).Append(subnodeSpellingFeature).Append("_"u8).Append(subnodePronFeature)
                          .ToArray());
            // S_P_SR1_PR1_SR2_PR2
            features.Add(b.Clear().Append(subnodeSpellingFeature).Append("_"u8).Append(subnodePronFeature)
                          .Append("_"u8).Append(rightSpellingFeatures[0]).Append("_"u8).Append(rightPronFeatures[0])
                          .Append("_"u8).Append(rightSpellingFeatures[1]).Append("_"u8).Append(rightPronFeatures[1])
                          .ToArray());
            // SL2_PL2_SL1_PL1_S_P_SR1_PR1
            features.Add(b.Clear().Append(leftSpellingFeatures[1]).Append("_"u8).Append(leftPronFeatures[1])
                          .Append("_"u8).Append(leftSpellingFeatures[0]).Append("_"u8).Append(leftPronFeatures[0])
                          .Append("_"u8).Append(subnodeSpellingFeature).Append("_"u8).Append(subnodePronFeature)
                          .Append("_"u8).Append(rightSpellingFeatures[0]).Append("_"u8).Append(rightPronFeatures[0])
                          .ToArray());
            // SL2_PL2_SL1_PL1_S_P_SR1_PR1_SR2_PR2
            features.Add(b.Clear().Append(leftSpellingFeatures[1]).Append("_"u8).Append(leftPronFeatures[1])
                          .Append("_"u8).Append(leftSpellingFeatures[0]).Append("_"u8).Append(leftPronFeatures[0])
                          .Append("_"u8).Append(subnodeSpellingFeature).Append("_"u8).Append(subnodePronFeature)
                          .Append("_"u8).Append(rightSpellingFeatures[0]).Append("_"u8).Append(rightPronFeatures[0])
                          .Append("_"u8).Append(rightSpellingFeatures[1]).Append("_"u8).Append(rightPronFeatures[1])
                          .ToArray());
        }

        // PL1, PL2, ...
        for (int i = 0; i < kNumLeftProns; ++i) features.Add(leftPronFeatures[i]);

        // PR1_PR2, (PR1_PR2_PR3, ...)
        for (int len = 2; len <= kNumRightProns; ++len)
        {
            b.Clear();
            for (int k = 0; k < len; ++k)
            {
                if (k != 0) b.Append("_"u8);
                b.Append(rightPronFeatures[k]);
            }
            features.Add(b.ToArray());
        }

        // P_PR1
        features.Add(Concat(subnodePronFeature, "_"u8, rightPronFeatures[0]));

        // PR1, PR2, ...
        for (int i = 0; i < kNumRightProns; ++i) features.Add(rightPronFeatures[i]);

        // P
        features.Add(subnodePronFeature);

        // Code point category features (see char_category.h)
        //
        // C0 - category of the first code point of the node
        // C-1 - category of the last code point of the node
        // L1C-1 - category of the last code point of the previous node
        // R1C0 - category of the first code point of the next node
        //
        // The features are:
        // C0, C0_L1C-1, C-1_R1C0
        var charCategories = lattice.TextAnalysis.CharCategories;
        int surfaceBeginIndex = node.Begin;
        byte[]? c0 = null, cm1 = null, ch0 = null, chm1 = null;
        if (surfaceBeginIndex < node.End)
        {
            c0 = Concat("C0:"u8, charCategories.Slice(surfaceBeginIndex, surfaceBeginIndex + 1));
            ch0 = Concat("CH0:"u8, lattice.Slice(surfaceBeginIndex, surfaceBeginIndex + 1).Span);

            cm1 = Concat("C-1:"u8, charCategories.Slice(node.End - 1, node.End));
            chm1 = Concat("CH-1:"u8, lattice.Slice(node.End - 1, node.End).Span);
            features.Add(c0);
            features.Add(Concat(c0, "_"u8, nmFeature));
            features.Add(Concat(cm1, "_"u8, nmFeature));
        }
        // WC: Code point of the current node
        features.Add(Concat("WC:"u8, charCategories.Slice(node.Begin, node.End)));

        // L1
        byte[]? l1Cm1 = null, l1Chm1 = null;
        if (index > 0)
        {
            JapaneseNodeMecari prev = nodes[index - 1];
            int prevSurfaceBeginIndex = lattice.SkipWhitespaces(prev.Begin);
            if (prevSurfaceBeginIndex < prev.End)
            {
                l1Cm1 = Concat("L1C-1:"u8, charCategories.Slice(prev.End - 1, prev.End));
                l1Chm1 = Concat("L1CH-1:"u8, lattice.Slice(prev.End - 1, prev.End).Span);
            }
            // WL1C
            features.Add(Concat("WL1C:"u8, charCategories.Slice(prevSurfaceBeginIndex, prev.End)));
        }

        // L1C-1_C0
        if (c0 != null && l1Cm1 != null)
        {
            features.Add(Concat(l1Cm1, "_"u8, c0));
            features.Add(Concat(l1Cm1, "_"u8, nodeSurfaceFeature));
        }

        // L1CH-1_CH0, L1CH-1
        if (ch0 != null && l1Chm1 != null)
        {
            features.Add(Concat(l1Chm1, "_"u8, ch0));
            features.Add(l1Chm1);
        }

        byte[]? r1Ch0 = null, r1C0 = null;
        if (index + 1 < nodes.Count)
        {
            JapaneseNodeMecari next = nodes[index + 1];
            int nextSurfaceBeginIndex = lattice.SkipWhitespaces(next.Begin);
            if (nextSurfaceBeginIndex < next.End)
            {
                r1C0 = Concat("R1C0:"u8, charCategories.Slice(nextSurfaceBeginIndex, nextSurfaceBeginIndex + 1));
                r1Ch0 = Concat("R1CH0:"u8, lattice.Slice(nextSurfaceBeginIndex, nextSurfaceBeginIndex + 1).Span);
            }
            // WR1C
            features.Add(Concat("WR1C:"u8, charCategories.Slice(nextSurfaceBeginIndex, next.End)));
        }

        // CH-1_R1CH0. R1CH0
        if (chm1 != null && r1Ch0 != null)
        {
            features.Add(Concat(chm1, "_"u8, r1Ch0));
            features.Add(r1Ch0);
        }

        // C0_R1C0
        if (c0 != null && r1C0 != null)
        {
            features.Add(Concat(c0, "_"u8, r1C0));
            features.Add(Concat(nodeSurfaceFeature, "_"u8, r1C0));
        }

        // R2
        byte[]? r2C0 = null;
        if (index + 2 < nodes.Count)
        {
            JapaneseNodeMecari next = nodes[index + 2];
            int nextSurfaceBeginIndex = lattice.SkipWhitespaces(next.Begin);
            if (nextSurfaceBeginIndex < next.End)
            {
                r2C0 = Concat("R2C0:"u8, charCategories.Slice(nextSurfaceBeginIndex, nextSurfaceBeginIndex + 1));
                // C++ also builds an unused "R2CH0:" feature here.
            }
        }

        // C0_R2C0
        if (c0 != null && r2C0 != null) features.Add(Concat(c0, "_"u8, r2C0));

        // R1C0_R2C0, W_R2C0
        if (r1C0 != null && r2C0 != null)
        {
            features.Add(Concat(r1C0, "_"u8, r2C0));
            features.Add(Concat(rightSurfaceFeatures[0], "_"u8, r2C0));
        }

        return features;
    }

    // ---------------------------------------------------------------------
    // Edge feature formatting and the edge weight cache.

    // C++ `AppendUint`: decimal digits of `v`.
    private static int AppendUint(Span<byte> buf, int p, int v)
    {
        if (v < 10)
        {
            buf[p++] = (byte)('0' + v);
            return p;
        }
        Span<byte> tmp = stackalloc byte[24];
        int len = 0;
        while (v > 0)
        {
            tmp[len++] = (byte)('0' + (v % 10));
            v /= 10;
        }
        while (len > 0)
        {
            buf[p++] = tmp[--len];
        }
        return p;
    }

    // Returns the length written to `buf`.
    internal static int FormatStateTransitionFeature(Span<byte> buf, JapaneseAccentState fromState,
                                                     JapaneseAccentState toState)
    {
        int p = 0;
        p = AppendUint(buf, p, fromState.Id);
        buf[p++] = (byte)':';
        p = AppendUint(buf, p, toState.Id);
        return p;
    }

    internal static int FormatMoraStateTransitionFeature(Span<byte> buf, int fromMoraCount,
                                                         JapaneseAccentState fromState, int toMoraCount,
                                                         JapaneseAccentState toState)
    {
        int p = 0;
        p = AppendUint(buf, p, fromMoraCount);
        buf[p++] = (byte)'/';
        p = AppendUint(buf, p, fromState.Id);
        buf[p++] = (byte)':';
        p = AppendUint(buf, p, toMoraCount);
        buf[p++] = (byte)'/';
        p = AppendUint(buf, p, toState.Id);
        return p;
    }

    internal static int FormatLexAccentTransitionFeature(Span<byte> buf, int fromMoraCount, byte lexAccentFrom,
                                                         JapaneseAccentState fromState, int toMoraCount,
                                                         byte lexAccentTo, JapaneseAccentState toState)
    {
        int p = 0;
        p = AppendUint(buf, p, fromMoraCount);
        buf[p++] = (byte)'/';
        p = AppendUint(buf, p, lexAccentFrom);
        buf[p++] = (byte)'/';
        p = AppendUint(buf, p, fromState.Id);
        buf[p++] = (byte)':';
        p = AppendUint(buf, p, toMoraCount);
        buf[p++] = (byte)'/';
        p = AppendUint(buf, p, lexAccentTo);
        buf[p++] = (byte)'/';
        p = AppendUint(buf, p, toState.Id);
        return p;
    }

    private const int MaxCachedMoras = 7;
    private const int MaxCachedLexMoras = 5;

    // In the mora-state cache (Features 1 & 2), each `mora_count` has its regular
    // states plus `AfterDownPitch()` and `Null()`.
    private static int NumCachedMoraStatesForMoraCount(int moraCount) =>
        JapaneseAccentState.NumRegularStatesForMoraCount(moraCount) + 2;

    private static readonly int[] CachedMoraStateBaseOffsets = MakeCachedMoraStateBaseOffsets();

    private static int[] MakeCachedMoraStateBaseOffsets()
    {
        var offsets = new int[MaxCachedMoras + 2];
        int sum = 0;
        for (int m = 0; m <= MaxCachedMoras; ++m)
        {
            offsets[m] = sum;
            sum += NumCachedMoraStatesForMoraCount(m);
        }
        offsets[MaxCachedMoras + 1] = sum;
        return offsets;
    }

    private static readonly int NumCachedMoraStates = CachedMoraStateBaseOffsets[MaxCachedMoras + 1];

    // In the lexical cache (Feature 3), each (mora_count, lex_accent) pair has
    // its regular states plus `AfterDownPitch()`.
    private static int NumCachedLexStatesForMoraCount(int moraCount) =>
        JapaneseAccentState.NumRegularStatesForMoraCount(moraCount) + 1;

    // Lexical accent type in [0, mora_count] has `mora_count + 1` values.
    private static int NumCachedLexMoraStatesForMoraCount(int moraCount) =>
        (moraCount + 1) * NumCachedLexStatesForMoraCount(moraCount);

    private static readonly int[] CachedLexMoraStateBaseOffsets = MakeCachedLexMoraStateBaseOffsets();

    private static int[] MakeCachedLexMoraStateBaseOffsets()
    {
        var offsets = new int[MaxCachedLexMoras + 2];
        int sum = 0;
        for (int m = 1; m <= MaxCachedLexMoras; ++m)
        {
            offsets[m] = sum;
            sum += NumCachedLexMoraStatesForMoraCount(m);
        }
        offsets[MaxCachedLexMoras + 1] = sum;
        return offsets;
    }

    private static readonly int NumCachedLexMoraStates = CachedLexMoraStateBaseOffsets[MaxCachedLexMoras + 1];

    private static readonly int NumCachedUniqueStates = NumCachedMoraStatesForMoraCount(MaxCachedMoras);

    private static int GetCachedUniqueStateIndex(JapaneseAccentState state)
    {
        int kMaxRegular = JapaneseAccentState.NumRegularStatesForMoraCount(MaxCachedMoras);
        if (state.Id < kMaxRegular) return state.Id;
        if (state.IsAfterDownPitch) return kMaxRegular;
        if (state.IsNull) return kMaxRegular + 1;
        return -1;
    }

    private static JapaneseAccentState[] MakeCachedUniqueStates()
    {
        var states = new JapaneseAccentState[NumCachedUniqueStates];
        int kMaxRegular = JapaneseAccentState.NumRegularStatesForMoraCount(MaxCachedMoras);
        for (int s = 0; s < kMaxRegular; ++s)
        {
            states[s] = new JapaneseAccentState((byte)s);
        }
        states[kMaxRegular] = JapaneseAccentState.AfterDownPitch();
        states[kMaxRegular + 1] = JapaneseAccentState.Null();
        return states;
    }

    private static int GetCachedMoraStateIndex(int moraCount, JapaneseAccentState state)
    {
        if ((uint)moraCount > MaxCachedMoras) return -1;
        int baseOffset = CachedMoraStateBaseOffsets[moraCount];
        int numRegular = JapaneseAccentState.NumRegularStatesForMoraCount(moraCount);
        if (state.Id < numRegular) return baseOffset + state.Id;
        if (state.IsAfterDownPitch) return baseOffset + numRegular;
        if (state.IsNull) return baseOffset + numRegular + 1;
        return -1;
    }

    private static int GetCachedLexMoraStateIndex(int moraCount, byte lexAccent, JapaneseAccentState state)
    {
        if (moraCount < 1 || moraCount > MaxCachedLexMoras || lexAccent > moraCount)
        {
            return -1;
        }
        int numRegular = JapaneseAccentState.NumRegularStatesForMoraCount(moraCount);
        int localState;
        if (state.Id < numRegular)
        {
            localState = state.Id;
        }
        else if (state.IsAfterDownPitch)
        {
            localState = numRegular;
        }
        else
        {
            return -1;
        }
        int numStates = NumCachedLexStatesForMoraCount(moraCount);
        return CachedLexMoraStateBaseOffsets[moraCount] + lexAccent * numStates + localState;
    }

    private readonly record struct CachedMoraState(int Mora, JapaneseAccentState State, int UniqueStateIdx);

    private static CachedMoraState[] MakeCachedMoraStates()
    {
        var states = new CachedMoraState[NumCachedMoraStates];
        JapaneseAccentState[] uniqueStates = MakeCachedUniqueStates();
        for (int m = 0; m <= MaxCachedMoras; ++m)
        {
            foreach (JapaneseAccentState s in uniqueStates)
            {
                int idx = GetCachedMoraStateIndex(m, s);
                if (idx >= 0)
                {
                    states[idx] = new CachedMoraState(m, s, GetCachedUniqueStateIndex(s));
                }
            }
        }
        return states;
    }

    private readonly record struct CachedLexMoraState(int Mora, byte Lex, JapaneseAccentState State);

    private static CachedLexMoraState[] MakeCachedLexMoraStates()
    {
        var states = new CachedLexMoraState[NumCachedLexMoraStates];
        JapaneseAccentState[] uniqueStates = MakeCachedUniqueStates();
        for (int m = 1; m <= MaxCachedLexMoras; ++m)
        {
            for (int lex = 0; lex <= m; ++lex)
            {
                foreach (JapaneseAccentState s in uniqueStates)
                {
                    int idx = GetCachedLexMoraStateIndex(m, (byte)lex, s);
                    if (idx >= 0)
                    {
                        states[idx] = new CachedLexMoraState(m, (byte)lex, s);
                    }
                }
            }
        }
        return states;
    }

    // Flattened [from][to] weight tables.
    private sealed class EdgeWeightCache
    {
        public readonly float[] MoraStateWeights = new float[NumCachedMoraStates * NumCachedMoraStates];
        public readonly float[] LexMoraStateWeights = new float[NumCachedLexMoraStates * NumCachedLexMoraStates];
    }

    private EdgeWeightCache? BuildEdgeWeightCache()
    {
        if (_ownedFeatureIndexer == null || !_ownedFeatureIndexer.IsOk || _config == null ||
            _config.Value.Version < LatestVersion)
        {
            return null;
        }
        var cache = new EdgeWeightCache();

        JapaneseAccentState[] uniqueStates = MakeCachedUniqueStates();
        int numUnique = uniqueStates.Length;
        var stateTransWeights = new float[numUnique * numUnique];
        Span<byte> buf = stackalloc byte[64];
        for (int i = 0; i < numUnique; ++i)
        {
            for (int j = 0; j < numUnique; ++j)
            {
                stateTransWeights[i * numUnique + j] =
                    ScoreFeature(buf[..FormatStateTransitionFeature(buf, uniqueStates[i], uniqueStates[j])]);
            }
        }

        CachedMoraState[] moraStates = MakeCachedMoraStates();
        for (int i = 0; i < moraStates.Length; ++i)
        {
            CachedMoraState from = moraStates[i];
            for (int j = 0; j < moraStates.Length; ++j)
            {
                CachedMoraState to = moraStates[j];
                cache.MoraStateWeights[i * NumCachedMoraStates + j] =
                    stateTransWeights[from.UniqueStateIdx * numUnique + to.UniqueStateIdx] +
                    ScoreFeature(buf[..FormatMoraStateTransitionFeature(buf, from.Mora, from.State, to.Mora,
                                                                        to.State)]);
            }
        }

        CachedLexMoraState[] lexStates = MakeCachedLexMoraStates();
        for (int i = 0; i < lexStates.Length; ++i)
        {
            CachedLexMoraState from = lexStates[i];
            for (int j = 0; j < lexStates.Length; ++j)
            {
                CachedLexMoraState to = lexStates[j];
                cache.LexMoraStateWeights[i * NumCachedLexMoraStates + j] =
                    ScoreFeature(buf[..FormatLexAccentTransitionFeature(buf, from.Mora, from.Lex, from.State,
                                                                        to.Mora, to.Lex, to.State)]);
            }
        }

        return cache;
    }

    // ---------------------------------------------------------------------
    // Context helpers (C++ free function templates; visible for testing).

    // C++ `internal::PronValue`.
    internal static ReadOnlyMemory<byte> PronValue<TSubNode>(in TSubNode subnode)
        where TSubNode : struct, IJapaneseSubNode =>
        subnode.Pron.Span.StartsWith(SpecialProns.AnySilUtf8) ? AnySilBytes : subnode.Pron;

    private static readonly byte[] AnySilBytes = Encoding.UTF8.GetBytes(SpecialProns.AnySil);

    // C++ `internal::GetSubNodesRangePronValues<N>` over a forward range.
    private static ReadOnlyMemory<byte>[] GetSubNodesRangeValues<TSubNode>(SubNodesRange<TSubNode> range, int n,
                                                                          bool spelling)
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new ReadOnlyMemory<byte>[n];
        int count = 0;
        if (n > 0)
        {
            for (SubNodesIterator<TSubNode> it = range.Begin(), end = range.End(); it != end; it.Increment())
            {
                ref TSubNode subnode = ref it.Current;
                result[count++] = spelling
                    ? BaseJapaneseNodes.GetJapaneseSubNodeSpellingOrPron(it.Node, subnode)
                    : PronValue(subnode);
                if (count == n) break;
            }
        }
        while (count != n) result[count++] = AnySilBytes;
        return result;
    }

    // Reverse-range variant. Like C++, `it.Node` of a reverse iterator is the
    // node of its base iterator.
    private static ReadOnlyMemory<byte>[] GetSubNodesRangeValues<TSubNode>(ReverseSubNodesRange<TSubNode> range,
                                                                          int n, bool spelling)
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new ReadOnlyMemory<byte>[n];
        int count = 0;
        if (n > 0)
        {
            for (ReverseSubNodesIterator<TSubNode> it = range.Begin(), end = range.End(); it != end; it.Increment())
            {
                ref TSubNode subnode = ref it.Current;
                result[count++] = spelling
                    ? BaseJapaneseNodes.GetJapaneseSubNodeSpellingOrPron(it.Node, subnode)
                    : PronValue(subnode);
                if (count == n) break;
            }
        }
        while (count != n) result[count++] = AnySilBytes;
        return result;
    }

    public static ReadOnlyMemory<byte>[] GetLeftSurfaces<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                                   int nodeIndex, int n)
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new ReadOnlyMemory<byte>[n];
        int len = Math.Min(nodeIndex, n);
        for (int i = 0; i < len; ++i) result[i] = nodes[nodeIndex - i - 1].Surface;
        for (int i = len; i < n; ++i) result[i] = ReadOnlyMemory<byte>.Empty;
        return result;
    }

    public static ReadOnlyMemory<byte>[] GetRightSurfaces<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                                    int nodeIndex, int n)
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new ReadOnlyMemory<byte>[n];
        int len = Math.Min(nodes.Count - nodeIndex - 1, n);
        for (int i = 0; i < len; ++i) result[i] = nodes[nodeIndex + i + 1].Surface;
        for (int i = len; i < n; ++i) result[i] = ReadOnlyMemory<byte>.Empty;
        return result;
    }

    public static ReadOnlyMemory<byte>[] GetLeftProns<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                                int nodeIndex, int subnodeIndex, int n)
        where TSubNode : struct, IJapaneseSubNode =>
        GetSubNodesRangeValues(
            SubNodesIterators.MakeReverseSubNodesRange(SubNodesIterators.MakeSpan(nodes, 0, nodeIndex + 1), 0,
                                                       subnodeIndex),
            n, spelling: false);

    public static ReadOnlyMemory<byte>[] GetRightProns<TSubNode>(IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                                 int nodeIndex, int subnodeIndex, int n)
        where TSubNode : struct, IJapaneseSubNode
    {
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> span = SubNodesIterators.MakeSpan(nodes);
        SubNodesIterators.NextSubNode(span, ref nodeIndex, ref subnodeIndex);
        return GetSubNodesRangeValues(SubNodesIterators.MakeSubNodesRange(span.Slice(nodeIndex), subnodeIndex), n,
                                      spelling: false);
    }

    public static ReadOnlyMemory<byte>[] GetLeftSubnodeSpellings<TSubNode>(
        IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes, int nodeIndex, int subnodeIndex, int n)
        where TSubNode : struct, IJapaneseSubNode =>
        GetSubNodesRangeValues(
            SubNodesIterators.MakeReverseSubNodesRange(SubNodesIterators.MakeSpan(nodes, 0, nodeIndex + 1), 0,
                                                       subnodeIndex),
            n, spelling: true);

    public static ReadOnlyMemory<byte>[] GetRightSubnodeSpellings<TSubNode>(
        IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes, int nodeIndex, int subnodeIndex, int n)
        where TSubNode : struct, IJapaneseSubNode
    {
        ReadOnlyListSlice<BaseJapaneseNode<TSubNode>> span = SubNodesIterators.MakeSpan(nodes);
        SubNodesIterators.NextSubNode(span, ref nodeIndex, ref subnodeIndex);
        return GetSubNodesRangeValues(SubNodesIterators.MakeSubNodesRange(span.Slice(nodeIndex), subnodeIndex), n,
                                      spelling: true);
    }

    private static byte[] Concat(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        var result = new byte[a.Length + b.Length];
        a.CopyTo(result);
        b.CopyTo(result.AsSpan(a.Length));
        return result;
    }

    private static byte[] Concat(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, ReadOnlySpan<byte> c)
    {
        var result = new byte[a.Length + b.Length + c.Length];
        a.CopyTo(result);
        b.CopyTo(result.AsSpan(a.Length));
        c.CopyTo(result.AsSpan(a.Length + b.Length));
        return result;
    }
}

// Growable UTF-8 byte buffer with absl::StrCat-like appends (integers are
// written in decimal).
internal sealed class ByteStringBuilder
{
    private byte[] _buf;
    private int _len;

    public ByteStringBuilder(int capacity = 64)
    {
        _buf = new byte[Math.Max(capacity, 16)];
    }

    public ReadOnlySpan<byte> Span => _buf.AsSpan(0, _len);

    public ByteStringBuilder Clear()
    {
        _len = 0;
        return this;
    }

    public ByteStringBuilder Append(ReadOnlySpan<byte> s)
    {
        EnsureCapacity(s.Length);
        s.CopyTo(_buf.AsSpan(_len));
        _len += s.Length;
        return this;
    }

    public ByteStringBuilder Append(long v)
    {
        EnsureCapacity(20);
        v.TryFormat(_buf.AsSpan(_len), out int written, default, System.Globalization.CultureInfo.InvariantCulture);
        _len += written;
        return this;
    }

    public byte[] ToArray() => Span.ToArray();

    private void EnsureCapacity(int extra)
    {
        if (_len + extra <= _buf.Length) return;
        Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _len + extra));
    }
}
