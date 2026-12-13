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


// C# port of mecari/pron_converter/pron_aligner_data.h.

using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;
using Decoder = Mecari.Deps.EliasFano.Decoder;
using Mecari.Deps.Farmhash;
using Subako.Nlp.Flatbuffers;
using Fbs = global::mecari.japanese_pron_aligner;

namespace Mecari.PronConverter;

/// <summary>
/// The data used for pronunciation alignment and reading-to-pron conversion.
///
/// Contains surface-pron pairs (as fingerprints) and their alignment costs.
/// Thread-safe for concurrent reads.
/// </summary>
public sealed class PronAlignerData
{
    private readonly Decoder _decoder;
    // Raw little-endian uint16 costs.
    private readonly ReadOnlyMemory<byte> _costs;

    /// <summary>
    /// Validates <paramref name="bytes"/> as a <c>PronAlignerDataFbs</c>
    /// FlatBuffer and constructs <see cref="PronAlignerData"/>. The data
    /// references <paramref name="bytes"/> without copying.
    /// Throws <see cref="StatusException"/> on invalid data.
    /// </summary>
    public static PronAlignerData FromFlatBuffer(ArraySegment<byte> bytes)
    {
        // A ByteBuffer spans its whole array: copy when the segment does not
        // cover the array exactly so that the verifier sees the exact buffer.
        byte[] array = bytes.Array is { } a && bytes.Offset == 0 && bytes.Count == a.Length ? a : bytes.ToArray();
        var bb = new ByteBuffer(array);
        bool ok;
        try
        {
            var verifier = new Verifier(bb, new Google.FlatBuffers.Options());
            ok = verifier.VerifyBuffer(null, false, Fbs.PronAlignerDataFbsVerify.Verify);
        }
        catch (Exception)
        {
            // The C# verifier may throw on malformed input instead of failing.
            ok = false;
        }
        if (!ok)
        {
            throw Status.InvalidArgument("Invalid PronAlignerDataFbs FlatBuffer");
        }
        return FromFlatBuffer(Fbs.PronAlignerDataFbs.GetRootAsPronAlignerDataFbs(bb));
    }

    /// <summary>
    /// Validates <paramref name="data"/> and constructs <see cref="PronAlignerData"/>.
    /// The backing FlatBuffer must outlive this object.
    /// </summary>
    public static PronAlignerData FromFlatBuffer(Fbs.PronAlignerDataFbs data)
    {
        if (data.ByteBuffer is null || data.GetFingerprintsBytes() is null || data.GetCostsBytes() is null)
        {
            throw Status.InvalidArgument("PronAlignerDataFbs is missing fingerprints or costs");
        }
        Decoder decoder = Decoder.Make(FingerprintBytes(data));
        if (decoder.Size != (uint)data.CostsLength)
        {
            throw Status.InvalidArgument("PronAlignerDataFbs fingerprints and costs size mismatch");
        }
        return new PronAlignerData(decoder, FbVector.AsBytes<ushort>(data.GetCostsBytes(), data.CostsLength));
    }

    /// <summary>The backing flatbuffer must outlive this object.</summary>
    public PronAlignerData(Fbs.PronAlignerDataFbs data)
        : this(Decoder.Make(FingerprintBytes(data)),
               FbVector.AsBytes<ushort>(data.GetCostsBytes(), data.CostsLength))
    {
    }

    private PronAlignerData(Decoder decoder, ReadOnlyMemory<byte> costs)
    {
        _decoder = decoder;
        _costs = costs;
    }

    private static ReadOnlyMemory<byte> FingerprintBytes(Fbs.PronAlignerDataFbs data)
    {
        ArraySegment<byte> seg = data.GetFingerprintsBytes() ?? default;
        return seg.Array is null ? ReadOnlyMemory<byte>.Empty : seg.AsMemory();
    }

    /// <summary>Returns the cost of <paramref name="surface"/> pronounced as <paramref name="pron"/>, if known.</summary>
    public ushort? GetCost(ReadOnlySpan<byte> surface, ReadOnlySpan<byte> pron)
    {
        ulong fp = Fingerprint(surface, pron);
        uint idx = _decoder.LowerBound(fp);
        if (idx < _decoder.Size && _decoder.IteratorAt(idx).Value == fp)
        {
            return BinaryPrimitives.ReadUInt16LittleEndian(_costs.Span.Slice((int)idx * 2, 2));
        }
        return null;
    }

    /// <inheritdoc cref="GetCost(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public ushort? GetCost(string surface, string pron) =>
        GetCost(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pron));

    /// <summary><c>farmhash64(surface + "\t" + pron)</c>.</summary>
    public static ulong Fingerprint(ReadOnlySpan<byte> surface, ReadOnlySpan<byte> pron)
    {
        int len = surface.Length + 1 + pron.Length;
        byte[]? rented = null;
        Span<byte> key = len <= 256 ? stackalloc byte[256] : (rented = ArrayPool<byte>.Shared.Rent(len));
        key = key[..len];
        surface.CopyTo(key);
        key[surface.Length] = (byte)'\t';
        pron.CopyTo(key[(surface.Length + 1)..]);
        ulong result = FarmhashNa.Hash64(key);
        if (rented is not null) ArrayPool<byte>.Shared.Return(rented);
        return result;
    }

    /// <inheritdoc cref="Fingerprint(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public static ulong Fingerprint(string surface, string pron) =>
        Fingerprint(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pron));
}
