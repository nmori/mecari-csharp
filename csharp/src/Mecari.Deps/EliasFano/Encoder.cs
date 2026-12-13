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

// C# port of elias_fano::Encoder (gloop/util/coding/elias_fano/coding.h/.cc).

using System.Diagnostics;
using System.Numerics;
using Mecari.Deps.Abseil;

namespace Mecari.Deps.EliasFano;

/// <summary>
/// Low-level Elias-Fano encoder writing into a caller-provided buffer. Prefer
/// <see cref="Encoder2"/>, which manages the buffer and options.
/// </summary>
public sealed class Encoder
{
    private readonly Options _opts;
    private readonly Memory<byte> _buf;
    private readonly ulong _lowMask;
    private ulong _lastValue;
    private long _actualBytes;
    private readonly int _dense1;
    private readonly int _dense0;
    private uint _size;
    private readonly int _high;
    private readonly int _low;
    private readonly int _sparse;

    /// <summary>
    /// Returns the min possible encoding bytes for an elias-fano encoding
    /// specified by the options.
    /// </summary>
    public static long MinEncodingBytes(Options opts) => Coding.MinEncodingBytes(opts);

    /// <summary>
    /// Returns the max possible encoding bytes for an elias-fano encoding
    /// specified by the options.
    /// </summary>
    public static long MaxEncodingBytes(Options opts)
    {
        long r = Coding.MaxEncodingBytes(opts);
        Debug.Assert(MinEncodingBytes(opts) <= r);
        return r;
    }

    /// <summary>
    /// Creates encoder with specified options. Encoded elias-fano will be
    /// encoded in the buffer, which must be at least
    /// <c>MaxEncodingBytes(opts)</c> long.
    /// </summary>
    public Encoder(Options opts, Memory<byte> buffer)
    {
        _opts = opts.Clone();
        Status.Check(buffer.Length >= MaxEncodingBytes(opts),  // Crash OK
            "span must be at least MaxEncodingLength(opts) long");
        _buf = buffer;
        // We zero initialize everything because memory sanitizers are not smart
        // enough to check how many bits we use from each loaded word. In a
        // better world we can zero initialize the high bytes only.
        buffer.Span.Clear();

        _lowMask = (1UL << _opts.Width) - 1;
        var p = EfLayout.MakeL2(_opts, _opts.MaxSparseSize).Pointers;
        _high = p.High;
        _low = p.Low;
        _dense1 = p.Dense1;
        _dense0 = p.Dense0;
        _sparse = p.Sparse;
        Options.Encode(_opts, buffer.Span);
    }

    public Options Options => _opts;

    /// <summary>Returns the number of appended values.</summary>
    public uint Size => _size;

    // Test access (testing::CodecAccess).
    internal uint SizeForTesting { set => _size = value; }
    internal ulong LastValueForTesting { set => _lastValue = value; }

    /// <summary>
    /// Appends value.
    /// REQUIRES: Values are given in non-decreasing order; v &lt;= max_value;
    /// no more than opts.size() values are given.
    /// </summary>
    public void Append(ulong v)
    {
        Debug.Assert(v >= _lastValue);
        Debug.Assert(v <= _opts.MaxValue);
        Debug.Assert(_size != _opts.Size);
        ulong pos = _size + (v >> _opts.Width);
        SetBit(pos);
        Encode56(_size++, v & _lowMask);
        _lastValue = v;
    }

    /// <summary>
    /// Finalizes the encoding and returns the actual bytes of the encoding.
    /// REQUIRES: Last value fed through Append is equal to opts.max_value();
    /// Append was called exactly opts.size() times.
    /// </summary>
    public long Finalize()
    {
        Status.RetCheck(_actualBytes == 0, "Finalize() called more than once", "actual_bytes_ == 0");
        Status.RetCheck(_lastValue == _opts.MaxValue, null, "last_value_ == opts_.max_value()");
        Status.RetCheck(_size == _opts.Size, null, "size_ == opts_.size()");
        // Add an extra one bit past the end of the unary stream. This makes
        // iterator implementation simpler.
        SetBit(_opts.Bits);
        uint sparseSize = 0;
        if (_opts.HasIndex(Options.Index.Ones)) BuildIndex(true, _dense1, ref sparseSize);
        if (_opts.HasIndex(Options.Index.Zeros)) BuildIndex(false, _dense0, ref sparseSize);
        _actualBytes = Coding.EncodedSize(_opts, sparseSize);
        return _actualBytes;
    }

    // Encodes up to 56 bit wide value into the low bits array.
    private void Encode56(uint i, ulong value)
    {
        if (_opts.Width == 0) return;
        Debug.Assert((value & ~_lowMask) == 0,
            $"Value {value:x} cannot be represented in {_opts.Width} bits");
        ulong pos = (ulong)i * _opts.Width;
        Span<byte> s = _buf.Span;
        int ptr = checked(_low + (int)(pos / 8));
        ulong word = EfMemory.Load64(s, ptr);
        word &= ~(_lowMask << (int)(pos % 8));
        word |= value << (int)(pos % 8);
        EfMemory.Store64(s, ptr, word);
    }

