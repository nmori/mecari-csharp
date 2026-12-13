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

// C# port of mecari/foreign_script/foreign_to_kana/g2p_lattice.h/.cc.
//
// C++ free functions live in the static class `G2PLatticeUtil`. The C++
// `G2PPathConstraintTransition<NodeT>` template works with any node type that
// has `romaji()` and `begin()`; here that is the `IG2PRomajiNode` interface.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.Mallocator;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Textproto;
using Subako.Nlp.Unicode;

namespace Mecari.ForeignScript.ForeignToKana;

/// <summary>A node with a Romaji label (C++: duck-typed `romaji()` + `begin()`).</summary>
public interface IG2PRomajiNode
{
    ReadOnlySpan<byte> Romaji { get; }

    int Begin { get; }
}

[InlineArray(7)]
public struct RomajiBytes7
{
    private byte _element0;
}

// A node in the G2P lattice. Covers a code point span [begin, end) in the
// source text and carries a candidate Romaji label.
//
// Compatible with TextLatticeViterbiDecoder (inherits ViterbiDecoderNodeData).
public class G2PNode : TextLatticeViterbiDecoderNodeData, IG2PRomajiNode
{
    // Dot-product score assigned by the feature indexer.
    public float Score;

    public uint GraphemeTrieId;

    // The Romaji candidate for this span, e.g. "wa", "-", "'".
    // Stored inline because the lifetime of the source string (vocabulary
    // flatbuffer) is separate from the lattice itself.
    private RomajiBytes7 _romajiData;
    private byte _romajiLen;

    // Sparse feature vector populated by G2PFeatureExtractor.
    public SparseIndexedFloatFeatureVector? FeatureVector;

    public List<DebugFeature>? DebugFeatureVector;

    public int RomajiLen => _romajiLen;

    public ReadOnlySpan<byte> Romaji => ((ReadOnlySpan<byte>)_romajiData)[.._romajiLen];

    // Throws a StatusException if the romaji is longer than 7 bytes.
    public void SetRomaji(ReadOnlySpan<byte> r)
    {
        Status.RetCheck(r.Length <= 7, $"Romaji too long: {Encoding.UTF8.GetString(r)}", "r.size() <= sizeof(romaji_data)");
        r.CopyTo(_romajiData);
        _romajiLen = (byte)r.Length;
    }

    public void SetRomaji(string r) => SetRomaji(Encoding.UTF8.GetBytes(r));

    public override void Clear()
    {
        base.Clear();
        _romajiLen = 0;
        FeatureVector = null;
        DebugFeatureVector = null;
        Score = 0;
    }

    public string DebugString(UnicodeString text) =>
        $"[{Begin}, {End}) text=\"{TextFormatStrings.Utf8SafeCEscape(text.Utf8Slice(Begin, End).Span)}\"" +
        $" romaji=\"{TextFormatStrings.Utf8SafeCEscape(Romaji)}\" score={FormatUtil.SixDigits(Score)}";
}

