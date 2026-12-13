// Copyright (c) 2010-2025, Susumu Yata
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// - Redistributions of source code must retain the above copyright notice,
//   this list of conditions and the following disclaimer.
// - Redistributions in binary form must reproduce the above copyright notice,
//   this list of conditions and the following disclaimer in the documentation
//   and/or other materials provided with the distribution.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
// ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
// LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
// CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
// SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
// INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
// CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
// ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
//
// marisa-trie is dual licensed under BSD-2-Clause OR LGPL-2.1-or-later; this
// port is distributed under the BSD-2-Clause option.

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/algorithm/sort.h.
//
// A multikey quicksort on byte strings; the exact element order (including the
// order of equal keys) and the returned count of distinct keys match C++.
// Iterators are replaced with indices into a span.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Mecari.Deps.Marisa.Grimoire;

internal static class Sort
{
    private const int InsertionSortThreshold = 10;

    /// <summary>
    /// Sorts the keys and returns the number of distinct keys.
    /// </summary>
    public static int Run<T>(Span<T> keys)
        where T : struct, ISortKey
    {
        return SortRange(keys, 0, keys.Length, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetLabel<T>(in T unit, int depth)
        where T : struct, ISortKey
    {
        Debug.Assert(depth <= unit.Length);

        return (depth < unit.Length) ? unit[depth] : -1;
    }

    private static int Median<T>(in T a, in T b, in T c, int depth)
        where T : struct, ISortKey
    {
        int x = GetLabel(a, depth);
        int y = GetLabel(b, depth);
        int z = GetLabel(c, depth);
        if (x < y)
        {
            if (y < z)
            {
                return y;
            }
            else if (x < z)
            {
                return z;
            }
            return x;
        }
        else if (x < z)
        {
            return x;
        }
        else if (y < z)
        {
            return z;
        }
        return y;
    }

    internal static int Compare<T>(in T lhs, in T rhs, int depth)
        where T : struct, ISortKey
    {
        for (int i = depth; i < lhs.Length; ++i)
        {
            if (i == rhs.Length)
            {
                return 1;
            }
            if (lhs[i] != rhs[i])
            {
                return lhs[i] - rhs[i];
            }
        }
        if (lhs.Length == rhs.Length)
        {
            return 0;
        }
        return (lhs.Length < rhs.Length) ? -1 : 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Swap<T>(Span<T> keys, int a, int b)
    {
        (keys[a], keys[b]) = (keys[b], keys[a]);
    }

    private static int InsertionSort<T>(Span<T> keys, int l, int r, int depth)
        where T : struct, ISortKey
    {
        Debug.Assert(l <= r);

        int count = 1;
        for (int i = l + 1; i < r; ++i)
        {
            int result = 0;
            for (int j = i; j > l; --j)
            {
                result = Compare(keys[j - 1], keys[j], depth);
                if (result <= 0)
                {
                    break;
                }
                Swap(keys, j - 1, j);
            }
            if (result != 0)
            {
                ++count;
            }
        }
        return count;
    }

    private static int SortRange<T>(Span<T> keys, int l, int r, int depth)
        where T : struct, ISortKey
    {
        Debug.Assert(l <= r);

        int count = 0;
        while ((r - l) > InsertionSortThreshold)
        {
            int pl = l;
            int pr = r;
            int pivotL = l;
            int pivotR = r;

            int pivot = Median(keys[l], keys[l + ((r - l) / 2)], keys[r - 1], depth);
            for (;;)
            {
                while (pl < pr)
                {
                    int label = GetLabel(keys[pl], depth);
                    if (label > pivot)
                    {
                        break;
                    }
                    else if (label == pivot)
                    {
                        Swap(keys, pl, pivotL);
                        ++pivotL;
                    }
                    ++pl;
                }
                while (pl < pr)
                {
                    int label = GetLabel(keys[--pr], depth);
                    if (label < pivot)
                    {
                        break;
                    }
                    else if (label == pivot)
                    {
                        Swap(keys, pr, --pivotR);
                    }
                }
                if (pl >= pr)
                {
                    break;
                }
                Swap(keys, pl, pr);
                ++pl;
            }
            while (pivotL > l)
            {
                Swap(keys, --pivotL, --pl);
            }
            while (pivotR < r)
            {
                Swap(keys, pivotR, pr);
                ++pivotR;
                ++pr;
            }

            if (((pl - l) > (pr - pl)) || ((r - pr) > (pr - pl)))
            {
                if ((pr - pl) == 1)
                {
                    ++count;
                }
                else if ((pr - pl) > 1)
                {
                    if (pivot == -1)
                    {
                        ++count;
                    }
                    else
                    {
                        count += SortRange(keys, pl, pr, depth + 1);
                    }
                }

                if ((pl - l) < (r - pr))
                {
                    if ((pl - l) == 1)
                    {
                        ++count;
                    }
                    else if ((pl - l) > 1)
                    {
                        count += SortRange(keys, l, pl, depth);
                    }
                    l = pr;
                }
                else
                {
                    if ((r - pr) == 1)
                    {
                        ++count;
                    }
                    else if ((r - pr) > 1)
                    {
                        count += SortRange(keys, pr, r, depth);
                    }
                    r = pl;
                }
            }
            else
            {
                if ((pl - l) == 1)
                {
                    ++count;
                }
                else if ((pl - l) > 1)
                {
                    count += SortRange(keys, l, pl, depth);
                }

                if ((r - pr) == 1)
                {
                    ++count;
                }
                else if ((r - pr) > 1)
                {
                    count += SortRange(keys, pr, r, depth);
                }

                l = pl;
                r = pr;
                if ((pr - pl) == 1)
                {
                    ++count;
                }
                else if ((pr - pl) > 1)
                {
                    if (pivot == -1)
                    {
                        l = r;
                        ++count;
                    }
                    else
                    {
                        ++depth;
                    }
                }
            }
        }

        if ((r - l) > 1)
        {
            count += InsertionSort(keys, l, r, depth);
        }
        return count;
    }
}
