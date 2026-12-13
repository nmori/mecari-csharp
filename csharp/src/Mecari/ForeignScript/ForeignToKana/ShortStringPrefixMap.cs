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

// C# port of mecari/foreign_script/foreign_to_kana/short_string_prefix_map.h/.cc.
//
// The C++ class keeps pointers into the flatbuffer. Here the (small) struct
// vectors are decoded once into managed arrays at `Create` time: keys as the
// little-endian uint64 view of `KeyShortStringFb` (C++ `GetKey`), values as
// 8-byte records (7 data bytes + length, `ValueShortStringFb`).

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Mecari.Deps.Abseil;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana;

public sealed class ShortStringPrefixMap
{
    private const int ValueRecordSize = 8;

    private readonly ulong[] _keys;
    private readonly byte[] _values;
    private readonly LengthGroup[] _lengthGroups;
    private readonly FirstByteGroup[] _firstByteGroups;
    private readonly uint _maxKeyLength;

    private readonly record struct LengthGroup(uint Length, uint Offset, uint Count);

    private readonly record struct FirstByteGroup(ushort LgOffset, ushort LgCount);

    public readonly struct Match(ReadOnlyMemory<byte> value, int keyLen)
    {
        public ReadOnlyMemory<byte> Value { get; } = value;

        public int KeyLen { get; } = keyLen;
    }

    private ShortStringPrefixMap(ulong[] keys, byte[] values, LengthGroup[] lengthGroups,
                                 FirstByteGroup[] firstByteGroups, uint maxKeyLength)
    {
        _keys = keys;
        _values = values;
        _lengthGroups = lengthGroups;
        _firstByteGroups = firstByteGroups;
        _maxKeyLength = maxKeyLength;
    }

    public static ShortStringPrefixMap Create(Fbs.ShortStringPrefixMapDataFb? data)
    {
        Status.RetCheck(data != null, null, "data != nullptr");
        Fbs.ShortStringPrefixMapDataFb d = data.Value;
        Status.RetCheck(HasField(d, 4), null, "data->keys() != nullptr");
        Status.RetCheck(HasField(d, 6), null, "data->values() != nullptr");
        Status.RetCheck(HasField(d, 8), null, "data->length_groups() != nullptr");
        Status.RetCheck(HasField(d, 10), null, "data->first_byte_groups() != nullptr");
        Status.RetCheck(d.FirstByteGroupsLength == 256, $"({d.FirstByteGroupsLength} vs. 256)",
                        "data->first_byte_groups()->size() == 256");
        Status.RetCheck(d.KeysLength == d.ValuesLength, $"({d.KeysLength} vs. {d.ValuesLength})",
                        "data->keys()->size() == data->values()->size()");

        var keys = new ulong[d.KeysLength];
        for (int i = 0; i < keys.Length; ++i)
        {
            Fbs.KeyShortStringFb k = d.Keys(i)!.Value;
            ulong raw = k.Length;
            for (int j = 0; j < 7; ++j)
            {
                raw |= (ulong)k.Data(j) << (8 * (j + 1));
            }
            keys[i] = raw;
        }
        var values = new byte[d.ValuesLength * ValueRecordSize];
        for (int i = 0; i < d.ValuesLength; ++i)
        {
            Fbs.ValueShortStringFb v = d.Values(i)!.Value;
            for (int j = 0; j < 7; ++j)
            {
                values[i * ValueRecordSize + j] = v.Data(j);
            }
            values[i * ValueRecordSize + 7] = v.Length;
        }
        var lengthGroups = new LengthGroup[d.LengthGroupsLength];
        for (int i = 0; i < lengthGroups.Length; ++i)
        {
            Fbs.LengthGroupFb g = d.LengthGroups(i)!.Value;
            lengthGroups[i] = new LengthGroup(g.Length, g.Offset, g.Count);
        }
        var firstByteGroups = new FirstByteGroup[256];
        for (int i = 0; i < 256; ++i)
        {
            Fbs.FirstByteGroupFb g = d.FirstByteGroups(i)!.Value;
            firstByteGroups[i] = new FirstByteGroup(g.LgOffset, g.LgCount);
        }
        return new ShortStringPrefixMap(keys, values, lengthGroups, firstByteGroups, d.MaxKeyLength);
    }

    // Whether the table has the field at the given vtable offset (C++: the
    // vector accessor returns non-null).
    private static bool HasField(Fbs.ShortStringPrefixMapDataFb d, int vtableOffset) => vtableOffset switch
    {
        4 => d.Keys(0) != null,
        6 => d.Values(0) != null,
        8 => d.LengthGroups(0) != null,
        10 => d.FirstByteGroups(0) != null,
        _ => false,
    };

