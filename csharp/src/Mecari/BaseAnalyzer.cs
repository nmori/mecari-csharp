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


// C# port of mecari/base_analyzer.h.

namespace Mecari;

/// <summary>
/// The lattice operations <see cref="BaseAnalyzer{TLattice, TNode}"/> needs
/// (C++ <c>LatticeT::SetText</c>). Implemented by
/// <see cref="BaseJapaneseLattice{TNode, TSubNode}"/> (and so by every Japanese
/// lattice: <c>JapaneseLatticeMecari</c>, <c>JapaneseLatticeMecariPronOnly</c>,
/// <c>JapaneseLatticePopulatorOnly</c>, <c>MecabMozc.JapaneseLatticeMecab</c>).
/// Analyzers over a concrete lattice can additionally constrain
/// <c>TLattice : BaseJapaneseLattice&lt;TNode, TSubNode&gt;</c>.
/// </summary>
public interface IAnalyzerLattice
{
    /// <summary>Sets the text to analyze (UTF-8). Throws <see cref="Mecari.Deps.Abseil.StatusException"/> on error.</summary>
    void SetText(ReadOnlyMemory<byte> sentence, bool copyText, AnalyzerDiagnostics? diagnostics);
}

/// <summary>
/// Base class of analyzers (C++ <c>BaseAnalyzer&lt;LatticeT&gt;</c>). <typeparamref name="TNode"/>
/// is <c>LatticeT::value_type</c>. C++ <c>absl::Status</c> results become exceptions;
/// <c>status()</c> becomes <see cref="CheckStatus"/>.
/// </summary>
public abstract class BaseAnalyzer<TLattice, TNode>
    where TLattice : IAnalyzerLattice
{
    /// <summary>Throws if the analyzer is not usable (C++ <c>status()</c>).</summary>
    public abstract void CheckStatus();

    /// <summary>
    /// Populates nodes with the partial or full annotations in <paramref name="annotation"/>.
    /// when <paramref name="unknownTokens"/> is passed, OOV nodes which are added for making
    /// a complete lattice are aggregated.
    /// </summary>
    public abstract void PopulateNodes(AnnotatedSentence annotation, TLattice lattice,
                                       TextDictionary? unknownTokens, AnalyzerDiagnostics? diagnostics);

    /// <summary>Populates nodes. lattice.SetText() must be called in advance.</summary>
    public abstract void PopulateNodes(TLattice lattice, AnalyzerDiagnostics? diagnostics);

    /// <summary>Finds the best path in the lattice.</summary>
    public abstract List<TNode> FindBestPath(TLattice lattice);

    /// <summary>Enumerates the nbest results in the lattice.</summary>
    public abstract List<List<TNode>> NBest(TLattice lattice, int nbestSize);

    /// <summary>Populates the lattice and finds the best path in it.</summary>
    public virtual List<TNode> Analyze(ReadOnlyMemory<byte> sentence, TLattice lattice,
                                       AnalyzerDiagnostics? diagnostics)
    {
        PrepareForFindBestPath(sentence, lattice, diagnostics);
        return FindBestPath(lattice);
    }

    public virtual List<TNode> Analyze(AnnotatedSentence sentence, TLattice lattice,
                                       AnalyzerDiagnostics? diagnostics)
    {
        PrepareForFindBestPath(sentence, lattice, diagnostics);
        return FindBestPath(lattice);
    }

    public virtual List<List<TNode>> Analyze(ReadOnlyMemory<byte> sentence, TLattice lattice, int nbestSize,
                                             AnalyzerDiagnostics? diagnostics)
    {
        PrepareForFindBestPath(sentence, lattice, diagnostics);
        return NBest(lattice, nbestSize);
    }

    public virtual List<List<TNode>> Analyze(AnnotatedSentence sentence, TLattice lattice, int nbestSize,
                                             AnalyzerDiagnostics? diagnostics)
    {
        PrepareForFindBestPath(sentence, lattice, diagnostics);
        return NBest(lattice, nbestSize);
    }

    public virtual void PrepareForFindBestPath(ReadOnlyMemory<byte> sentence, TLattice lattice,
                                               AnalyzerDiagnostics? diagnostics) =>
        PopulateNodes(sentence, lattice, diagnostics);

    public virtual void PrepareForFindBestPath(AnnotatedSentence sentence, TLattice lattice,
                                               TextDictionary? unknownTokens, AnalyzerDiagnostics? diagnostics) =>
        PopulateNodes(sentence, lattice, unknownTokens, diagnostics);

    public void PrepareForFindBestPath(AnnotatedSentence sentence, TLattice lattice,
                                       AnalyzerDiagnostics? diagnostics = null) =>
        PrepareForFindBestPath(sentence, lattice, unknownTokens: null, diagnostics);

    public virtual void PopulateNodes(ReadOnlyMemory<byte> sentence, TLattice lattice) =>
        PopulateNodes(sentence, lattice, diagnostics: null);

    public virtual void PopulateNodes(AnnotatedSentence annotation, TLattice lattice,
                                      TextDictionary? unknownTokens) =>
        PopulateNodes(annotation, lattice, unknownTokens, diagnostics: null);

    public virtual void PopulateNodes(AnnotatedSentence annotation, TLattice lattice) =>
        PopulateNodes(annotation, lattice, unknownTokens: null, diagnostics: null);

    /// <summary>Populates nodes to the <paramref name="lattice"/> from the raw sentence.</summary>
    public virtual void PopulateNodes(ReadOnlyMemory<byte> sentence, TLattice lattice,
                                      AnalyzerDiagnostics? diagnostics)
    {
        lattice.SetText(sentence, copyText: false, diagnostics);
        PopulateNodes(lattice, diagnostics);
    }
}
