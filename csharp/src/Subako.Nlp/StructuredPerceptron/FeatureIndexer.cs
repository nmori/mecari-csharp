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

// C# port of subako_nlp/structured_perceptron/feature_indexer.h/.cc.

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Mecari.Deps.Farmhash;
using Mecari.Deps.XxHash;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;

namespace Subako.Nlp.StructuredPerceptron;

/// <summary>The fingerprint functions of feature_indexer.h.</summary>
public static class FeatureFingerprint
{
    public static uint FingerprintXxHash32(ReadOnlySpan<byte> data) => XxHashUtil.Hash32(data);

    public static uint FingerprintXxHash3_32(ReadOnlySpan<byte> data) => unchecked((uint)XxHashUtil.Hash3_64(data));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Fingerprint32(FeatureIndexerHashFunction hashFn, ReadOnlySpan<byte> s) => hashFn switch
    {
        FeatureIndexerHashFunction.FARMHASH32 => FarmhashMk.Hash32(s),
        FeatureIndexerHashFunction.XXHASH32 => FingerprintXxHash32(s),
        FeatureIndexerHashFunction.XXHASH3_32 => FingerprintXxHash3_32(s),
        _ => throw new ArgumentOutOfRangeException(nameof(hashFn), hashFn, "unknown FeatureIndexerHashFunction"),
    };
}

// This struct is used to aggregate multiple fingerprints into a single one.
//
// The fingerprints produced do not change (as the underlying fingerprint method
// does not change). The fingerprints are not homomorphic, i.e.,
// Mixer(Fingerprint(a), Fingerprint(b)) != Fingerprint(StrCat(a, b)).
//
// This is a mutable struct (no allocation): keep it in a local variable and do
// not copy it unintentionally.
public struct Fingerprint32Mixer
{
    [InlineArray(32)]
    private struct Buffer32
    {
        private uint _element0;
    }

    private readonly FeatureIndexerHashFunction _hashFn;
    private Buffer32 _buffer;
    private int _size;

    public Fingerprint32Mixer(FeatureIndexerHashFunction hashFn)
    {
        _hashFn = hashFn;
        _size = 0;
    }

    // Adds a new value to mix into the generated fingerprint. This can be called
    // as many times as needed.
    public void Add(uint value)
    {
        if (_size == 32)
        {
            _buffer[0] = Value();
            _size = 1;
        }
        _buffer[_size] = value;
        ++_size;
    }

    // Returns the fingerprint of the currently provided constituent
    // fingerprints. This can be called while adding further fingerprints with
    // Add() freely.
    public readonly uint Value()
    {
        ReadOnlySpan<uint> values = MemoryMarshal.CreateReadOnlySpan(
            ref Unsafe.AsRef(in _buffer[0]), _size);
        if (BitConverter.IsLittleEndian)
        {
            return FeatureFingerprint.Fingerprint32(_hashFn, MemoryMarshal.AsBytes(values));
        }
        // The C++ code hashes the in-memory (little-endian on all supported
        // platforms) representation.
        Span<byte> le = stackalloc byte[32 * sizeof(uint)];
        for (int i = 0; i < values.Length; ++i)
            BinaryPrimitives.WriteUInt32LittleEndian(le[(i * 4)..], values[i]);
        return FeatureFingerprint.Fingerprint32(_hashFn, le[..(values.Length * 4)]);
    }
}

// Base feature indexer interface.
// Has 2 implementations, `FeatureIndexer` and `MutableFeatureIndexer`.
public abstract class BaseFeatureIndexer
{
    protected FeatureIndexerHashFunction _hashFn;

    protected BaseFeatureIndexer(FeatureIndexerHashFunction hashFn) => _hashFn = hashFn;

    // Current status (C++ status()): null when OK, otherwise the error.
    public abstract StatusException? StatusError { get; }

    public bool IsOk => StatusError is null;

    // Throws the current status if it is not OK (C++ RETURN_IF_ERROR(status())).
    public void CheckStatus()
    {
        if (StatusError is { } e) throw new StatusException(e.Code, e.Message, e);
    }

    // Feature index from feature key.
    public uint Id(ReadOnlySpan<byte> key) => IdFromFingerprint(Fingerprint(_hashFn, key));

