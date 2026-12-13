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

// Round-trip tests for the C# port of marisa-trie 0.3.1: build -> save -> map
// (unaligned slice) -> all search APIs, checked against brute force.

using System.Text;
using Mecari.Deps.Marisa;

namespace Mecari.Deps.Tests.Marisa;

public class RoundTripTest
{
    private static List<byte[]> MakeKeys(int seed, int count)
    {
        var random = new Random(seed);
        string[] syllables =
        [
            "あ", "い", "う", "か", "き", "く", "さ", "し", "た", "ち", "な", "に", "は", "ま", "や", "ら",
            "ん", "ー", "ア", "イ", "カ", "キ", "日", "本", "語", "東", "京", "a", "b", "c", "1", "2", "🍣",
        ];
        var set = new HashSet<string>(StringComparer.Ordinal);
        while (set.Count < count)
        {
            var sb = new StringBuilder();
            int length = 1 + random.Next(8);
            for (int i = 0; i < length; ++i)
            {
                sb.Append(syllables[random.Next(syllables.Length)]);
            }
            set.Add(sb.ToString());
        }
        return set.Select(Encoding.UTF8.GetBytes).ToList();
    }

    public static TheoryData<int> Configs() => new()
    {
        0,
        1 | (int)TailMode.Text | (int)NodeOrder.Label | (int)CacheLevel.Tiny,
        2 | (int)TailMode.Binary | (int)NodeOrder.Weight | (int)CacheLevel.Huge,
        3 | (int)TailMode.Text | (int)NodeOrder.Label | (int)CacheLevel.Tiny,
        4 | (int)TailMode.Binary | (int)NodeOrder.Label | (int)CacheLevel.Small,
        6 | (int)TailMode.Text | (int)NodeOrder.Weight | (int)CacheLevel.Large,
    };

    [Theory]
    [MemberData(nameof(Configs))]
    public void AllSearchApisMatchBruteForce(int flags)
    {
        List<byte[]> keys = MakeKeys(flags + 7, 5000);
        var keyset = new Keyset();
        var random = new Random(flags);
        foreach (byte[] key in keys)
        {
            keyset.PushBack(key, (float)random.Next(1, 100));
        }
        var built = new Trie();
        built.Build(keyset, flags);
        Assert.Equal(keys.Count, built.NumKeys);

        // Save into the middle of a larger buffer at an odd offset, then map.
        byte[] bytes = built.ToArray();
        Assert.Equal(built.IoSize, bytes.Length);
        var buffer = new byte[bytes.Length + 13];
        bytes.CopyTo(buffer, 7);
        var trie = new Trie();
        trie.Map(buffer.AsMemory(7, bytes.Length));
        Assert.Equal(bytes, trie.ToArray());
        Assert.Equal(built.NumNodes, trie.NumNodes);
        Assert.Equal(built.NumTries, trie.NumTries);
        Assert.Equal(built.TailMode, trie.TailMode);
        Assert.Equal(built.NodeOrder, trie.NodeOrder);
        Assert.Equal(built.TotalSize, trie.TotalSize);

        var idToKey = new Dictionary<int, byte[]>();
        for (int i = 0; i < keyset.Size; ++i)
        {
            idToKey[keyset[i].Id] = keys[i];
        }
        Assert.Equal(keys.Count, idToKey.Count);

        var agent = new Agent();
        for (int i = 0; i < keys.Count; ++i)
        {
            agent.SetQuery(keys[i]);
            Assert.True(trie.Lookup(agent));
            Assert.Equal(keyset[i].Id, agent.Key.Id);
            Assert.True(agent.Key.Span.SequenceEqual(keys[i]));

            agent.SetQuery(keyset[i].Id);
            trie.ReverseLookup(agent);
            Assert.True(agent.Key.Span.SequenceEqual(keys[i]));
        }

        // Missing keys.
        var keySet = new HashSet<string>(keys.Select(Convert.ToHexString));
        var missRandom = new Random(1);
        for (int n = 0; n < 2000; ++n)
        {
            byte[] baseKey = keys[missRandom.Next(keys.Count)];
            byte[] probe = baseKey.Concat(new[] { (byte)missRandom.Next(256) }).ToArray();
            agent.SetQuery(probe);
            Assert.Equal(keySet.Contains(Convert.ToHexString(probe)), trie.Lookup(agent));
        }

        // Common prefix search: all keys that are prefixes of the query, in
        // increasing length.
        for (int n = 0; n < 1000; ++n)
        {
            byte[] query = keys[missRandom.Next(keys.Count)].Concat(keys[missRandom.Next(keys.Count)]).ToArray();
            var expected = new List<int>();
            for (int length = 0; length <= query.Length; ++length)
            {
                if (keySet.Contains(Convert.ToHexString(query, 0, length)))
                {
                    expected.Add(length);
                }
            }
            agent.SetQuery(query);
            var actual = new List<int>();
            while (trie.CommonPrefixSearch(agent))
            {
                actual.Add(agent.Key.Length);
                Assert.True(query.AsSpan(0, agent.Key.Length).SequenceEqual(agent.Key.Span));
                Assert.True(idToKey[agent.Key.Id].AsSpan().SequenceEqual(agent.Key.Span));
            }
            Assert.Equal(expected, actual);
        }

        // Predictive search: all keys starting with the query.
        for (int n = 0; n < 300; ++n)
        {
            byte[] key = keys[missRandom.Next(keys.Count)];
            byte[] query = key.AsSpan(0, missRandom.Next(key.Length + 1)).ToArray();
            var expected = keys.Where(k => k.AsSpan().StartsWith(query)).Select(Convert.ToHexString).OrderBy(s => s).ToList();
            agent.SetQuery(query);
            var actual = new List<string>();
            while (trie.PredictiveSearch(agent))
            {
                Assert.True(idToKey[agent.Key.Id].AsSpan().SequenceEqual(agent.Key.Span));
                actual.Add(Convert.ToHexString(agent.Key.Span));
            }
            actual.Sort();
            Assert.Equal(expected, actual);
        }

        // Label order enumerates keys in byte order.
        if ((flags & ConfigMask.NodeOrder) == (int)NodeOrder.Label)
        {
            agent.SetQuery(ReadOnlySpan<byte>.Empty);
            byte[]? previous = null;
            int count = 0;
            while (trie.PredictiveSearch(agent))
            {
                ++count;
                if (previous is not null)
                {
                    Assert.True(previous.AsSpan().SequenceCompareTo(agent.Key.Span) < 0);
                }
                previous = agent.Key.Span.ToArray();
            }
            Assert.Equal(keys.Count, count);
        }
    }

