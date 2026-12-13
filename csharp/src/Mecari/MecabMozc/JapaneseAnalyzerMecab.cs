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


// C# port of mecari/mecab_mozc/japanese_analyzer_mecab.h.
//
// C++ `JapaneseAnalyzerMecab<LatticeT = JapaneseLatticeMecab>`; the C# class
// fixes the lattice type.

using Mecari.Semiotic;
using Subako.Nlp.TextLattice;
using NodeT = Mecari.MecabMozc.JapaneseNodeMecab;

namespace Mecari.MecabMozc;

public class JapaneseAnalyzerMecab : BaseJapaneseAnalyzer<JapaneseLatticeMecab, NodeT, JapaneseSubNodeMecab>
{
    private readonly OwnedJapaneseAnalyzerMecabResources _ownedResources;

    public JapaneseAnalyzerMecab(OwnedJapaneseAnalyzerMecabResources ownedResources)
        : base(ownedResources.LatticePopulatorResources)
    {
        _ownedResources = ownedResources;
    }

    public override List<NodeT> FindBestPath(JapaneseLatticeMecab lattice)
    {
        if (!lattice.AnnotationMismatchAllowed && !lattice.SentencePathConstraint.IsEmpty)
        {
            return PathConstraint.DecodeWithPathConstraintSearch<NodeT, JapaneseSubNodeMecab, Scorer>(
                lattice, ScoringFunction(_ownedResources.TransitionMatrix));
        }
        return TextLatticeViterbiDecoder<NodeT>.Decode(lattice, ScoringFunction(_ownedResources.TransitionMatrix));
    }

    public override List<List<NodeT>> NBest(JapaneseLatticeMecab lattice, int nbestSize) =>
        TextLatticeViterbiDecoder<NodeT>.NBest(lattice, nbestSize, ScoringFunction(_ownedResources.TransitionMatrix));

    // NB: Node bias score is currently populated in the BaseAnalyzer
    // when populating from dictionary.

    public int GetScore(NodeT lnode, NodeT rnode) => GetScore(_ownedResources.TransitionMatrix, lnode, rnode);

    // The score of transition from lnode to rnode, for debugging.
    public int GetTransitionScore(NodeT lnode, NodeT rnode) =>
        GetTransitionScore(_ownedResources.TransitionMatrix, lnode, rnode);

    /// <summary>C++ <c>ScoringFunction(transition_matrix)</c> (a struct scorer).</summary>
    public static Scorer ScoringFunction(TransitionMatrix transitionMatrix) => new(transitionMatrix);

    public readonly struct Scorer(TransitionMatrix transitionMatrix) : ITextLatticeScorer<NodeT>
    {
        public float Score(NodeT lnode, NodeT rnode) => GetScore(transitionMatrix, lnode, rnode);
    }

    private static int GetScore(TransitionMatrix transitionMatrix, NodeT lnode, NodeT rnode)
    {
        int? semioticScore = GetSemioticScore(lnode, rnode);
        if (semioticScore.HasValue) return semioticScore.Value;
        return transitionMatrix.GetScore(lnode, rnode);
    }

    private static int GetTransitionScore(TransitionMatrix transitionMatrix, NodeT lnode, NodeT rnode)
    {
        int? semioticScore = GetSemioticScore(lnode, rnode);
        if (semioticScore.HasValue) return semioticScore.Value;
        return transitionMatrix.GetTransitionScore(lnode, rnode);
    }

    // Boost semiotic classes because Mozc/Mecab doesn't have scores for
    // them.
    private static int? GetSemioticScore(NodeT lnode, NodeT rnode)
    {
        if (rnode.HasAttribute(JapaneseNodeAttribute.UnkNode) ||
            (rnode.SemioticType == JapaneseSemioticType.INTEGER &&
             rnode.HasAttribute(JapaneseNodeAttribute.CounterSandhiNum)))
        {
            int sandhiBoost = rnode.HasAttribute(JapaneseNodeAttribute.CounterSandhiNum) ? 1 : 0;
            const int kBaseSemioticScore = -4300;
            const int kBaseIntSemioticScore = 2650;
            const int kUnkEdgeScore = -4399;

            // Semiotic score for classes that compete with N ints with separators.
            const int kInt2SemioticScore = 2 * (kBaseIntSemioticScore + kUnkEdgeScore) - kUnkEdgeScore + 10;
            const int kInt3SemioticScore = 3 * (kBaseIntSemioticScore + kUnkEdgeScore) - kUnkEdgeScore + 10;

            switch (rnode.SemioticType)
            {
                case JapaneseSemioticType.INTEGER:
                {
                    // Importantly, this score needs to be high enough so that kanji
                    // numbers are kept together, e.g. 二十四 in 二十四年{にじゅーよねん}.
                    //
                    // Less importantly, for better readings (not used for bootstrap
                    // corpus or re-segmentation), it also needs to be:
                    // 1. High enough to avoid choosing wrong dictionary entries.
                    //    E.g. `10{てん}` in "10キロ".
                    // 2. Low enough to allow dictionary entries to win when Mecab is
                    //    is confident.
                    int score = 2650 + rnode.Score;
                    return score + sandhiBoost;
                }
                case JapaneseSemioticType.DIGITS:
                    return kBaseSemioticScore + sandhiBoost;
                case JapaneseSemioticType.DIGITS_EN:
                    return kBaseSemioticScore + sandhiBoost;
                case JapaneseSemioticType.FRACTION:
                    // Prefer fraction over "X divide Y".
                    return kBaseSemioticScore + sandhiBoost;
                case JapaneseSemioticType.TIME_OF_DAY_12:
                    return kBaseSemioticScore;
                case JapaneseSemioticType.TIME_OF_DAY_24:
                    return kBaseSemioticScore - 1;
                case JapaneseSemioticType.MONEY:
                    return kBaseSemioticScore;
                case JapaneseSemioticType.MONEY_AS_DECIMAL:
                    return kBaseSemioticScore - 1;
                case JapaneseSemioticType.MONEY_WITH_COUNTRY:
                    return kBaseSemioticScore - 2;
                case JapaneseSemioticType.MONEY_WITH_COUNTRY_AS_DECIMAL:
                    return kBaseSemioticScore - 3;
                case JapaneseSemioticType.RATIO:
                    return kInt2SemioticScore - 1;
                case JapaneseSemioticType.DATE_RYMD:
                    return kBaseSemioticScore;
                case JapaneseSemioticType.DATE_YMD:
                    return kInt3SemioticScore - 1;
                case JapaneseSemioticType.DATE_YM:
                case JapaneseSemioticType.DATE_MD:
                    return kInt2SemioticScore - 2;
                case JapaneseSemioticType.DATE_DM:
                case JapaneseSemioticType.DATE_MY:
                    return kInt2SemioticScore - 3;
                case JapaneseSemioticType.DATE_DMY:
                case JapaneseSemioticType.DATE_MDY:
                    return kInt3SemioticScore - 3;
                default:
                    break;
            }
        }
        return null;
    }
}
