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

// C# port of gloop/util/coding/shrunk-array.h/.cc (used by hamlex's
// ShrunkArrayElementDecoder and ShrunkArrayBuilder).
//
// Only the parts used by hamlex are ported: the writer for uint64 input (the
// encoding does not depend on the C++ raw input type) and the
// UnalignedLittleEndianReader (Bind, Bind1, Get, SharedGet), which reads the
// little-endian uint64 array stored in a flatbuffer byte vector.
//
// A "shrunk array" is simply a read-only array of uint64 that represents a
// larger array of uint64. See the C++ header for the full description of the
// data layout, which is reproduced bit for bit here.

using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex;

public static class ShrunkArray
{
    // The following are constants, not parameters. Things might break if they
    // were changed.
    private const int kPositionInTagMapBits = 5;
    private const int kPositionsPerTagMap = 1 << kPositionInTagMapBits;
    private const int kPositionInTagMapMask = kPositionsPerTagMap - 1;
    private const int kPositionsPerHalfBlock = kPositionsPerTagMap * 2;
    private const int kPositionsPerBlock = kPositionsPerTagMap * 4;
    private const int kPositionInBlockMask = kPositionsPerBlock - 1;
    private const int kHalfBlockSizeMax = 1 << (kPositionInTagMapBits + 1 + 6);
    private const int kHalfBlockSizeBits = kPositionInTagMapBits + 1 + 6 + 1;
    private const int kProfileBits = 64 / kPositionsPerTagMap;
    private const int kNumProfiles = 1 << kProfileBits;
    private const int kProfileMask = kNumProfiles - 1;
    private const int kSublexBits = 2;
    private const int kNumSublexicons = 1 << kSublexBits;
    private const int kSublexMask = kNumSublexicons - 1;
    private const int kNumLexWidths = kNumProfiles + kNumSublexicons - 1;

    private const long kint64one = 1;
    private const ulong kuint64one = 1;
    private const ulong kOffsetMax = ulong.MaxValue >> kHalfBlockSizeBits;

    // Write(raw_array, complexity, decode_key, shrunk_vector) reads the
    // elements of raw_array, encodes them, appends the result to shrunk_vector,
    // and writes a decode key that will be needed to recover the raw values
    // from the shrunk array. The complexity parameter must be 1, 2, or 3. See
    // the C++ header for details.
    public static void Write(ReadOnlySpan<ulong> rawArray, int complexity, Span<ulong> decodeKey,
                             List<ulong> shrunkVector)
    {
        Debug.Assert(decodeKey.Length >= 2);
        var writer = new Writer(rawArray.ToArray(), complexity, shrunkVector);
        writer.DoIt(decodeKey);
    }

    // The number of bits needed to distinguish n values:
    private static int BitsNeededToDistinguish(long n) =>
        n <= 1 ? 0 : (63 - BitOperations.LeadingZeroCount((ulong)(n - 1))) + 1;

    // The number of bits needed to represent the value n.
    private static int BitsNeededToRepresent(ulong n) => 64 - BitOperations.LeadingZeroCount(n);

    // Convert int to ulong, clamping negative values to zero.
    private static ulong Clamp(int n) => (ulong)Math.Max(0, n);

    // Writer implements ShrunkArray::Write().
    private sealed class Writer
    {
        // A ValueFreq is a raw value and the number of times it occurs.
        private struct ValueFreq
        {
            public ulong Value;
            public long Freq;
        }

        // An array of ValueInfo is intended to parallel a sorted array of
        // ValueFreq, and contains cumulative information about the values.
        private struct ValueInfo
        {
            // Positions occupied by all prior values, not including this value.
            public long PositionsPrior;

            // The maximum of all prior values, not including this value.
            public ulong ValueMaxPrior;

            // Bits needed to represent value_max_prior.
            public int WidthMaxPrior;

            // Index into values_remaining_at_rank_of_width_, or negative.
            public int ValuesRemainingRank;
        }

        private struct DirectSplit
        {
            public long Bits;       // Total bits used by this and all narrower profiles.
            public int NextWidth;   // Width of next narrower profile.
        }

        // Inputs
        private readonly ulong[] _in;
        private readonly int _complexity;
        private readonly List<ulong> _out;

        // Stats
        private long _positionsIndexed;
        private int _widthMin;
        private int _widthMax;
        private int _widthSpan;
        private long _values;
        private readonly long[] _valuesOfWidth = new long[65];
        private readonly long[] _positionsOfWidth = new long[65];
        private readonly Dictionary<ulong, long> _freqOfValueMap = new();
        private long[] _freqOfValueVec = [];
        private long _valuesRepeated;
        private readonly long[] _valuesNonrepeatedOfWidth = new long[65];
        private ValueFreq[] _sortedValuesRepeated = [];
        private ValueInfo[]? _valueInfo;
        private long[][]? _valuesRemainingAtRankOfWidth;

        // Search state
        private long _bestBitsIndex;
        private long _bestBitsMain;
        private long _bestBitsLex;
        private readonly int[] _bestWidthMain = new int[kNumProfiles];
        private readonly int[] _bestWidthLex = new int[kNumLexWidths];
        private readonly DirectSplit[][] _directSplitTable =
            [new DirectSplit[65], new DirectSplit[65], new DirectSplit[65]];

        // Encoding state
        private ulong _offsetBase;
        private int _bitsBuffered;
        private ulong _bitBuffer;
        private int _directBegin;
        private int _directEnd;
        private int _directLast;
        private readonly ulong[] _directValueMax = new ulong[kNumProfiles];
        private readonly Dictionary<ulong, ulong> _lexiconIndexForValue = new();
        private readonly List<ulong> _vecLexiconIndexForValue = new();

        public Writer(ulong[] input, int complexity, List<ulong> shrunkVector)
        {
            _in = input;
            _complexity = complexity;
            _out = shrunkVector;
            Status.Check(_complexity >= 1);
            Status.Check(_complexity <= 3);
        }

        private long Positions => _in.Length;

        private void ForEachValueFreq(Action<ulong, long> func)
        {
            if (_freqOfValueVec.Length != 0)
            {
                for (int value = 0; value < _freqOfValueVec.Length; ++value)
                {
                    if (_freqOfValueVec[value] == 0) continue;
                    func((ulong)value, _freqOfValueVec[value]);
                }
            }
            else
            {
                foreach (var (value, freq) in _freqOfValueMap) func(value, freq);
            }
        }

        // MoreFrequentThenSmaller(p1, p2) returns true if the first is more
        // frequent than the second, or in case of a tie, if the first value is
        // less than the second.
        private static int CompareMoreFrequentThenSmaller(ValueFreq p1, ValueFreq p2)
        {
            if (p1.Freq != p2.Freq) return p1.Freq > p2.Freq ? -1 : 1;
            return p1.Value.CompareTo(p2.Value);
        }

