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


// C# port of mecari/pron_converter/pron_aligner.h/.cc.
//
// C++ `absl::string_view` slices (whose `data()` pointers are compared and
// subtracted) are represented as `ArraySegment<byte>`: slices of the same
// array can be compared/subtracted through their `Offset`s, exactly like the
// C++ pointer arithmetic.

using System.Text;
using Subako.Nlp.Unicode;

namespace Mecari.PronConverter;

/// <summary>
/// A list of (surface, pron) pairs (C++
/// <c>std::vector&lt;std::pair&lt;absl::string_view, absl::string_view&gt;&gt;</c>).
/// The slices reference the input surface/pron buffers.
/// </summary>
public sealed class PronAlignment : List<(ArraySegment<byte> Surface, ArraySegment<byte> Pron)>
{
    public PronAlignment()
    {
    }

    public PronAlignment(IEnumerable<(ArraySegment<byte> Surface, ArraySegment<byte> Pron)> collection)
        : base(collection)
    {
    }

    /// <summary>Debug/test helper: the pairs as .NET strings.</summary>
    public List<(string Surface, string Pron)> ToStringPairs() =>
        this.Select(p => (Encoding.UTF8.GetString(p.Surface), Encoding.UTF8.GetString(p.Pron))).ToList();
}

/// <summary>
/// Computes character-by-mora pron(pron) to surface alignment.
/// Advanced API (class) to get more detailed information; the static methods
/// are the C++ free functions.
/// </summary>
public sealed class PronAligner
{
    public const uint UnalignedCost = uint.MaxValue;

    public const uint RobustAlignmentCostBase = ushort.MaxValue;

    private const int MaxLength = 8;

    // The costs of Robust alignment.
    // kRobustAlignmentCost[k - 1] stores the cost of the pron of length `k`.
    // The cost of length 2 is the smallest, reflecting the average length of
    // pron for single Kanji. Multiply kRobustAlignmentCostBase to get the actual
    // cost. The cost increases non-linearly to prefer shorter pron.
    private static readonly uint[] RobustAlignmentCostWeight = [10, 5, 20, 30, 50, 80, 120, 170];

    private readonly PronAlignerData _pronAlignerData;
    private PronAlignment _alignment = [];
    private readonly List<int> _surface2alignment = [];
    private uint _cost = UnalignedCost;

    private sealed class Token
    {
        public ArraySegment<byte> Pron;
        public uint Cost;
        public uint BacktraceCost;
        public Token? Prev;
    }

    public PronAligner(PronAlignerData pronAlignerData, ArraySegment<byte> surface, ArraySegment<byte> pron,
                       bool allowRobustAlignment = false)
    {
        _pronAlignerData = pronAlignerData;
        List<ArraySegment<byte>> surfaces = SplitIntoMoraSlices(surface);
        List<ArraySegment<byte>> prons = SplitIntoMoraSlices(pron);

        var tokens = new List<Token>[surfaces.Count + 2];
        for (int t = 0; t < tokens.Length; ++t) tokens[t] = new List<Token>(8);

        var bos = new Token { Pron = pron.Slice(0, 0) };
        tokens[0].Add(bos);

        var eos = new Token { Pron = pron.Slice(pron.Count, 0) };
        tokens[surfaces.Count + 1].Add(eos);

        for (int i = 0; i < surfaces.Count; ++i)
        {
            int rangeBegin = i;
            int rangeEnd = prons.Count - surfaces.Count + i;
            if (rangeEnd < rangeBegin)
            {
                MakeUnaligned(surface, pron);
                return;
            }
            for (int j = rangeBegin; j <= rangeEnd; ++j)
            {
                int length = Math.Min(MaxLength, rangeEnd - rangeBegin + 1);
                for (int k = 0; k < length; ++k)
                {
                    if (j + k > rangeEnd || (i == 0 && j >= 1) ||
                        (i == surfaces.Count - 1 && j + k < rangeEnd))
                    {
                        continue;
                    }
                    int subEnd = j + k + 1 == prons.Count ? pron.Offset + pron.Count : prons[j + k + 1].Offset;
                    var subPron = new ArraySegment<byte>(pron.Array!, prons[j].Offset, subEnd - prons[j].Offset);
                    if (!GetAlignmentCost(_pronAlignerData, surfaces[i], subPron, out uint cost))
                    {
                        if (allowRobustAlignment)
                        {
                            cost = RobustAlignmentCostWeight[k] * RobustAlignmentCostBase;
                        }
                        else
                        {
                            continue;
                        }
                    }
                    tokens[i + 1].Add(new Token { Pron = subPron, Cost = cost });
                }
            }
        }

        for (int i = 1; i < tokens.Length; ++i)
        {
            foreach (Token rtoken in tokens[i])
            {
                int rpos = rtoken.Pron.Offset - pron.Offset;
                uint bestCost = int.MaxValue;
                Token? bestToken = null;
                foreach (Token ltoken in tokens[i - 1])
                {
                    int lpos = ltoken.Pron.Offset - pron.Offset + ltoken.Pron.Count;
                    if (rpos != lpos || (i > 1 && ltoken.Prev is null)) continue;
                    uint c = unchecked(ltoken.BacktraceCost + rtoken.Cost);
                    if (bestCost > c)
                    {
                        bestToken = ltoken;
                        bestCost = c;
                    }
                }
                // TODO: Implements workaround for best_token == nullptr.
                rtoken.Prev = bestToken;
                rtoken.BacktraceCost = bestCost;
            }
        }

        if (eos.Prev is null)
        {
            MakeUnaligned(surface, pron);
            return;
        }

        // Backtrace.
        var alignment = new (ArraySegment<byte>, ArraySegment<byte>)[surfaces.Count];
        int index = surfaces.Count - 1;

        _cost = 0;
        uint prevCost = 0;
        for (Token token = eos.Prev; index >= 0 && token.Prev is not null; token = token.Prev)
        {
            // Not allow to have contiguous robust alignments.
            if (IsInvalidAlignment(prevCost, token.Cost)) break;
            alignment[index] = (surfaces[index], token.Pron);
            prevCost = token.Cost;
            _cost = unchecked(_cost + token.Cost);
            --index;
        }

        if (index != -1)
        {
            MakeUnaligned(surface, pron);
            return;
        }

        _alignment = new PronAlignment(alignment);
        MakeSurface2Alignment();
    }

