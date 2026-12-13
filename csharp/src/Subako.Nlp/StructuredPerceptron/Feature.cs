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

// C# port of subako_nlp/structured_perceptron/feature.h/.cc.
//
// C++ aliases: `FloatFeatureWeightVector` = DenseFloatFeatureVector and
// `IndexedFloatFeatureVector` = SparseIndexedFloatFeatureVector. Use
// `using FloatFeatureWeightVector = ...;` locally if desired.
//
// The C++ `std::vector` base classes are replaced by growable arrays with
// ref-returning indexers. Compound assignment operators (+=, -=, *=, /=)
// mutate the vector in place like in C++ (C# 14 user-defined compound
// assignment); binary operators return new vectors.

using System.Collections;
using System.Runtime.InteropServices;
using System.Text;

namespace Subako.Nlp.StructuredPerceptron;

public struct IndexedFloatFeature : IEquatable<IndexedFloatFeature>
{
    public const uint InvalidIndex = uint.MaxValue;

    public uint Index;
    public float Value;

    public IndexedFloatFeature(uint index, float value)
    {
        Index = index;
        Value = value;
    }

    public void Clear()
    {
        Index = 0;
        Value = 0;
    }

    public readonly void Deconstruct(out uint index, out float value)
    {
        index = Index;
        value = Value;
    }

    public readonly bool Equals(IndexedFloatFeature other) => Index == other.Index && Value.Equals(other.Value);

    public override readonly bool Equals(object? obj) => obj is IndexedFloatFeature other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(Index, Value);

    public override readonly string ToString() => $"Feature({Index}, {AbslFormat.SixDigits(Value)})";
}

public struct DebugFeature
{
    public byte[] Key;
    public float Value;
    // The index used by the FeatureIndexer.
    public uint Index;
    public float Score;
    // The fingerprint corresponding to key used to obtain the index. In the
    // simplest case, this fingerprint is obtained with
    // Fingerprint32(key); however, in some cases when a feature is
    // constructed from other features (e.g., ngrams), the fingerprint is
    // constructed from the fingerprints of its constituent features.
    //
    // Independently to how the fingerprint is constructed, it determines the
    // identity of the feature. The index for a given fingerprint for accessing
    // the associated feature scores.
    public uint Fingerprint;

    public override readonly string ToString() =>
        $"DebugFeature({Encoding.UTF8.GetString(Key ?? [])}, {AbslFormat.SixDigits(Value)}, {Index}, {AbslFormat.SixDigits(Score)})";
}

/// <summary>Sparse feature vector (C++ IndexedFloatFeatureVector).</summary>
public sealed class SparseIndexedFloatFeatureVector : IEnumerable<IndexedFloatFeature>
{
    private IndexedFloatFeature[] _items;
    private int _count;

    public SparseIndexedFloatFeatureVector() => _items = [];

    public SparseIndexedFloatFeatureVector(int capacity) => _items = capacity == 0 ? [] : new IndexedFloatFeature[capacity];

    public SparseIndexedFloatFeatureVector(ReadOnlySpan<IndexedFloatFeature> items)
    {
        _items = items.ToArray();
        _count = items.Length;
    }

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    public ref IndexedFloatFeature this[int i]
    {
        get
        {
            if ((uint)i >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(i));
            return ref _items[i];
        }
    }

    public Span<IndexedFloatFeature> AsSpan() => _items.AsSpan(0, _count);

    public static implicit operator ReadOnlySpan<IndexedFloatFeature>(SparseIndexedFloatFeatureVector v) => v.AsSpan();

    public void Add(IndexedFloatFeature feature)
    {
        if (_count == _items.Length) Grow(_count + 1);
        _items[_count++] = feature;
    }

    public void Add(uint index, float value) => Add(new IndexedFloatFeature(index, value));

    public void Clear() => _count = 0;

    public void Reserve(int capacity)
    {
        if (capacity > _items.Length) Array.Resize(ref _items, capacity);
    }

    public void Resize(int size)
    {
        if (size > _items.Length) Grow(size);
        if (size > _count) Array.Clear(_items, _count, size - _count);
        _count = size;
    }

    private void Grow(int min)
    {
        int cap = Math.Max(min, Math.Max(4, _items.Length * 2));
        Array.Resize(ref _items, cap);
    }

    public SparseIndexedFloatFeatureVector Clone() => new(AsSpan());

    /// <summary>C++ copy assignment: replaces the contents with `other`.</summary>
    public void CopyFrom(SparseIndexedFloatFeatureVector other)
    {
        if (ReferenceEquals(this, other)) return;
        Clear();
        Reserve(other._count);
        other.AsSpan().CopyTo(_items);
        _count = other._count;
    }

