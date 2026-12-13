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

// C# port of mecari/fuzzy_pron/fuzzy_token_to_node_aligner.h/.cc.
//
// C++ `MoraAlignment` (vector of pairs of mora string vectors) is
// `List<(List<string> First, List<string> Second)>`; moras are UTF-8 decoded
// strings whose `Utf8Length` is used where C++ uses `std::string::size()`.
// Fuzzy match alignments are `(int First, int Second)` UTF-8 byte offsets.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Mecari.PitchAccent;
using Subako.Nlp.Mallocator;

namespace Mecari.FuzzyPron;

public static class FuzzyTokenToNodeAlignerInternal
{
    public const byte KNoAccentType = unchecked((byte)-1);

    private static int Utf8Length(string s) => Encoding.UTF8.GetByteCount(s);

    public static List<string> GetTokenMoras(Token token, int tokenPartIndex, int tokenPronBegin, int len)
    {
        var result = new List<string>();
        int consumed = 0;
        while (consumed < len && tokenPartIndex < token.PronParts.Count)
        {
            Token.Types.PronPart part = token.PronParts[tokenPartIndex];
            byte[] partPron = Encoding.UTF8.GetBytes(part.Pron);
            int nextLen = Math.Min(len - consumed, partPron.Length - tokenPronBegin);
            var moras = new List<byte[]>();
            JapaneseMoras.AppendAsMoras(partPron.AsSpan(tokenPronBegin, nextLen), true, moras);
            foreach (byte[] mora in moras) result.Add(Encoding.UTF8.GetString(mora));
            consumed += nextLen;
            ++tokenPartIndex;
            tokenPronBegin = 0;
        }
        return result;
    }

    // Aligns two sequences of moras based on their fuzzy pron alignment.
    // Assumes that fuzzy pron equivalence classes mora count differs by at most 1.
    public static List<(List<string> First, List<string> Second)> GetMoraAlignment(
        IReadOnlyList<string> firstMoras, IReadOnlyList<string> secondMoras,
        IReadOnlyList<(int First, int Second)> fuzzyMatchAlignment)
    {
        var result = new List<(List<string> First, List<string> Second)>();
        int firstMoraIndex = 0, firstConsumed = 0;
        int secondMoraIndex = 0, secondConsumed = 0;
        (int First, int Second)? prev = null;
        foreach ((int First, int Second) fuzzyPair in fuzzyMatchAlignment)
        {
            if (prev is { } p)
            {
                // Append 1 mora to previous result if we overran on one of the sequences.
                bool secondOverran = secondConsumed > p.Second && firstConsumed < fuzzyPair.First;
                bool firstOverran = firstConsumed > p.First && secondConsumed < fuzzyPair.Second;
                if (firstOverran != secondOverran)
                {
                    if (secondOverran)
                    {
                        Debug.Assert(firstMoraIndex < firstMoras.Count);
                        firstConsumed += Utf8Length(firstMoras[firstMoraIndex]);
                        result[^1].First.Add(firstMoras[firstMoraIndex++]);
                    }
                    if (firstOverran)
                    {
                        Debug.Assert(secondMoraIndex < secondMoras.Count);
                        secondConsumed += Utf8Length(secondMoras[secondMoraIndex]);
                        result[^1].Second.Add(secondMoras[secondMoraIndex++]);
                    }
                }
            }
            while (firstConsumed < fuzzyPair.First && secondConsumed < fuzzyPair.Second)
            {
                Debug.Assert(firstMoraIndex < firstMoras.Count);
                Debug.Assert(secondMoraIndex < secondMoras.Count);
                firstConsumed += Utf8Length(firstMoras[firstMoraIndex]);
                secondConsumed += Utf8Length(secondMoras[secondMoraIndex]);
                result.Add(([firstMoras[firstMoraIndex++]], [secondMoras[secondMoraIndex++]]));
            }
            // Append moras that underrun to previous result.
            while (firstConsumed < fuzzyPair.First)
            {
                Debug.Assert(firstMoraIndex < firstMoras.Count);
                firstConsumed += Utf8Length(firstMoras[firstMoraIndex]);
                result[^1].First.Add(firstMoras[firstMoraIndex++]);
            }
            while (secondConsumed < fuzzyPair.Second)
            {
                Debug.Assert(secondMoraIndex < secondMoras.Count);
                secondConsumed += Utf8Length(secondMoras[secondMoraIndex]);
                result[^1].Second.Add(secondMoras[secondMoraIndex++]);
            }
            prev = fuzzyPair;
        }
        return result;
    }

