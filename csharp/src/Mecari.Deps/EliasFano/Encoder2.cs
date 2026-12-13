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

// C# port of elias_fano::Encoder2 (gloop/util/coding/elias_fano/coding.h/.cc).

using Mecari.Deps.Abseil;

namespace Mecari.Deps.EliasFano;

/// <summary>
/// Elias-Fano encoder that buffers the values (delta-varint encoded) and
/// computes the options automatically.
/// </summary>
public sealed class Encoder2
{
    public const long DefaultMaxWastedSpace = 1024;

    // Buffered values: the first value, then deltas, varint64 encoded.
    private byte[] _valsEnc = [];
    private int _valsLen;
    private readonly Options.EncodingVersion _version;
    private readonly Options.Index _index;
    private uint _numVals;
    private ulong _minDelta = ulong.MaxValue;
    private ulong _maxVal;
    private byte[] _encoded = [];

    public Encoder2(Options.Index index = Options.Index.All,
        Options.EncodingVersion version = Options.EncodingVersion.Version3)
    {
        Status.Check(version == Options.EncodingVersion.Version3);
        Status.Check(index >= Options.Index.None);
        Status.Check(index <= Options.Index.All);
        _version = version;
        _index = index;
    }

    public void Reset()
    {
        _valsEnc = [];
        _valsLen = 0;
        _numVals = 0;
        _minDelta = ulong.MaxValue;
        _maxVal = 0;
    }

    /// <summary>Returns false if values are not added in increasing order.</summary>
    public bool Append(ulong value) => Append([value]);

    /// <summary>Returns false if values are not added in increasing order.</summary>
    public bool Append(ReadOnlySpan<ulong> values)
    {
        if (values.IsEmpty) return true;

        if (_numVals == 0)
        {
            _maxVal = values[0];
            EncVal(_maxVal);
            ++_numVals;
            values = values[1..];
        }

        foreach (ulong v in values)
        {
            if (v < _maxVal) return false;
            ulong delta = v - _maxVal;
            _minDelta = Math.Min(_minDelta, delta);
            EncVal(delta);
            _maxVal = v;
        }
        _numVals += (uint)values.Length;

        return true;
    }

    private void EncVal(ulong val)
    {
        if (_valsEnc.Length - _valsLen < Varint.Max64)
        {
            Array.Resize(ref _valsEnc, Math.Max(_valsEnc.Length * 2, 64));
        }
        _valsLen += Varint.Encode64(_valsEnc.AsSpan(_valsLen), val);
    }

    /// <summary>
    /// Finalizes the encoding and returns the encoded bytes (CHECK-fails, i.e.
    /// throws, on error). The returned array is also kept by this encoder.
    /// <paramref name="maxWastedSpace"/> only affects memory usage in C++ and is
    /// accepted for API compatibility.
    /// </summary>
    public byte[] Finalize(long maxWastedSpace = DefaultMaxWastedSpace)
    {
        _encoded = FinalizeToStr(maxWastedSpace);
        return _encoded;
    }

    /// <summary>Finalizes the encoding and returns the encoded bytes.</summary>
    public byte[] FinalizeToStr(long maxWastedSpace = DefaultMaxWastedSpace)
    {
        _ = maxWastedSpace;
        var opts = Coding.GetOptions(_numVals, _maxVal, _index, _version);

        var encoded = new byte[checked((int)Encoder.MaxEncodingBytes(opts))];
        var encoder = new Encoder(opts, encoded);

        ulong value = 0;
        int p = 0;
        ReadOnlySpan<byte> vals = _valsEnc.AsSpan(0, _valsLen);
        for (long i = 0; i < _numVals; ++i)
        {
            Status.RetCheck(Varint.TryParse64(vals, ref p, out ulong delta), null, "dec.get_varint64(&delta)");
            value += delta;

            encoder.Append(value);
        }
        _valsEnc = [];
        _valsLen = 0;

        long size = encoder.Finalize();
        Array.Resize(ref encoded, checked((int)size));
        return encoded;
    }

    /// <summary>Returns the number of appended values.</summary>
    public uint Size => _numVals;

    /// <summary>Returns the maximum among the appended values.</summary>
    public ulong MaxValue => _maxVal;

    /// <summary>
    /// Returns the max possible encoding for an elias-fano encoding specified
    /// by the input properties.
    /// </summary>
    public static long MaxEncodingBytes(uint size, ulong maxValue,
        Options.Index index = Options.Index.All,
        Options.EncodingVersion version = Options.EncodingVersion.Version3) =>
        Coding.MaxEncodingBytes(Coding.GetOptions(size, maxValue, index, version));

    public string DebugString() => Coding.GetOptions(Size, MaxValue, _index, _version).DebugString();
}
