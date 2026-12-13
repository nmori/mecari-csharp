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

// C# port of mecari/japanese_annotation_populator.h.
//
// The C++ class template `JapaneseAnnotationPopulator<LatticeT>` is the generic
// class `JapaneseAnnotationPopulator<TNode, TSubNode>` working on any
// `BaseJapaneseLattice<TNode, TSubNode>` whose sub-nodes carry accents
// (JapaneseLatticeMecari, JapaneseLatticeMecariPronOnly,
// JapaneseLatticePopulatorOnly, MecabMozc.JapaneseLatticeMecab). Use
// `JapaneseAnnotationPopulator.Create(...)` to infer the type arguments.
//
// C++ `absl::flat_hash_set` / `absl::flat_hash_map` (unspecified iteration
// order) are `HashSet` / `Dictionary`, which enumerate in insertion order (no
// element is ever removed). The order only matters for ties that C++ leaves
// unspecified (e.g. which of several previous pron offsets is used as the
// pron begin during backtracking).

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.FuzzyPron;
using Mecari.Lexicon;
using Mecari.PitchAccent;
using Mecari.Semiotic;
using Subako.Nlp.Mallocator;
using Subako.Nlp.Textproto;
using Subako.Nlp.Unicode;

namespace Mecari;

/// <summary>Type-inferring factory for <see cref="JapaneseAnnotationPopulator{TNode, TSubNode}"/>.</summary>
public static class JapaneseAnnotationPopulator
{
    public static JapaneseAnnotationPopulator<TNode, TSubNode> Create<TNode, TSubNode>(
        JapaneseLatticePopulator<TNode, TSubNode> latticePopulator, AnnotatedSentence? annotation,
        BaseJapaneseLattice<TNode, TSubNode> lattice, TextDictionary? unknownTokens = null,
        AnalyzerDiagnostics? diagnostics = null)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent =>
        new(latticePopulator, annotation, lattice, unknownTokens, diagnostics);
}