    public static List<(List<string> First, List<string> Second)> GetTokenNodeMoraAlignment<TSubNode>(
        Token token, BaseJapaneseNode<TSubNode> node, IReadOnlyList<(int First, int Second)> fuzzyMatchAlignment,
        int tokenPartIndex, int tokenPronBegin)
        where TSubNode : struct, IJapaneseSubNode
    {
        List<string> tokenMoras =
            GetTokenMoras(token, tokenPartIndex, tokenPronBegin, fuzzyMatchAlignment[^1].First);
        var nodeMoraBytes = new List<byte[]>();
        foreach (ref TSubNode subnode in node.SubNodes)
        {
            JapaneseMoras.AppendAsMoras(subnode.Pron.Span, keepAllChars: true, nodeMoraBytes);
        }
        List<string> nodeMoras = nodeMoraBytes.ConvertAll(m => Encoding.UTF8.GetString(m));
        return GetMoraAlignment(tokenMoras, nodeMoras, fuzzyMatchAlignment);
    }

    public static bool Match<TSubNode>(Token token, int tokenPartIndex, int tokenPronBegin,
                                       BaseJapaneseNode<TSubNode> node,
                                       List<(List<string> First, List<string> Second)> moraAlignment,
                                       JapaneseAccentLabel[]? results)
        where TSubNode : struct, IJapaneseSubNode
    {
        Token.Types.PronPart TokenPart() => token.PronParts[tokenPartIndex];
        Token.Types.PronPart.Types.Accent TokenPartAccent() =>
            TokenPart().Accent ?? new Token.Types.PronPart.Types.Accent();
        int TokenPartPronSize() => Utf8Length(TokenPart().Pron);

        int curTokenPartAccentType =
            (int)TokenPartAccent().Type -
            JapaneseMoras.LengthInMora(Encoding.UTF8.GetBytes(TokenPart().Pron).AsSpan(0, tokenPronBegin));

        int subnodeIndex = 0;
        int subnodePronPos = 0;
        int subnodeMoraPos = 0;
        foreach ((List<string> First, List<string> Second) alignmentPair in moraAlignment)
        {
            bool partHasAccent = TokenPart().Accent != null;
            if (tokenPronBegin == 0 && partHasAccent && TokenPartAccent().BeginGroup)
            {
                // Subnode crosses accent phrase start. Abort.
                if (subnodePronPos != 0)
                {
                    return false;
                }
                if (results != null) results[subnodeIndex] = results[subnodeIndex] with { PhraseStart = true };
            }

            // Advance token moras.
            bool accentMatched = false;
            bool prevAccentMatched = false;
            foreach (string mora in alignmentPair.First)
            {
                --curTokenPartAccentType;
                if (accentMatched && prevAccentMatched && mora == "ー")
                {
                    // Transferring elongated accent
                    // Example: ま!ー → まぁ!
                    prevAccentMatched = false;
                }
                else
                {
                    if (accentMatched)
                    {
                        // Accent matched on a previous mora. Abort.
                        // Example: Can't align ぐ!あ with ぐぁ because ぐぁ is a single mora.
                        return false;
                    }
                    accentMatched = curTokenPartAccentType == 0;
                    prevAccentMatched = accentMatched;
                }
                int moraSize = Utf8Length(mora);
                tokenPronBegin += moraSize;
                if (tokenPronBegin >= TokenPartPronSize())
                {
                    tokenPronBegin -= TokenPartPronSize();
                    ++tokenPartIndex;
                    if (tokenPartIndex == token.PronParts.Count)
                    {
                        curTokenPartAccentType = 0;
                    }
                    else
                    {
                        curTokenPartAccentType =
                            (int)TokenPartAccent().Type - (moraSize == tokenPronBegin ? 1 : 0);
                    }
                }
            }

            // Advance the subnode moras.
            foreach (string mora in alignmentPair.Second)
            {
                subnodePronPos += Utf8Length(mora);
                ++subnodeMoraPos;
                if (subnodePronPos == node.SubNodes[subnodeIndex].Pron.Length)
                {
                    subnodePronPos = 0;
                    if (accentMatched)
                    {
                        if (results != null)
                        {
                            results[subnodeIndex] = results[subnodeIndex] with { Type = (byte)subnodeMoraPos };
                        }
                        accentMatched = false;
                    }
                    else if (results != null && partHasAccent && results[subnodeIndex].Type == KNoAccentType)
                    {
                        results[subnodeIndex] = results[subnodeIndex] with { Type = 0 };
                    }
                    subnodeMoraPos = 0;
                    ++subnodeIndex;
                }
                else if (subnodePronPos > node.SubNodes[subnodeIndex].Pron.Length)
                {
                    // Subnode does not end at a mora boundary. Abort.
                    return false;
                }
            }

            if (accentMatched && results != null)
            {
                results[subnodeIndex] = results[subnodeIndex] with { Type = (byte)subnodeMoraPos };
            }
        }

        return true;
    }
}

