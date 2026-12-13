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


// C# port of mecari/proto_util.h.

using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;

namespace Mecari;

/// <summary>Repeated-field helpers (port of <c>proto_util.h</c>).</summary>
public static class ProtoUtil
{
    /// <summary>Moves all elements from <paramref name="src"/> and appends them to <paramref name="dst"/>, leaving <paramref name="src"/> empty.</summary>
    public static void ExtractAndAppendElements<T>(RepeatedField<T> src, RepeatedField<T> dst)
    {
        dst.Capacity = Math.Max(dst.Capacity, dst.Count + src.Count);
        foreach (T elem in src)
        {
            dst.Add(elem);
        }
        src.Clear();
    }

    /// <summary>
    /// Removes elements at the indices in <paramref name="indices"/> from <paramref name="field"/>,
    /// preserving the relative order of remaining elements. Duplicate or unsorted indices are
    /// handled safely. Returns the number of removed elements.
    /// </summary>
    public static int RemoveAt<T>(RepeatedField<T> field, IEnumerable<int> indices)
    {
        var sorted = indices.Distinct().ToList();
        if (sorted.Count == 0) return 0;
        sorted.Sort();
        Status.Check(sorted[0] >= 0);
        Status.Check(sorted[^1] < field.Count);

        int idxPos = 0;
        int writeIdx = sorted[0];
        for (int readIdx = sorted[0]; readIdx < field.Count; ++readIdx)
        {
            if (idxPos < sorted.Count && readIdx == sorted[idxPos])
            {
                ++idxPos;
            }
            else
            {
                (field[writeIdx], field[readIdx]) = (field[readIdx], field[writeIdx]);
                ++writeIdx;
            }
        }
        int removed = field.Count - writeIdx;
        DeleteSubrange(field, writeIdx, removed);
        return removed;
    }

    /// <summary>
    /// Removes elements in half-open index ranges <c>[begin, end)</c> in <paramref name="subranges"/>
    /// from <paramref name="field"/>, preserving the relative order of remaining elements. Empty,
    /// overlapping, or unsorted subranges are handled safely. Returns the number of removed elements.
    /// </summary>
    public static int RemoveSubranges<T>(RepeatedField<T> field, IReadOnlyList<(int Begin, int End)> subranges)
    {
        if (subranges.Count == 0 || field.Count == 0) return 0;
        var toRemove = new bool[field.Count];
        bool anyRemoved = false;
        foreach (var (begin, end) in subranges)
        {
            if (begin >= end) continue;
            Status.Check(begin >= 0);
            Status.Check(end <= field.Count);
            for (int i = begin; i < end; ++i)
            {
                toRemove[i] = true;
                anyRemoved = true;
            }
        }
        if (!anyRemoved) return 0;

        int writeIdx = 0;
        for (int readIdx = 0; readIdx < field.Count; ++readIdx)
        {
            if (!toRemove[readIdx])
            {
                if (writeIdx != readIdx)
                {
                    (field[writeIdx], field[readIdx]) = (field[readIdx], field[writeIdx]);
                }
                ++writeIdx;
            }
        }
        int removed = field.Count - writeIdx;
        DeleteSubrange(field, writeIdx, removed);
        return removed;
    }

    /// <summary>Sorts <paramref name="field"/> in ascending order and removes consecutive duplicates.</summary>
    public static void SortAndUnique<T>(RepeatedField<T> field)
    {
        var values = field.ToList();
        values.Sort(Comparer<T>.Default);
        field.Clear();
        for (int i = 0; i < values.Count; ++i)
        {
            if (i == 0 || !EqualityComparer<T>.Default.Equals(values[i], values[i - 1])) field.Add(values[i]);
        }
    }

    private static void DeleteSubrange<T>(RepeatedField<T> field, int start, int count)
    {
        for (int i = start + count - 1; i >= start; --i)
        {
            field.RemoveAt(i);
        }
    }
}