        private void InitStats()
        {
            Status.Check(Positions > 0);

            // Complexity 1 is trivial, and needs only width_max_.
            if (_complexity == 1)
            {
                _widthMax = BitsNeededToRepresent(_in.Max());
                return;
            }

            // Determine how much padding the end of the index would need.
            long halfBlocks = (Positions - 1) / kPositionsPerHalfBlock + 1;
            if ((halfBlocks & 1) != 0)
            {
                _positionsIndexed = halfBlocks * kPositionsPerHalfBlock;
            }
            else
            {
                long quarterBlocks = (Positions - 1) / kPositionsPerTagMap + 1;
                _positionsIndexed = (quarterBlocks & 1) != 0 ? quarterBlocks * kPositionsPerTagMap : Positions;
            }

            // Calculate value frequencies and extreme values.
            ulong valueMax;
            {
                ulong min = _in.Min();
                ulong max = _in.Max();
                _widthMin = BitsNeededToRepresent(min);
                valueMax = max;
                _widthMax = BitsNeededToRepresent(valueMax);
                _widthSpan = _widthMax - _widthMin + 1;
            }

            // Initialize counters for non-repeated values of each width.
            Array.Fill(_positionsOfWidth, 0, _widthMin, _widthSpan);
            Array.Fill(_valuesOfWidth, 0, _widthMin, _widthSpan);
            Array.Fill(_valuesNonrepeatedOfWidth, 0, _widthMin, _widthSpan);

            // Compute frequencies of values.
            ulong valuesRepeated = 0;
            const ulong kSizeMultiplier = 10;
            if (valueMax < kSizeMultiplier * (ulong)Positions)
            {
                ulong values = 0;
                _freqOfValueVec = new long[checked((int)(valueMax + 1))];
                foreach (ulong value in _in)
                {
                    long freq = ++_freqOfValueVec[(int)value];
                    values += freq == 1 ? 1UL : 0UL;
                    valuesRepeated += freq == 2 ? 1UL : 0UL;
                }
                _values = (long)values;
            }
            else
            {
                foreach (ulong value in _in)
                {
                    _freqOfValueMap.TryGetValue(value, out long freq);
                    ++freq;
                    _freqOfValueMap[value] = freq;
                    valuesRepeated += freq == 2 ? 1UL : 0UL;
                }
                _values = _freqOfValueMap.Count;
            }
            _valuesRepeated = (long)valuesRepeated;

            // Collect and sort repeated values, and count non-repeated values of
            // each width.
            _sortedValuesRepeated = new ValueFreq[Math.Max(_valuesRepeated, 1)];
            long n = 0;
            ForEachValueFreq((value, freq) =>
            {
                Debug.Assert(freq >= 1);
                if (freq == 1)
                {
                    ++_valuesNonrepeatedOfWidth[BitsNeededToRepresent(value)];
                }
                else
                {
                    _sortedValuesRepeated[n++] = new ValueFreq { Value = value, Freq = freq };
                }
            });

            Status.Check(n == _valuesRepeated);

            Array.Sort(_sortedValuesRepeated, 0, (int)_valuesRepeated,
                       Comparer<ValueFreq>.Create(CompareMoreFrequentThenSmaller));

            // Summarize the distribution of values and positions by width, for
            // the full set and for prefixes of the sorted array of repeated
            // values.

            // For complexity 2, only the first element of value_info_ is needed.
            long valuesAnnotated = _complexity == 2 ? 0 : _valuesRepeated;

            _valueInfo = new ValueInfo[valuesAnnotated + 1];
            long positionsPrior = 0;
            int widthMaxPrior = 0, ranks = 0;
            ulong valueMaxPrior = 0, valueThreshold = 0;

            _valueInfo[0].PositionsPrior = positionsPrior;
            _valueInfo[0].ValueMaxPrior = valueMaxPrior;
            _valueInfo[0].WidthMaxPrior = widthMaxPrior;
            _valueInfo[0].ValuesRemainingRank = ranks++;

            for (long i = 1; i <= valuesAnnotated; ++i)
            {
                ValueFreq vf = _sortedValuesRepeated[i - 1];
                valueMaxPrior = Math.Max(valueMaxPrior, vf.Value);
                if (valueMaxPrior > valueThreshold)
                {
                    widthMaxPrior = BitsNeededToRepresent(valueMaxPrior);
                    valueThreshold = ulong.MaxValue >> (64 - widthMaxPrior);
                }
                _valueInfo[i].ValueMaxPrior = valueMaxPrior;
                _valueInfo[i].WidthMaxPrior = widthMaxPrior;
                positionsPrior += vf.Freq;
                _valueInfo[i].PositionsPrior = positionsPrior;
                _valueInfo[i].ValuesRemainingRank =
                    BitOperations.PopCount(unchecked((uint)i)) > kNumProfiles - 1 ? -1 : ranks++;
            }

            _valuesRemainingAtRankOfWidth = new long[ranks][];
            for (int r = 0; r < ranks; ++r) _valuesRemainingAtRankOfWidth[r] = new long[65];

            for (long i = _valuesRepeated; ;)
            {
                if (i <= valuesAnnotated)
                {
                    int rank = _valueInfo[i].ValuesRemainingRank;
                    if (rank >= 0)
                    {
                        Array.Copy(_valuesOfWidth, _widthMin, _valuesRemainingAtRankOfWidth[rank], _widthMin,
                                   _widthSpan);
                    }
                }

                if (--i < 0) break;
                ValueFreq vf = _sortedValuesRepeated[i];
                int width = BitsNeededToRepresent(vf.Value);
                _positionsOfWidth[width] += vf.Freq;
                ++_valuesOfWidth[width];
            }

            for (int w = _widthMin; w <= _widthMax; ++w)
            {
                _positionsOfWidth[w] += _valuesNonrepeatedOfWidth[w];
                _valuesOfWidth[w] += _valuesNonrepeatedOfWidth[w];
            }
        }

        // BestDirectSplit(positions_of_width, p, w) returns the optimal split
        // between profile p+1 (of width w) and profile p.
        private DirectSplit BestDirectSplit(long[] positionsOfWidth, int p, int w)
        {
            Status.Check(p >= 0);
            Status.Check(w >= _widthMin);

            // Start with nothing in profile p+1.
            long bits = 0;
            int nextW = w;
            DirectSplit best;
            best.NextWidth = nextW;
            best.Bits = _directSplitTable[p][nextW].Bits;

            // Try adding more to profile p+1.
            while (nextW > _widthMin)
            {
                bits += positionsOfWidth[nextW--] * w;
                long bitsTotal = bits + _directSplitTable[p][nextW].Bits;
                if (bitsTotal < best.Bits)
                {
                    best.Bits = bitsTotal;
                    best.NextWidth = nextW;
                }
            }

            return best;
        }

