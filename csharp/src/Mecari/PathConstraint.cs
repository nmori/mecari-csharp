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

// C# port of mecari/path_constraint.h/.cc.
//
// The C++ templates over `NodeT` become generics over
// `TNode : BaseJapaneseNode<TSubNode>`. Constraint pron parts are encoded to
// UTF-8 once, in `SentencePathConstraint` (`TokenInfo.PronParts`), and
// `MatchPathConstraint` takes them instead of the proto's `pron_parts`.
// `PathConstraintSearchState` is not generic (the C++ template parameter is
// unused).

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Subako.Nlp.TextLattice;
using static Mecari.FuzzyPron.JapaneseFuzzyPronMatch;

namespace Mecari;

// Precomputed sentence constraints.
public sealed class SentencePathConstraint
{
    public sealed class TokenInfo
    {
        // Whether this token contains pronunciation parts that require
        // the full `MatchPathConstraint` processing (due to "*" or "sil").
        public bool HasWildcard;

        public bool IsLiteralOrPassthrough;
        public bool HasPronConstraint;
        public byte[] ConstraintPron = [];
        public Token Token = null!;
        public Span Span;

        // Not in C++: `Token.PronParts[i].Pron` as UTF-8.
        public byte[][] PronParts = [];
    }

    private readonly List<TokenInfo> _tokensInfo = [];

    public SentencePathConstraint()
    {
    }

    public SentencePathConstraint(AnnotatedSentence annotation, IReadOnlyList<Span> spans)
    {
        _tokensInfo.Capacity = annotation.Tokens.Count;
        for (int i = 0; i < annotation.Tokens.Count; ++i)
        {
            Token token = annotation.Tokens[i];
            var info = new TokenInfo();
            _tokensInfo.Add(info);
            info.Token = token;
            info.Span = spans[i];
            info.IsLiteralOrPassthrough = token.TokenType == Token.Types.TokenType.Literal ||
                                          token.TokenType == Token.Types.TokenType.Passthrough;
            info.HasPronConstraint = PathConstraint.TokenHasConstraint(token);

            var constraintPron = new ArrayBufferWriter<byte>();
            info.PronParts = new byte[token.PronParts.Count][];
            for (int j = 0; j < token.PronParts.Count; ++j)
            {
                byte[] pron = Encoding.UTF8.GetBytes(token.PronParts[j].Pron);
                info.PronParts[j] = pron;
                if (pron.AsSpan().SequenceEqual(SpecialProns.UnkPronUtf8) ||
                    pron.AsSpan().SequenceEqual(SpecialProns.AnySilUtf8))
                {
                    info.HasWildcard = true;
                }
                // Special prons ("∅", "*", "sil") are matched via special logic
                // in `MatchPathConstraint` rather than via the `ConstraintPron`
                // string.
                if (!PathConstraint.IsConstraintSpecialPart(pron))
                {
                    constraintPron.Write(pron);
                }
            }
            info.ConstraintPron = constraintPron.WrittenSpan.ToArray();
        }
    }

    public IReadOnlyList<TokenInfo> TokensInfo => _tokensInfo;

    public bool IsEmpty => _tokensInfo.Count == 0;
}