    /// <summary>String convenience overload (UTF-8 encodes the inputs).</summary>
    public PronAligner(PronAlignerData pronAlignerData, string surface, string pron,
                       bool allowRobustAlignment = false)
        : this(pronAlignerData, Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pron), allowRobustAlignment)
    {
    }

    private static bool IsInvalidAlignment(uint prevCost, uint curCost) =>
        prevCost > RobustAlignmentCostBase && curCost > RobustAlignmentCostBase;

    private static List<ArraySegment<byte>> SplitIntoMoraSlices(ArraySegment<byte> s)
    {
        var result = new List<ArraySegment<byte>>();
        for (var it = new MoraIterator(s, NonMoraHandling.YieldNonMoraAsIndividualCodePoints); !it.AtEnd;
             it.Increment())
        {
            result.Add(s.Slice(it.CurrentOffset, it.CurrentLength));
        }
        return result;
    }

    public int Size => _alignment.Count;

    public ArraySegment<byte> Surface(int i) => _alignment[i].Surface;

    public ArraySegment<byte> Pron(int i) => _alignment[i].Pron;

    public PronAlignment Alignment => _alignment;

    public uint Cost => _cost;

    /// <summary>
    /// Given a character-wise span [begin, end), returns the sub-pron
    /// corresponding to the span. Returns an empty string if no alignment is
    /// found. Note that the span (begin/end) is not the index for `alignment`, but
    /// the Unicode character index with respect to the input `surface`.
    ///
    /// Example:
    /// alignment: [東|とう][京|きょう][大|だい][学|がく]
    ///  slice_pron(0, 1) = とう
    ///  slice_pron(0, 2) = とうきょう
    ///  slice_pron(1, 4) = きょうだいがく
    ///
    /// alignment: [東京|とうょう][大|だい][学|がく]
    ///  slice_pron(0, 1) = "" (no aligment for "東")
    ///  slice_pron(0, 2) = とうきょう
    ///  slice_pron(1, 4) = きょうだいがく
    /// </summary>
    public ArraySegment<byte> SlicePron(int begin, int end)
    {
        if (end == 0) return ArraySegment<byte>.Empty;
        int b = _surface2alignment[begin];
        int e = _surface2alignment[end - 1];
        if (b <= e && (begin == 0 || _surface2alignment[begin - 1] != b) &&
            (end == _surface2alignment.Count || _surface2alignment[end] != e))
        {
            ArraySegment<byte> pb = _alignment[b].Pron;
            ArraySegment<byte> pe = _alignment[e].Pron;
            int len = pe.Offset - pb.Offset + pe.Count;
            return new ArraySegment<byte>(pb.Array!, pb.Offset, len);
        }
        return ArraySegment<byte>.Empty;
    }

    private void MakeUnaligned(ArraySegment<byte> surface, ArraySegment<byte> pron)
    {
        _alignment = [(surface, pron)];
        _cost = UnalignedCost;
        MakeSurface2Alignment();
    }

    private void MakeSurface2Alignment()
    {
        _surface2alignment.Clear();
        for (int i = 0; i < _alignment.Count; ++i)
        {
            int size = Utf8Decode.Utf8StrLen(_alignment[i].Surface);
            for (int n = 0; n < size; ++n) _surface2alignment.Add(i);
        }
        _surface2alignment.Add(_alignment.Count);
    }

    // ---- Free functions of pron_aligner.h ----

    /// <summary>
    /// Returns internal cost that `surface` is pronounced as `pron`.
    /// smaller is better.
    /// </summary>
    public static bool GetAlignmentCost(PronAlignerData pronAlignerData, ReadOnlySpan<byte> surface,
                                        ReadOnlySpan<byte> pron, out uint cost)
    {
        ushort? result = pronAlignerData.GetCost(surface, pron);
        if (result is not { } value)
        {
            cost = 0;
            return false;
        }
        cost = value;
        return true;
    }

    private static PronAlignment GetPronAlignmentInternal(ArraySegment<byte> surface, ArraySegment<byte> pron,
                                                          PronAlignerData pronAlignerData,
                                                          bool allowRobustAlignment, out uint cost)
    {
        var aligner = new PronAligner(pronAlignerData, surface, pron, allowRobustAlignment);
        cost = aligner.Cost;
        return new PronAlignment(aligner.Alignment);
    }

    /// <summary>
    /// Computes character-by-mora pron(pron) to surface alignment.
    ///
    /// This module accepts both pron and reading.
    /// Example:
    /// {東,とう},{京,きょう} = GetPronAlignment("東京", "とうきょう")
    /// {東,とう},{京,きょー} = GetPronAlignment("東京", "とうきょー")
    ///
    /// We can identify the invalid pron assignment by finding the sub
    /// character whose pron starts with ー
    /// Example:
    /// {武,たけ},{井,ー} = GetPronAlignment("武井", "たけー")
    /// "井" should be pronounced as "い" in this case.
    /// </summary>
    public static PronAlignment GetPronAlignment(ArraySegment<byte> surface, ArraySegment<byte> pron,
                                                 PronAlignerData pronAlignerData, out uint cost) =>
        GetPronAlignmentInternal(surface, pron, pronAlignerData, allowRobustAlignment: false, out cost);

    /// <inheritdoc cref="GetPronAlignment(ArraySegment{byte}, ArraySegment{byte}, PronAlignerData, out uint)"/>
    public static PronAlignment GetPronAlignment(ArraySegment<byte> surface, ArraySegment<byte> pron,
                                                 PronAlignerData pronAlignerData) =>
        GetPronAlignment(surface, pron, pronAlignerData, out _);

    /// <inheritdoc cref="GetPronAlignment(ArraySegment{byte}, ArraySegment{byte}, PronAlignerData, out uint)"/>
    public static PronAlignment GetPronAlignment(string surface, string pron, PronAlignerData pronAlignerData) =>
        GetPronAlignment(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pron), pronAlignerData, out _);

    /// <summary>
    /// If the pronunciation of a kanji character is unknown, but can be predicted
    /// from the alignments of surrounding characters, we will use the predicted
    /// alignment. Note that the robust mode uses more heap memory and is slightly
    /// slower because it generates unknown alignments.
    ///
    /// Example:
    /// Only {千,ち} and {の,の} are known
    /// {千,ち},{温,はる},{の,の} = GetRobustPronAlignment("千温の", "ちはるの")
    /// {温,はる} can be predicted from the surrounding alignments.
    ///
    /// Note that predicted alignments are not allowed to be continuous.
    /// </summary>
    public static PronAlignment GetRobustPronAlignment(ArraySegment<byte> surface, ArraySegment<byte> pron,
                                                       PronAlignerData pronAlignerData, out uint cost) =>
        GetPronAlignmentInternal(surface, pron, pronAlignerData, allowRobustAlignment: true, out cost);

    /// <inheritdoc cref="GetRobustPronAlignment(ArraySegment{byte}, ArraySegment{byte}, PronAlignerData, out uint)"/>
    public static PronAlignment GetRobustPronAlignment(ArraySegment<byte> surface, ArraySegment<byte> pron,
                                                       PronAlignerData pronAlignerData) =>
        GetRobustPronAlignment(surface, pron, pronAlignerData, out _);

    /// <inheritdoc cref="GetRobustPronAlignment(ArraySegment{byte}, ArraySegment{byte}, PronAlignerData, out uint)"/>
    public static PronAlignment GetRobustPronAlignment(string surface, string pron,
                                                       PronAlignerData pronAlignerData) =>
        GetRobustPronAlignment(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pron), pronAlignerData,
                               out _);

    public static uint GetPronAlignmentCost(ArraySegment<byte> surface, ArraySegment<byte> pron,
                                            PronAlignerData pronAlignerData)
    {
        GetPronAlignment(surface, pron, pronAlignerData, out uint cost);
        return cost;
    }

    public static uint GetPronAlignmentCost(string surface, string pron, PronAlignerData pronAlignerData) =>
        GetPronAlignmentCost(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pron), pronAlignerData);
}