    // Feature index from fingerprint.
    public abstract uint IdFromFingerprint(uint fp);

    // Number of features.
    public abstract int Size { get; }

    // Returns the dot product with `fv`.
    public abstract float Dot(ReadOnlySpan<IndexedFloatFeature> fv);

    public float Dot(SparseIndexedFloatFeatureVector fv) => Dot(fv.AsSpan());

    // Returns the weight of a known individual feature
    // for debugging and testing purposes.
    public abstract float GetWeight(uint index);

    // Returns the score of an individual feature for debugging purposes.
    public float Score(uint index, float value) => GetWeight(index) * value;

    // Turns a string into a fingerprint which is used for id generation.
    public static uint Fingerprint(FeatureIndexerHashFunction hashFn, ReadOnlySpan<byte> key) =>
        FeatureFingerprint.Fingerprint32(hashFn, key);

    public FeatureIndexerHashFunction HashFn => _hashFn;
}

// Immutable feature indexer backed by a `FeatureIndexerData` flatbuffer.
//
// Thread-safe; lookups and dot products do not allocate.
public sealed class FeatureIndexer : BaseFeatureIndexer
{
    private readonly StatusException? _status;
    private Decoder? _decoder;
    private FeatureIndexerData _data;
    private FeatureWeightsData _weightsType;
    // FeatureWeightsFloats.weights or the quantized codebook (float, LE).
    private ReadOnlyMemory<byte> _floats;
    // Quantized weight indices (uint8 or uint16 LE).
    private ReadOnlyMemory<byte> _weightIndices;

    private FeatureIndexer(FeatureIndexerData? featureIndexerData)
        : base(featureIndexerData?.HashFn ?? FeatureIndexerHashFunction.FARMHASH32)
    {
        try
        {
            Load(featureIndexerData);
        }
        catch (StatusException e)
        {
            _status = e;
        }
    }

    // `featureIndexerData` (its ByteBuffer) must stay alive and unmodified
    // while the indexer is used. Errors are reported through CheckStatus().
    public static FeatureIndexer New(FeatureIndexerData? featureIndexerData) => new(featureIndexerData);

    public override StatusException? StatusError => _status;

    public override int Size => (int)_decoder!.Size;

    // Returns IndexedFloatFeature.InvalidIndex if the key is unknown.
    public override uint IdFromFingerprint(uint fp)
    {
        var decoder = _decoder!;
        uint idx = decoder.LowerBound(fp);
        if (idx < decoder.Size && decoder.IteratorAt(idx).Value == fp) return idx;
        return IndexedFloatFeature.InvalidIndex;
    }