        private void FillDirectSplitTable(long[] positionsOfWidth, int pMax)
        {
            Status.Check(pMax >= 0);
            long positionsSum = 0;

            for (int w = _widthMin; w <= _widthMax; ++w)
            {
                positionsSum += positionsOfWidth[w];
                _directSplitTable[0][w].Bits = positionsSum * w;
            }

            for (int p = 0; p < pMax; ++p)
            {
                for (int w = _widthMin; w <= _widthMax; ++w)
                {
                    _directSplitTable[p + 1][w] = BestDirectSplit(positionsOfWidth, p, w);
                }
            }
        }

        // Returns the number of lexicon bits required for the last lexicon and
        // overwrites widthLex[0 .. kNumSublexicons-1] with the entry widths.
        private long LastLexSize(long valuesLex, ReadOnlySpan<long> valuesLexOfWidth, Span<int> widthLex)
        {
            // Fill the sub-lexicons, putting the smallest values in the first
            // sub-lexicon, and so on.
            int w = _widthMin - 1;
            long valuesPending = 0, bitsLex = 0;

            for (int s = 0; s < kNumSublexicons; ++s)
            {
                int roundingBias = kNumSublexicons - 1 - s;
                long values = (valuesLex + roundingBias) >> kSublexBits;
                while (valuesPending < values) valuesPending += valuesLexOfWidth[++w];
                // The data layout requires lexicon entry widths to be nonzero:
                int widthSublex = Math.Max(w, 1);
                widthLex[s] = widthSublex;
                bitsLex += values * widthSublex;
                valuesPending -= values;
            }

            Debug.Assert(valuesPending == 0);
            Debug.Assert(w <= _widthMax);
            return bitsLex;
        }

        // Explores the parameter space recursively. See the C++ source for the
        // detailed description of the inputs, outputs and heuristics.
        private bool FindBestLexicons(int profilesRemaining, int widthStart, long valuesCovered, long bitsToBeat,
                                      out long bitsMain, out long bitsLex, Span<int> widthMain, Span<int> widthLex)
        {
            bitsMain = 0;
            bitsLex = 0;
            Debug.Assert(profilesRemaining >= 1);
            Debug.Assert(valuesCovered <= _valuesRepeated);

            // We will use exactly one profile in this call, leaving the rest to
            // a recursive call.
            --profilesRemaining;

            long valuesRepeatedUncovered = _valuesRepeated - valuesCovered;
            long valuesUncovered = _values - valuesCovered;
            int vi = checked((int)valuesCovered);
            long positionsCovered = _valueInfo![vi].PositionsPrior;
            Debug.Assert(_valueInfo[vi].ValuesRemainingRank >= 0);
            long[] valuesRemainingOfWidth = _valuesRemainingAtRankOfWidth![_valueInfo[vi].ValuesRemainingRank];

            long bestBitsMain = -1, bestBitsLex = -1, bestBitsTotal;
            long valuesLex;
            Span<long> valuesLexOfWidth = stackalloc long[65];
            int tryWidthMain;
            Span<int> tryWidthLex = stackalloc int[kNumSublexicons];

            // The greatest main width among the direct profiles, or -1 if we
            // don't use any direct profiles:
            int bestWidthDirectMax = -1;

            if (profilesRemaining == 0)
            {
                // We must use the last lexicon, and it must include all the
                // nonrepeated values.
                for (int w = _widthMin; w <= _widthMax; ++w)
                {
                    valuesLexOfWidth[w] = valuesRemainingOfWidth[w] + _valuesNonrepeatedOfWidth[w];
                }

                valuesLex = valuesUncovered;
                tryWidthMain = BitsNeededToDistinguish(valuesLex);
                bestBitsMain = (Positions - positionsCovered) * tryWidthMain;
                bestBitsLex = LastLexSize(valuesLex, valuesLexOfWidth, tryWidthLex);
                bestBitsTotal = bestBitsMain + bestBitsLex;
                if (bestBitsTotal < bitsToBeat)
                {
                    widthMain[0] = tryWidthMain;
                    tryWidthLex.CopyTo(widthLex);
                }
            }
            else
            {
                // We may use the last lexicon, or we may use a non-last lexicon.
                // First consider using the last lexicon, which may include some
                // of the nonrepeated values.
                int p = profilesRemaining - 1;  // last direct profile
                valuesRemainingOfWidth.AsSpan(_widthMin, _widthSpan).CopyTo(valuesLexOfWidth[_widthMin..]);
                valuesLex = valuesRepeatedUncovered;
                long positionsLex = Positions - positionsCovered - (_values - _valuesRepeated);
                bestBitsTotal = bitsToBeat;

                long tryBitsTotal, tryBitsMain, tryBitsLex;

                // Start out including none of the nonrepeated values, then try
                // including the widest ones, then the next-widest ones, and so
                // on.
                for (int w = _widthMax; w >= _widthMin; --w)
                {
                    // We need enough lexicon entries to satisfy width_start.
                    if (valuesLex < (kint64one << widthStart)) goto next_w;

                    // Bits needed for positions containing lexicon indices:
                    tryWidthMain = BitsNeededToDistinguish(valuesLex);
                    tryBitsMain = positionsLex * tryWidthMain;

                    // try_width_main and positions_lex are nondecreasing, so if
                    // they already use too many bits, stop the loop.
                    if (tryBitsMain >= bestBitsTotal) break;

                    // Add the bits needed for positions containing literal values.
                    tryBitsMain += _directSplitTable[p][w].Bits;

                    // If we already use too many bits without the lexicon, don't
                    // bother computing the lexicon size.
                    if (tryBitsMain >= bestBitsTotal) goto next_w;

                    // Add the bits needed for the lexicon.
                    tryBitsLex = LastLexSize(valuesLex, valuesLexOfWidth, tryWidthLex);
                    tryBitsTotal = tryBitsLex + tryBitsMain;

                    if (tryBitsTotal < bestBitsTotal)
                    {
                        bestBitsTotal = tryBitsTotal;
                        bestBitsLex = tryBitsLex;
                        bestBitsMain = tryBitsMain;
                        widthMain[profilesRemaining] = tryWidthMain;
                        tryWidthLex.CopyTo(widthLex[profilesRemaining..]);
                        bestWidthDirectMax = w;
                    }

                next_w:
                    {
                        long delta = _valuesNonrepeatedOfWidth[w];
                        valuesLexOfWidth[w] += delta;
                        valuesLex += delta;
                        positionsLex += delta;
                    }
                }

                // Now consider using a non-last lexicon.

                Span<int> nextWidthMain = stackalloc int[kNumProfiles - 1];
                Span<int> nextWidthLex = stackalloc int[kNumLexWidths - 1];

                // Note: in C++ `values_lex` is redeclared here as an `int`.
                for (int w = widthStart, valuesLexInt = unchecked((int)(kint64one << w));
                     // Our self-imposed pruning constraints require a non-last
                     // lexicon to contain only repeated values...
                     valuesLexInt <= valuesRepeatedUncovered &&
                     // ...and to leave enough values that the last lexicon's
                     // main width can be at least w.
                     valuesLexInt + (valuesLexInt >> 1) < valuesUncovered;
                     ++w, valuesLexInt = unchecked((int)(kint64one << w)))
                {
                    int nextVi = vi + valuesLexInt;
                    positionsLex = _valueInfo[nextVi].PositionsPrior - positionsCovered;
                    long tryBitsMain2 = positionsLex * w;
                    if (tryBitsMain2 >= bestBitsTotal) continue;
                    int tryWidthLex2 = _valueInfo[nextVi].WidthMaxPrior;
                    Debug.Assert(_valueInfo[vi].ValueMaxPrior <= _valueInfo[nextVi].ValueMaxPrior);

                    // If value_max_prior is different at both ends of the range
                    // covered by the lexicon, then try_width_lex is the correct
                    // width for the lexicon entries; otherwise, it may be an
                    // overestimate, so tighten it up.
                    if (_valueInfo[vi].ValueMaxPrior == _valueInfo[nextVi].ValueMaxPrior)
                    {
                        Debug.Assert(_valueInfo[nextVi].ValuesRemainingRank >= 0);
                        long[] nextValuesRemainingOfWidth =
                            _valuesRemainingAtRankOfWidth[_valueInfo[nextVi].ValuesRemainingRank];
                        while (valuesRemainingOfWidth[tryWidthLex2] == nextValuesRemainingOfWidth[tryWidthLex2])
                        {
                            --tryWidthLex2;
                            Debug.Assert(tryWidthLex2 >= _widthMin);
                        }
                    }

                    // C++ computes this product in `int`.
                    long tryBitsLex2 = unchecked(valuesLexInt * tryWidthLex2);
                    long nextBitsToBeat = bestBitsTotal - tryBitsMain2 - tryBitsLex2;
                    if (nextBitsToBeat <= 0) continue;

                    if (FindBestLexicons(profilesRemaining, w, valuesCovered + valuesLexInt, nextBitsToBeat,
                                         out long nextBitsMain, out long nextBitsLex, nextWidthMain, nextWidthLex))
                    {
                        bestBitsMain = tryBitsMain2 + nextBitsMain;
                        bestBitsLex = tryBitsLex2 + nextBitsLex;
                        Debug.Assert(bestBitsTotal > bestBitsMain + bestBitsLex);
                        bestBitsTotal = bestBitsMain + bestBitsLex;
                        widthMain[0] = w;
                        nextWidthMain[..profilesRemaining].CopyTo(widthMain[1..]);
                        widthLex[0] = tryWidthLex2;
                        nextWidthLex[..(profilesRemaining + kNumSublexicons - 1)].CopyTo(widthLex[1..]);
                        bestWidthDirectMax = -1;

                        // Notice that width_lex[0] could be zero, which would
                        // mean this profile isn't an indirect profile at all,
                        // but is actually a direct profile. That's okay.
                    }
                }
            }

            if (bestBitsTotal >= bitsToBeat) return false;

            if (bestWidthDirectMax >= 0)
            {
                int p = profilesRemaining - 1;
                int w = widthMain[p] = bestWidthDirectMax;
                widthLex[p] = -1;
                while (--p >= 0)
                {
                    w = widthMain[p] = _directSplitTable[p + 1][w].NextWidth;
                    widthLex[p] = -1;
                }
            }

            bitsMain = bestBitsMain;
            bitsLex = bestBitsLex;
            return true;
        }

