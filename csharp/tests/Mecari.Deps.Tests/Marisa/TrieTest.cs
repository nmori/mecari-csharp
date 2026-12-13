// Copyright (c) 2010-2025, Susumu Yata
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// - Redistributions of source code must retain the above copyright notice,
//   this list of conditions and the following disclaimer.
// - Redistributions in binary form must reproduce the above copyright notice,
//   this list of conditions and the following disclaimer in the documentation
//   and/or other materials provided with the distribution.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
// ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
// LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
// CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
// SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
// INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
// CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
// ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
//
// marisa-trie is dual licensed under BSD-2-Clause OR LGPL-2.1-or-later; this
// port is distributed under the BSD-2-Clause option.

// C# port of marisa-trie 0.3.1 tests/trie-test.cc.

using System.Text;
using Mecari.Deps.Marisa;
using Mecari.Deps.Marisa.Grimoire;
using GKey = Mecari.Deps.Marisa.Grimoire.Key;
using Range = Mecari.Deps.Marisa.Grimoire.Range;

namespace Mecari.Deps.Tests.Marisa;

public sealed class TrieTest : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"marisa-trie-test-{Guid.NewGuid():N}.dat");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private static byte[] U8(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void TestConfig()
    {
        var config = new Config();

        Assert.Equal(NumTries.Default, config.NumTries);
        Assert.Equal(TailMode.Default, config.TailMode);
        Assert.Equal(NodeOrder.Default, config.NodeOrder);
        Assert.Equal(CacheLevel.Default, config.CacheLevel);

        config.Parse(10 | (int)TailMode.Binary | (int)NodeOrder.Label | (int)CacheLevel.Tiny);

        Assert.Equal(10, config.NumTries);
        Assert.Equal(TailMode.Binary, config.TailMode);
        Assert.Equal(NodeOrder.Label, config.NodeOrder);
        Assert.Equal(CacheLevel.Tiny, config.CacheLevel);

        config.Parse(0);

        Assert.Equal(NumTries.Default, config.NumTries);
        Assert.Equal(TailMode.Default, config.TailMode);
        Assert.Equal(NodeOrder.Default, config.NodeOrder);
        Assert.Equal(CacheLevel.Default, config.CacheLevel);
    }

    [Fact]
    public void TestHeader()
    {
        var header = new Header();

        {
            using var writer = new Writer();
            writer.Open(_path);
            header.Write(writer);
        }

        {
            using var mapper = new Mapper();
            mapper.Open(_path);
            header.Map(mapper);
        }

        {
            using var reader = new Reader();
            reader.Open(_path);
            header.Read(reader);
        }

        Assert.Equal("We love Marisa.\0"u8.ToArray(), File.ReadAllBytes(_path));
    }

    [Fact]
    public void TestKey()
    {
        var key = default(GKey);

        Assert.Empty(key.Array);
        Assert.Equal(0, key.Length);
        Assert.Equal(0, key.Id);
        Assert.Equal(0, key.Terminal);

        byte[] str = U8("xyz");

        key.SetStr(str, 0, 3);
        key.SetWeight(10.0F);
        key.SetId(20);

        Assert.Same(str, key.Array);
        Assert.Equal(0, key.Ptr);
        Assert.Equal(3, key.Length);
        Assert.Equal((byte)'x', key[0]);
        Assert.Equal((byte)'y', key[1]);
        Assert.Equal((byte)'z', key[2]);
        Assert.Equal(10.0F, key.Weight);
        Assert.Equal(20, key.Id);

        key.SetTerminal(30);
        Assert.Equal(30, key.Terminal);

        key.Substr(1, 2);

        Assert.Equal(1, key.Ptr);
        Assert.Equal(2, key.Length);
        Assert.Equal((byte)'y', key[0]);
        Assert.Equal((byte)'z', key[1]);

        var key2 = default(GKey);
        key2.SetStr(U8("abc"), 0, 3);

#pragma warning disable CS1718 // Comparison made to same variable (as in the C++ test).
        Assert.True(key == key);
#pragma warning restore CS1718
        Assert.True(key != key2);
        Assert.True(key > key2);
        Assert.True(key2 < key);

        var rKey = default(ReverseKey);

        Assert.Equal(0, rKey.Length);
        Assert.Equal(0, rKey.Id);
        Assert.Equal(0, rKey.Terminal);

        rKey.SetStr(str, 0, 3);
        rKey.SetWeight(100.0F);
        rKey.SetId(200);

        Assert.Equal(0, rKey.Ptr);
        Assert.Equal(3, rKey.Length);
        Assert.Equal((byte)'z', rKey[0]);
        Assert.Equal((byte)'y', rKey[1]);
        Assert.Equal((byte)'x', rKey[2]);
        Assert.Equal(100.0F, rKey.Weight);
        Assert.Equal(200, rKey.Id);

        rKey.SetTerminal(300);
        Assert.Equal(300, rKey.Terminal);

        rKey.Substr(1, 2);

        Assert.Equal(0, rKey.Ptr);
        Assert.Equal(2, rKey.Length);
        Assert.Equal((byte)'y', rKey[0]);
        Assert.Equal((byte)'x', rKey[1]);

        var rKey2 = default(ReverseKey);
        rKey2.SetStr(U8("abc"), 0, 3);

#pragma warning disable CS1718 // Comparison made to same variable (as in the C++ test).
        Assert.True(rKey == rKey);
#pragma warning restore CS1718
        Assert.True(rKey != rKey2);
        Assert.True(rKey > rKey2);
        Assert.True(rKey2 < rKey);
    }

    [Fact]
    public void TestRange()
    {
        var range = default(Range);

        Assert.Equal(0, range.Begin);
        Assert.Equal(0, range.End);
        Assert.Equal(0, range.KeyPos);

        range.SetBegin(1);
        range.SetEnd(2);
        range.SetKeyPos(3);

        Assert.Equal(1, range.Begin);
        Assert.Equal(2, range.End);
        Assert.Equal(3, range.KeyPos);

        range = Range.Make(10, 20, 30);

        Assert.Equal(10, range.Begin);
        Assert.Equal(20, range.End);
        Assert.Equal(30, range.KeyPos);

        var wRange = default(WeightedRange);

        Assert.Equal(0, wRange.Begin);
        Assert.Equal(0, wRange.End);
        Assert.Equal(0, wRange.KeyPos);
        Assert.Equal(0.0F, wRange.Weight);

        wRange.SetBegin(10);
        wRange.SetEnd(20);
        wRange.SetKeyPos(30);
        wRange.SetWeight(40.0F);

        Assert.Equal(10, wRange.Begin);
        Assert.Equal(20, wRange.End);
        Assert.Equal(30, wRange.KeyPos);
        Assert.Equal(40.0F, wRange.Weight);

        WeightedRange wRange2 = WeightedRange.Make(100, 200, 300, 400.0F);

        Assert.Equal(100, wRange2.Begin);
        Assert.Equal(200, wRange2.End);
        Assert.Equal(300, wRange2.KeyPos);
        Assert.Equal(400.0F, wRange2.Weight);

        Assert.True(wRange < wRange2);
        Assert.True(wRange2 > wRange);
    }

    [Fact]
    public void TestEntry()
    {
        var entry = default(Entry);

        Assert.Equal(0, entry.Length);
        Assert.Equal(0, entry.Id);

        byte[] str = U8("XYZ");

        entry.SetStr(str, 0, 3);
        entry.SetId(123);

        Assert.Equal(0, entry.Ptr);
        Assert.Equal(3, entry.Length);
        Assert.Equal((byte)'Z', entry[0]);
        Assert.Equal((byte)'Y', entry[1]);
        Assert.Equal((byte)'X', entry[2]);
        Assert.Equal(123, entry.Id);
    }

    private static Entry MakeEntry(byte[] str)
    {
        var entry = default(Entry);
        entry.SetStr(str, 0, str.Length);
        return entry;
    }

    // strlen(&tail[offset]).
    private static int TailStrlen(Tail tail, int offset)
    {
        int length = 0;
        while (tail[offset + length] != 0)
        {
            ++length;
        }
        return length;
    }

    private static void CheckTextTail(Tail tail, Vector<uint> offsets, Entry[] entries)
    {
        Assert.Equal(entries.Length, offsets.Size);
        for (int i = 0; i < entries.Length; ++i)
        {
            int offset = (int)offsets[i];
            Assert.Equal(entries[i].Length, TailStrlen(tail, offset));
            for (int j = 0; j < entries[i].Length; ++j)
            {
                Assert.Equal(entries[i].Array[entries[i].Ptr + j], tail[offset + j]);
            }
        }
    }

    private static Vector<Entry> SixEntries()
    {
        var entries = new Vector<Entry>();
        entries.PushBack(MakeEntry(U8("abc")));
        entries.PushBack(MakeEntry(U8("bc")));
        entries.PushBack(MakeEntry(U8("abc")));
        entries.PushBack(MakeEntry(U8("c")));
        entries.PushBack(MakeEntry(U8("ABC")));
        entries.PushBack(MakeEntry(U8("AB")));
        return entries;
    }

    [Fact]
    public void TestTextTail()
    {
        var tail = new Tail();
        var entries = new Vector<Entry>();
        var offsets = new Vector<uint>();
        tail.Build(entries, offsets, TailMode.Text);

        Assert.Equal(TailMode.Text, tail.Mode);
        Assert.Equal(0, tail.Size);
        Assert.True(tail.Empty);
        Assert.Equal(tail.Size, tail.TotalSize);
        Assert.Equal(sizeof(ulong) * 6, tail.IoSize);

        Assert.True(offsets.Empty);

        entries.PushBack(MakeEntry(U8("X")));

        tail.Build(entries, offsets, TailMode.Text);

        Assert.Equal(TailMode.Text, tail.Mode);
        Assert.Equal(2, tail.Size);
        Assert.False(tail.Empty);
        Assert.Equal(tail.Size, tail.TotalSize);
        Assert.Equal(sizeof(ulong) * 7, tail.IoSize);

        Assert.Equal(entries.Size, offsets.Size);
        Assert.Equal(0U, offsets[0]);
        Assert.Equal((byte)'X', tail[(int)offsets[0]]);
        Assert.Equal((byte)'\0', tail[(int)offsets[0] + 1]);

        entries = SixEntries();

        tail.Build(entries, offsets, TailMode.Text);
        Entry[] sorted = entries.AsSpan().ToArray();
        Array.Sort(sorted, Entry.CompareById);

        Assert.Equal(11, tail.Size);
        CheckTextTail(tail, offsets, sorted);

        {
            using var writer = new Writer();
            writer.Open(_path);
            tail.Write(writer);
        }

        tail.Clear();

        Assert.Equal(0, tail.Size);
        Assert.Equal(tail.Size, tail.TotalSize);

        {
            using var mapper = new Mapper();
            mapper.Open(_path);
            tail.Map(mapper);

            Assert.Equal(TailMode.Text, tail.Mode);
            Assert.Equal(11, tail.Size);
            CheckTextTail(tail, offsets, sorted);
            tail.Clear();
        }

        {
            using var reader = new Reader();
            reader.Open(_path);
            tail.Read(reader);
        }

        Assert.Equal(11, tail.Size);
        CheckTextTail(tail, offsets, sorted);

        {
            var stream = new MemoryStream();
            using var writer = new Writer();
            writer.Open(stream);
            tail.Write(writer);
            tail.Clear();
            stream.Position = 0;
            using var reader = new Reader();
            reader.Open(stream);
            tail.Read(reader);
        }

        Assert.Equal(11, tail.Size);
        CheckTextTail(tail, offsets, sorted);
    }

    [Fact]
    public void TestBinaryTail()
    {
        var tail = new Tail();
        var entries = new Vector<Entry>();
        var offsets = new Vector<uint>();
        tail.Build(entries, offsets, TailMode.Binary);

        Assert.Equal(TailMode.Text, tail.Mode);
        Assert.Equal(0, tail.Size);
        Assert.True(tail.Empty);
        Assert.Equal(tail.Size, tail.TotalSize);
        Assert.Equal(sizeof(ulong) * 6, tail.IoSize);

        Assert.True(offsets.Empty);

        entries.PushBack(MakeEntry(U8("X")));

        tail.Build(entries, offsets, TailMode.Binary);

        Assert.Equal(TailMode.Binary, tail.Mode);
        Assert.Equal(1, tail.Size);
        Assert.False(tail.Empty);
        Assert.Equal(tail.Size + sizeof(ulong), tail.TotalSize);
        Assert.Equal(sizeof(ulong) * 8, tail.IoSize);

        Assert.Equal(entries.Size, offsets.Size);
        Assert.Equal(0U, offsets[0]);

        byte[] binaryEntry = [(byte)'N', (byte)'P', 0, (byte)'T', (byte)'r', (byte)'i', (byte)'e'];
        entries.At(0).SetStr(binaryEntry, 0, binaryEntry.Length);

        tail.Build(entries, offsets, TailMode.Text);

        Assert.Equal(TailMode.Binary, tail.Mode);
        Assert.Equal(entries[0].Length, tail.Size);

        Assert.Equal(entries.Size, offsets.Size);
        Assert.Equal(0U, offsets[0]);

        entries = SixEntries();

        tail.Build(entries, offsets, TailMode.Binary);
        Entry[] sorted = entries.AsSpan().ToArray();
        Array.Sort(sorted, Entry.CompareById);

        Assert.Equal(TailMode.Binary, tail.Mode);
        Assert.Equal(8, tail.Size);
        Assert.Equal(sorted.Length, offsets.Size);
        for (int i = 0; i < sorted.Length; ++i)
        {
            int offset = (int)offsets[i];
            for (int j = 0; j < sorted[i].Length; ++j)
            {
                Assert.Equal(sorted[i].Array[sorted[i].Ptr + j], tail[offset + j]);
            }
        }
    }

    [Fact]
    public void TestHistory()
    {
        var history = new History();

        Assert.Equal(0, history.NodeId);
        Assert.Equal(0, history.LoudsPos);
        Assert.Equal(0, history.KeyPos);
        Assert.Equal(MarisaConstants.InvalidLinkId, history.LinkId);
        Assert.Equal(MarisaConstants.InvalidKeyId, history.KeyId);

        history.SetNodeId(100);
        history.SetLoudsPos(200);
        history.SetKeyPos(300);
        history.SetLinkId(400);
        history.SetKeyId(500);

        Assert.Equal(100, history.NodeId);
        Assert.Equal(200, history.LoudsPos);
        Assert.Equal(300, history.KeyPos);
        Assert.Equal(400U, history.LinkId);
        Assert.Equal(500U, history.KeyId);
    }

    [Fact]
    public void TestState()
    {
        var state = new State();

        Assert.Equal(0, state.KeyBufSize);
        Assert.Equal(0, state.HistorySize);
        Assert.Equal(0, state.NodeId);
        Assert.Equal(0, state.QueryPos);
        Assert.Equal(0, state.HistoryPos);
        Assert.Equal(StatusCode.ReadyToAll, state.StatusCode);

        state.SetNodeId(10);
        state.SetQueryPos(100);
        state.SetHistoryPos(1000);
        state.SetStatusCode(StatusCode.EndOfPredictiveSearch);

        Assert.Equal(10, state.NodeId);
        Assert.Equal(100, state.QueryPos);
        Assert.Equal(1000, state.HistoryPos);
        Assert.Equal(StatusCode.EndOfPredictiveSearch, state.StatusCode);

        state.LookupInit();
        Assert.Equal(StatusCode.ReadyToAll, state.StatusCode);

        state.ReverseLookupInit();
        Assert.Equal(StatusCode.ReadyToAll, state.StatusCode);

        state.CommonPrefixSearchInit();
        Assert.Equal(StatusCode.ReadyToCommonPrefixSearch, state.StatusCode);

        state.PredictiveSearchInit();
        Assert.Equal(StatusCode.ReadyToPredictiveSearch, state.StatusCode);
    }

    [Fact]
    public void TestSortMatchesByteOrder()
    {
        // The multikey quicksort orders keys like std::string and counts
        // distinct keys (except that a single key range counts as 0, as in C++).
        var random = new Random(99);
        var keys = new Vector<GKey>();
        var raw = new List<byte[]>();
        for (int i = 0; i < 3000; ++i)
        {
            var bytes = new byte[random.Next(6)];
            for (int j = 0; j < bytes.Length; ++j)
            {
                bytes[j] = (byte)(random.Next(3) * 100);
            }
            raw.Add(bytes);
            var key = default(GKey);
            key.SetStr(bytes, 0, bytes.Length);
            keys.PushBack(key);
        }
        int count = Sort.Run(keys.AsSpan());
        var expected = raw.Select(b => b).ToList();
        expected.Sort((a, b) => a.AsSpan().SequenceCompareTo(b));
        for (int i = 0; i < expected.Count; ++i)
        {
            Assert.True(keys[i].Array.AsSpan(keys[i].Ptr, keys[i].Length).SequenceEqual(expected[i]));
        }
        Assert.Equal(raw.Select(Convert.ToHexString).Distinct().Count(), count);
    }
}