    public Span<IndexedFloatFeature>.Enumerator GetEnumerator() => AsSpan().GetEnumerator();

    IEnumerator<IndexedFloatFeature> IEnumerable<IndexedFloatFeature>.GetEnumerator()
    {
        for (int i = 0; i < _count; ++i) yield return _items[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<IndexedFloatFeature>)this).GetEnumerator();

    // fvec += fvec2
    public void operator +=(SparseIndexedFloatFeatureVector fvec)
    {
        int n = fvec._count;
        Reserve(_count + n);
        for (int i = 0; i < n; ++i) Add(fvec._items[i]);
    }

    // fvec -= fvec2
    public void operator -=(SparseIndexedFloatFeatureVector fvec)
    {
        int n = fvec._count;
        Reserve(_count + n);
        for (int i = 0; i < n; ++i)
        {
            var (index, value) = fvec._items[i];
            Add(index, -value);
        }
    }

    // -fvec
    public static SparseIndexedFloatFeatureVector operator -(SparseIndexedFloatFeatureVector v)
    {
        var fvec = new SparseIndexedFloatFeatureVector(v._count);
        foreach (var (index, value) in v) fvec.Add(index, -value);
        return fvec;
    }

    // fvec += w;
    public void operator +=(float w) => AddScalar(w);

    // fvec -= w;
    public void operator -=(float w) => AddScalar(-w);

    // fvec *= w;
    public void operator *=(float w) => MulScalar(w);

    // fvec /= w;
    public void operator /=(float w) => MulScalar((float)(1.0 / w));

    private void AddScalar(float w)
    {
        foreach (ref IndexedFloatFeature feature in AsSpan()) feature.Value += w;
    }

    private void MulScalar(float w)
    {
        foreach (ref IndexedFloatFeature feature in AsSpan()) feature.Value *= w;
    }

    public static SparseIndexedFloatFeatureVector operator +(SparseIndexedFloatFeatureVector fvec1,
        SparseIndexedFloatFeatureVector fvec2)
    {
        var fvec = fvec1.Clone();
        fvec += fvec2;
        return fvec;
    }

    public static SparseIndexedFloatFeatureVector operator -(SparseIndexedFloatFeatureVector fvec1,
        SparseIndexedFloatFeatureVector fvec2)
    {
        var fvec = fvec1.Clone();
        fvec -= fvec2;
        return fvec;
    }

    public static SparseIndexedFloatFeatureVector operator *(float w, SparseIndexedFloatFeatureVector fvec)
    {
        var tmp = fvec.Clone();
        tmp *= w;
        return tmp;
    }

    public static SparseIndexedFloatFeatureVector operator *(SparseIndexedFloatFeatureVector fvec, float w) => w * fvec;

    public static SparseIndexedFloatFeatureVector operator +(SparseIndexedFloatFeatureVector fvec, float w)
    {
        var tmp = fvec.Clone();
        tmp += w;
        return tmp;
    }

    public static SparseIndexedFloatFeatureVector operator -(SparseIndexedFloatFeatureVector fvec, float w)
    {
        var tmp = fvec.Clone();
        tmp -= w;
        return tmp;
    }

    public static SparseIndexedFloatFeatureVector operator /(SparseIndexedFloatFeatureVector fvec, float w)
    {
        var tmp = fvec.Clone();
        tmp /= w;
        return tmp;
    }

    // fvec1 * fvec2
    public static float operator *(SparseIndexedFloatFeatureVector fvec1, SparseIndexedFloatFeatureVector fvec2) =>
        Dot(fvec1, fvec2);

    // fvec1 * fvec2
    public static float Dot(SparseIndexedFloatFeatureVector fvec1, SparseIndexedFloatFeatureVector fvec2)
    {
        float result = 0.0f;

        if (ReferenceEquals(fvec1, fvec2))
        {
            foreach (var (_, val) in fvec1) result += val * val;
        }
        else
        {
            var fvec = new Dictionary<uint, float>(fvec1.Count);
            foreach (var (index, value) in fvec1)
            {
                CollectionsMarshal.GetValueRefOrAddDefault(fvec, index, out _) += value;
            }

            foreach (var (index, value) in fvec2)
            {
                result += CollectionsMarshal.GetValueRefOrAddDefault(fvec, index, out _) * value;
            }
        }

        return result;
    }

    // Sorts internal feature index in ascending order.
    public void Sort() => StableSort(AsSpan(), static (a, b) => a.Index.CompareTo(b.Index));