// Matches and/or populates lattice from the annotations provided
// via an AnnotatedSentence.
public sealed class JapaneseAnnotationPopulator<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    private static readonly byte[] UnkPron = Encoding.UTF8.GetBytes(SpecialProns.UnkPron);
    private static readonly byte[] EmptyPron = Encoding.UTF8.GetBytes(SpecialProns.EmptyPron);
    private static readonly byte[] AnySil = Encoding.UTF8.GetBytes(SpecialProns.AnySil);

    private readonly JapaneseLatticePopulator<TNode, TSubNode> _latticePopulator;
    private readonly AnnotatedSentence? _annotation;
    private readonly BaseJapaneseLattice<TNode, TSubNode>? _lattice;
    private readonly TextDictionary? _unknownTokens;
    private readonly AnalyzerDiagnostics? _diagnostics;

    // Spans corresponding to _annotation.Tokens.
    private List<Span> _spans = [];

    public JapaneseAnnotationPopulator(JapaneseLatticePopulator<TNode, TSubNode> latticePopulator,
                                       AnnotatedSentence? annotation, BaseJapaneseLattice<TNode, TSubNode>? lattice,
                                       TextDictionary? unknownTokens, AnalyzerDiagnostics? diagnostics)
    {
        _latticePopulator = latticePopulator;
        _annotation = annotation;
        _lattice = lattice;
        _unknownTokens = unknownTokens;
        _diagnostics = diagnostics;
    }

    public void Populate(bool copyText = false)
    {
        Status.RetCheck(_lattice != null);
        Status.RetCheck(_annotation != null);

        // If the annotation has no constraints, use the fast path of simply
        // populating the lattice.
        if (!PathConstraint.SentenceHasConstraint(_annotation))
        {
            _lattice.SetText(Encoding.UTF8.GetBytes(_annotation.Tokens[0].Surface), copyText, _diagnostics);
            _latticePopulator.PopulateNodes();
        }
        else
        {
            _lattice.SetText(Encoding.UTF8.GetBytes(Detokenizer.Detokenize(_annotation)), copyText: true,
                             _diagnostics);
            CalculateTokenSpans();
            PopulateBoundaryConstraints();
            _latticePopulator.PopulateNodes();
            MatchOrInsertFromAnnotation();
            // C++ moves `spans_` into the constraint.
            List<Span> spans = _spans;
            _spans = [];
            _lattice.SentencePathConstraint = new SentencePathConstraint(_annotation, spans);
        }
        _latticePopulator.PostProcess();
        _latticePopulator.MakeTraversable();
    }

    public BaseJapaneseLattice<TNode, TSubNode>? MutableLattice => _lattice;

    public IReadOnlyList<Span> TokenSpans => _spans;

    private BaseJapaneseLattice<TNode, TSubNode> Lattice => _lattice!;

    private AnnotatedSentence Annotation => _annotation!;

    // Populates boundary constraints from `annotation` to `lattice`.
    public void PopulateBoundaryConstraints()
    {
        for (int i = 0; i < Annotation.Tokens.Count; ++i)
        {
            Token token = Annotation.Tokens[i];
            Span span = _spans[i];
            Lattice.SetBoundaryConstraint((int)span.BeginWs, BoundaryConstraintType.BoundarySplit);
            Lattice.SetBoundaryConstraint((int)span.End, BoundaryConstraintType.BoundarySplit);

            // Handles this token as one unique token. Intra boundary is
            // not allowed.
            if (token.TokenType == Token.Types.TokenType.Token)
            {
                for (int n = (int)span.BeginWs + 1; n < (int)span.End; ++n)
                    Lattice.SetBoundaryConstraint(n, BoundaryConstraintType.BoundaryJoin);
            }
        }
    }

    public void MatchOrInsertFromAnnotation()
    {
        for (int i = 0; i < Annotation.Tokens.Count; ++i)
        {
            Token token = Annotation.Tokens[i];
            if (!PathConstraint.TokenHasConstraint(token)) continue;
            Span span = _spans[i];

            if (token.SemioticTypes.Count != 0)
            {
                var semioticTypes = new HashSet<JapaneseSemioticType>(token.SemioticTypes.Count);
                foreach (var st in token.SemioticTypes)
                {
                    semioticTypes.Add(JapaneseSemioticTypes.JapaneseTokenToNodeSemioticType((int)st));
                }
                if (token.TokenType == Token.Types.TokenType.Compound)
                {
                    throw Status.InvalidArgument("Token cannot be both COMPOUND and have semiotic constraints: " +
                                                 TextprotoPrint.Utf8TextProto(token));
                }
                AddSemioticConstraint(semioticTypes, span);
            }
            else if (token.TokenType == Token.Types.TokenType.Compound)
            {
                MaybeInsertCompoundNode(span, token);
            }
            else if (token.TokenType == Token.Types.TokenType.CompoundPreferTags)
            {
                MatchCompoundPreferTags(span, token);
            }
            else if (token.TokenType == Token.Types.TokenType.Token)
            {
                MaybeInsertConstraintNode(span, token);
            }
            else if (token.TokenType == Token.Types.TokenType.Literal)
            {
                MaybeInsertLiteralNode(span, token);
            }
            else if (token.TokenType == Token.Types.TokenType.Passthrough)
            {
                InsertPasshtroughNode(span, token);
            }
        }

        // Finally, mark nodes that violate the boundary constraints as INVALID.
        Lattice.RemoveNodesWithInvalidBoundary();
    }

    //=== The methods below are visible for testing.

    // Finds a matching node at the given `span` with the highest fuzzy match
    // score. When there are no matching nodes at the given span, inserts one
    // instead. Returns true if a new node has been inserted.
    public void MaybeInsertConstraintNode(Span span, Token token)
    {
        TNode? oracleNode = null;
        bool hasAccent = TokenHasAccent(token);
        byte[] pron = ConcatTokenProns(token);
        if (pron.Length == 0) pron = UnkPron;
        bool isUnkPron = pron.AsSpan().SequenceEqual(UnkPron);

        var matchedAlignments = new List<(int, int)>();

        var fuzzyTokenToNodeAligner = new FuzzyTokenToNodeAligner(Lattice.MutableAllocator(), token);

        bool nodeExistsInSpan = false;
        if (isUnkPron)
        {
            foreach (TNode node in Lattice.BeginNodes((int)span.BeginWs))
            {
                if (node.End == (int)span.End)
                {
                    oracleNode = node;
                    nodeExistsInSpan = true;
                    break;
                }
            }
        }
        else
        {
            // For all nodes consistent with the oracle pronunciation and accents,
            // find one with the highest fuzzy match score.
            int bestOracleScore = 0;
            foreach (TNode node in Lattice.BeginNodes((int)span.BeginWs))
            {
                if (node.End != (int)span.End) continue;
                nodeExistsInSpan = true;
                node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
                matchedAlignments.Clear();
                // Note: Order of the arguments to `FuzzyMatchPron` is important
                // for the correct alignments.
                int score = FuzzyMatchPron(pron, node.ConcatPron(), hasAccent ? matchedAlignments : null);
                // If we find a better score, populate the node with oracle accents.
                // Where alignments are available, ensure that the within-token pitch
                // accents are consistent with the subnode boundaries.
                if (score > bestOracleScore &&
                    (matchedAlignments.Count == 0 ||
                     fuzzyTokenToNodeAligner.PopulateMatchedAccent(0, 0, matchedAlignments, node)))
                {
                    oracleNode = node;
                    bestOracleScore = score;
                }
            }
            oracleNode?.RemoveAttribute(JapaneseNodeAttribute.InvalidNode);
        }

        if (oracleNode == null)
        {
            oracleNode = Lattice.Insert(span);
            oracleNode.AddAttribute(JapaneseNodeAttribute.UnkNode);
            oracleNode.AddAttribute(JapaneseNodeAttribute.AnnotationInserted);
            if (!nodeExistsInSpan) oracleNode.AddAttribute(JapaneseNodeAttribute.CompoundNode);
            if (isUnkPron)
            {
                PopulateOovPron(oracleNode);
            }
            else
            {
                PopulateNodeFromToken(token, oracleNode);
            }

            if (_unknownTokens != null && !isUnkPron)
            {
                var unkToken = new Token
                {
                    Surface = Encoding.UTF8.GetString(oracleNode.Surface.Span),
                    Summary = "constraint_dummy",
                };
                foreach (var part in token.PronParts) unkToken.PronParts.Add(part.Clone());
                _unknownTokens.Entries.Add(unkToken);
            }
        }
        else if (!isUnkPron)
        {
            oracleNode.AddAttribute(JapaneseNodeAttribute.AnnotationMatch);
        }
    }

    // Given the pron constraint for the `span`.
    // keeps the nodes that match the constraint.
    // If no nodes are found, insert the compound as one word just in case.
    public void MaybeInsertCompoundNode(Span span, Token token)
    {
        byte[] pron = ConcatTokenProns(token);
        if (pron.Length == 0) pron = UnkPron;
        bool tokenHasAccent = TokenHasAccent(token);
        int spanBeginWs = (int)span.BeginWs;
        int spanEnd = (int)span.End;

        // All nodes in the span become INVALID_NODE first.
        for (int index = spanBeginWs; index < spanEnd; ++index)
        {
            foreach (TNode node in Lattice.BeginNodes(index))
            {
                if (node.End <= spanEnd) node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            }
        }

        // Maps the byte index of the concatenated Token pron
        // to the part index and byte index of the pron within that part.
        var pronToPosition = new List<TokenPronPosition>(pron.Length);
        for (int partI = 0; partI < token.PronParts.Count; ++partI)
        {
            int partPronSize = Encoding.UTF8.GetByteCount(token.PronParts[partI].Pron);
            for (int pronI = 0; pronI < partPronSize; ++pronI)
            {
                pronToPosition.Add(new TokenPronPosition(partI, pronI));
            }
        }
        var fuzzyTokenToNodeAligner = new FuzzyTokenToNodeAligner(Lattice.MutableAllocator(), token);
        var matchedAlignments = new List<(int, int)>();

        int size = span.SizeWs;
        bool hasConstraint = false;

        var state = new CompoundNodeMatcherState(size + 1);
        var enodes = state.Enodes;
        enodes[0].Add((null, 0));

        static int NodeLen(TNode node) => node.End - node.Begin;

        bool CanConnect(TNode? lnode, TNode rnode)
        {
            if (lnode == null || Lattice.HasEdge(lnode, rnode))
            {
                hasConstraint = true;
                return true;
            }
            return false;
        }

        static bool MatchWildcard(bool isWildcard, ref int pronConsumed)
        {
            if (isWildcard)
            {
                pronConsumed = 1;
                return true;
            }
            return false;
        }

        static bool MatchAnySil(bool isAnySil, bool prevAnySil, TNode node, ref int pronConsumed)
        {
            if ((prevAnySil || isAnySil) && SpecialProns.IsSilNode(node))
            {
                pronConsumed = isAnySil ? AnySil.Length : 0;
                return true;
            }
            return false;
        }

        static bool MatchEmptyPron(TNode node, ref int pronConsumed)
        {
            if (node.PronsEq(EmptyPron) || node.PronsEq(UnkPron))
            {
                pronConsumed = 0;
                return true;
            }
            return false;
        }

        ReadOnlySpan<byte> pronView = pron;
        if (pron.AsSpan().SequenceEqual(UnkPron))
        {
            // Check whether there is at least one valid path in the span.
            for (int index = 0; index < size; ++index)
            {
                foreach (var ln in enodes[index])
                {
                    foreach (TNode rnode in Lattice.BeginNodes(spanBeginWs + index))
                    {
                        TNode? lnode = ln.Node;
                        if (rnode.End > spanEnd || !CanConnect(lnode, rnode)) continue;
                        int enodeIndex = index + NodeLen(rnode);
                        state.AddMatch(1, 1, enodeIndex, lnode, rnode);
                    }
                }
            }
        }
        else
        {
            // Nodes with the highest fuzzy match score for each span.
            // Key: (pron_end, node_end).
            var bestNodes = new Dictionary<(int, int), ScoreAndNodes>();
            ScoreAndNodes BestNodesAt((int, int) key)
            {
                if (!bestNodes.TryGetValue(key, out ScoreAndNodes? value))
                {
                    value = new ScoreAndNodes();
                    bestNodes.Add(key, value);
                }
                return value;
            }

            // Follow the pron constraint.
            for (int index = 0; index < size; ++index)
            {
                foreach (var ln in enodes[index])
                {
                    TNode? lnode = ln.Node;
                    int pronOffset = ln.PronEnd;
                    ReadOnlySpan<byte> suffix = pronView[pronOffset..];
                    bool isWildcard = suffix.StartsWith(UnkPron);
                    bool isAnySil = SpecialProns.IsAnySilPrefix(suffix);
                    bool prevAnySil = !isAnySil && PrecededByAnySil(pronView, pronOffset);
                    foreach (TNode rnode in Lattice.BeginNodes(spanBeginWs + index))
                    {
                        if (rnode.End > spanEnd || rnode.SubNodes.IsEmpty || !CanConnect(lnode, rnode))
                        {
                            continue;
                        }
                        // Finds the *prefix* match here.
                        matchedAlignments.Clear();
                        int nodeEnd = index + NodeLen(rnode);
                        int pronConsumed = 0;
                        int fuzzyMatchScore = 0;
                        bool matched;
                        if (MatchWildcard(isWildcard, ref pronConsumed) ||
                            // Match consecutive silences for any-sil.
                            MatchAnySil(isAnySil, prevAnySil, rnode, ref pronConsumed))
                        {
                            matched = true;
                        }
                        else
                        {
                            // Match rnode as prefix of the suffix:
                            fuzzyMatchScore = FuzzyMatchPronPrefix(suffix, rnode.ConcatPron(), out pronConsumed,
                                                                   tokenHasAccent ? matchedAlignments : null);
                            matched =
                                (fuzzyMatchScore > 0 &&
                                 (matchedAlignments.Count == 0 ||
                                  (
                                      // Performance optimization: Avoid validating accent
                                      // boundaries if we're going to skip the node anyway.
                                      // (C++ `operator[]` inserts a default entry.)
                                      BestNodesAt((nodeEnd, pronOffset + pronConsumed)).Score <= fuzzyMatchScore &&
                                      !(nodeEnd == size && pronOffset + pronConsumed != pron.Length) &&
                                      fuzzyTokenToNodeAligner.CanPopulateMatchedAccent(
                                          pronToPosition[pronOffset].PartIndex,
                                          pronToPosition[pronOffset].PartPronIndex, matchedAlignments, rnode)))) ||
                                // Match nodes with empty prons implicitly.
                                //
                                // For any-sil tokens, never match empty prons.
                                (!(isAnySil || prevAnySil) && MatchEmptyPron(rnode, ref pronConsumed));
                        }
                        if (matched)
                        {
                            int pronEnd = pronOffset + pronConsumed;
                            if (nodeEnd == size && pronEnd != pron.Length) continue;

                            // If there are multiple fuzzy pron matches for the same token
                            // pron and surface, only allow the ones with the highest  score.
                            ScoreAndNodes bestNodesInSpan = BestNodesAt((nodeEnd, pronEnd));
                            if (bestNodesInSpan.Score > fuzzyMatchScore) continue;
                            if (bestNodesInSpan.Score < fuzzyMatchScore)
                            {
                                bestNodesInSpan.Score = fuzzyMatchScore;
                                bestNodesInSpan.Nodes.Clear();
                            }
                            bestNodesInSpan.Nodes.Add(rnode);
                        }
                    }
                    foreach (var it in bestNodes)
                    {
                        int nodeEnd = it.Key.Item1;
                        int pronEnd = it.Key.Item2;
                        foreach (TNode rnode in it.Value.Nodes)
                        {
                            state.AddMatch(pronOffset, pronEnd, nodeEnd, lnode, rnode);
                        }
                    }
                    bestNodes.Clear();
                }
            }
        }

        if (enodes[size].Count == 0)
        {
            bool hasNode = Lattice.HasNode(spanBeginWs, spanEnd);
            TNode node = Lattice.Insert(span);
            if (pron.AsSpan().SequenceEqual(UnkPron))
            {
                PopulateOovPron(node);
            }
            else
            {
                PopulateNodeFromToken(token, node);
            }
            node.AddAttribute(JapaneseNodeAttribute.UnkNode);
            node.AddAttribute(JapaneseNodeAttribute.PartialNode);
            node.AddAttribute(JapaneseNodeAttribute.AnnotationInserted);
            if (!hasNode) node.AddAttribute(JapaneseNodeAttribute.CompoundNode);
            if (_unknownTokens != null)
            {
                var unkToken = new Token
                {
                    Surface = Encoding.UTF8.GetString(node.Surface.Span),
                    Summary = hasConstraint ? "compound_dummy:invalid_constraint" : "compound_dummy:pron_mismatch",
                };
                foreach (var part in token.PronParts) unkToken.PronParts.Add(part.Clone());
                _unknownTokens.Entries.Add(unkToken);
            }
        }
        else
        {
            // Right-to-left backtrack.
            var visited = new HashSet<(TNode? Node, int PronEnd)>();
            var stack = new List<(TNode? Node, int PronEnd)>();
            foreach (var enode in enodes[size]) stack.Add(enode);

            while (stack.Count != 0)
            {
                var nodeAndPronEnd = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                if (!visited.Add(nodeAndPronEnd)) continue;
                TNode? node = nodeAndPronEnd.Node;
                int pronEnd = nodeAndPronEnd.PronEnd;
                // The first enode is a begin marker, a NULL node.
                if (node == null) continue;

                node.RemoveAttribute(JapaneseNodeAttribute.PartiallyAlignedNode);
                node.RemoveAttribute(JapaneseNodeAttribute.InvalidNode);

                HashSet<(TNode? Node, int PronEnd)> prevNodes = state.PrevNodes[nodeAndPronEnd];
                if (prevNodes.Count == 0) throw Status.Internal("Empty prev_nodes during backtracking");
                int pronBegin = prevNodes.First().PronEnd;

                // Token pron substring corresponding to this node.
                ReadOnlySpan<byte> pronPrefix = pronView[..pronEnd];
                ReadOnlySpan<byte> pronSubstr = pronPrefix[pronBegin..];
                if (pronSubstr.EndsWith(UnkPron))
                {
                    node.AddAttribute(JapaneseNodeAttribute.PartialNode);
                    node.AddAttribute(JapaneseNodeAttribute.LiteralNode);
                    // We do not add ANNOTATION_MATCH here as we shouldn't treat it as
                    // such downstream.
                }
                else
                {
                    node.AddAttribute(JapaneseNodeAttribute.AnnotationMatch);
                    if (SpecialProns.IsSilNode(node) && pronPrefix.EndsWith(AnySil))
                    {
                        node.AddAttribute(JapaneseNodeAttribute.AnySilNode);
                    }
                    else if (node.PronsEq(UnkPron) && AllPronEndsEqual(prevNodes, pronEnd))
                    {
                        node.SetPron(EmptyPron);
                    }
                    else if (tokenHasAccent && !node.PronsEq(EmptyPron) && !node.PronsEq(UnkPron))
                    {
                        // This was a fuzzy match, populate accents if necessary.
                        matchedAlignments.Clear();
                        if (FuzzyMatchPron(pronSubstr, node.ConcatPron(), matchedAlignments) == 0)
                        {
                            throw Status.Internal("Fuzzy match pron failed during backtracking: " +
                                                  TextprotoPrint.Utf8TextProto(token));
                        }
                        TokenPronPosition tokenPos = pronToPosition[pronBegin];
                        if (!fuzzyTokenToNodeAligner.PopulateMatchedAccent(tokenPos.PartIndex, tokenPos.PartPronIndex,
                                                                           matchedAlignments, node))
                        {
                            throw Status.Internal("Accent alignment failed during backtracking");
                        }
                    }
                }

                // Add previous nodes.
                foreach (var prev in prevNodes)
                {
                    stack.Add(prev);
                }
            }
        }
    }

    // Marks nodes that do not match any given tags as INVALID,
    // as long as it does not make the lattice non-traversable.
    public void MatchCompoundPreferTags(Span span, Token token)
    {
        if (token.PronParts.Count != 0 &&
            (token.PronParts.Count != 1 || token.PronParts[0].Pron != SpecialProns.UnkPron))
        {
            throw Status.InvalidArgument("COMPOUND_PREFER_TAGS token must not have a pronunciation: " +
                                         TextprotoPrint.Utf8TextProto(token));
        }
        if (token.Tags.Count == 0)
        {
            throw Status.InvalidArgument("COMPOUND_PREFER_TAGS token must have at least one tag: " +
                                         TextprotoPrint.Utf8TextProto(token));
        }

        byte tagMask = 0;
        foreach (var protoTag in token.Tags)
        {
            JapaneseDictionaryTag tag = JapaneseDictionaryTags.FromProto((int)protoTag);
            tagMask |= (byte)tag;
        }

        // For now, we only check the other nodes in the same span.
        // This is enough because we currently only use tags for verbatim and emoji.
        var matchingEndIndices = new HashSet<int>();
        for (uint index = span.BeginWs; index < span.End; ++index)
        {
            matchingEndIndices.Clear();
            foreach (TNode node in Lattice.BeginNodes((int)index))
            {
                if (node.HasAnyTag(tagMask)) matchingEndIndices.Add(node.End);
            }
            foreach (TNode node in Lattice.BeginNodes((int)index))
            {
                if (!matchingEndIndices.Contains(node.End)) continue;
                if (!node.HasAnyTag(tagMask)) node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            }
        }
    }

    public void MaybeInsertLiteralNode(Span span, Token token)
    {
        bool found = false;
        foreach (TNode node in Lattice.EachBeginNodeIn((int)span.BeginWs, (int)span.End))
        {
            if (node.End > (int)span.End) continue;
            if (node.End == (int)span.End) found = true;
            node.AddAttribute(JapaneseNodeAttribute.PartialNode);
            node.AddAttribute(JapaneseNodeAttribute.LiteralNode);
        }
        if (!found)
        {
            // It's possible that no nodes exists, e.g. when the LITERAL tokens are
            // over-segmented (e.g. 1,000 as 3 literal tokens).
            TNode unkNode = Lattice.Insert(span);
            unkNode.AddAttribute(JapaneseNodeAttribute.UnkNode | JapaneseNodeAttribute.PartialNode |
                                 JapaneseNodeAttribute.LiteralNode | JapaneseNodeAttribute.AnnotationInserted);
            foreach (var part in token.PronParts)
            {
                unkNode.AddPron(part.Pron);
            }
        }
    }

    public void InsertPasshtroughNode(Span span, Token token)
    {
        foreach (TNode node in Lattice.EachBeginNodeIn((int)span.BeginWs, (int)span.End))
        {
            if (node.End <= (int)span.End) node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
        }
        TNode unkNode = Lattice.Insert(span);
        unkNode.AddAttribute(JapaneseNodeAttribute.PassthroughNode | JapaneseNodeAttribute.PartialNode |
                             JapaneseNodeAttribute.LiteralNode | JapaneseNodeAttribute.UnkNode);
        if (token.PronParts.Count == 0)
        {
            unkNode.AddPron(EmptyPron);
        }
        else
        {
            foreach (var part in token.PronParts)
            {
                unkNode.AddPron(part.Pron);
            }
        }
    }

    // Marks all the nodes at the given span that do not have
    // any of the given semiotic types as invalid.
    public void AddSemioticConstraint(IReadOnlySet<JapaneseSemioticType> semioticTypes, Span span)
    {
        bool found = false;
        foreach (TNode node in Lattice.BeginNodes((int)span.BeginWs))
        {
            if (node.End != (int)span.End || !semioticTypes.Contains(node.SemioticType))
            {
                node.AddAttribute(JapaneseNodeAttribute.InvalidNode);
            }
            else
            {
                found = true;
                node.AddAttribute(JapaneseNodeAttribute.AnnotationMatch);
            }
        }
        if (!found)
        {
            throw Status.Unknown(
                $"No nodes satisfy the given semiotic constraints at [{span.BeginWs}, {span.End}), " +
                "semiotic type constraints: " +
                string.Join(", ", semioticTypes.Select(JapaneseSemioticTypes.JapaneseSemioticTypeString)));
        }
    }

    // Populates the `_spans` list with a Span for each Token.
    public void CalculateTokenSpans()
    {
        Span span = default;
        _spans.Capacity = Math.Max(_spans.Capacity, Annotation.Tokens.Count);
        foreach (Token token in Annotation.Tokens)
        {
            Status.RetCheck(token.Surface.Length != 0,
                            TextprotoPrint.Utf8TextProto(token) + "\n" + TextprotoPrint.Utf8TextProto(Annotation));
            span.BeginWs = span.Begin;
            if (token.HasPrecedingSpace) ++span.Begin;
            int tokenSurfaceLen = Utf8Decode.Utf8StrLen(Encoding.UTF8.GetBytes(token.Surface));
            span.End = span.Begin + (uint)tokenSurfaceLen;
            _spans.Add(span);
            span.Begin = span.End;
        }
        Status.RetCheck(span.Begin == (uint)Lattice.Size, $"{span.Begin} vs. {Lattice.Size}");
    }

    // Fuzzy match a pronunciation prefix.
    //
    // Returns a similarity score, or 0 if there is no match.
    // Similarity score is higher when the match is closer to the exact match.
    // If non-null, `matchedAlignments` are populated by byte-level
    // span alignments.
    private static int FuzzyMatchPronPrefix(ReadOnlySpan<byte> pron, ReadOnlySpan<byte> prefix, out int consumed,
                                            List<(int, int)>? matchedAlignments) =>
        JapaneseFuzzyPronMatch.FuzzyPronStartsWith(pron, prefix, out consumed, matchedAlignments);

    private static int FuzzyMatchPron(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b,
                                      List<(int, int)>? matchedAlignments)
    {
        int result = FuzzyMatchPronPrefix(a, b, out int consumed, matchedAlignments);
        if (consumed == a.Length) return result;
        return 0;
    }

    private void PopulateNodeFromToken(Token token, TNode node)
    {
        node.SubNodes.Resize(token.PronParts.Count);
        for (int i = 0; i < token.PronParts.Count; ++i)
        {
            Token.Types.PronPart pronPart = token.PronParts[i];
            ref TSubNode subnode = ref node.SubNodes[i];
            subnode.Pron = Lattice.MutableAllocator().AllocateString(Encoding.UTF8.GetBytes(pronPart.Pron));
            uint[] lexAccentType = [.. pronPart.LexAccentType];
            subnode.LexAccentType = new LexicalAccentTypes(lexAccentType);
            if (pronPart.Accent != null)
            {
                if (typeof(TSubNode) == typeof(JapaneseSubNodeWithAccentLabel))
                {
                    ref JapaneseSubNodeWithAccentLabel labeled =
                        ref System.Runtime.CompilerServices.Unsafe.As<TSubNode, JapaneseSubNodeWithAccentLabel>(
                            ref subnode);
                    labeled.AccentLabel ??= Lattice.MutableAllocator().Of<AccentLabel>().New();
                }
                subnode.SetOracleAccent(pronPart.Accent.BeginGroup, unchecked((byte)pronPart.Accent.Type));
            }
        }
    }

    private static bool AllPronEndsEqual(HashSet<(TNode? Node, int PronEnd)> prevNodes, int pronEnd)
    {
        foreach (var prevNode in prevNodes)
        {
            if (prevNode.PronEnd != pronEnd) return false;
        }
        return true;
    }

    private sealed class ScoreAndNodes
    {
        public int Score;
        public readonly List<TNode> Nodes = [];
    }

    private sealed class CompoundNodeMatcherState
    {
        // List indices are lattice positions.
        // Elements are pairs of a node and a pron offset.
        public readonly List<HashSet<(TNode? Node, int PronEnd)>> Enodes;

        // Value is the set of valid left pron offsets for a node.
        public readonly Dictionary<(TNode? Node, int PronEnd), HashSet<(TNode? Node, int PronEnd)>> PrevNodes = [];

        public CompoundNodeMatcherState(int enodesSize)
        {
            Enodes = new List<HashSet<(TNode? Node, int PronEnd)>>(enodesSize);
            for (int i = 0; i < enodesSize; ++i) Enodes.Add([]);
        }

        public void AddMatch(int pronBegin, int pronEnd, int enodeIndex, TNode? lnode, TNode rnode)
        {
            rnode.AddAttribute(JapaneseNodeAttribute.PartiallyAlignedNode);
            Enodes[enodeIndex].Add((rnode, pronEnd));
            if (!PrevNodes.TryGetValue((rnode, pronEnd), out var prev))
            {
                prev = [];
                PrevNodes.Add((rnode, pronEnd), prev);
            }
            prev.Add((lnode, pronBegin));
        }
    }

    private static bool PrecededByAnySil(ReadOnlySpan<byte> str, int offset) =>
        offset >= AnySil.Length && SpecialProns.IsAnySilPrefix(str[(offset - AnySil.Length)..]);

    private readonly record struct TokenPronPosition(
        int PartIndex,  // index into Token.PronParts
        int PartPronIndex);  // index into Token.PronParts.Pron

    private static bool TokenHasAccent(Token token)
    {
        if (token.PronParts.Count == 0) return false;
        foreach (var part in token.PronParts)
        {
            if (part.Accent != null) return true;
        }
        return false;
    }

    private static byte[] ConcatTokenProns(Token token)
    {
        var result = new List<byte>();
        foreach (var part in token.PronParts) result.AddRange(Encoding.UTF8.GetBytes(part.Pron));
        return [.. result];
    }

    private void PopulateOovPron(TNode node) => _latticePopulator.PopulateOovPron(node);
}