    // Returns the value of the bit at position pos.
    internal bool GetBit(ulong pos) =>
        (_buf.Span[checked(_high + (int)(pos / 8))] & (1 << (int)(pos % 8))) != 0;

    // Sets the bit at position pos to one.
    internal void SetBit(ulong pos) =>
        _buf.Span[checked(_high + (int)(pos / 8))] |= (byte)(1 << (int)(pos % 8));

    // Sets the bit at position pos to zero.
    private void UnsetBit(ulong pos) =>
        _buf.Span[checked(_high + (int)(pos / 8))] &= (byte)~(1 << (int)(pos % 8));

    // Builds an index on ones or zeros based on `one`. Updates sparse_size.
    private void BuildIndex(bool one, int dense, ref uint sparseSize)
    {
        if (!one)
        {
            if (_opts.ZeroBits == 0) return;
            // Unset last bit. Now this zero bit is a sentinel after which we
            // never look.
            UnsetBit(_opts.Bits);
        }

        uint i = 0;  // dense index
        var deltas = new List<ulong>((int)Options.D1);
        long b = 0;
        ulong high = LoadHigh(one, b);

        ulong NextPos()
        {
            while (high == 0)
            {
                b += 8;
                high = LoadHigh(one, b);
            }
            ulong res = (ulong)b * 8 + (ulong)BitOperations.TrailingZeroCount(high);
            high &= high - 1;
            return res;
        }

        ulong @base = NextPos();
        for (ulong pos = @base; pos != _opts.Bits; pos = NextPos())
        {
            if (deltas.Count == Options.D1)
            {
                WriteDeltas(@base, deltas, dense, i, ref sparseSize);
                ++i;
                @base = pos;
                deltas.Clear();
            }
            deltas.Add(pos - @base);
        }
        // Write the last D1 deltas.
        while (deltas.Count < Options.D1) deltas.Add(_opts.Bits - @base);
        // Set last bit again.
        if (!one) SetBit(_opts.Bits);
        WriteDeltas(@base, deltas, dense, i, ref sparseSize);
    }

    private ulong LoadHigh(bool one, long b)
    {
        ulong w = EfMemory.Load64(_buf.Span, checked(_high + (int)b));
        return one ? w : ~w;
    }

    // Writes deltas in dense entry or sparse index. Updates sparse_size.
    private void WriteDeltas(ulong @base, List<ulong> deltas, int dense, uint denseIdx, ref uint sparseSize)
    {
        Debug.Assert(deltas.Count == Options.D1);
        Span<byte> s = _buf.Span;
        int entry = checked(dense + (int)denseIdx * EfLayout.DenseEntrySize);
        Debug.Assert(@base >= (ulong)denseIdx * Options.D1);
        if (deltas[^1] < Options.R)
        {
            @base -= (ulong)denseIdx * Options.D1;
            Status.RetCheck(@base <= uint.MaxValue, _opts.DebugString(), "base.value() <= std::numeric_limits<uint32_t>::max()");
            WriteU32(s, entry, (uint)@base);
            // Write each D2-th occurrence.
            for (int k = 0; k < deltas.Count / (int)Options.D2; k++)
            {
                // TODO: In v4 write deltas[i * Options::D2] - i * Options::D2.
                // Then we can cutoff at more than Options::R.
                WriteU16(s, entry + 4 + 2 * k, unchecked((ushort)deltas[k * (int)Options.D2]));
            }
        }
        else
        {
            WriteU32(s, entry, sparseSize);
            // Marking the first delta as non-zero to denote we are using the
            // sparse index.
            WriteU16(s, entry + 4, ushort.MaxValue);
            // Write position of each occurrence in the sparse index.
            long maxSparseSize = _opts.MaxSparseSize;
            for (int k = 0; k != Options.D1; k++)
            {
                // We're currently describing rank'th one or zero (depending on
                // index).
                ulong rank = (ulong)denseIdx * Options.D1 + (ulong)k;
                Status.RetCheck(@base + deltas[k] - rank <= uint.MaxValue, _opts.DebugString(),
                    "base.value() + deltas[i] - rank <= std::numeric_limits<uint32_t>::max()");
                WriteU32(s, checked(_sparse + (int)sparseSize * EfLayout.SparseEntrySize),
                    (uint)(@base + deltas[k] - rank));
                sparseSize++;
                Debug.Assert(sparseSize <= maxSparseSize);
            }
        }
    }

    private static void WriteU32(Span<byte> s, int offset, uint v) =>
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s.Slice(offset, 4), v);

    private static void WriteU16(Span<byte> s, int offset, ushort v) =>
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(s.Slice(offset, 2), v);
}