    private ReadOnlyMemory<byte> GetValue(int index)
    {
        int offset = index * ValueRecordSize;
        return _values.AsMemory(offset, _values[offset + 7]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong PackInput(ReadOnlySpan<byte> input)
    {
        Span<byte> buf = stackalloc byte[8];
        buf.Clear();
        input.CopyTo(buf);
        ulong raw = BinaryPrimitives.ReadUInt64LittleEndian(buf);
        raw |= (ulong)input.Length << 56;
        return BinaryPrimitives.ReverseEndianness(raw);
    }

    private int FindIndex(uint groupOffset, uint groupCount, ReadOnlySpan<byte> input)
    {
        ulong packedInput = PackInput(input);
        int begin = (int)groupOffset;
        int end = begin + (int)groupCount;

        // Linear search for small groups, binary search for large groups.
        if (groupCount <= 64)
        {
            for (int it = begin; it != end; ++it)
            {
                if (_keys[it] == packedInput)
                {
                    return it;
                }
            }
        }
        else
        {
            int it = LowerBound(begin, end, packedInput, ulong.MaxValue);
            if (it != end && _keys[it] == packedInput)
            {
                return it;
            }
        }

        return -1;
    }

    // std::lower_bound over keys[begin, end) comparing `key & mask` with `value`.
    private int LowerBound(int begin, int end, ulong value, ulong mask)
    {
        int count = end - begin;
        int first = begin;
        while (count > 0)
        {
            int step = count / 2;
            int it = first + step;
            if ((_keys[it] & mask) < value)
            {
                first = it + 1;
                count -= step + 1;
            }
            else
            {
                count = step;
            }
        }
        return first;
    }

    // Finds the longest prefix of `input` that exists in the map.
    public Match LongestPrefixMatch(ReadOnlySpan<byte> input)
    {
        if (input.IsEmpty) return default;
        FirstByteGroup b0Group = _firstByteGroups[input[0]];
        int lgOffset = b0Group.LgOffset;
        for (int i = lgOffset, n = lgOffset + b0Group.LgCount; i < n; ++i)
        {
            LengthGroup group = _lengthGroups[i];
            int len = (int)group.Length;
            if (input.Length < len) continue;
            int index = FindIndex(group.Offset, group.Count, input[..len]);
            if (index != -1)
            {
                return new Match(GetValue(index), len);
            }
        }
        return default;
    }

    // Returns the maximum length of any key in the map.
    public int MaxKeyLength => (int)_maxKeyLength;

    // Returns true if `s` is a prefix (either proper prefix or exact match) of at
    // least one key in the map. Used to determine ambiguous cut points when
    // parsing romaji right-to-left.
    public bool IsKeyPrefix(ReadOnlySpan<byte> s)
    {
        if (s.IsEmpty || (uint)s.Length > _maxKeyLength) return false;
        byte b0 = s[0];
        FirstByteGroup b0Group = _firstByteGroups[b0];
        int lgCount = b0Group.LgCount;
        if (lgCount == 0) return false;
        int lgOffset = b0Group.LgOffset;

        // Pack `s` as if it were a key of length s.Length, for prefix comparison.
        // Keys within a length group are sorted by their packed uint64 value,
        // where the length byte is the least significant. For a key of length L
        // to start with s (length M <= L), we need its first M bytes to equal
        // s's bytes. We check this by masking off the irrelevant trailing bytes.
        int sLen = s.Length;

        for (int i = 0; i < lgCount; ++i)
        {
            LengthGroup group = _lengthGroups[lgOffset + i];
            int keyLen = (int)group.Length;
            if (keyLen < sLen)
            {
                // Length groups are sorted descending — once we reach keys
                // shorter than s, no longer key can follow.
                break;
            }

            // After byteswap, the packed uint64 layout is:
            //   bits [63:56] = b0 (first char)
            //   bits [55:48] = b1
            //   ...
            //   bits [7:0] = length
            // To compare only the first sLen characters, mask off the bottom
            // (8-sLen) bytes (which include the length and trailing zero bytes).
            ulong byteMask = ~0UL << (8 * (8 - sLen));

            // Pack only the prefix bytes; the length byte (LSB) will be zeroed by
            // mask.
            ulong packedPrefix = PackInput(s) & byteMask;

            // Lower bound: first key whose first sLen bytes >= s bytes.
            int begin = (int)group.Offset;
            int end = begin + (int)group.Count;
            int it = LowerBound(begin, end, packedPrefix, byteMask);
            if (it != end && (_keys[it] & byteMask) == packedPrefix)
            {
                return true;
            }
        }
        return false;
    }
}