        private void ChooseParams()
        {
            _bestBitsIndex = 0;
            _bestBitsMain = 0;
            _bestBitsLex = 0;
            for (int i = 0; i < kNumProfiles; ++i) _bestWidthMain[i] = -1;
            for (int i = 0; i < kNumLexWidths; ++i) _bestWidthLex[i] = -1;

            /////////////////////////
            // one-profile strategies

            // direct:
            _bestBitsMain = Positions * _widthMax;
            _bestWidthMain[kNumProfiles - 1] = _widthMax;

            // All remaining modes require more than 1 memory access to decode.
            if (_complexity == 1) return;

            // indirect:
            long bitsToBeat = _bestBitsMain;
            if (FindBestLexicons(1,  // profiles_remaining
                                 0,  // width_start
                                 0,  // values_covered
                                 bitsToBeat, out long bitsMain, out long bitsLex,
                                 _bestWidthMain.AsSpan(kNumProfiles - 1),
                                 _bestWidthLex.AsSpan(kNumProfiles - 1)))
            {
                _bestBitsMain = bitsMain;
                _bestBitsLex = bitsLex;
            }

            //////////////////////////
            // four-profile strategies

            // With more than one profile, we need an index.
            long blocks = (Positions - 1) / kPositionsPerBlock + 1;
            long bitsIndex = blocks * 64 +                        // for the offset/size fields
                             _positionsIndexed * kProfileBits;   // for the profile tag maps
            bitsToBeat = _bestBitsMain + _bestBitsLex - bitsIndex;

            // Just assume we'll need the most possible pad bits (63), and
            // subtract them from the budget now.
            bitsToBeat -= 63;

            // all-direct:
            FillDirectSplitTable(_positionsOfWidth, kNumProfiles - 2);
            DirectSplit split = BestDirectSplit(_positionsOfWidth, kNumProfiles - 2, _widthMax);
            if (split.Bits < bitsToBeat)
            {
                bitsToBeat = split.Bits;
                _bestBitsMain = split.Bits;
                _bestBitsLex = 0;
                _bestBitsIndex = bitsIndex;
                for (int i = 0; i < kNumLexWidths; ++i) _bestWidthLex[i] = -1;
                int p = kNumProfiles;
                _bestWidthMain[--p] = _widthMax;
                int w = _bestWidthMain[--p] = split.NextWidth;
                while (--p >= 0)
                {
                    w = _bestWidthMain[p] = _directSplitTable[p + 1][w].NextWidth;
                }
            }

            // All remaining modes require more than 2 memory accesses to decode.
            if (_complexity == 2) return;

            // some-indirect:
            FillDirectSplitTable(_valuesNonrepeatedOfWidth, kNumProfiles - 2);
            if (FindBestLexicons(kNumProfiles,
                                 0,  // width_start
                                 0,  // values_covered
                                 bitsToBeat, out bitsMain, out bitsLex, _bestWidthMain, _bestWidthLex))
            {
                _bestBitsMain = bitsMain;
                _bestBitsLex = bitsLex;
                _bestBitsIndex = bitsIndex;
            }
        }

