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

// C# port of mecari/base_japanese_analyzer.h.
//
// C++ -> C# mapping:
//   template <typename LatticeT> -> <TLattice, TNode, TSubNode> (TNode/TSubNode
//     are C++ `LatticeT::value_type` and `NodeT::value_type`).
//   C++ analyzers are mixins over a virtual `BaseJapaneseAnalyzer` base
//     (`JapaneseAnalyzerLinear` = node scorer + accent scorer). C# has single
//     inheritance: the node scorer is a subclass
//     (`JapaneseAnalyzerWithLinearNodeScorer`), the accent scorer is a
//     component (`PitchAccent.LinearAccentScorer`) shared by
//     `JapaneseAnalyzerWithLinearAccentScorer` and `JapaneseAnalyzerLinear`.
//   `std::optional<OwnedJapaneseLatticePopulatorResources>` -> the analyzer
//     owns (and disposes) the resources when built from owned resources.
//
// Thread safety: like C++, analyzers are immutable after construction and
// `Analyze`/`PopulateNodes`/`FindBestPath`/`PredictAccents` may be called
// concurrently, each call with its own lattice (the lattice populator is
// created per call).

using Mecari.CounterSuffix;
using Mecari.Deps.Abseil;
using Mecari.Lexicon;
using Mecari.MecabMozc;
using Mecari.Semiotic;
using Subako.Nlp.TextLattice;

namespace Mecari;