// Forward cursor over the subnodes of a sequence of lattice nodes spanning a
// single token. The sequence starts with `lnode` followed by nodes along
// `pathToEnd` up to `totalNodes`.
//
// A struct: copies are independent cursors (as in C++).
public struct PathConstraintSubnodeCursor<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    private TNode? _currentNode;
    private TextLatticeViterbiPathToEnd<TNode, PathConstraintSearchState>.Enumerator _pathIt;
    private int _remainingPathNodes;
    private int _subIdx;
    private int _subnodeIndex;

    public PathConstraintSubnodeCursor(TNode? lnode, TextLatticeViterbiPathToEnd<TNode, PathConstraintSearchState> pathToEnd,
                                       int totalNodes)
    {
        _currentNode = lnode;
        _pathIt = pathToEnd.GetEnumerator();
        _remainingPathNodes = totalNodes > 1 ? totalNodes - 1 : 0;
        _subIdx = 0;
        _subnodeIndex = 0;
        if (totalNodes == 0 || _currentNode == null || _currentNode.SubNodes.IsEmpty)
        {
            AdvanceNode();
        }
    }

    [MemberNotNullWhen(false, nameof(_currentNode))]
    public readonly bool AtEnd => _currentNode == null;

    public readonly ref TSubNode SubNode => ref _currentNode!.SubNodes[_subIdx];

    public readonly int SubNodeIndex => _subnodeIndex;

    public void Next()
    {
        if (AtEnd) return;
        ++_subnodeIndex;
        ++_subIdx;
        if (_subIdx >= _currentNode.SubNodes.Count)
        {
            AdvanceNode();
        }
    }

    private void AdvanceNode()
    {
        while (_remainingPathNodes > 0)
        {
            _pathIt.MoveNext();
            _currentNode = _pathIt.Current.Node;
            --_remainingPathNodes;
            _subIdx = 0;
            if (!_currentNode.SubNodes.IsEmpty)
            {
                return;
            }
        }
        _currentNode = null;
        _subIdx = 0;
    }
}

// Constraint state for use with DecodeWithConstrainedSearch.
//
// The A* search expands nodes right-to-left (from EOS toward BOS). This state
// tracks which token we are currently matching and how many nodes have been
// accumulated for it so far.
public struct PathConstraintSearchState : ITextLatticeConstraintState, IEquatable<PathConstraintSearchState>
{
    // Index of the token currently being matched (counts down from
    // tokens.Count toward 0 as we move left).
    public int TokenIdx;
    // Number of nodes accumulated for the current in-progress token.
    public int TokenNodeCount;
    // Whether this state is Markovian and can be safely deduplicated in the
    // closed set of constrained search.
    public bool ClosedSetEligible;

    public PathConstraintSearchState(int tokenIdx, int tokenNodeCount, bool closedSetEligible = true)
    {
        TokenIdx = tokenIdx;
        TokenNodeCount = tokenNodeCount;
        ClosedSetEligible = closedSetEligible;
    }

    public readonly bool IsClosedSetEligible => ClosedSetEligible;

    public readonly bool Equals(PathConstraintSearchState other) =>
        TokenIdx == other.TokenIdx && TokenNodeCount == other.TokenNodeCount &&
        ClosedSetEligible == other.ClosedSetEligible;

    public override readonly bool Equals(object? obj) => obj is PathConstraintSearchState other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(TokenIdx, TokenNodeCount, ClosedSetEligible);

    public static bool operator ==(PathConstraintSearchState a, PathConstraintSearchState b) => a.Equals(b);

    public static bool operator !=(PathConstraintSearchState a, PathConstraintSearchState b) => !a.Equals(b);
}

