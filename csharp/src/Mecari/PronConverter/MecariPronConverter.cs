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


// C# port of mecari/pron_converter/mecari_pron_converter.h
// (C++ namespace `mecari::japanese_pron_converter`).
//
// NOTE: `Convert` analyzes an `AnnotatedSentence`, which needs
// `JapaneseAnnotationPopulator` (see BaseJapaneseAnalyzer's
// `PopulateNodesWithAnnotation`); until that is merged it throws
// `Unimplemented`.

using System.Runtime.InteropServices;
using System.Text;

namespace Mecari.PronConverter;

// Converts pronunciations by running the input through a Mecari model.
public sealed class MecariPronConverter<TLattice, TNode, TSubNode>
    where TLattice : BaseJapaneseLattice<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    private readonly BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> _analyzer;

    public MecariPronConverter(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
    {
        _analyzer = analyzer;
    }

    // Throws `StatusException` on errors.
    public string Convert(string text, string pron)
    {
        var input = new AnnotatedSentence();
        var token = new Token { Surface = text, TokenType = Token.Types.TokenType.Compound };
        token.PronParts.Add(new Token.Types.PronPart { Pron = pron });
        input.Tokens.Add(token);

        TLattice lattice = _analyzer.NewLattice();
        List<TNode> nodes = _analyzer.Analyze(input, lattice, diagnostics: null);
        var output = new List<byte>();
        foreach (TNode node in nodes)
        {
            foreach (ref TSubNode subnode in node.SubNodes)
            {
                output.AddRange(subnode.Pron.Span);
            }
        }
        return Encoding.UTF8.GetString(CollectionsMarshal.AsSpan(output));
    }
}

public static class MecariPronConverter
{
    /// <summary>Creates a converter for <paramref name="analyzer"/> (infers the type arguments).</summary>
    public static MecariPronConverter<TLattice, TNode, TSubNode> Create<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent => new(analyzer);
}