        private void InitEncodingState()
        {
            // Initialize bit buffer.
            _bitBuffer = 0;
            if (_bestBitsIndex > 0)
            {
                // Need padding to align the index section.
                ulong u = (ulong)_bestBitsLex;
                _bitsBuffered = (int)(unchecked(0UL - u) & 63);
            }
            else
            {
                _bitsBuffered = 0;
            }

            // Calculate base offset.
            Status.Check((ulong)_out.Count <= (kOffsetMax - (ulong)_bitsBuffered - (ulong)_bestBitsLex) >> 6,
                         ": ShrunkArray capacity exceeded");
            _offsetBase = ((ulong)_out.Count << 6) + (ulong)_bitsBuffered + (ulong)_bestBitsLex;

            // Find the range of direct profiles.
            _directEnd = kNumProfiles - (_bestWidthLex[kNumProfiles - 1] >= 0 ? 1 : 0);
            for (_directBegin = _bestBitsIndex > 0 ? 0 : kNumProfiles - 1;
                 _directBegin < _directEnd && _bestWidthLex[_directBegin] >= 0;
                 ++_directBegin)
            {
            }
            _directLast = _directEnd - 1;

            // Calculate the maximum representable value for each direct profile.
            for (int p = _directBegin; p < _directEnd; ++p)
            {
                int w = _bestWidthMain[p];
                const ulong allones = ulong.MaxValue;
                _directValueMax[p] = w == 0 ? 0 : ~((allones << 1) << (w - 1));
            }
        }

        // Appends the data (which may be nonzero only in the bottom width bits)
        // to the output vector as a bit field of the given width (0..64).
        private void AppendBitField(ulong data, int width)
        {
            Debug.Assert(width >= 0);
            Debug.Assert(width <= 64);
            Debug.Assert(width == 64 || (data >> width) == 0);
            Debug.Assert(_bitsBuffered < 64);
            _bitBuffer |= data << _bitsBuffered;
            _bitsBuffered += width;
            if (_bitsBuffered >= 64)
            {
                _out.Add(_bitBuffer);
                _bitsBuffered -= 64;
                // Again, can't shift by 64 bits.
                _bitBuffer = (data >> 1) >> (width - _bitsBuffered - 1);
            }
        }

        private void EncodeLexicons()
        {
            // Verify that the lexicon indices will fit in lexicon_index_for_value_.
            for (int p = 0; p < kNumProfiles; ++p)
            {
                if (_bestWidthLex[p] >= 0)
                {
                    Status.Check(_bestWidthMain[p] <= 64 - kProfileBits);
                }
            }

            // Write out the lexicons in reverse order, constructing the map
            // from values to lexicon indices for use when writing the index and
            // main sections.

            // First do the last lexicon, which is unlike the others.
            int profile = kNumProfiles - 1;

            // Count the number of values in non-last lexicons.
            long valuesLexNonlast = 0;
            for (int p = 0; p <= kNumProfiles - 2; ++p)
            {
                if (_bestWidthLex[p] >= 0)
                {
                    valuesLexNonlast += kint64one << _bestWidthMain[p];
                }
            }

            long i;
            if (_bestWidthLex[profile] >= 0)
            {
                // The last lexicon includes all repeated values that aren't in
                // other lexicons, and includes all nonrepeated values that are
                // too wide for the widest direct profile.
                Status.Check(valuesLexNonlast <= _valuesRepeated);
                int widthDirectMax =
                    // main width of widest direct profile,
                    // or width_min_ - 1 if there are no direct profiles
                    _directBegin == _directEnd ? _widthMin - 1 : _bestWidthMain[_directLast];
                Status.Check(widthDirectMax + 1 >= _widthMin);

                long valuesLexLast = _valuesRepeated - valuesLexNonlast;
                for (int w = widthDirectMax + 1; w < _widthMax + 1; ++w)
                {
                    valuesLexLast += _valuesNonrepeatedOfWidth[w];
                }
                Status.Check(valuesLexLast <= kint64one << _bestWidthMain[profile]);

                // Copy the repeated values into a to-be-sorted array.
                var sortedValuesLex = new ulong[valuesLexLast];
                i = 0;
                while (i + valuesLexNonlast < _valuesRepeated)
                {
                    sortedValuesLex[i] = _sortedValuesRepeated[valuesLexNonlast + i].Value;
                    ++i;
                }

                // Copy the nonrepeated values that don't fit in width_direct_max.
                if (widthDirectMax < 64)
                {
                    long j = i;
                    ForEachValueFreq((value, freq) =>
                    {
                        if (freq != 1) return;  // Never copy repeated values.
                        if (widthDirectMax < _widthMin || value >> widthDirectMax > 0)
                        {
                            sortedValuesLex[j++] = value;
                        }
                    });
                    i = j;
                }

                Status.Check(i == valuesLexLast);
                Array.Sort(sortedValuesLex);

                // Divide the sorted array into kNumSublexicons partitions, of the
                // same sizes that were calculated by LastLexSize. We will
                // interleave these partitions from back to front, so initialize
                // i_for_sublex[j] to the end of partition j.
                Span<long> iForSublex = stackalloc long[kNumSublexicons];
                for (int sublex = kNumSublexicons - 1; sublex >= 0; --sublex)
                {
                    iForSublex[sublex] = i;
                    int roundingBias = kNumSublexicons - 1 - sublex;
                    i -= (valuesLexLast + roundingBias) >> kSublexBits;
                }

                Status.Check(i == 0);

                // Write out the lexicon and update the map.
                for (i = valuesLexLast - 1; i >= 0; --i)
                {
                    int sublex = (int)(i & kSublexMask);
                    ulong value = sortedValuesLex[--iForSublex[sublex]];
                    AppendBitField(value, _bestWidthLex[profile + sublex]);
                    ulong v = ((ulong)i << kProfileBits) | (uint)profile;
                    _lexiconIndexForValue[value] = v;
                    // Since profile == 3, we should check that v < 2^64 - 1 for
                    // latter distinguishing between lexicon (> 0) and
                    // non-lexicon values (0).
                    Status.Check(v < ulong.MaxValue);
                }

                Status.Check(iForSublex[0] == 0);
            }

            // The other lexicons are much simpler.
            i = valuesLexNonlast;
            while (--profile >= 0)
            {
                int w = _bestWidthLex[profile];
                if (w < 0) continue;
                long valuesLex = kint64one << _bestWidthMain[profile];
                long start = i - valuesLex;
                while (i > start)
                {
                    ulong value = _sortedValuesRepeated[--i].Value;
                    AppendBitField(value, w);
                    _lexiconIndexForValue[value] = ((ulong)(i - start) << kProfileBits) | (uint)profile;
                    // Note that lexicon_index_for_value_[value] < 2^64 - 1 since
                    // profile < 3.
                }
            }
            Status.Check(i == 0);

            _vecLexiconIndexForValue.Clear();
            _vecLexiconIndexForValue.Capacity = Math.Max(_vecLexiconIndexForValue.Capacity, _in.Length);
            foreach (ulong value in _in)
            {
                if (_lexiconIndexForValue.TryGetValue(value, out ulong index))
                {
                    _vecLexiconIndexForValue.Add(index + 1);
                }
                else
                {
                    _vecLexiconIndexForValue.Add(0);
                }
            }
        }

