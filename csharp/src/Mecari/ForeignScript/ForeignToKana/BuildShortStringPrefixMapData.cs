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

// C# port of mecari/foreign_script/foreign_to_kana/build_short_string_prefix_map_data.cc.
//
// The C++ binary is run by Bazel genrules to produce
// `romaji_to_hiragana_data.bin` (--inverse) and `hiragana_to_romaji_data.bin`
// from `hiragana_to_romaji.tsv`. The C# port runs `Build` lazily at runtime on
// the embedded TSV (see RomajiToHiraganaData / HiraganaToRomajiData); the
// produced bytes are identical to the C++ FlatBufferBuilder output.
// `Run(Options)` is the library part of the command-line tool.

using System.Runtime.InteropServices;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana;

public static class BuildShortStringPrefixMapData
{
    public sealed class Options
    {
        // TSV with key-value mappings.
        public string Input { get; set; } = "mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.tsv";

        // Output binary file.
        public string Output { get; set; } = "/tmp/short_string_prefix_map_data.bin";

        // If true, invert the TSV columns (use column 2 as key, column 1 as
        // value).
        public bool Inverse { get; set; }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct KeyShortString
    {
        public byte Length;
        public unsafe fixed byte Data[7];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct ValueShortString
    {
        public unsafe fixed byte Data[7];
        public byte Length;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct LengthGroup
    {
        public uint Length;
        public uint Offset;
        public uint Count;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct FirstByteGroup
    {
        public ushort LgOffset;
        public ushort LgCount;
    }

    // Main entry point of the C++ binary (flags: --input, --output, --inverse).
    public static void Run(Options options)
    {
        Status.Check(options.Input.Length != 0, "--input is required");
        Status.Check(options.Output.Length != 0, "--output is required");
        byte[] contents = Filesystem.GetBinaryContents(options.Input);
        byte[] data = Build(contents, options.Inverse);
        Filesystem.SetContents(options.Output, data);
    }

    // Builds the ShortStringPrefixMapDataFb flatbuffer from the TSV contents.
    public static unsafe byte[] Build(ReadOnlySpan<byte> contents, bool inverse)
    {
        var pairs = new List<(byte[] Key, byte[] Value)>();
        foreach (Range lineRange in contents.Split((byte)'\n'))
        {
            ReadOnlySpan<byte> line = contents[lineRange];
            if (line.IsEmpty) continue;
            int tab = line.IndexOf((byte)'\t');
            if (tab < 0) continue;
            ReadOnlySpan<byte> part0 = line[..tab];
            ReadOnlySpan<byte> part1 = line[(tab + 1)..];
            if (part1.Contains((byte)'\t')) continue;
            if (inverse)
            {
                pairs.Add((part1.ToArray(), part0.ToArray()));
            }
            else
            {
                pairs.Add((part0.ToArray(), part1.ToArray()));
            }
        }

        // Sort primarily by 1st byte, secondarily by key length descending,
        // tertiarily lexicographically by key ascending.
        static int Compare((byte[] Key, byte[] Value) lhs, (byte[] Key, byte[] Value) rhs)
        {
            byte lB0 = lhs.Key.Length == 0 ? (byte)0 : lhs.Key[0];
            byte rB0 = rhs.Key.Length == 0 ? (byte)0 : rhs.Key[0];
            if (lB0 != rB0) return lB0.CompareTo(rB0);
            if (lhs.Key.Length != rhs.Key.Length)
            {
                return rhs.Key.Length.CompareTo(lhs.Key.Length);
            }
            return lhs.Key.AsSpan().SequenceCompareTo(rhs.Key);
        }
        // The comparator is a total order on distinct keys; a stable sort makes
        // the (unspecified in C++) order of duplicate keys well-defined.
        (byte[] Key, byte[] Value)[] sorted =
            [.. pairs.OrderBy(p => p, Comparer<(byte[] Key, byte[] Value)>.Create(Compare))];

        var keysList = new List<KeyShortString>(sorted.Length);
        var valuesList = new List<ValueShortString>(sorted.Length);
        var lengthGroupsList = new List<LengthGroup>();
        var firstByteGroupsList = new FirstByteGroup[256];

        uint maxKeyLen = 0;
        if (sorted.Length != 0)
        {
            byte currentB0 = sorted[0].Key.Length == 0 ? (byte)0 : sorted[0].Key[0];
            uint currentLen = (uint)sorted[0].Key.Length;
            uint currentOffset = 0;
            uint currentCount = 0;
            ushort lgStartForB0 = 0;
            ushort lgCountForB0 = 0;

            for (uint i = 0; i < sorted.Length; ++i)
            {
                (byte[] key, byte[] value) = sorted[i];
                Status.RetCheck(key.Length <= 7, $"Key too long: {System.Text.Encoding.UTF8.GetString(key)}",
                                "pairs[i].first.size() <= k_buf.size()");
                var k = new KeyShortString { Length = (byte)key.Length };
                for (int j = 0; j < key.Length; ++j)
                {
                    k.Data[6 - j] = key[j];
                }
                keysList.Add(k);
                maxKeyLen = Math.Max(maxKeyLen, (uint)key.Length);

                Status.RetCheck(value.Length <= 7, $"Value too long: {System.Text.Encoding.UTF8.GetString(value)}",
                                "pairs[i].second.size() <= v_buf.size()");
                var v = new ValueShortString { Length = (byte)value.Length };
                for (int j = 0; j < value.Length; ++j)
                {
                    v.Data[j] = value[j];
                }
                valuesList.Add(v);

                byte b0 = key.Length == 0 ? (byte)0 : key[0];
                uint len = (uint)key.Length;

                if (i == 0)
                {
                    currentCount = 1;
                }
                else if (b0 == currentB0 && len == currentLen)
                {
                    currentCount++;
                }
                else
                {
                    lengthGroupsList.Add(new LengthGroup { Length = currentLen, Offset = currentOffset, Count = currentCount });
                    lgCountForB0++;

                    if (b0 != currentB0)
                    {
                        firstByteGroupsList[currentB0] = new FirstByteGroup { LgOffset = lgStartForB0, LgCount = lgCountForB0 };
                        currentB0 = b0;
                        lgStartForB0 = (ushort)lengthGroupsList.Count;
                        lgCountForB0 = 0;
                    }

                    currentLen = len;
                    currentOffset = i;
                    currentCount = 1;
                }
            }
            lengthGroupsList.Add(new LengthGroup { Length = currentLen, Offset = currentOffset, Count = currentCount });
            lgCountForB0++;
            firstByteGroupsList[currentB0] = new FirstByteGroup { LgOffset = lgStartForB0, LgCount = lgCountForB0 };
        }

        var fbb = new FlatBufferBuilder(1024);
        Fbs.ShortStringPrefixMapDataFb.StartKeysVector(fbb, keysList.Count);
        VectorOffset keysFb = EndStructVector(fbb, CollectionsMarshal.AsSpan(keysList));
        Fbs.ShortStringPrefixMapDataFb.StartValuesVector(fbb, valuesList.Count);
        VectorOffset valuesFb = EndStructVector(fbb, CollectionsMarshal.AsSpan(valuesList));
        Fbs.ShortStringPrefixMapDataFb.StartLengthGroupsVector(fbb, lengthGroupsList.Count);
        VectorOffset lengthGroupsFb = EndStructVector(fbb, CollectionsMarshal.AsSpan(lengthGroupsList));
        Fbs.ShortStringPrefixMapDataFb.StartFirstByteGroupsVector(fbb, firstByteGroupsList.Length);
        VectorOffset firstByteGroupsFb = EndStructVector(fbb, firstByteGroupsList.AsSpan());

        fbb.Finish(Fbs.ShortStringPrefixMapDataFb.CreateShortStringPrefixMapDataFb(
            fbb, keysFb, valuesFb, lengthGroupsFb, firstByteGroupsFb, maxKeyLen).Value);
        return fbb.SizedByteArray();
    }

    // C++ FlatBufferBuilder::CreateVectorOfStructs: pushes the raw struct bytes
    // (little-endian, as laid out in memory) after StartVector.
    private static unsafe VectorOffset EndStructVector<T>(FlatBufferBuilder fbb, ReadOnlySpan<T> items)
        where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(items);
        if (bytes.Length > 0)
        {
            fixed (byte* p = bytes)
            {
                fbb.Add<byte>((IntPtr)p, bytes.Length);
            }
        }
        return fbb.EndVector();
    }
}