    [Fact]
    public void BuildIsDeterministic()
    {
        List<byte[]> keys = MakeKeys(3, 3000);
        byte[]? first = null;
        for (int round = 0; round < 3; ++round)
        {
            var keyset = new Keyset();
            foreach (byte[] key in keys)
            {
                keyset.PushBack(key);
            }
            var trie = new Trie();
            trie.Build(keyset, (int)NodeOrder.Label | (int)CacheLevel.Tiny);
            byte[] bytes = trie.ToArray();
            if (first is null)
            {
                first = bytes;
            }
            else
            {
                Assert.Equal(first, bytes);
            }

            // Load -> Write reproduces the same bytes.
            var loaded = new Trie();
            loaded.Read(new MemoryStream(bytes));
            Assert.Equal(bytes, loaded.ToArray());
        }
    }

    [Fact]
    public void ConcurrentSearchesWithSeparateAgents()
    {
        List<byte[]> keys = MakeKeys(11, 20000);
        var keyset = new Keyset();
        foreach (byte[] key in keys)
        {
            keyset.PushBack(key);
        }
        var built = new Trie();
        built.Build(keyset);
        var trie = new Trie();
        trie.Map(built.ToArray());
        var ids = new int[keys.Count];
        for (int i = 0; i < keys.Count; ++i)
        {
            ids[i] = keyset[i].Id;
        }

        Parallel.For(0, 8, worker =>
        {
            var agent = new Agent();
            for (int i = worker; i < keys.Count; i += 8)
            {
                agent.SetQuery(keys[i]);
                Assert.True(trie.Lookup(agent));
                Assert.Equal(ids[i], agent.Key.Id);

                agent.SetQuery(ids[i]);
                trie.ReverseLookup(agent);
                Assert.True(agent.Key.Span.SequenceEqual(keys[i]));

                agent.SetQuery(keys[i]);
                int last = -1;
                while (trie.CommonPrefixSearch(agent))
                {
                    last = agent.Key.Id;
                }
                Assert.Equal(ids[i], last);
            }
        });
    }

    [Fact]
    public void HotPathsDoNotAllocate()
    {
        List<byte[]> keys = MakeKeys(5, 2000);
        var keyset = new Keyset();
        foreach (byte[] key in keys)
        {
            keyset.PushBack(key);
        }
        var built = new Trie();
        built.Build(keyset);
        var trie = new Trie();
        trie.Map(built.ToArray());

        var agent = new Agent();
        void RunAll()
        {
            foreach (byte[] key in keys)
            {
                agent.SetQuery(key.AsSpan());
                trie.Lookup(agent);
                agent.SetQuery(key.AsSpan());
                while (trie.CommonPrefixSearch(agent))
                {
                }
                agent.SetQuery(agent.Key.Id);
                trie.ReverseLookup(agent);
            }
        }

        RunAll();  // Warm up (grows the agent buffers, JIT).
        long before = GC.GetAllocatedBytesForCurrentThread();
        RunAll();
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0, after - before);
    }
}