// Edge scorer for the serving path: uses a pre-computed float array
// (materialized weights indexed by [l * num + r], square matrix).
// numGraphemes is the effective dimension (num_spellings + 1).
public readonly struct DirectEdgeScorer<TNode> : ITextLatticeScorer<TNode>
    where TNode : G2PNode
{
    private readonly float[] _graphemeEdgeWeights;
    private readonly uint _numGraphemes;

    public DirectEdgeScorer(float[] graphemeEdgeWeights, uint numGraphemes)
    {
        _graphemeEdgeWeights = graphemeEdgeWeights;
        _numGraphemes = numGraphemes + 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Score(TNode lnode, TNode rnode) =>
        G2PLatticeUtil.ScoreEdge(
            rnode, _graphemeEdgeWeights[lnode.GraphemeTrieId * _numGraphemes + rnode.GraphemeTrieId]);
}

public readonly struct EdgeScorer<TNode> : ITextLatticeScorer<TNode>
    where TNode : G2PNode
{
    private readonly uint[] _graphemeEdgeFeatureIds;
    private readonly DenseFloatFeatureVector _weightVector;
    private readonly uint _numGraphemes;

    public EdgeScorer(uint[] graphemeEdgeFeatureIds, DenseFloatFeatureVector weightVector, uint numGraphemes)
    {
        _graphemeEdgeFeatureIds = graphemeEdgeFeatureIds;
        _weightVector = weightVector;
        _numGraphemes = numGraphemes + 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Score(TNode lnode, TNode rnode)
    {
        uint gId = _graphemeEdgeFeatureIds[lnode.GraphemeTrieId * _numGraphemes + rnode.GraphemeTrieId];
        float gW = gId != IndexedFloatFeature.InvalidIndex ? _weightVector[gId] : 0.0f;
        return G2PLatticeUtil.ScoreEdge(rnode, gW);
    }
}

// A prefix of the romaji suffix.
public struct RomajiPrefix : IEquatable<RomajiPrefix>, ITextLatticeConstraintState
{
    // The data has to be large enough to hold both:
    // - The maximum size of a single romaji->kana mapping + 1.
    // - The maximum size of a single node's romaji + 1.
    //
    // The +1 is to allow for a gemination prefix.
    //
    // The maximum size of a single romaji->kana mapping is 3.
    // The maximum size of a single node's romaji is:
    //   - 4 for the automatic alignments (max_romaji_span=4)
    //   - 6 for the supervised alignments.
    //
    // Note that we store the string aligned to the end of the buffer.
    public const int BufSize = 7;

    private RomajiBytes7 _data;
    private byte _len;

    public readonly int Len => _len;

    [UnscopedRef]
    public readonly ReadOnlySpan<byte> View => ((ReadOnlySpan<byte>)_data)[(BufSize - _len)..];

    // Prepends as much of s as possible to the prefix.
    // Removes the prepended part from s.
    public void TruncatedPrepend(ref ReadOnlySpan<byte> s)
    {
        int lenToPrepend = Math.Min(s.Length, BufSize - _len);
        s[(s.Length - lenToPrepend)..].CopyTo(((Span<byte>)_data)[(BufSize - _len - lenToPrepend)..]);
        _len += (byte)lenToPrepend;
        s = s[..^lenToPrepend];
    }

    // Keeps the first `newLen` bytes of the view (C++: copies them into a new
    // prefix).
    internal void KeepFirst(int newLen)
    {
        var newPrefix = default(RomajiPrefix);
        newPrefix._len = (byte)newLen;
        View[..newLen].CopyTo(((Span<byte>)newPrefix._data)[(BufSize - newLen)..]);
        this = newPrefix;
    }

    public readonly bool IsClosedSetEligible => true;

    public readonly bool Equals(RomajiPrefix other) => View.SequenceEqual(other.View);

    public override readonly bool Equals(object? obj) => obj is RomajiPrefix other && Equals(other);

    public override readonly int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(View);
        return hash.ToHashCode();
    }

    public static bool operator ==(RomajiPrefix a, RomajiPrefix b) => a.Equals(b);

    public static bool operator !=(RomajiPrefix a, RomajiPrefix b) => !a.Equals(b);

    public override readonly string ToString() => Encoding.UTF8.GetString(View);
}

public static class G2PLatticeUtil
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ScoreEdge(G2PNode rnode, float graphemeEdgeWeight) => rnode.Score + graphemeEdgeWeight;

    // Returns true if the edge (left, right) is valid.
    // Left is the Romaji label of the previous edge, right is the Romaji label of
    // the current edge.
    public static bool IsValidEdge(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        byte a = left.IsEmpty ? (byte)0 : left[^1];
        byte b = right.IsEmpty ? (byte)0 : right[0];

        // A long-vowel mark can only be preceded by a vowel.
        if (b == '-') return RomajiMatchers.IsRomajiVowel(a);

        // [a-z][a-z] bigrams are checked using the table generated by
        // extract_invalid_pairs.
        // Valid bigrams are:
        // 1. A substring of any romaji key
        // 2. A substring on the boundary of any two romaji keys.
        // 3. A valid gemination.
        // All other pairs are invalid.
        if (a >= 'a' && a <= 'z' && b >= 'a' && b <= 'z')
        {
            if (InvalidRomajiBigrams.IsInvalid(a - 'a', b - 'a')) return false;
        }

        return true;
    }

    public static bool IsValidEdge(string left, string right) =>
        IsValidEdge(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));

    public static void PrecomputeGraphemeEdgeFeatureIds(BaseFeatureIndexer indexer, uint numGraphemes,
                                                        out uint[] edgeFeatureIds)
    {
        uint numGraphemesEffective = numGraphemes + 1;
        edgeFeatureIds = new uint[numGraphemesEffective * numGraphemesEffective];
        for (uint g1 = 0; g1 < numGraphemesEffective; ++g1)
        {
            for (uint g2 = 0; g2 < numGraphemesEffective; ++g2)
            {
                edgeFeatureIds[g1 * numGraphemesEffective + g2] = GetGraphemeEdgeFeatureId(indexer, numGraphemes, g1, g2);
            }
        }
    }

    private static uint GetGraphemeEdgeFeatureId(BaseFeatureIndexer indexer, uint vocabularySize,
                                                 uint lGraphemeTrieId, uint rGraphemeTrieId)
    {
        uint lId = unchecked(lGraphemeTrieId + vocabularySize);
        uint rId = unchecked(rGraphemeTrieId + vocabularySize);
        ulong combined = ((ulong)lId << 32) | rId;
        Span<byte> s = stackalloc byte[sizeof(ulong)];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(s, combined);
        uint fp = FeatureFingerprint.Fingerprint32(indexer.HashFn, s);
        return indexer.IdFromFingerprint(fp);
    }

    public static byte[] GetRomajiFromPath<TNode>(IReadOnlyList<TNode> path)
        where TNode : G2PNode
    {
        int size = 0;
        foreach (TNode node in path) size += node.RomajiLen;
        var result = new byte[size];
        int pos = 0;
        foreach (TNode node in path)
        {
            node.Romaji.CopyTo(result.AsSpan(pos));
            pos += node.RomajiLen;
        }
        return result;
    }

    // Accumulates romaji right-to-left and prunes paths that cannot produce
    // valid romaji. Whenever the buffer is full, it strips the longest
    // unambiguous suffix (one whose left boundary cannot be straddled by any
    // romaji key) and validates it. Paths that accumulate a suffix that is not
    // valid romaji, or whose buffer is completely ambiguous, are pruned
    // (returns false; C++: std::nullopt).
    public static bool G2PPathConstraintTransition<TNode>(
        TNode lnode, TextLatticeViterbiPathToEnd<TNode, RomajiPrefix> pathToEnd, out RomajiPrefix newState)
        where TNode : class, IG2PRomajiNode =>
        G2PPathConstraintTransitionImpl(lnode.Romaji, lnode.Begin == 0, pathToEnd.Front.State, out newState);

    // The conversion is fully validated in G2PPathConstraintTransition,
    // so any path that reaches here is valid.
    public static bool G2PPathConstraintSatisfied(RomajiPrefix state) => true;

    // Returns the length of the longest *interior* unambiguous suffix of `s`,
    // i.e. the longest suffix s[cut..end] with cut > 0 such that no romaji key
    // straddles the cut.  A key straddles `cut` if it starts at some position
    // cut - k (where k >= 1) in the left part and continues into the right
    // part, meaning s.substr(cut - k, k + 1) is a prefix (proper or exact) of a
    // key.
    //
    // "Interior" (cut > 0) means we don't consume the entire buffer: there is at
    // least one character remaining on the left that might combine with future
    // romaji prepended from the left.  The full-buffer (cut == 0) case is
    // handled separately at start-of-text.
    //
    // Returns 0 if no interior safe cut exists within `s` (more context needed).
    private static int LongestUnambiguousSuffix(ReadOnlySpan<byte> s)
    {
        ShortStringPrefixMap map = RomajiToHiraganaData.GetEmbeddedRomajiToHiraganaData();
        int maxKeyLen = map.MaxKeyLength;
        // suffixLen < s.Length ensures cut > 0 (interior cuts only).
        for (int suffixLen = 1; suffixLen < s.Length; ++suffixLen)
        {
            int cut = s.Length - suffixLen;
            bool ambiguous = false;
            // Check for gemination across the cut point (e.g., s[cut - 1] ==
            // s[cut]). Gemination is handled dynamically during conversion (kk
            // -> っ + k), so kk does not exist in the prefix map.
            if (s[cut - 1] == s[cut] && RomajiMatchers.IsGeminatable(s[cut]))
            {
                ambiguous = true;
            }
            else
            {
                // Check if any key starts at cut - k (where 1 <= k <= min(cut,
                // maxKeyLen - 1)) and extends into s[cut] (taking k + 1
                // characters total).
                int maxCheck = Math.Min(cut, maxKeyLen - 1);
                for (int k = 1; k <= maxCheck; ++k)
                {
                    if (map.IsKeyPrefix(s.Slice(cut - k, k + 1)))
                    {
                        ambiguous = true;
                        break;
                    }
                }
            }
            if (!ambiguous)
            {
                return suffixLen;
            }
        }
        return 0;
    }

    // Accumulates romaji right-to-left and prunes paths that cannot produce
    // valid romaji.
    //
    // The algorithm:
    //  1. Prepend nodeRomaji into the buffer (truncating if it overflows).
    //  2. Once the buffer holds at least max_key_length characters, find the
    //     longest unambiguous suffix — the suffix whose left boundary cannot be
    //     "absorbed" by romaji prepended in the future — and validate it.
    //     If validation fails, prune; if it passes, strip that suffix and
    //     refill.
    //  3. Repeat while the buffer stays at or above the threshold.
    //  4. At start-of-text, validate the entire remaining buffer.
    //  5. If we couldn't consume all of nodeRomaji (buffer always full and never
    //     shrank), the path is too long — prune.
    public static bool G2PPathConstraintTransitionImpl(ReadOnlySpan<byte> nodeRomaji, bool isStartOfText,
                                                       RomajiPrefix prefix, out RomajiPrefix result)
    {
        result = default;
        ReadOnlySpan<byte> toPrepend = nodeRomaji;
        prefix.TruncatedPrepend(ref toPrepend);

        // Drain unambiguous suffixes as soon as the buffer holds enough
        // characters to guarantee a complete romaji mora plus preceding context
        // is present.
        //
        // This length is:
        // 1. max_key_length + 1 because a max-length key might be prepended,
        //    and we need to be able to absorb it completely.
        //    This is because we only cut at interior points (cut > 0), so buffer
        //    containing exactly a max-length key would not be drainable.
        // 2. For geminatable prefixes, we add another +1 to allow for cutting
        //    before the gemination.
        int drainThreshold =
            RomajiToHiraganaData.GetEmbeddedRomajiToHiraganaData().MaxKeyLength + 1 +
            (prefix.Len > 0 && RomajiMatchers.IsGeminatable(prefix.View[0]) ? 1 : 0);
        Debug.Assert(drainThreshold <= RomajiPrefix.BufSize);
        while (prefix.Len >= drainThreshold)
        {
            int unambiguousLen = LongestUnambiguousSuffix(prefix.View);

            if (unambiguousLen == 0)
            {
                // No interior cut found — every cut has a key potentially
                // straddling it. This can only happen when the buffer is
                // completely full (BufSize == drainThreshold) due to truncation.
                // At start-of-text we fall through to the BOS check; otherwise
                // prune.
                if (isStartOfText && toPrepend.IsEmpty) break;
                return false;
            }

            // Validate the unambiguous suffix.
            ReadOnlySpan<byte> unambiguousSuffix = prefix.View[(prefix.Len - unambiguousLen)..];
            if (!RomajiToKana.CanConvertRomajiToHiragana(unambiguousSuffix))
            {
                return false;
            }

            // Strip the unambiguous suffix from the buffer.
            prefix.KeepFirst(prefix.Len - unambiguousLen);

            // Try to top the buffer back up with more of toPrepend.
            if (!toPrepend.IsEmpty)
            {
                prefix.TruncatedPrepend(ref toPrepend);
            }
        }

        // We failed to consume all of nodeRomaji — the path is invalid.
        if (!toPrepend.IsEmpty) return false;

        // Buffer is not full. If we're at the start of text, validate what's
        // left.
        if (isStartOfText)
        {
            if (!RomajiToKana.CanConvertRomajiToHiragana(prefix.View)) return false;
            result = default;
            return true;
        }

        // Not at start of text — keep accumulating.
        result = prefix;
        return true;
    }
}