// Given a token, a node, and a fuzzy pron match alignment, matches and
// populates oracle pitch accents on the node from the accents specified on the
// token.
//
// The Node's pron must be a fuzzy prefix of the token's pron from a given
// position.
//
// The match only succeeds if all `phrase_starts` match subnode boundaries.
// Accents are propagated correctly by converting the mora index on the token's
// pron to the subnode mora index using mora alignments derived from the fuzzy
// match alignments.
//
// Examples (token pron + node pron => result):
//
//  けゔぃん^2 + けびん => ^けび!ん
//  ぐぁば^1 + ぐあば => ^ぐあ!ば - accent mora changed from 1 to 2
//  い^0 ち^0 + いち => no alignment, cannot set phrase_start
//  ぐあば^1 + ぐぁば =>
//    no alignment, invalid accent position because ぐぁ is a single mora.
public sealed class FuzzyTokenToNodeAligner
{
    private readonly Token _token;  // unowned
    private readonly MAllocatorOf<AccentLabel>? _allocator;  // unowned

    // The given token must outlive this object. `allocator` is needed only for
    // nodes whose sub-nodes hold an `AccentLabel` (JapaneseNodeMecari).
    public FuzzyTokenToNodeAligner(MAllocatorOf<AccentLabel>? allocator, Token token)
    {
        _token = token;
        _allocator = allocator;
    }

    // C++ `if constexpr (std::is_base_of_v<MAllocatorOf<AccentLabel>, AllocatorT>)`.
    public FuzzyTokenToNodeAligner(MAllocator allocator, Token token)
        : this(allocator.TryOf<AccentLabel>(), token)
    {
    }

    // Returns true if the accent satisfies pron boundaries and mora alignment.
    public bool CanPopulateMatchedAccent<TSubNode>(int tokenPartIndex, int tokenPronBegin,
                                                   IReadOnlyList<(int First, int Second)> matchedAlignments,
                                                   BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        Debug.Assert(matchedAlignments.Count != 0);
        var moraAlignment = FuzzyTokenToNodeAlignerInternal.GetTokenNodeMoraAlignment(
            _token, node, matchedAlignments, tokenPartIndex, tokenPronBegin);
        return FuzzyTokenToNodeAlignerInternal.Match(_token, tokenPartIndex, tokenPronBegin, node, moraAlignment,
                                                     results: null);
    }

    // Populates node's accents taking into account pitch accent
    // start boundaries and returning the resulting node accent position.
    //
    // Returns false the Node cannot be aligned to the Token's accent positions.
    public bool PopulateMatchedAccent<TSubNode>(int tokenPartIndex, int tokenPronBegin,
                                                IReadOnlyList<(int First, int Second)> matchedAlignments,
                                                BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        Debug.Assert(matchedAlignments.Count != 0);

        var nodeAccents = new JapaneseAccentLabel[node.SubNodes.Count];
        Array.Fill(nodeAccents, new JapaneseAccentLabel(false, FuzzyTokenToNodeAlignerInternal.KNoAccentType));
        var moraAlignment = FuzzyTokenToNodeAlignerInternal.GetTokenNodeMoraAlignment(
            _token, node, matchedAlignments, tokenPartIndex, tokenPronBegin);
        if (!FuzzyTokenToNodeAlignerInternal.Match(_token, tokenPartIndex, tokenPronBegin, node, moraAlignment,
                                                   nodeAccents))
        {
            return false;
        }

        // Populate subnode accents.
        for (int i = 0; i < nodeAccents.Length; ++i)
        {
            JapaneseAccentLabel accent = nodeAccents[i];
            if (accent.Type == FuzzyTokenToNodeAlignerInternal.KNoAccentType) continue;
            ref TSubNode subnode = ref node.SubNodes[i];

            if (typeof(TSubNode) == typeof(JapaneseSubNodeWithAccentLabel))
            {
                ref JapaneseSubNodeWithAccentLabel labeled =
                    ref Unsafe.As<TSubNode, JapaneseSubNodeWithAccentLabel>(ref subnode);
                labeled.AccentLabel ??= _allocator!.New();
            }
            subnode.SetOracleAccent(accent.PhraseStart, accent.Type);
        }

        return true;
    }
}
