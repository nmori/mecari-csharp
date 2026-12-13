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

// C# port of subako_nlp/unicode/grapheme_clusters.h/.cc.
//
// Deviation: the C++ code uses libunibreak (set_graphemebreaks_utf8). This
// port uses the ICU character break iterator (extended grapheme clusters,
// UAX #29) over the UTF-8 text, which implements the same rules; results can
// differ only where the two libraries implement different Unicode versions
// or treat ill-formed UTF-8 differently.

using Mecari.Deps.Icu;

namespace Subako.Nlp.Unicode;

/// <summary>Grapheme cluster helpers (port of <c>grapheme_clusters.h</c>).</summary>
public static class GraphemeClusters
{
    /// <summary>Counts the grapheme clusters of a UTF-8 string.</summary>
    public static int CountGraphemeClusters(ReadOnlySpan<byte> text)
    {
        if (text.IsEmpty) return 0;
        List<int> boundaries = CharacterBreakIterator.GetBoundariesUtf8(text);
        int count = 0;
        foreach (int b in boundaries)
        {
            if (b > 0) ++count;
        }
        return count;
    }

    /// <summary>
    /// Splits the input UTF-8 string into individual grapheme clusters.
    /// The returned slices reference the input <paramref name="text"/>.
    /// </summary>
    public static List<ReadOnlyMemory<byte>> SplitGraphemeClusters(ReadOnlyMemory<byte> text)
    {
        var result = new List<ReadOnlyMemory<byte>>();
        if (text.IsEmpty) return result;
        List<int> boundaries = CharacterBreakIterator.GetBoundariesUtf8(text.Span);
        int start = 0;
        foreach (int b in boundaries)
        {
            if (b <= start) continue;
            result.Add(text[start..b]);
            start = b;
        }
        return result;
    }

    /// <summary>
    /// Returns the set of grapheme cluster boundaries, represented as an array
    /// of <c>text.Length + 1</c> bools. The first and last elements of the
    /// resulting array are always true.
    /// </summary>
    public static bool[] GetGraphemeClusterBoundariesSet(ReadOnlySpan<byte> text)
    {
        var result = new bool[text.Length + 1];
        result[0] = true;
        if (text.IsEmpty) return result;
        foreach (int b in CharacterBreakIterator.GetBoundariesUtf8(text))
        {
            result[b] = true;
        }
        result[text.Length] = true;
        return result;
    }

    /// <summary>
    /// Returns the set of grapheme cluster boundaries based on a pre-split list
    /// of grapheme clusters that partition the input <paramref name="text"/>.
    /// The clusters must concatenate to exactly <paramref name="text"/>; a
    /// violation (a C++ DCHECK) throws ArgumentException.
    /// </summary>
    public static bool[] GetGraphemeClusterBoundariesSet(ReadOnlySpan<byte> text,
                                                         IReadOnlyList<ReadOnlyMemory<byte>> graphemeClusters)
    {
        int length = text.Length;
        var result = new bool[length + 1];
        result[0] = true;
        int pos = 0;
        foreach (ReadOnlyMemory<byte> graphemeCluster in graphemeClusters)
        {
            int clusterSize = graphemeCluster.Length;
            if (pos + clusterSize > length || !text.Slice(pos, clusterSize).SequenceEqual(graphemeCluster.Span))
            {
                throw new ArgumentException("Grapheme clusters must partition the text", nameof(graphemeClusters));
            }
            pos += clusterSize;
            result[pos] = true;
        }
        if (pos != length)
        {
            throw new ArgumentException("Grapheme clusters must partition the text", nameof(graphemeClusters));
        }
        return result;
    }
}