    private static void StableSort(Span<IndexedFloatFeature> span, Comparison<IndexedFloatFeature> cmp)
    {
        if (span.Length < 2) return;
        var keyed = new (IndexedFloatFeature F, int I)[span.Length];
        for (int i = 0; i < span.Length; ++i) keyed[i] = (span[i], i);
        Array.Sort(keyed, (x, y) =>
        {
            int c = cmp(x.F, y.F);
            return c != 0 ? c : x.I.CompareTo(y.I);
        });
        for (int i = 0; i < span.Length; ++i) span[i] = keyed[i].F;
    }

    // Merges redundant indexes.
    // Must call compress before calling dot products over two vectors.
    public void Compress()
    {
        if (IsEmpty) return;

        // First, sort by index.
        Sort();

        // Within each same-index span, sort values (for determinism) and sum them.
        int prevEnd = 0;
        static void SumSpan(Span<IndexedFloatFeature> span)
        {
            StableSort(span, static (a, b) => a.Value < b.Value ? -1 : b.Value < a.Value ? 1 : 0);
            for (int i = 1; i < span.Length; ++i) span[0].Value += span[i].Value;
        }
        for (int i = 1; i < _count; ++i)
        {
            if (_items[i - 1].Index != _items[i].Index)
            {
                SumSpan(_items.AsSpan(prevEnd, i - prevEnd));
                prevEnd = i;
            }
        }
        SumSpan(_items.AsSpan(prevEnd, _count - prevEnd));

        // Finally, remove all features except the first in each span.

        // Find the first element to remove:
        bool ShouldRemove(int i) => _items[i - 1].Index == _items[i].Index || _items[i].Value == 0.0f;
        int first = 0;
        if (_items[0].Value != 0)
        {
            while (++first < _count)
                if (ShouldRemove(first)) break;
            if (first == _count) return;
        }
        int cur = first;
        while (++cur != _count)
        {
            if (!ShouldRemove(cur))
            {
                _items[first] = _items[cur];
                ++first;
            }
        }
        Resize(first);
    }

    // Serialization.
    public bool ParseFromString(string line)
    {
        Clear();
        if (line.Length == 0) return true;

        foreach (var token in line.Split('\t', ' '))
        {
            int colon = token.IndexOf(':');
            ReadOnlySpan<char> first = colon < 0 ? token : token.AsSpan(0, colon);
            ReadOnlySpan<char> second = ReadOnlySpan<char>.Empty;
            if (colon >= 0)
            {
                var rest = token.AsSpan(colon + 1);
                int colon2 = rest.IndexOf(':');
                second = colon2 < 0 ? rest : rest[..colon2];
            }
            if (!AbslFormat.SimpleAtoi(first, out uint index)) return false;
            if (!AbslFormat.SimpleAtof(second, out float value)) return false;
            if (index == IndexedFloatFeature.InvalidIndex) return false;
            Add(index, value);
        }
        return true;
    }

    // Deserialization (mostly for testing)
    public override string ToString() => FeatureOps.ToString(AsSpan());
}

/// <summary>Dense feature vector (C++ FloatFeatureWeightVector).</summary>
public sealed class DenseFloatFeatureVector : IEnumerable<float>
{
    private float[] _items;
    private int _count;

    public DenseFloatFeatureVector() => _items = [];

    public DenseFloatFeatureVector(int size)
    {
        _items = size == 0 ? [] : new float[size];
        _count = size;
    }

    public DenseFloatFeatureVector(ReadOnlySpan<float> items)
    {
        _items = items.ToArray();
        _count = items.Length;
    }

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    public ref float this[int i]
    {
        get
        {
            if ((uint)i >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(i));
            return ref _items[i];
        }
    }

    public ref float this[uint i] => ref this[(int)i];

    public Span<float> AsSpan() => _items.AsSpan(0, _count);

    public ArraySegment<float> AsArraySegment() => new(_items, 0, _count);

    public static implicit operator ReadOnlySpan<float>(DenseFloatFeatureVector v) => v.AsSpan();

    public void Add(float value)
    {
        if (_count == _items.Length) Grow(_count + 1);
        _items[_count++] = value;
    }

    public void Clear() => _count = 0;

    public void Reserve(int capacity)
    {
        if (capacity > _items.Length) Array.Resize(ref _items, capacity);
    }

    /// <summary>std::vector::resize(size, v).</summary>
    public void Resize(int size, float v = 0.0f)
    {
        if (size > _items.Length) Grow(size);
        if (size > _count) _items.AsSpan(_count, size - _count).Fill(v);
        _count = size;
    }

    private void Grow(int min)
    {
        int cap = Math.Max(min, Math.Max(4, _items.Length * 2));
        Array.Resize(ref _items, cap);
    }

    public DenseFloatFeatureVector Clone() => new(AsSpan());