// Returns the constraint transition function and terminal predicate for use
// with DecodeWithConstrainedSearch, given a precomputed SentencePathConstraint.
//
// The transition function returns false (C++: std::nullopt) to prune a
// hypothesis, or sets an updated state if the node is compatible. The terminal
// predicate returns true when all tokens have been successfully matched.
//
//
// This is needed because not all annotation constraints can be guaranteed
// by simply marking mismatching nodes as invalid. Consider the following:
//
// Input:
// - text: 東野宮
// - pron constraint: ひがしののみや
//
// Lexicon:
// - 東 ひがし
// - 東 ひがしの
// - 野宮 ののみや
// - 野宮 のみや
//
// Here, all the nodes in the lattice will be allowed.
// This can result in an incorrect path such as 1 → 4, producing ひがしのみや.
// Similarly, if the pron constraint is ひがしのみや, constraining only the
// nodes could still result in ひがしののみや.
public sealed class PathConstraintTransition<TNode, TSubNode>(SentencePathConstraint constraint)
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    public SentencePathConstraint Constraint { get; } = constraint;

    // C++ `operator()`. Matches `TextLatticeConstrainedSearchTransition`.
    public bool Transition(TNode lnode, TextLatticeViterbiPathToEnd<TNode, PathConstraintSearchState> pathToEnd,
                           out PathConstraintSearchState newState)
    {
        PathConstraintSearchState state = pathToEnd.Front.State;
        newState = default;
        if (state.TokenIdx == 0)
        {
            // No more tokens to match; only BOS (ending at 0) is allowed.
            if (lnode.End == 0)
            {
                newState = state;
                return true;
            }
            return false;
        }

        IReadOnlyList<SentencePathConstraint.TokenInfo> tokens = Constraint.TokensInfo;
        SentencePathConstraint.TokenInfo info = tokens[state.TokenIdx - 1];
        Span span = info.Span;
        int expectedBegin = info.Token.HasPrecedingSpace ? (int)span.BeginWs : (int)span.Begin;
        int spanEnd = (int)span.End;

        // If the node starts at or after the token's right boundary (span.End),
        // it can only be swallowed if this is the last token (state.TokenIdx == 1)
        // and it is a valid swallowable special node.
        if (lnode.Begin >= spanEnd)
        {
            if (state.TokenIdx == 1 && PathConstraint.PathConstraintIsSpecialNode(lnode))
            {
                ++state.TokenNodeCount;
                newState = state;
                return true;
            }
            return false;
        }

        if (info.IsLiteralOrPassthrough)
        {
            if (state.TokenNodeCount == 0)
            {
                bool lastToken = state.TokenIdx == 1;
                if (lnode.End != spanEnd &&
                    !(lastToken && lnode.End >= spanEnd && PathConstraint.PathConstraintIsSpecialNode(lnode)))
                {
                    return false;
                }
            }

            if (lnode.Begin > expectedBegin)
            {
                // Intermediate node inside this literal token. Keep TokenNodeCount
                // clamped so that all paths arriving at the same lattice node share
                // the same Markov search state and can be pruned by the closed set.
                state.TokenNodeCount = 1;
                newState = state;
                return true;
            }

            if (lnode.Begin < expectedBegin)
            {
                return false;
            }

            // lnode.Begin == expectedBegin: literal token matched.
            --state.TokenIdx;
            state.TokenNodeCount = 0;
            newState = state;
            return true;
        }

        // Consume nodes right-to-left, checking at each token's left boundary.
        ++state.TokenNodeCount;

        if (lnode.Begin > expectedBegin)
        {
            // We're still inside this token's span; accumulate and continue.
            // If this token has pronunciation constraints, the partial pronunciation
            // is stored in `pathToEnd` rather than in `state`. Because different
            // paths may arrive at the same node with different partial
            // pronunciations, intermediate states within pron-constrained tokens
            // are non-Markovian and must NOT be deduplicated in the closed set.
            if (info.HasPronConstraint)
            {
                state.ClosedSetEligible = false;
            }
            newState = state;
            return true;
        }

        if (lnode.Begin < expectedBegin)
        {
            // Overshot the token's left boundary; incompatible segmentation.
            return false;
        }

        // lnode.Begin == expectedBegin: we've reached this token's left edge.
        // Find the rightmost node of this token (the last node in left-to-right
        // order).
        TNode rightmost = lnode;
        if (state.TokenNodeCount > 1)
        {
            int remaining = state.TokenNodeCount - 1;
            foreach (var step in pathToEnd)
            {
                --remaining;
                if (remaining == 0)
                {
                    rightmost = step.Node;
                    break;
                }
            }
            if (remaining > 0)
            {
                return false;
            }
        }

        // Check that the rightmost node ends exactly at the token's right boundary,
        // modulo swallowable trailing special nodes.
        {
            bool lastToken = state.TokenIdx == 1;
            if (rightmost.End != spanEnd &&
                !(lastToken && rightmost.End >= spanEnd && PathConstraint.PathConstraintIsSpecialNode(rightmost)))
            {
                return false;
            }
        }

        // Check pronunciation compatibility.
        if (info.HasPronConstraint && !info.IsLiteralOrPassthrough)
        {
            // Compute the concatenated path pronunciation for this token's nodes.
            var pathTokenPron = new ArrayBufferWriter<byte>();
            int subnodesCount = lnode.SubNodes.Count;
            List<int>? subnodeByteOffsets = info.HasWildcard ? new List<int>(subnodesCount + 1) : null;
            foreach (ref TSubNode subnode in lnode.SubNodes)
            {
                subnodeByteOffsets?.Add(pathTokenPron.WrittenCount);
                if (!PathConstraint.IsConstraintSpecialPart(subnode.Pron.Span))
                {
                    pathTokenPron.Write(subnode.Pron.Span);
                }
            }
            if (state.TokenNodeCount > 1)
            {
                int remaining = state.TokenNodeCount - 1;
                foreach (var step in pathToEnd)
                {
                    subnodesCount += step.Node.SubNodes.Count;
                    foreach (ref TSubNode subnode in step.Node.SubNodes)
                    {
                        subnodeByteOffsets?.Add(pathTokenPron.WrittenCount);
                        if (!PathConstraint.IsConstraintSpecialPart(subnode.Pron.Span))
                        {
                            pathTokenPron.Write(subnode.Pron.Span);
                        }
                    }
                    if (--remaining == 0) break;
                }
            }
            subnodeByteOffsets?.Add(pathTokenPron.WrittenCount);

            if (!info.HasWildcard)
            {
                if (info.ConstraintPron.Length != 0 && !FuzzyPronEq(pathTokenPron.WrittenSpan, info.ConstraintPron))
                {
                    return false;
                }
            }
            else
            {
                // Wildcard path: use full recursive matching.
                int stride = info.PronParts.Length + 1;
                int memoSize = (subnodesCount + 1) * stride;
                Span<sbyte> memo = memoSize <= 256 ? stackalloc sbyte[memoSize] : new sbyte[memoSize];
                memo.Fill(-1);
                var cursor = new PathConstraintSubnodeCursor<TNode, TSubNode>(lnode, pathToEnd, state.TokenNodeCount);
                if (!PathConstraint.MatchPathConstraint(cursor, info.PronParts, 0, stride,
                                                        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(subnodeByteOffsets),
                                                        pathTokenPron.WrittenSpan, memo))
                {
                    return false;
                }
            }
        }

        // Token matched: move to the next token to the left.
        --state.TokenIdx;
        state.TokenNodeCount = 0;
        state.ClosedSetEligible = true;
        newState = state;
        return true;
    }
}