        // Determines the profile to use for the given value, and the main field
        // to be written (either a lexicon index or the value itself).
        private void EncodeValue(ulong value, out int profile, out ulong mainField)
        {
            if (_lexiconIndexForValue.TryGetValue(value, out ulong index))
            {
                profile = (int)(index & kProfileMask);
                mainField = index >> kProfileBits;
            }
            else
            {
                Debug.Assert(_directBegin <= _directLast);
                int p;
                for (p = _directBegin; p < _directLast && value > _directValueMax[p]; ++p)
                {
                }
                profile = p;
                mainField = value;
            }
        }

        // Reads the value in position pos and encodes it into profile and
        // main_field.
        private void EncodeValueFromPos(int pos, out int profile, out ulong mainField)
        {
            ulong index = _vecLexiconIndexForValue[pos];

            if (index != 0)
            {
                --index;
                profile = (int)(index & kProfileMask);
                mainField = index >> kProfileBits;
            }
            else
            {
                Debug.Assert(_directBegin <= _directLast);
                ulong value = _in[pos];
                int p;
                for (p = _directBegin; p < _directLast && value > _directValueMax[p]; ++p)
                {
                }
                profile = p;
                mainField = value;
            }
        }

        private void EncodeIndex()
        {
            Status.Check(_bitsBuffered == 0);
            Status.Check(_bitBuffer == 0);

            ulong tagMap = 0;                                    // profile tag map for the current quarter-block
            ulong offset = _offsetBase + (ulong)_bestBitsIndex;  // offset of next main field
            ulong offsetQ1 = 0;                                  // offset of second quarter of block

            // We will use in_[0] as padding at the end of the index.
            Status.Check(Positions >= 1);

            for (long position = 0; position < _positionsIndexed; ++position)
            {
                int profile;
                if (position < Positions)
                {
                    EncodeValueFromPos((int)position, out profile, out _);
                }
                else
                {
                    EncodeValue(_in[0], out profile, out _);
                }

                // Incrementally construct the profile tag map.
                int shift = (int)(position & kPositionInTagMapMask) * kProfileBits;
                tagMap |= (ulong)profile << shift;
                offset += (ulong)(long)_bestWidthMain[profile];

                // Write out complete array elements.
                if (shift == kPositionInTagMapMask * kProfileBits)
                {
                    int quarter = (int)((position >> kPositionInTagMapBits) & 3);
                    if (quarter == 0)
                    {
                        Status.Check(offset <= kOffsetMax, ": ShrunkArray capacity exceeded");
                        offsetQ1 = offset;
                    }
                    else if (quarter == 2)
                    {
                        // Third tag map is preceded by the offset and size fields.
                        int size = unchecked((int)(offset - offsetQ1));
                        Debug.Assert(size <= kHalfBlockSizeMax);
                        _out.Add((offsetQ1 << kHalfBlockSizeBits) | unchecked((ulong)(long)size));
                    }
                    _out.Add(tagMap);
                    tagMap = 0;
                }
            }

            // If we ended on an odd half-block boundary, we still owe the offset
            // and size fields. The size will not be used, so leave it zero.
            if ((_positionsIndexed & kPositionInBlockMask) == kPositionsPerHalfBlock)
            {
                _out.Add(offsetQ1 << kHalfBlockSizeBits);
            }

            // Buffer any unwritten bits.
            _bitBuffer = tagMap;
            _bitsBuffered = (int)(_positionsIndexed & kPositionInTagMapMask) * kProfileBits;
        }

        private void EncodeMain()
        {
            for (int i = 0; i < _in.Length; ++i)
            {
                EncodeValueFromPos(i, out int profile, out ulong mainField);
                AppendBitField(mainField, _bestWidthMain[profile]);
            }
        }

        private void EncodeArray()
        {
            InitEncodingState();
            EncodeLexicons();
            if (_bestBitsIndex > 0) EncodeIndex();
            EncodeMain();
            if (_bitsBuffered > 0) _out.Add(_bitBuffer);
        }

        private void MakeDecodeKey(Span<ulong> decodeKey)
        {
            // Verify that the field values are within the correct ranges.
            Status.Check(_offsetBase << 13 >> 13 == _offsetBase);

            for (int p = 0; p < kNumProfiles; ++p)
            {
                Status.Check(_bestWidthMain[p] >= -1);
                Status.Check(_bestWidthMain[p] <= 64);
                Status.Check(_bestWidthLex[p] >= -1);
                Status.Check(_bestWidthLex[p] <= 64);
            }

            // The last lexicon widths are either all positive or all -1, never 0.
            for (int j = kNumProfiles - 1; j < kNumLexWidths; ++j)
            {
                Status.Check(_bestWidthLex[j] != 0);
            }

            if (_bestWidthLex[kNumProfiles - 1] == -1)
            {
                for (int j = kNumProfiles; j < kNumLexWidths; ++j)
                {
                    Status.Check(_bestWidthLex[j] == -1);
                }
            }
            else
            {
                for (int j = kNumProfiles; j < kNumLexWidths; ++j)
                {
                    Status.Check(_bestWidthLex[j] <= 64);
                    Status.Check(_bestWidthLex[j] >= 1);
                }
            }

            decodeKey[0] = Clamp(_bestWidthMain[3]) | (Clamp(_bestWidthLex[6] - 1) << 7) | (_offsetBase << 13);
            decodeKey[1] =
                Clamp(_bestWidthMain[0]) | (Clamp(_bestWidthLex[0]) << 7) |
                (Clamp(_bestWidthMain[1]) << 14) | (Clamp(_bestWidthLex[1]) << 21) |
                (Clamp(_bestWidthMain[2]) << 28) | (Clamp(_bestWidthLex[2]) << 35) |
                (Clamp(_bestWidthLex[3]) << 42) |
                (Clamp(_bestWidthLex[4] - 1) << 49) |
                (Clamp(_bestWidthLex[5] - 1) << 55) |
                ((_bestBitsIndex > 0 ? 1UL : 0UL) << 63);
        }

        public void DoIt(Span<ulong> decodeKey)
        {
            // Dismiss empty input, to avoid awkward corner cases.
            if (Positions == 0)
            {
                decodeKey[0] = decodeKey[1] = 0;
                return;
            }

            InitStats();
            if (_widthMax != 0)
            {
                Status.Check(Positions <= long.MaxValue / _widthMax, ": ShrunkArray raw input too big");
            }
            ChooseParams();
            _valueInfo = null;
            _valuesRemainingAtRankOfWidth = null;
            EncodeArray();
            MakeDecodeKey(decodeKey);
        }
    }