    /// <summary>C++ copy assignment: replaces the contents with `other`.</summary>
    public void CopyFrom(DenseFloatFeatureVector other)
    {
        if (ReferenceEquals(this, other)) return;
        Clear();
        Reserve(other._count);
        other.AsSpan().CopyTo(_items);
        _count = other._count;
    }

    /// <summary>C++ move assignment: takes the storage of `other`, leaving it empty.</summary>
    public void MoveFrom(DenseFloatFeatureVector other)
    {
        if (ReferenceEquals(this, other)) return;
        _items = other._items;
        _count = other._count;
        other._items = [];
        other._count = 0;
    }

    public Span<float>.Enumerator GetEnumerator() => AsSpan().GetEnumerator();

    IEnumerator<float> IEnumerable<float>.GetEnumerator()
    {
        for (int i = 0; i < _count; ++i) yield return _items[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<float>)this).GetEnumerator();

    // wvec += w;
    public void operator +=(float w) => AddScalar(w);

    // wvec -= w;
    public void operator -=(float w) => AddScalar(-w);

    // wvec *= w;
    public void operator *=(float w) => MulScalar(w);

    // wvec /= w;
    public void operator /=(float w) => MulScalar((float)(1.0 / w));

    private void AddScalar(float w)
    {
        foreach (ref float v in AsSpan()) v += w;
    }

    private void MulScalar(float w)
    {
        foreach (ref float v in AsSpan()) v *= w;
    }

    // -wvec
    // NOTE: Like the C++ operator, this negates `wvec` in place and returns a
    // copy of it.
    public static DenseFloatFeatureVector operator -(DenseFloatFeatureVector wvec)
    {
        wvec.MulScalar(-1.0f);
        return wvec.Clone();
    }

    // wvec += fvec;
    public void operator +=(SparseIndexedFloatFeatureVector fvec) => AddSparse(fvec);

    private void AddSparse(SparseIndexedFloatFeatureVector fvec)
    {
        foreach (var (idx, val) in fvec)
        {
            if ((uint)_count <= idx) Resize((int)(idx + 1), 0.0f);
            _items[idx] += val;
        }
    }

    // wvec -= fvec;
    public void operator -=(SparseIndexedFloatFeatureVector fvec)
    {
        SparseIndexedFloatFeatureVector tmp = fvec.Clone();
        AddSparse(-tmp);
    }

    public void MaybeExpand(int index, float v = 0.0f)
    {
        if (_count <= index) Resize(index + 1, v);
    }

    // Serialization.
    public bool ParseFromString(string line)
    {
        Clear();
        if (line.Length == 0) return true;

        foreach (var token in line.Split('\t', ' '))
        {
            if (!AbslFormat.SimpleAtof(token, out float value)) return false;
            Add(value);
        }
        return true;
    }

    public override string ToString()
    {
        var result = new StringBuilder();
        for (int i = 0; i < _count; ++i)
        {
            if (i > 0) result.Append(' ');
            result.Append(AbslFormat.SixDigits(_items[i]));
        }

        return result.ToString();
    }

    // Returns non zero dimension size.
    public int NonZeroSize()
    {
        int size = 0;
        foreach (float f in AsSpan())
        {
            if (f != 0.0) ++size;
        }
        return size;
    }

    public static float operator *(DenseFloatFeatureVector w, SparseIndexedFloatFeatureVector fvec) =>
        FeatureOps.Dot(w, fvec.AsSpan());

    public static float operator *(SparseIndexedFloatFeatureVector fvec, DenseFloatFeatureVector w) => w * fvec;
}

/// <summary>Free functions of feature.h.</summary>
public static class FeatureOps
{
    // const float* w * v (no bounds check against the weight vector size
    // other than the span bounds).
    public static float Dot(ReadOnlySpan<float> w, ReadOnlySpan<IndexedFloatFeature> v)
    {
        float result = 0.0f;
        foreach (var (index, value) in v) result += w[(int)index] * value;
        return result;
    }

    // DenseFloatFeatureVector * fvec: features beyond the size of `w` are
    // ignored.
    public static float Dot(DenseFloatFeatureVector w, ReadOnlySpan<IndexedFloatFeature> fvec)
    {
        var ws = w.AsSpan();
        float result = 0.0f;
        foreach (var (idx, val) in fvec)
        {
            if (idx >= (uint)ws.Length) continue;
            result += ws[(int)idx] * val;
        }
        return result;
    }

    public static string ToString(ReadOnlySpan<IndexedFloatFeature> fvec)
    {
        var result = new StringBuilder();
        for (int i = 0; i < fvec.Length; ++i)
        {
            if (i > 0) result.Append(' ');
            result.Append(fvec[i].Index).Append(':').Append(AbslFormat.SixDigits(fvec[i].Value));
        }
        return result.ToString();
    }
}