// Base G2P lattice with common constraints.
public abstract class BaseG2PLattice<TNode> : TextLatticeWithCustomEdgeConstraint<TNode>
    where TNode : G2PNode
{
    protected override bool HasCustomEdge(TNode lnode, TNode rnode) =>
        G2PLatticeUtil.IsValidEdge(lnode.Romaji, rnode.Romaji);

    // C++ G2PAllocator: AllocT<NodeT, 512>, AllocT<char, 128>,
    // AllocT<IndexedFloatFeatureVector, 1024>, AllocT<DebugFeatureVector, 1024>.
    protected override MAllocator CreateDefaultAllocator() =>
        new(MAllocator.AllocT<TNode>(512), MAllocator.AllocT<byte>(128),
            MAllocator.AllocT<SparseIndexedFloatFeatureVector>(1024, static () => new SparseIndexedFloatFeatureVector()),
            MAllocator.AllocT<List<DebugFeature>>(1024, static () => []));

    public void AllocateFeatureVectors(bool debug = false)
    {
        MAllocator allocator = MutableAllocator();
        foreach (TNode node in EachBeginNode())
        {
            if (node.FeatureVector == null)
            {
                node.FeatureVector = allocator.New<SparseIndexedFloatFeatureVector>();
            }
            node.FeatureVector.Clear();
            if (debug)
            {
                if (node.DebugFeatureVector == null)
                {
                    node.DebugFeatureVector = allocator.New<List<DebugFeature>>();
                }
                node.DebugFeatureVector.Clear();
            }
        }
    }

    public override string DebugString()
    {
        UnicodeString text = Text;
        var sb = new StringBuilder();
        sb.Append(text.ToString()).Append('\n');
        bool first = true;
        foreach (TNode node in EachBeginNode())
        {
            if (!first) sb.Append('\n');
            first = false;
            sb.Append(node.DebugString(text));
        }
        return sb.ToString();
    }
}

// The G2P lattice: a TextLattice parameterised over G2PNode.
public sealed class G2PLattice : BaseG2PLattice<G2PNode>
{
}
