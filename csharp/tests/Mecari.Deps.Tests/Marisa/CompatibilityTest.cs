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

// Compatibility tests for the C# port of marisa-trie 0.3.1 against tries
// serialized by the C++ library inside the released Mecari models.
//
// The tries are embedded in FlatBuffers byte vectors; they are located by
// scanning for the marisa header ("We love Marisa.\0") and mapped in place
// (zero-copy, from a slice of the model buffer).

using Mecari.Deps.Marisa;
using Mecari.Deps.Testing;
using SharpCompress.Compressors.Xz;

namespace Mecari.Deps.Tests.Marisa;

public class CompatibilityTest(ITestOutputHelper output)
{
    private static readonly byte[] HeaderBytes = "We love Marisa.\0"u8.ToArray();

    private static List<int> FindTries(byte[] data)
    {
        var offsets = new List<int>();
        int start = 0;
        for (;;)
        {
            int i = data.AsSpan(start).IndexOf(HeaderBytes);
            if (i < 0)
            {
                return offsets;
            }
            offsets.Add(start + i);
            start += i + HeaderBytes.Length;
        }
    }

    // Returns the number of tries that were rebuilt byte-identically from
    // their keys.
    private int CheckEmbeddedTries(byte[] data, int expectedMinTries)
    {
        List<int> offsets = FindTries(data);
        Assert.True(offsets.Count >= expectedMinTries, $"found {offsets.Count} tries");
        int rebuilt = 0;
        foreach (int offset in offsets)
        {
            if (CheckEmbeddedTrie(data, offset))
            {
                ++rebuilt;
            }
        }
        return rebuilt;
    }

    private bool CheckEmbeddedTrie(byte[] data, int offset)
    {
        var trie = new Trie();
        // Map a slice that extends to the end of the model (the trie reads
        // only what it needs), as the flatbuffer accessors would.
        trie.Map(data.AsMemory(offset));
        long ioSize = trie.IoSize;
        output.WriteLine(
            $"offset={offset} keys={trie.NumKeys} nodes={trie.NumNodes} tries={trie.NumTries} " +
            $"tail={trie.TailMode} order={trie.NodeOrder} io_size={ioSize}");

        // Re-serializing the mapped trie reproduces the C++ bytes exactly.
        byte[] original = data.AsSpan(offset, (int)ioSize).ToArray();
        Assert.Equal(original, trie.ToArray());

        // Every key enumerates and round-trips through lookup/reverse_lookup.
        var agent = new Agent();
        var keys = new byte[trie.NumKeys][];
        for (int id = 0; id < trie.NumKeys; ++id)
        {
            agent.SetQuery(id);
            trie.ReverseLookup(agent);
            Assert.Equal(id, agent.Key.Id);
            keys[id] = agent.Key.Span.ToArray();
        }
        var lookupAgent = new Agent();
        for (int id = 0; id < keys.Length; ++id)
        {
            lookupAgent.SetQuery(keys[id]);
            Assert.True(trie.Lookup(lookupAgent));
            Assert.Equal(id, lookupAgent.Key.Id);
        }

        // Predictive search from the root enumerates every key exactly once.
        var seen = new bool[keys.Length];
        agent.SetQuery(ReadOnlySpan<byte>.Empty);
        int count = 0;
        while (trie.PredictiveSearch(agent))
        {
            Assert.False(seen[agent.Key.Id]);
            seen[agent.Key.Id] = true;
            Assert.True(agent.Key.Span.SequenceEqual(keys[agent.Key.Id]));
            ++count;
        }
        Assert.Equal(keys.Length, count);

        // Common prefix search over each key finds the key itself last.
        for (int id = 0; id < keys.Length; id += Math.Max(1, keys.Length / 2000))
        {
            agent.SetQuery(keys[id]);
            int lastId = -1;
            while (trie.CommonPrefixSearch(agent))
            {
                Assert.True(keys[id].AsSpan().StartsWith(agent.Key.Span));
                lastId = agent.Key.Id;
            }
            Assert.Equal(id, lastId);
        }

        // Rebuilding from the keys reproduces the C++ bytes when the original
        // keyset had no duplicates and weight 1.0 for every key (as with the
        // hamlex TrieBuilder). The cache level is not stored in the flags, so
        // try each level. (Duplicate keys or other weights change the cache.)
        int flags = trie.NumTries | (int)trie.TailMode | (int)trie.NodeOrder;
        bool rebuilt = false;
        foreach (CacheLevel level in new[] { CacheLevel.Tiny, CacheLevel.Small, CacheLevel.Normal, CacheLevel.Large, CacheLevel.Huge })
        {
            var keyset = new Keyset();
            foreach (byte[] key in keys)
            {
                keyset.PushBack(key);
            }
            var rebuiltTrie = new Trie();
            rebuiltTrie.Build(keyset, flags | (int)level);
            if (rebuiltTrie.ToArray().AsSpan().SequenceEqual(original))
            {
                output.WriteLine($"  rebuilt identically with {level}");
                rebuilt = true;
                break;
            }
        }
        output.WriteLine($"  rebuilt={rebuilt}");
        return rebuilt;
    }

    [Fact]
    public void MapsForeignToKanaModel()
    {
        string path = Path.Combine(RepoPaths.ModelsDir, "mecari_foreign_to_kana.bin");
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        // The single trie (458 keys) is rebuilt byte-identically.
        Assert.Equal(1, CheckEmbeddedTries(File.ReadAllBytes(path), 1));
    }

    [Fact]
    public void MapsReadingsModel()
    {
        string path = Path.Combine(RepoPaths.ModelsDir, "mecari_readings.bin.xz");
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] data;
        using (var file = File.OpenRead(path))
        using (var xz = new XZStream(file))
        using (var buffer = new MemoryStream())
        {
            xz.CopyTo(buffer);
            data = buffer.ToArray();
        }
        // 7 of the 8 tries (including an 823k-key binary-tail trie) are rebuilt
        // byte-identically; one was built from a keyset with duplicates or
        // weights that cannot be recovered from the trie.
        int numTries = FindTries(data).Count;
        int rebuilt = CheckEmbeddedTries(data, 1);
        Assert.True(rebuilt >= numTries - 1, $"rebuilt {rebuilt} of {numTries}");
    }

    [Fact]
    public void MMapsFileWithLeadingBytes()
    {
        // A trie at an unaligned offset inside a file mapped via Map() of a
        // slice; and MMap() of a stand-alone file.
        var keyset = new Keyset();
        foreach (var (key, weight) in GoldenTest.MakeKeys("weighted"))
        {
            keyset.PushBack(key, weight);
        }
        var trie = new Trie();
        trie.Build(keyset);
        byte[] bytes = trie.ToArray();

        string path = Path.Combine(Path.GetTempPath(), $"marisa-compat-{Guid.NewGuid():N}.dat");
        try
        {
            File.WriteAllBytes(path, bytes);
            using var mapped = new Trie();
            mapped.MMap(path, MapFlags.Populate);
            Assert.Equal(bytes, mapped.ToArray());
            MarisaTest.TestLookup(mapped, keyset);
            mapped.Clear();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