    // UnalignedLittleEndianReader binds to a shrunk array stored as unaligned
    // little-endian uint64s (e.g. a flatbuffer byte vector) and recovers the
    // original raw values that were passed to Write().
    //
    // Get() uses (and updates) a cache of the index decoding state to speed up
    // sequential reads and cannot be called concurrently; SharedGet() can be
    // called concurrently.
    public sealed class UnalignedLittleEndianReader
    {
        private ReadOnlyMemory<byte> _shrunkArray;

        // Extracted from the decode_key:
        private readonly int[] _widthMain = new int[kNumProfiles];
        private readonly int[] _widthLex = new int[kNumLexWidths];
        private bool _indexPresent;

        // offset_lex_[p] is the offset (in bits, from the start of the shrunk
        // array) to the point from which lexicon p grows downward. Notice that
        // offset_lex_[0] is the base offset.
        private readonly ulong[] _offsetLex = new ulong[kNumProfiles];

        // width_sum_lex_last_[s] is the sum of sub-lexicon widths 0..s.
        private readonly int[] _widthSumLexLast = new int[kNumSublexicons];

        // Cache of index decoding state to speed up sequential reads, used only
        // if index_present_:
        private long _tagMapPtr;   // Index (in uint64 units) of the current profile tag map.
        private ulong _tagMap;     // The tag map shifted, with the current position in the bottom two bits.
        private ulong _offsetMain; // Offset in bits to the next main field.
        private ulong _position;   // Current position.

        // Bind(shrunk_array, decode_key) sets up the reader to recover raw
        // values from the given shrunk array (bytes of little-endian uint64s).
        // The decode key is given as its two uint64 values.
        public void Bind(ReadOnlyMemory<byte> shrunkArray, ulong decodeKey0, ulong decodeKey1)
        {
            _shrunkArray = shrunkArray;

            ulong dk0 = decodeKey0;
            _widthMain[3] = (int)(dk0 & 0x7F);
            Status.Check(_widthMain[3] <= 64, "width_main_[3] <= 64");
            _widthLex[6] = (int)((dk0 >> 7) & 0x3F) + 1;
            Status.Check(_widthLex[6] <= 64, "width_lex_[6] <= 64");
            ulong offset;
            _offsetLex[0] = offset = dk0 >> 13;

            ulong dk1 = decodeKey1;
            int wm, wl;
            _widthMain[0] = wm = (int)(dk1 & 0x7F);
            _widthLex[0] = wl = (int)((dk1 >> 7) & 0x7F);
            CheckWidths(wm, wl, ref offset);
            _offsetLex[1] = offset;

            _widthMain[1] = wm = (int)((dk1 >> 14) & 0x7F);
            _widthLex[1] = wl = (int)((dk1 >> 21) & 0x7F);
            CheckWidths(wm, wl, ref offset);
            _offsetLex[2] = offset;

            _widthMain[2] = wm = (int)((dk1 >> 28) & 0x7F);
            _widthLex[2] = wl = (int)((dk1 >> 35) & 0x7F);
            CheckWidths(wm, wl, ref offset);
            _offsetLex[3] = offset;

            _widthLex[3] = wl = (int)((dk1 >> 42) & 0x7F);
            Status.Check(wl <= 64);
            int sum;
            _widthSumLexLast[0] = sum = wl;
            _widthLex[4] = wl = (int)((dk1 >> 49) & 0x3F) + 1;
            Status.Check(wl <= 64);
            _widthSumLexLast[1] = sum += wl;
            _widthLex[5] = wl = (int)((dk1 >> 55) & 0x3F) + 1;
            Status.Check(wl <= 64);
            _widthSumLexLast[2] = sum += wl;
            _widthSumLexLast[3] = sum += _widthLex[6];
            _indexPresent = (dk1 >> 63) != 0;

            // All valid positions are less than raw_size, so kuint64max is an
            // invalid position that cannot be passed to Get().
            _position = ulong.MaxValue;

            if (_indexPresent)
            {
                // Index must be 64-bit aligned.
                Status.Check((_offsetLex[0] & 63) == 0, "offset_lex_[0] & 63 == 0");
            }
            else
            {
                // Profiles 0..2 are unused, and their widths must be zero.
                Status.Check(dk1 << 22 == 0, "dk1 << 22 == 0");
            }

            if (_widthLex[3] == 0)
            {
                // Lexicon 3 is unused, so lexicon widths 4..6 will never be used.
                // They must have been stored as zero (before being incremented).
                Status.Check(_widthLex[4] == 1);
                Status.Check(_widthLex[5] == 1);
                Status.Check(_widthLex[6] == 1);
            }

            // Reserved bits must be zero.
            Status.Check(((dk1 >> 61) & 3) == 0);
        }

        // Bind(shrunk_array, decode_key) with the decode key given as its 16
        // little-endian bytes.
        public void Bind(ReadOnlyMemory<byte> shrunkArray, ReadOnlySpan<byte> decodeKey) =>
            Bind(shrunkArray, BinaryPrimitives.ReadUInt64LittleEndian(decodeKey),
                 BinaryPrimitives.ReadUInt64LittleEndian(decodeKey[8..]));

        private static void CheckWidths(int wm, int wl, ref ulong offset)
        {
            Status.Check(wm <= 64);
            Status.Check(wl <= 64);
            if (wl > 0)
            {
                Status.Check(wm < 64);
                Status.Check((ulong)wl <= ulong.MaxValue >> wm);
                Status.Check(offset >= (kuint64one << wm) * (ulong)wl);
                offset -= (kuint64one << wm) * (ulong)wl;
            }
        }

        // Bind1 is like Bind except that decode_key[1] is not accessed. It is
        // assumed to be zero, which is always true for arrays written with
        // complexity == 1.
        public void Bind1(ReadOnlyMemory<byte> shrunkArray, ulong decodeKey0)
        {
            // decode_key[1] is assumed to be zero, which implies no index and no
            // lexicons.
            _shrunkArray = shrunkArray;
            ulong dk0 = decodeKey0;
            _widthMain[3] = (int)(dk0 & 0x7F);
            Status.Check(_widthMain[3] <= 64, "width_main_[3] <= 64");
            _offsetLex[3] = dk0 >> 13;
            _widthLex[0] = 0;
            _widthLex[1] = 0;
            _widthLex[2] = 0;
            _widthLex[3] = 0;
            _indexPresent = false;

            // No lexicons, so lexicon width 6 must have been stored as zero.
            Status.Check(((dk0 >> 7) & 0x3F) == 0, "(dk0 >> 7) & 0x3F == 0");
        }

        // Get(position) returns the value of raw_array[position] that was
        // passed to Write(). Not thread-safe (uses a sequential-read cache).
        public ulong Get(long position) => GetInternal(true, (ulong)position);

