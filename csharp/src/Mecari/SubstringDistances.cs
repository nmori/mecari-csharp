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


// C# port of mecari/substring_distances.h/.cc.

using Mecari.Deps.Collections;
using Mecari.Deps.Marisa;

namespace Mecari;

/// <summary>
/// A data structure that, given a set of substrings and a string,
/// can efficiently calculate for any given substring from the set
/// and a code point index in the text, the distance from that index to the
/// closest preceding and/or following substring.
/// </summary>
public sealed class SubstringDistances
{
    public sealed class Substring
    {
        /// <summary>
        /// Substring identity (UTF-8).
        /// NB: Does not point to the original string.
        /// </summary>
        public required byte[] Str { get; init; }

        /// <summary>Code point start indices of this substring in the string.</summary>
        public List<uint> Indices { get; } = [];

        /// <summary>
        /// Distance from the given index to the start of the closest
        /// preceding substring.
        ///
        /// Returns 0 if the closest preceding substring starts at the given index.
        ///
        /// Complexity: O(log(|text|))
        /// </summary>
        public int? PrecedingDistance(uint cpIndex)
        {
            int upperBound = UpperBound(Indices, cpIndex);
            if (upperBound == 0) return null;
            return unchecked((int)(cpIndex - Indices[upperBound - 1]));
        }

        /// <summary>
        /// Distance from the given index to the start of the closest
        /// following substring.
        ///
        /// Returns 0 if the closest preceding substring starts at the given index.
        ///
        /// Complexity: O(log(|text|))
        /// </summary>
        public int? FollowingDistance(uint cpIndex)
        {
            int lowerBound = LowerBound(Indices, cpIndex);
            if (lowerBound == Indices.Count) return null;
            return unchecked((int)(Indices[lowerBound] - cpIndex));
        }

        /// <summary>
        /// Signed distance from the given index to the start of the closest
        /// substring.
        ///
        /// Complexity: O(log(|text|))
        /// </summary>
        public int SignedDistance(uint cpIndex)
        {
            int lowerBound = LowerBound(Indices, cpIndex);
            if (lowerBound == Indices.Count) return unchecked((int)(Indices[lowerBound - 1] - cpIndex));
            int rightDistance = unchecked((int)(Indices[lowerBound] - cpIndex));
            if (rightDistance == 0 || lowerBound == 0) return rightDistance;
            --lowerBound;
            int leftDistance = unchecked((int)(Indices[lowerBound] - cpIndex));
            return rightDistance < -leftDistance ? rightDistance : leftDistance;
        }

        public override string ToString() => $"\"{Internal.AbslStrings.Utf8SafeCHexEscape(Str)}\"";

        private static int LowerBound(List<uint> v, uint value)
        {
            int lo = 0, hi = v.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (v[mid] < value) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        private static int UpperBound(List<uint> v, uint value)
        {
            int lo = 0, hi = v.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (v[mid] <= value) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
    }

    public List<Substring> Substrings { get; } = [];

    /// <summary>Complexity: O(|text|) * O(log(|trie|))</summary>
    public static SubstringDistances Find(Trie? trie, Text text)
    {
        var result = new SubstringDistances();
        if (trie is null) return result;
        var tokens = new Dictionary<byte[], int>(ByteArrayComparer.Instance);
        var agent = new Agent();
        for (int i = 0; i < text.Size; ++i)
        {
            agent.SetQuery(text.Utf8Slice(i));
            while (trie.CommonPrefixSearch(agent))
            {
                byte[] token = agent.Key.Span.ToArray();
                if (!tokens.TryGetValue(token, out int outIndex))
                {
                    outIndex = result.Substrings.Count;
                    result.Substrings.Add(new Substring { Str = token });
                    tokens.Add(token, outIndex);
                }
                result.Substrings[outIndex].Indices.Add((uint)i);
            }
        }
        return result;
    }
}