/// <summary>Free functions of path_constraint.h/.cc.</summary>
public static class PathConstraint
{
    // Returns true if the token has a constraint.
    // If the token does not have a constraint, it can processed
    // directly as plain text.
    public static bool TokenHasConstraint(Token token)
    {
        if (token.TokenType != Token.Types.TokenType.Compound) return true;
        if (token.SemioticTypes.Count != 0) return true;
        var pronParts = token.PronParts;
        return !(pronParts.Count == 0 ||
                 (pronParts.Count == 1 && (pronParts[0].Pron.Length == 0 ||
                                           pronParts[0].Pron == SpecialProns.UnkPron)));
    }

    // Returns true if the sentence has a constraint.
    // If the sentence does not have a constraint, it can processed
    // directly as plain text.
    public static bool SentenceHasConstraint(AnnotatedSentence annotation) =>
        annotation.Tokens.Count != 1 || TokenHasConstraint(annotation.Tokens[0]);

    // Returns true if `pron` is a special constraint part that is NOT treated as a
    // literal pronunciation to match: empty (EmptyPron), unknown/wildcard
    // (UnkPron), or a generic any-sil (IsAnySilPrefix). Specific silences like
    // "sil-m" are NOT special — they fall through to exact/fuzzy pron matching.
    //
    // This intentionally mirrors the subnode predicate used in
    // PathConstraintIsSpecialNode for consistency.
    public static bool IsConstraintSpecialPart(ReadOnlySpan<byte> pron) =>
        pron.SequenceEqual(SpecialProns.EmptyPronUtf8) || pron.SequenceEqual(SpecialProns.UnkPronUtf8) ||
        SpecialProns.IsAnySilPrefix(pron);

