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

// C# port of subako_nlp/int_encoding/varint_uint8_splitter.h.

using System.Diagnostics;

namespace Subako.Nlp.IntEncoding;

// Splits a string of varint-encoded values by a uint8_t values.
// This is more efficient than decoding the entire string.
//
// Like the C++ version, a non-null empty input yields one empty piece.
public readonly ref struct VarintUint8Splitter
{
    private readonly ReadOnlySpan<byte> _data;
    private readonly byte _value;

    // Requires: value < 127
    public VarintUint8Splitter(ReadOnlySpan<byte> data, byte value)
    {
        Debug.Assert(value < 127);
        _data = data;
        _value = value;
    }

    // Finds the byte index of the given symbol in a varint-encoded array.
    // This is more efficient than decoding the entire array.
    // Returns -1 (npos) if not found.
    // Requires: symbol < 127
    public static int FindUint8InVarintArray(ReadOnlySpan<byte> encoded, byte symbol)
    {
        Debug.Assert(symbol < 127);
        byte prev = 0;
        for (int i = 0; i < encoded.Length; ++i)
        {
            byte b = encoded[i];
            if (IntDecode.IsVarintTrailByte(prev) && b == symbol)
            {
                return i;
            }
            prev = b;
        }
        return -1;
    }

    public Enumerator GetEnumerator() => new(_value, _data);

    /// <summary>Copies all pieces into arrays.</summary>
    public List<byte[]> ToList()
    {
        var result = new List<byte[]>();
        foreach (ReadOnlySpan<byte> piece in this)
        {
            result.Add(piece.ToArray());
        }
        return result;
    }

    public ref struct Enumerator
    {
        private readonly byte _value;
        private ReadOnlySpan<byte> _rest;
        private bool _hasRest;

        internal Enumerator(byte value, ReadOnlySpan<byte> data)
        {
            _value = value;
            _rest = data;
            _hasRest = true;
            Current = default;
        }

        public ReadOnlySpan<byte> Current { get; private set; }

        public bool MoveNext()
        {
            if (!_hasRest)
            {
                Current = default;
                return false;
            }
            int pos = FindUint8InVarintArray(_rest, _value);
            if (pos >= 0)
            {
                Current = _rest[..pos];
                _rest = _rest[(pos + 1)..];
            }
            else
            {
                Current = _rest;
                _rest = default;
                _hasRest = false;
            }
            return true;
        }
    }
}
