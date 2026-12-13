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

// C# port of marisa-trie 0.3.1 tests/marisa-test.cc.

using System.Text;
using Mecari.Deps.Marisa;

namespace Mecari.Deps.Tests.Marisa;

public sealed class MarisaTest : IDisposable
{
    private readonly Random _random = new(2468);
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"marisa-test-{Guid.NewGuid():N}.dat");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private static string Str(Key key) => Encoding.UTF8.GetString(key.Span);

    [Fact]
    public void TestEmptyTrie()
    {
        var trie = new Trie();

        Assert.Throws<InvalidOperationException>(() => trie.Save(_path));
        Assert.Throws<InvalidOperationException>(() => trie.Write(new MemoryStream()));
        Assert.Throws<InvalidOperationException>(() => trie.ToArray());

        var agent = new Agent();

        Assert.Throws<InvalidOperationException>(() => trie.Lookup(agent));
        Assert.Throws<InvalidOperationException>(() => trie.ReverseLookup(agent));
        Assert.Throws<InvalidOperationException>(() => trie.CommonPrefixSearch(agent));
        Assert.Throws<InvalidOperationException>(() => trie.PredictiveSearch(agent));

        Assert.Throws<InvalidOperationException>(() => trie.NumTries);
        Assert.Throws<InvalidOperationException>(() => trie.NumKeys);
        Assert.Throws<InvalidOperationException>(() => trie.NumNodes);

        Assert.Throws<InvalidOperationException>(() => trie.TailMode);
        Assert.Throws<InvalidOperationException>(() => trie.NodeOrder);

        Assert.Throws<InvalidOperationException>(() => trie.Empty);
        Assert.Throws<InvalidOperationException>(() => trie.Size);
        Assert.Throws<InvalidOperationException>(() => trie.TotalSize);
        Assert.Throws<InvalidOperationException>(() => trie.IoSize);

        var keyset = new Keyset();
        trie.Build(keyset);

        Assert.False(trie.Lookup(agent));
        Assert.Throws<ArgumentOutOfRangeException>(() => trie.ReverseLookup(agent));
        Assert.False(trie.CommonPrefixSearch(agent));
        Assert.False(trie.PredictiveSearch(agent));

        Assert.Equal(1, trie.NumTries);
        Assert.Equal(0, trie.NumKeys);
        Assert.Equal(1, trie.NumNodes);

        Assert.Equal(TailMode.Default, trie.TailMode);
        Assert.Equal(NodeOrder.Default, trie.NodeOrder);

        Assert.True(trie.Empty);
        Assert.Equal(0, trie.Size);
        Assert.NotEqual(0, trie.TotalSize);
        Assert.NotEqual(0, trie.IoSize);

        keyset.PushBack("");
        trie.Build(keyset);

        Assert.True(trie.Lookup(agent));
        trie.ReverseLookup(agent);
        Assert.True(trie.CommonPrefixSearch(agent));
        Assert.False(trie.CommonPrefixSearch(agent));
        Assert.True(trie.PredictiveSearch(agent));
        Assert.False(trie.PredictiveSearch(agent));

        Assert.Equal(1, trie.NumKeys);
        Assert.Equal(1, trie.NumNodes);

        Assert.False(trie.Empty);
        Assert.Equal(1, trie.Size);
        Assert.NotEqual(0, trie.TotalSize);
        Assert.NotEqual(0, trie.IoSize);
    }

    [Fact]
    public void TestTinyTrie()
    {
        var keyset = new Keyset();
        keyset.PushBack("bach");
        keyset.PushBack("bet");
        keyset.PushBack("chat");
        keyset.PushBack("check");
        keyset.PushBack("check");

        var trie = new Trie();
        trie.Build(keyset, 1);

        Assert.Equal(1, trie.NumTries);
        Assert.Equal(4, trie.NumKeys);
        Assert.Equal(7, trie.NumNodes);

        Assert.Equal(TailMode.Default, trie.TailMode);
        Assert.Equal(NodeOrder.Default, trie.NodeOrder);

        Assert.Equal(2, keyset[0].Id);
        Assert.Equal(3, keyset[1].Id);
        Assert.Equal(1, keyset[2].Id);
        Assert.Equal(0, keyset[3].Id);
        Assert.Equal(0, keyset[4].Id);

        var agent = new Agent();
        for (int i = 0; i < keyset.Size; ++i)
        {
            agent.SetQuery(keyset[i].Span);
            Assert.True(trie.Lookup(agent));
            Assert.Equal(keyset[i].Id, agent.Key.Id);

            agent.SetQuery(keyset[i].Id);
            trie.ReverseLookup(agent);
            Assert.Equal(keyset[i].Length, agent.Key.Length);
            Assert.True(agent.Key.Span.SequenceEqual(keyset[i].Span));
        }

        agent.SetQuery("be");
        Assert.False(trie.CommonPrefixSearch(agent));
        agent.SetQuery("beX");
        Assert.False(trie.CommonPrefixSearch(agent));
        agent.SetQuery("bet");
        Assert.True(trie.CommonPrefixSearch(agent));
        Assert.False(trie.CommonPrefixSearch(agent));
        agent.SetQuery("betX");
        Assert.True(trie.CommonPrefixSearch(agent));
        Assert.False(trie.CommonPrefixSearch(agent));

        agent.SetQuery("chatX");
        Assert.False(trie.PredictiveSearch(agent));
        agent.SetQuery("chat");
        Assert.True(trie.PredictiveSearch(agent));
        Assert.Equal(4, agent.Key.Length);
        Assert.False(trie.PredictiveSearch(agent));

        agent.SetQuery("cha");
        Assert.True(trie.PredictiveSearch(agent));
        Assert.Equal(4, agent.Key.Length);
        Assert.False(trie.PredictiveSearch(agent));

        agent.SetQuery("c");
        Assert.True(trie.PredictiveSearch(agent));
        Assert.Equal(5, agent.Key.Length);
        Assert.Equal("check", Str(agent.Key));
        Assert.True(trie.PredictiveSearch(agent));
        Assert.Equal(4, agent.Key.Length);
        Assert.Equal("chat", Str(agent.Key));
        Assert.False(trie.PredictiveSearch(agent));

        agent.SetQuery("ch");
        Assert.True(trie.PredictiveSearch(agent));
        Assert.Equal(5, agent.Key.Length);
        Assert.Equal("check", Str(agent.Key));
        Assert.True(trie.PredictiveSearch(agent));
        Assert.Equal(4, agent.Key.Length);
        Assert.Equal("chat", Str(agent.Key));
        Assert.False(trie.PredictiveSearch(agent));

        trie.Build(keyset, 1 | (int)NodeOrder.Label);

        Assert.Equal(1, trie.NumTries);
        Assert.Equal(4, trie.NumKeys);
        Assert.Equal(7, trie.NumNodes);

        Assert.Equal(TailMode.Default, trie.TailMode);
        Assert.Equal(NodeOrder.Label, trie.NodeOrder);

        Assert.Equal(0, keyset[0].Id);
        Assert.Equal(1, keyset[1].Id);
        Assert.Equal(2, keyset[2].Id);
        Assert.Equal(3, keyset[3].Id);
        Assert.Equal(3, keyset[4].Id);

        for (int i = 0; i < keyset.Size; ++i)
        {
            agent.SetQuery(keyset[i].Span);
            Assert.True(trie.Lookup(agent));
            Assert.Equal(keyset[i].Id, agent.Key.Id);

            agent.SetQuery(keyset[i].Id);
            trie.ReverseLookup(agent);
            Assert.Equal(keyset[i].Length, agent.Key.Length);
            Assert.True(agent.Key.Span.SequenceEqual(keyset[i].Span));
        }

        agent.SetQuery("");
        for (int i = 0; i < trie.Size; ++i)
        {
            Assert.True(trie.PredictiveSearch(agent));
            Assert.Equal(i, agent.Key.Id);
        }
        Assert.False(trie.PredictiveSearch(agent));
    }

    private void MakeKeyset(int numKeys, TailMode tailMode, Keyset keyset)
    {
        var keyBuf = new byte[16];
        for (int i = 0; i < numKeys; ++i)
        {
            int length = _random.Next() % keyBuf.Length;
            for (int j = 0; j < length; ++j)
            {
                keyBuf[j] = (byte)(_random.Next() % 10);
                if (tailMode == TailMode.Text)
                {
                    keyBuf[j] = (byte)(keyBuf[j] + '0');
                }
            }
            keyset.PushBack(keyBuf.AsSpan(0, length));
        }
    }

    internal static void TestLookup(Trie trie, Keyset keyset)
    {
        var agent = new Agent();
        for (int i = 0; i < keyset.Size; ++i)
        {
            agent.SetQuery(keyset[i].Span);
            Assert.True(trie.Lookup(agent));
            Assert.Equal(keyset[i].Id, agent.Key.Id);

            agent.SetQuery(keyset[i].Id);
            trie.ReverseLookup(agent);
            Assert.Equal(keyset[i].Length, agent.Key.Length);
            Assert.True(agent.Key.Span.SequenceEqual(keyset[i].Span));
        }
    }

    internal static void TestCommonPrefixSearch(Trie trie, Keyset keyset)
    {
        var agent = new Agent();
        for (int i = 0; i < keyset.Size; ++i)
        {
            agent.SetQuery(keyset[i].Span);
            Assert.True(trie.CommonPrefixSearch(agent));
            Assert.True(agent.Key.Id <= keyset[i].Id);
            while (trie.CommonPrefixSearch(agent))
            {
                Assert.True(agent.Key.Id <= keyset[i].Id);
            }
            Assert.Equal(keyset[i].Id, agent.Key.Id);
        }
    }

    internal static void TestCommonPrefixSearchAgentCopy(Trie trie, Keyset keyset)
    {
        if (keyset.Empty)
        {
            return;
        }
        var agent = new Agent();
        agent.SetQuery(keyset[0].Span);
        Assert.True(trie.CommonPrefixSearch(agent));
        byte[] originalAgentKey = agent.Key.Span.ToArray();
        var agentCopy = new Agent(agent);
        trie.CommonPrefixSearch(agent);
        Assert.Equal(originalAgentKey, agentCopy.Key.Span.ToArray());
    }

    internal static void TestPredictiveSearch(Trie trie, Keyset keyset)
    {
        var agent = new Agent();
        for (int i = 0; i < keyset.Size; ++i)
        {
            agent.SetQuery(keyset[i].Span);
            Assert.True(trie.PredictiveSearch(agent));
            Assert.Equal(keyset[i].Id, agent.Key.Id);
            while (trie.PredictiveSearch(agent))
            {
                Assert.True(agent.Key.Id > keyset[i].Id);
            }
        }
    }

    internal static void TestPredictiveSearchAgentCopy(Trie trie, Keyset keyset)
    {
        var agent = new Agent();
        for (int i = 0; i < keyset.Size; ++i)
        {
            agent.SetQuery(keyset[i].Span);
            Assert.True(trie.PredictiveSearch(agent));
            Assert.Equal(keyset[i].Id, agent.Key.Id);

            var agentCopies = new List<Agent>();
            var ids = new List<int>();
            var keys = new List<byte[]>();
            while (trie.PredictiveSearch(agent))
            {
                Assert.True(agent.Key.Id > keyset[i].Id);
                ids.Add(agent.Key.Id);
                keys.Add(agent.Key.Span.ToArray());

                // Tests copy constructor.
                agentCopies.Add(new Agent(agent));
            }

            for (int j = 0; j < agentCopies.Count; ++j)
            {
                var agentCopy = new Agent();

                // Tests copy assignment.
                agentCopy.CopyFrom(agentCopies[j]);

                Assert.Equal(ids[j], agentCopy.Key.Id);
                Assert.Equal(keys[j], agentCopy.Key.Span.ToArray());
                if (j + 1 < agentCopies.Count)
                {
                    Assert.True(trie.PredictiveSearch(agentCopy));
                    Assert.Equal(ids[j + 1], agentCopy.Key.Id);
                    Assert.Equal(keys[j + 1], agentCopy.Key.Span.ToArray());
                }
                else
                {
                    Assert.False(trie.PredictiveSearch(agentCopy));
                }
            }
        }
    }

    internal static void TestPredictiveSearchAgentMove(Trie trie, Keyset keyset)
    {
        var agents = new Agent[2] { new(), new() };
        int currentAgent = 0;

        void MoveAgent()
        {
            int otherAgent = (currentAgent + 1) % 2;
            agents[otherAgent] = agents[currentAgent];
            agents[currentAgent] = new Agent();
            currentAgent = otherAgent;
        }

        for (int i = 0; i < keyset.Size; ++i)
        {
            agents[currentAgent].SetQuery(keyset[i].Span);
            MoveAgent();

            Assert.True(trie.PredictiveSearch(agents[currentAgent]));
            MoveAgent();

            Assert.Equal(keyset[i].Id, agents[currentAgent].Key.Id);

            while (trie.PredictiveSearch(agents[currentAgent]))
            {
                MoveAgent();
                Assert.True(agents[currentAgent].Key.Id > keyset[i].Id);
            }
        }
    }

    private void TestTrie(int numTries, TailMode tailMode, NodeOrder nodeOrder, Keyset keyset)
    {
        for (int i = 0; i < keyset.Size; ++i)
        {
            keyset[i].SetWeight(1.0F);
        }

        var trie = new Trie();
        trie.Build(keyset, numTries | (int)tailMode | (int)nodeOrder);

        Assert.Equal(numTries, trie.NumTries);
        Assert.True(trie.NumKeys <= keyset.Size);

        Assert.Equal(tailMode, trie.TailMode);
        Assert.Equal(nodeOrder, trie.NodeOrder);

        TestLookup(trie, keyset);
        TestCommonPrefixSearch(trie, keyset);
        TestCommonPrefixSearchAgentCopy(trie, keyset);
        TestPredictiveSearch(trie, keyset);
        TestPredictiveSearchAgentCopy(trie, keyset);
        TestPredictiveSearchAgentMove(trie, keyset);

        trie.Save(_path);

        trie.Clear();
        trie.Load(_path);

        Assert.Equal(numTries, trie.NumTries);
        Assert.True(trie.NumKeys <= keyset.Size);

        Assert.Equal(tailMode, trie.TailMode);
        Assert.Equal(nodeOrder, trie.NodeOrder);

        TestLookup(trie, keyset);

        // fwrite/fread.
        using (var file = new FileStream(_path, FileMode.Create, FileAccess.Write))
        {
            trie.Write(file);
        }
        trie.Clear();
        using (var file = new FileStream(_path, FileMode.Open, FileAccess.Read))
        {
            trie.Read(file);
        }

        Assert.Equal(numTries, trie.NumTries);
        Assert.True(trie.NumKeys <= keyset.Size);

        Assert.Equal(tailMode, trie.TailMode);
        Assert.Equal(nodeOrder, trie.NodeOrder);

        TestLookup(trie, keyset);

        trie.Clear();
        trie.MMap(_path);

        Assert.Equal(numTries, trie.NumTries);
        Assert.True(trie.NumKeys <= keyset.Size);

        Assert.Equal(tailMode, trie.TailMode);
        Assert.Equal(nodeOrder, trie.NodeOrder);

        TestLookup(trie, keyset);

        {
            // operator<< / operator>>.
            var stream = new MemoryStream();
            trie.Write(stream);
            trie.Clear();
            stream.Position = 0;
            trie.Read(stream);
        }

        Assert.Equal(numTries, trie.NumTries);
        Assert.True(trie.NumKeys <= keyset.Size);

        Assert.Equal(tailMode, trie.TailMode);
        Assert.Equal(nodeOrder, trie.NodeOrder);

        TestLookup(trie, keyset);
        trie.Dispose();
    }

    private void TestTrie(TailMode tailMode, NodeOrder nodeOrder, Keyset keyset)
    {
        for (int i = 1; i < 5; ++i)
        {
            TestTrie(i, tailMode, nodeOrder, keyset);
        }
    }

    private void TestTrie(TailMode tailMode)
    {
        var keyset = new Keyset();
        MakeKeyset(1000, tailMode, keyset);

        TestTrie(tailMode, NodeOrder.Weight, keyset);
        TestTrie(tailMode, NodeOrder.Label, keyset);
    }

    [Fact]
    public void TestTrieText() => TestTrie(TailMode.Text);

    [Fact]
    public void TestTrieBinary() => TestTrie(TailMode.Binary);
}