    // Returns the dot product with `fv`.
    public override float Dot(ReadOnlySpan<IndexedFloatFeature> fv)
    {
        switch (_weightsType)
        {
            case FeatureWeightsData.FeatureWeightsFloats:
            {
                ReadOnlySpan<float> weights = MemoryMarshal.Cast<byte, float>(_floats.Span);
                float result = 0.0f;
                foreach (var (index, value) in fv) result += weights[(int)index] * value;
                return result;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed8:
            {
                ReadOnlySpan<float> codebook = MemoryMarshal.Cast<byte, float>(_floats.Span);
                ReadOnlySpan<byte> weightIndices = _weightIndices.Span;
                float result = 0.0f;
                foreach (var (index, value) in fv) result += codebook[weightIndices[(int)index]] * value;
                return result;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed16:
            {
                ReadOnlySpan<float> codebook = MemoryMarshal.Cast<byte, float>(_floats.Span);
                ReadOnlySpan<ushort> weightIndices = MemoryMarshal.Cast<byte, ushort>(_weightIndices.Span);
                float result = 0.0f;
                foreach (var (index, value) in fv) result += codebook[weightIndices[(int)index]] * value;
                return result;
            }
            default:
                return 0;
        }
    }

    // Returns the weight of a known individual feature
    // for debugging and testing purposes.
    public override float GetWeight(uint index) => _weightsType switch
    {
        FeatureWeightsData.FeatureWeightsFloats => MemoryMarshal.Cast<byte, float>(_floats.Span)[(int)index],
        FeatureWeightsData.FeatureWeightsQuantizedFixed8 =>
            MemoryMarshal.Cast<byte, float>(_floats.Span)[_weightIndices.Span[(int)index]],
        FeatureWeightsData.FeatureWeightsQuantizedFixed16 =>
            MemoryMarshal.Cast<byte, float>(_floats.Span)[
                MemoryMarshal.Cast<byte, ushort>(_weightIndices.Span)[(int)index]],
        _ => 0,
    };

    // Exports the internal weights as `weightVector`.
    // Quantized weight vector is converted into the original weight.
    public void ExportWeights(DenseFloatFeatureVector weightVector)
    {
        weightVector.Clear();
        switch (_weightsType)
        {
            case FeatureWeightsData.FeatureWeightsFloats:
            {
                var weights = MemoryMarshal.Cast<byte, float>(_floats.Span);
                weightVector.Reserve(weights.Length);
                foreach (float w in weights) weightVector.Add(w);
                break;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed8:
            {
                var codebook = MemoryMarshal.Cast<byte, float>(_floats.Span);
                var indices = _weightIndices.Span;
                weightVector.Reserve(indices.Length);
                foreach (byte weightIndex in indices) weightVector.Add(codebook[weightIndex]);
                break;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed16:
            {
                var codebook = MemoryMarshal.Cast<byte, float>(_floats.Span);
                var indices = MemoryMarshal.Cast<byte, ushort>(_weightIndices.Span);
                weightVector.Reserve(indices.Length);
                foreach (ushort weightIndex in indices) weightVector.Add(codebook[weightIndex]);
                break;
            }
            case FeatureWeightsData.NONE:
                break;
        }
    }

    // Returns true if the weights are quantized.
    public bool IsQuantized() => HasQuantizedWeights(_data);

    private static bool HasQuantizedWeights(FeatureIndexerData data) =>
        data.WeightsType == FeatureWeightsData.FeatureWeightsQuantizedFixed8 ||
        data.WeightsType == FeatureWeightsData.FeatureWeightsQuantizedFixed16;

    // Returns the number of weights in the given indexer data.
    public static int GetNumWeights(FeatureIndexerData fiData) => fiData.WeightsType switch
    {
        FeatureWeightsData.FeatureWeightsFloats => fiData.WeightsAsFeatureWeightsFloats().WeightsLength,
        FeatureWeightsData.FeatureWeightsQuantizedFixed8 =>
            fiData.WeightsAsFeatureWeightsQuantizedFixed8().WeightIndicesLength,
        FeatureWeightsData.FeatureWeightsQuantizedFixed16 =>
            fiData.WeightsAsFeatureWeightsQuantizedFixed16().WeightIndicesLength,
        _ => 0,
    };

    private static ReadOnlyMemory<byte> ToMemory(ArraySegment<byte>? segment) =>
        segment is { } s ? new ReadOnlyMemory<byte>(s.Array, s.Offset, s.Count) : ReadOnlyMemory<byte>.Empty;

    // The generated GetXBytes() of a vector returns a segment whose Count is
    // the number of elements (not bytes) for non-byte vectors; this returns
    // the segment covering all `length` elements of `elemSize` bytes.
    internal static ArraySegment<byte>? VectorBytes(ArraySegment<byte>? segment, int length, int elemSize) =>
        segment is { } s ? new ArraySegment<byte>(s.Array!, s.Offset, length * elemSize) : default(ArraySegment<byte>?);

    private void Load(FeatureIndexerData? featureIndexerData)
    {
        Status.RetCheck(featureIndexerData is not null, null, "feature_indexer_data != nullptr");
        _data = featureIndexerData.Value;
        if (!BitConverter.IsLittleEndian) throw Status.Unimplemented("big-endian platforms are not supported");

        var keysData = _data.GetKeysBytes();
        Status.RetCheck(keysData is not null, null, "keys_data != nullptr");
        _decoder = Decoder.Make(ToMemory(keysData));

        int numKeys = (int)_decoder.Size;
        _weightsType = _data.WeightsType;
        switch (_weightsType)
        {
            case FeatureWeightsData.FeatureWeightsFloats:
            {
                var data = _data.WeightsAsFeatureWeightsFloats();
                Status.RetCheck(data.WeightsLength == numKeys,
                    $"({data.WeightsLength} vs. {numKeys})", "data->weights()->size() == num_keys");
                _floats = ToMemory(VectorBytes(data.GetWeightsBytes(), data.WeightsLength, sizeof(float)));
                break;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed8:
            {
                var data = _data.WeightsAsFeatureWeightsQuantizedFixed8();
                Status.RetCheck(data.WeightIndicesLength == numKeys,
                    $"({data.WeightIndicesLength} vs. {numKeys})", "data->weight_indices()->size() == num_keys");
                Status.RetCheck(data.CodebookLength == 1 << 8,
                    $"({data.CodebookLength} vs. {1 << 8})", "data->codebook()->size() == 1 << 8");
                _floats = ToMemory(VectorBytes(data.GetCodebookBytes(), data.CodebookLength, sizeof(float)));
                _weightIndices = ToMemory(data.GetWeightIndicesBytes());
                break;
            }
            case FeatureWeightsData.FeatureWeightsQuantizedFixed16:
            {
                var data = _data.WeightsAsFeatureWeightsQuantizedFixed16();
                Status.RetCheck(data.WeightIndicesLength == numKeys,
                    $"({data.WeightIndicesLength} vs. {numKeys})", "data->weight_indices()->size() == num_keys");
                Status.RetCheck(data.CodebookLength == 1 << 16,
                    $"({data.CodebookLength} vs. {1 << 16})", "data->codebook()->size() == 1 << 16");
                _floats = ToMemory(VectorBytes(data.GetCodebookBytes(), data.CodebookLength, sizeof(float)));
                _weightIndices = ToMemory(
                    VectorBytes(data.GetWeightIndicesBytes(), data.WeightIndicesLength, sizeof(ushort)));
                break;
            }
            case FeatureWeightsData.NONE:
                throw Status.InvalidArgument("weights_data type is NONE");
        }
    }

    // The total in-memory size and the sizes of individual parts.
    public string SizeDebugString()
    {
        long totalValueBytes = _weightsType switch
        {
            FeatureWeightsData.FeatureWeightsFloats => sizeof(float) * (long)(_floats.Length / sizeof(float)),
            FeatureWeightsData.FeatureWeightsQuantizedFixed8 or FeatureWeightsData.FeatureWeightsQuantizedFixed16 =>
                _weightIndices.Length + (long)_floats.Length,
            _ => 0,
        };

        long numKeys = _decoder!.Size;
        long totalKeyBytes = _data.KeysLength;
        const double kMByte = 1024.0 * 1024.0;
        string result = "FeatureIndexer #features=" + AbslFormat.ItoaWithCommas(numKeys) +
                        " key=" + AbslFormat.SixDigits(totalKeyBytes / kMByte) + "M " +
                        "weights=" + AbslFormat.SixDigits(totalValueBytes / kMByte) + "M " +
                        "total=" + AbslFormat.SixDigits((totalValueBytes + totalKeyBytes) / kMByte) + "M.";
        if (HasQuantizedWeights(_data))
        {
            result += " Quantized as " +
                      (_data.WeightsType == FeatureWeightsData.FeatureWeightsQuantizedFixed16 ? "fixed16" : "fixed8");
        }
        return result;
    }
}

// A fixed size array of feature indexers.
public sealed class FeatureIndexersArray
{
    private readonly FeatureIndexer[] _indexers;

    private FeatureIndexersArray(FeatureIndexer[] indexers) => _indexers = indexers;

    // Makes N feature indexers from the given size and generator function.
    // Does not own `FeatureIndexerData` which must outlive the `FeatureIndexer`s.
    //
    // NB: If `n == 0`, returns `null`.
    public static FeatureIndexersArray? Make(int n, Func<int, FeatureIndexerData?> gen)
    {
        if (n == 0) return null;
        var indexers = new FeatureIndexer[n];
        for (int i = 0; i < n; ++i)
        {
            indexers[i] = FeatureIndexer.New(gen(i));
            if (indexers[i].StatusError is { } e)
            {
                throw new StatusException(e.Code,
                    $"{e.Message};  when constructing a feature indexer with index {i}", e);
            }
        }
        return new FeatureIndexersArray(indexers);
    }

    public FeatureIndexer this[int i] => _indexers[i];

    public int Count => _indexers.Length;
}