public class BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> : BaseAnalyzer<TLattice, TNode>, IDisposable
    where TLattice : BaseJapaneseLattice<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    private readonly OwnedJapaneseLatticePopulatorResources? _ownedJapaneseLatticePopulatorResources;
    private readonly JapaneseLatticePopulatorResources _japaneseLatticePopulatorResources;

    public BaseJapaneseAnalyzer(OwnedJapaneseLatticePopulatorResources ownedJapaneseLatticePopulatorResources)
    {
        _ownedJapaneseLatticePopulatorResources = ownedJapaneseLatticePopulatorResources;
        _japaneseLatticePopulatorResources = ownedJapaneseLatticePopulatorResources.AsResources();
    }

    public BaseJapaneseAnalyzer(JapaneseLatticePopulatorResources japaneseLatticePopulatorResources)
    {
        _japaneseLatticePopulatorResources = japaneseLatticePopulatorResources;
    }

    public override void CheckStatus()
    {
    }

    /// <summary>
    /// Populates nodes with the partial or full annotations in <paramref name="annotation"/>.
    /// when <paramref name="unknownTokens"/> is passed, OOV nodes which are added for making
    /// a complete lattice are aggregated.
    /// </summary>
    public override void PopulateNodes(AnnotatedSentence annotation, TLattice lattice, TextDictionary? unknownTokens,
                                       AnalyzerDiagnostics? diagnostics)
    {
        JapaneseLatticePopulator<TNode, TSubNode> latticePopulator = BuildLatticePopulator(lattice, diagnostics);
        PopulateNodesWithAnnotation(latticePopulator, annotation, lattice, unknownTokens, diagnostics);
    }

    /// <summary>Populates nodes. lattice.SetText() must be called in advance.</summary>
    public override void PopulateNodes(TLattice lattice, AnalyzerDiagnostics? diagnostics) =>
        BuildLatticePopulator(lattice, diagnostics).PopulateNodes();

    /// <summary>Populates pitch accents of <paramref name="nodes"/> (the best path). No-op by default.</summary>
    public virtual void PredictAccents(TLattice lattice, IReadOnlyList<TNode> nodes, AnalyzerDiagnostics? diagnostics)
    {
        // No-op by default.
    }

    /// <summary>
    /// Finds an arbitrary path through the lattice.
    /// If no path can be found, returns an empty list.
    /// </summary>
    public override List<TNode> FindBestPath(TLattice lattice)
    {
        if (!lattice.AnnotationMismatchAllowed && !lattice.SentencePathConstraint.IsEmpty)
        {
            return PathConstraint.DecodeWithPathConstraintSearch<TNode, TSubNode, ZeroScorer>(lattice, default);
        }
        return TextLatticeViterbiDecoder<TNode>.Decode(lattice, default(ZeroScorer));
    }

    public override List<List<TNode>> NBest(TLattice lattice, int nbestSize) =>
        TextLatticeViterbiDecoder<TNode>.NBest(lattice, nbestSize, default(ZeroScorer));

    public HamlexJapaneseLexicon Dictionary => _japaneseLatticePopulatorResources.Dictionary!;

    public PronType PronType => _japaneseLatticePopulatorResources.PronType;

    public SuffixWordVerbalizer SuffixWordVerbalizer => _japaneseLatticePopulatorResources.SuffixWordVerbalizer!;

    // Optional.
    public JapaneseMonetaryData? MonetaryData => _japaneseLatticePopulatorResources.MonetaryData;

    // Optional.
    public TimeZoneData? TimeZoneData => _japaneseLatticePopulatorResources.TimeZoneData;

    /// <summary>The lattice populator resources (C++ private member; read-only).</summary>
    public JapaneseLatticePopulatorResources LatticePopulatorResources => _japaneseLatticePopulatorResources;

    /// <summary>
    /// Not in C++ (C++ code writes <c>LatticeT lattice;</c>): creates an empty
    /// lattice of this analyzer's lattice type, for generic callers (CLI, tools).
    /// </summary>
    public TLattice NewLattice(bool debug = false) => AnalyzerLatticeFactory<TLattice>.Create(debug);

    /// <summary>
    /// C++ <c>PopulateNodes(JapaneseAnnotationPopulator&lt;LatticeT&gt;)</c>:
    /// populates <paramref name="lattice"/> from <paramref name="annotation"/>.
    /// </summary>
    protected virtual void PopulateNodesWithAnnotation(JapaneseLatticePopulator<TNode, TSubNode> latticePopulator,
                                                       AnnotatedSentence annotation, TLattice lattice,
                                                       TextDictionary? unknownTokens,
                                                       AnalyzerDiagnostics? diagnostics) =>
        JapaneseAnnotationPopulator.Create(latticePopulator, annotation, lattice, unknownTokens, diagnostics)
            .Populate();

    protected JapaneseLatticePopulator<TNode, TSubNode> BuildLatticePopulator(TLattice lattice,
                                                                              AnalyzerDiagnostics? diagnostics) =>
        new(_japaneseLatticePopulatorResources, lattice, diagnostics);

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing) _ownedJapaneseLatticePopulatorResources?.Dispose();
    }

    // C++ `[](const NodeT&, const NodeT&) { return 0; }`.
    private readonly struct ZeroScorer : ITextLatticeScorer<TNode>
    {
        public float Score(TNode lnode, TNode rnode) => 0;
    }
}

/// <summary>Creates lattices of the known Japanese lattice types (for <c>NewLattice</c>).</summary>
internal static class AnalyzerLatticeFactory<TLattice>
{
    public static readonly Func<bool, TLattice> Create = MakeCreate();

    private static Func<bool, TLattice> MakeCreate()
    {
        object f;
        if (typeof(TLattice) == typeof(JapaneseLatticeMecari)) f = (Func<bool, JapaneseLatticeMecari>)(d => new(d));
        else if (typeof(TLattice) == typeof(JapaneseLatticeMecariPronOnly)) f = (Func<bool, JapaneseLatticeMecariPronOnly>)(d => new(d));
        else if (typeof(TLattice) == typeof(JapaneseLatticePopulatorOnly)) f = (Func<bool, JapaneseLatticePopulatorOnly>)(d => new(d));
        else if (typeof(TLattice) == typeof(JapaneseLatticeMecab)) f = (Func<bool, JapaneseLatticeMecab>)(d => new(d));
        else f = (Func<bool, TLattice>)(d => (TLattice)Activator.CreateInstance(typeof(TLattice), d)!);
        return (Func<bool, TLattice>)f;
    }
}