        // SharedGet is like Get except that SharedGet can be called
        // concurrently, but is slower for sequential access.
        public ulong SharedGet(long position) => GetInternal(false, (ulong)position);

        // Shorthand for Bind() followed by Get().
        public ulong Get(ReadOnlyMemory<byte> shrunkArray, ulong decodeKey0, ulong decodeKey1, long position)
        {
            Bind(shrunkArray, decodeKey0, decodeKey1);
            return Get(position);
        }

        private ulong ReadUint64(long index) =>
            BinaryPrimitives.ReadUInt64LittleEndian(_shrunkArray.Span.Slice(checked((int)(index * 8)), 8));

        // ReadBitField(offset, width) returns the unsigned integer value of the
        // bit field of the specified width (1 to 64 inclusive) at the given bit
        // offset from the start of the array.
        private ulong ReadBitField(ulong offset, int width)
        {
            Debug.Assert(width <= 64);
            Debug.Assert(width >= 1);

            // Mask to apply after the field is aligned (begins at bit 0):
            ulong mask = ulong.MaxValue >> (64 - width);

            // Shift distance to align the field, for each direction:
            int shiftDown = (int)(offset & 63);
            int shiftUp = (int)(unchecked(0UL - offset) & 63);

            ReadOnlySpan<byte> data = _shrunkArray.Span;

            // The array element containing the first bit of the field:
            ulong bottom = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(checked((int)(offset >> 6) * 8), 8));

            // The array element containing the last bit of the field:
            ulong top = BinaryPrimitives.ReadUInt64LittleEndian(
                data.Slice(checked((int)((offset + (ulong)width - 1) >> 6) * 8), 8));

            return ((bottom >> shiftDown) | (top << shiftUp)) & mask;
        }

        // ReadLexicon(profile, index) returns the specified entry of the
        // specified profile's lexicon, or the index itself if the profile has
        // no lexicon.
        private ulong ReadLexicon(int profile, ulong index)
        {
            int width = _widthLex[profile];
            if (width == 0) return index;

            if (profile < kNumProfiles - 1)
            {
                // Non-last lexicons are very simple.
                return ReadBitField(_offsetLex[profile] - (index + 1) * (ulong)width, width);
            }

            // The last lexicon has sub-lexicons to deal with.
            Debug.Assert(profile == kNumProfiles - 1);
            int sublex = (int)(index & kSublexMask);
            width = _widthLex[kNumProfiles - 1 + sublex];
            ulong offset = _offsetLex[kNumProfiles - 1] -
                           (index >> kSublexBits) * (ulong)_widthSumLexLast[kNumProfiles - 1] -
                           (ulong)_widthSumLexLast[sublex];
            return ReadBitField(offset, width);
        }

        // Determines the profile of the given position and its offset in the
        // main section. If useCache is true, it initializes the index decoding
        // state cache. Requires index_present_.
        private void IndexLookup(bool useCache, ulong position, out int profile, out ulong offsetMain)
        {
            Debug.Assert(_indexPresent);
            if (useCache) _position = position;
            ulong block = position >> (kPositionInTagMapBits + 2);
            int positionInBlock = (int)(position & kPositionInBlockMask);
            int positionInTagMap = (int)(position & kPositionInTagMapMask);
            long descriptor = (long)(_offsetLex[0] >> 6) + (long)block * 5;
            ulong offsetAndSize = ReadUint64(descriptor + 2);

            // The calculation differs slightly depending on which quarter of the
            // block we're in.
            int quarter = positionInBlock >> kPositionInTagMapBits;
            int half = positionInBlock >> (kPositionInTagMapBits + 1);
            long tagMapPtr = descriptor + quarter + half;
            if (useCache) _tagMapPtr = tagMapPtr;
            ulong tagMap = ReadUint64(tagMapPtr);
            int shift = positionInTagMap * kProfileBits;
            ulong shiftedTagMap = tagMap >> shift;
            if (useCache) _tagMap = shiftedTagMap;
            profile = (int)(shiftedTagMap & 3);
            // Ignore the size field if we're in the first half of the block.
            ulong offset = (offsetAndSize >> 13) + (offsetAndSize & 0x1FFF & unchecked(0UL - (ulong)half));

            // Now we need to adjust the offset by the main field widths of some
            // of the positions in the profile tag map.
            int forward = quarter & 1;
            ulong forwardMask = unchecked(0UL - (ulong)forward);
            tagMap &= (ulong.MaxValue << shift) ^ forwardMask;
            int positionsIgnored = (int)((position ^ forwardMask) & kPositionInTagMapMask) + forward;

            // Count the main bits spanned by the positions of interest.
            const ulong kOddBits = 0x5555555555555555;  // 0b010101...

            int count00 = BitOperations.PopCount((~tagMap & (~tagMap >> 1)) & kOddBits),
                count01 = BitOperations.PopCount((tagMap & (~tagMap >> 1)) & kOddBits),
                count10 = BitOperations.PopCount((~tagMap & (tagMap >> 1)) & kOddBits),
                count11 = BitOperations.PopCount((tagMap & (tagMap >> 1)) & kOddBits);

            Debug.Assert(32 == count00 + count01 + count10 + count11);

            ulong delta = unchecked((ulong)(long)((count00 - positionsIgnored) * _widthMain[0] +
                                                  count01 * _widthMain[1] + count10 * _widthMain[2] +
                                                  count11 * _widthMain[3]));

            // The delta needs to be negated if we're measuring backward.
            delta = unchecked((delta ^ forwardMask) + (ulong)forward);
            offsetMain = unchecked(offset - delta);
            if (useCache) _offsetMain = offsetMain;
        }

        private ulong GetInternal(bool useCache, ulong position)
        {
            ulong offset;
            int profile, width;

            if (!_indexPresent)
            {
                profile = kNumProfiles - 1;
                width = _widthMain[kNumProfiles - 1];
                offset = _offsetLex[kNumProfiles - 1] + position * (ulong)width;
            }
            else
            {
                if (!useCache || position != _position)
                {
                    IndexLookup(useCache, position, out profile, out offset);
                }
                else
                {
                    // Finish advancing the cached state from last time.
                    if ((_position & kPositionInTagMapMask) != 0)
                    {
                        _tagMap >>= kProfileBits;
                    }
                    else
                    {
                        int quarter = (int)((_position >> kPositionInTagMapBits) & 3);
                        _tagMapPtr += 1 + (quarter == 2 ? 1 : 0);
                        _tagMap = ReadUint64(_tagMapPtr);
                    }

                    profile = (int)(_tagMap & 3);
                    offset = _offsetMain;
                }

                width = _widthMain[profile];

                // Start advancing the cached state for next time.
                if (useCache)
                {
                    ++_position;
                    _offsetMain += (ulong)width;
                }
            }

            ulong mainField = width == 0 ? 0 : ReadBitField(offset, width);
            return ReadLexicon(profile, mainField);
        }
    }
}
