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


// C# port of mecari/code_point_distances.h.

namespace Mecari;

/// <summary>
/// Distances from each code point in the input text to closest
/// preceding and following code point matching the given predicate.
///
/// The distance is inclusive, i.e. it is 0 if the code point itself matches
/// the predicate.
/// </summary>
public sealed class CodePointDistances
{
    private const uint kNone = uint.MaxValue;

    private struct BiDistance
    {
        public uint Left;
        public uint Right;
    }

    private BiDistance[] _distances = [];

    /// <summary>
    /// Computes the distances; <paramref name="predicate"/> receives code point indices.
    /// </summary>
    public static CodePointDistances Find(Text text, Func<int, bool> predicate)
    {
        var result = new CodePointDistances();
        int n = text.Size;
        if (n == 0) return result;
        result._distances = new BiDistance[n + 1];
        BiDistance[] dist = result._distances;

        // Find the first match.
        uint firstMatchI = kNone;
        for (int i = 0; i < n; ++i)
        {
            if (predicate(i))
            {
                firstMatchI = (uint)i;
                break;
            }
        }
        if (firstMatchI == kNone)
        {
            for (int i = 0; i <= n; ++i) dist[i].Left = dist[i].Right = kNone;
            return result;
        }

        // Populate distances to the first match.
        for (uint i = 0; i < firstMatchI; ++i)
        {
            dist[i].Left = kNone;
            dist[i].Right = firstMatchI - i;
        }
        dist[firstMatchI].Left = dist[firstMatchI].Right = 0;

        // Populate left distances.
        uint matchPos = firstMatchI;
        for (uint i = firstMatchI + 1; i < n; ++i)
        {
            if (predicate((int)i)) matchPos = i;
            dist[i].Left = i - matchPos;
        }
        dist[n].Left = (uint)n - matchPos;

        // Populate right distances.

        // `matchPos` is now the index of the last match.
        for (long i = n + 1; i-- > matchPos;) dist[i].Right = kNone;
        dist[matchPos].Right = 0;

        for (uint i = matchPos; i-- > 0;)
        {
            if (predicate((int)i)) matchPos = i;
            dist[i].Right = matchPos - i;
        }
        return result;
    }

    /// <summary>
    /// Distance from the i-th code point to the closest matching preceding
    /// code point. Inclusive: returns 0 if the code point itself matches.
    ///
    /// Requires: 0 &lt;= i &lt;= text.Size
    /// </summary>
    public uint? PrecedingDistance(int i)
    {
        uint result = _distances[i].Left;
        if (result == kNone) return null;
        return result;
    }

    /// <summary>
    /// Distance from the i-th code point to the closest matching following
    /// code point. Inclusive: returns 0 if the code point itself matches.
    ///
    /// Requires: 0 &lt;= i &lt;= text.Size
    /// </summary>
    public uint? FollowingDistance(int i)
    {
        uint result = _distances[i].Right;
        if (result == kNone) return null;
        return result;
    }
}