    // Returns true if `node` is a trailing-swallowable special node: all its
    // subnodes are empty (EmptyPron), unknown (UnkPron), or generic any-sil
    // (IsAnySilPrefix). Specific silences like "sil-m" are NOT swallowable.
    public static bool PathConstraintIsSpecialNode<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        foreach (ref TSubNode subnode in node.SubNodes)
        {
            if (!IsConstraintSpecialPart(subnode.Pron.Span)) return false;
        }
        return true;
    }

    // Recursively matches subnode sequence against constraint parts using
    // memoization.
    public static bool MatchPathConstraint<TNode, TSubNode>(
        PathConstraintSubnodeCursor<TNode, TSubNode> cursor, IReadOnlyList<byte[]> parts, int partIdx, int stride,
        ReadOnlySpan<int> subnodeByteOffsets, ReadOnlySpan<byte> pathTokenPron, Span<sbyte> memo)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        if (cursor.AtEnd && partIdx == parts.Count)
        {
            return true;
        }

        int stateIdx = cursor.SubNodeIndex * stride + partIdx;

        if (stateIdx < memo.Length && memo[stateIdx] != -1)
        {
            return memo[stateIdx] == 1;
        }

        // Empty (EmptyPron) and unknown (UnkPron) subnodes can be skipped
        // implicitly (consuming 1 subnode, 0 parts). Specific silences like "sil-m"
        // are not skipped here; they are only matchable by an explicit sil part.
        if (!cursor.AtEnd)
        {
            ReadOnlySpan<byte> pron = cursor.SubNode.Pron.Span;
            if (pron.SequenceEqual(SpecialProns.EmptyPronUtf8) || pron.SequenceEqual(SpecialProns.UnkPronUtf8))
            {
                var nextCursor = cursor;
                nextCursor.Next();
                if (MatchPathConstraint(nextCursor, parts, partIdx, stride, subnodeByteOffsets, pathTokenPron, memo))
                {
                    return Memoize(memo, stateIdx, true);
                }
            }
        }

        if (partIdx == parts.Count)
        {
            return Memoize(memo, stateIdx, false);
        }

        ReadOnlySpan<byte> part = parts[partIdx];
        if (IsConstraintSpecialPart(part))
        {
            if (part.SequenceEqual(SpecialProns.UnkPronUtf8))
            {
                // "*" matches 1 or more subnodes
                var nextCursor = cursor;
                while (!nextCursor.AtEnd)
                {
                    nextCursor.Next();
                    if (MatchPathConstraint(nextCursor, parts, partIdx + 1, stride, subnodeByteOffsets, pathTokenPron,
                                            memo))
                    {
                        return Memoize(memo, stateIdx, true);
                    }
                }
                return Memoize(memo, stateIdx, false);
            }
            else if (part.SequenceEqual(SpecialProns.EmptyPronUtf8))
            {
                // "∅" matches 0 subnodes
                if (MatchPathConstraint(cursor, parts, partIdx + 1, stride, subnodeByteOffsets, pathTokenPron, memo))
                {
                    return Memoize(memo, stateIdx, true);
                }
                if (!cursor.AtEnd)
                {
                    if (cursor.SubNode.Pron.Span.SequenceEqual(SpecialProns.EmptyPronUtf8))
                    {
                        var nextCursor = cursor;
                        nextCursor.Next();
                        if (MatchPathConstraint(nextCursor, parts, partIdx + 1, stride, subnodeByteOffsets,
                                                pathTokenPron, memo))
                        {
                            return Memoize(memo, stateIdx, true);
                        }
                    }
                }
                return Memoize(memo, stateIdx, false);
            }
            else
            {
                // "sil"
                // Silence matches 1 or more silence subnodes
                var nextCursor = cursor;
                while (!nextCursor.AtEnd)
                {
                    if (!nextCursor.SubNode.Pron.Span.StartsWith(SpecialProns.AnySilUtf8))
                    {
                        break;
                    }
                    nextCursor.Next();
                    if (MatchPathConstraint(nextCursor, parts, partIdx + 1, stride, subnodeByteOffsets, pathTokenPron,
                                            memo))
                    {
                        return Memoize(memo, stateIdx, true);
                    }
                }
                return Memoize(memo, stateIdx, false);
            }
        }

        if (cursor.AtEnd) return Memoize(memo, stateIdx, false);

        // 1-to-1 and many subnodes to 1 part match using FuzzyPronStartsWith
        ReadOnlySpan<byte> subnodePron = cursor.SubNode.Pron.Span;
        ReadOnlySpan<byte> remainingPathView = pathTokenPron[subnodeByteOffsets[cursor.SubNodeIndex]..];
        int score = FuzzyPronStartsWith(remainingPathView, part, out int consumed);
        if (score > 0 && consumed > 0)
        {
            int startOffset = subnodeByteOffsets[cursor.SubNodeIndex];
            int targetOffset = startOffset + consumed;
            var afterCursor = cursor;
            while (!afterCursor.AtEnd && subnodeByteOffsets[afterCursor.SubNodeIndex] < targetOffset)
            {
                afterCursor.Next();
            }
            if (subnodeByteOffsets[afterCursor.SubNodeIndex] == targetOffset)
            {
                if (MatchPathConstraint(afterCursor, parts, partIdx + 1, stride, subnodeByteOffsets, pathTokenPron,
                                        memo))
                {
                    return Memoize(memo, stateIdx, true);
                }
            }
        }

        // 1 subnode to many parts match
        var mergedParts = new ArrayBufferWriter<byte>();
        mergedParts.Write(part);
        for (int count = 2; partIdx + count <= parts.Count; ++count)
        {
            byte[] nextPart = parts[partIdx + count - 1];
            if (SpecialProns.IsSpecialPron(nextPart)) break;
            mergedParts.Write(nextPart);
            if (FuzzyPronEq(subnodePron, mergedParts.WrittenSpan))
            {
                var nextCursor = cursor;
                nextCursor.Next();
                if (MatchPathConstraint(nextCursor, parts, partIdx + count, stride, subnodeByteOffsets, pathTokenPron,
                                        memo))
                {
                    return Memoize(memo, stateIdx, true);
                }
            }
        }

        return Memoize(memo, stateIdx, false);
    }

    private static bool Memoize(Span<sbyte> memo, int stateIdx, bool outcome)
    {
        if (stateIdx < memo.Length)
        {
            memo[stateIdx] = outcome ? (sbyte)1 : (sbyte)0;
        }
        return outcome;
    }

    public static bool IsPathConstraintSatisfied(PathConstraintSearchState state) =>
        state.TokenIdx == 0 && state.TokenNodeCount == 0;

    // Performs constrained A* search, encapsulating state, transition, and terminal
    // predicate setup. Used across Japanese analyzers.
    public static List<TNode> DecodeWithPathConstraintSearch<TNode, TSubNode, TScorer>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, TScorer scorer)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
        where TScorer : ITextLatticeScorer<TNode>
    {
        SentencePathConstraint constraint = lattice.SentencePathConstraint;
        var initialState = new PathConstraintSearchState(constraint.TokensInfo.Count, 0);
        var transition = new PathConstraintTransition<TNode, TSubNode>(constraint);
        return TextLatticeViterbiDecoder<TNode>.DecodeWithConstrainedSearch(
            lattice, scorer, initialState, transition.Transition, IsPathConstraintSatisfied);
    }

    public static List<TNode> DecodeWithPathConstraintSearch<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, TextLatticeScorer<TNode> scorer)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        DecodeWithPathConstraintSearch(lattice, new DelegateTextLatticeScorer<TNode>(scorer));
}
