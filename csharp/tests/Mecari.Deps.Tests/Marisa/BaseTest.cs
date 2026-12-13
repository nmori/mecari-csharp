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

// C# port of marisa-trie 0.3.1 tests/base-test.cc.

using System.Text;
using Mecari.Deps.Marisa;

namespace Mecari.Deps.Tests.Marisa;

public class BaseTest
{
    private static byte[] U8(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void TestSwap()
    {
        int x = 100, y = 200;
        (x, y) = (y, x);
        Assert.Equal(200, x);
        Assert.Equal(100, y);

        double a = 1.23, b = 2.34;
        (a, b) = (b, a);
        Assert.Equal(2.34, a);
        Assert.Equal(1.23, b);
    }

    [Fact]
    public void TestException()
    {
        // MARISA_THROW maps to .NET exceptions (see Base.cs).
        var ex = Assert.Throws<MarisaException>(void () => throw new MarisaException("Message"));
        Assert.Equal("Message", ex.Message);
        // A bad header is a std::runtime_error in C++.
        Assert.Throws<MarisaException>(() => new Trie().Map(U8("bad header bytes!")));
        // An undefined config flag is a std::invalid_argument in C++.
        Assert.Throws<ArgumentException>(() => new Trie().Build(new Keyset(), 0x100000));
    }

    [Fact]
    public void TestKey()
    {
        byte[] str = U8("apple");

        var key = default(Key);

        Assert.True(key.Memory.IsEmpty);
        Assert.Equal(0, key.Length);

        key.SetStr(str);

        Assert.True(key.Span.SequenceEqual(str));
        Assert.Equal(str.Length, key.Length);

        key.SetStr(str.AsMemory(0, 4));

        Assert.True(key.Span.SequenceEqual(str.AsSpan(0, 4)));
        Assert.Equal(4, key.Length);

        key.SetStr("orange");

        Assert.Equal(6, key.Length);
        Assert.True(key.Span.SequenceEqual("orange"u8));

        key.SetWeight(1.0F);

        Assert.Equal(1.0F, key.Weight);

        key.SetId(100);

        Assert.Equal(100, key.Id);
    }

    [Fact]
    public void TestKeyset()
    {
        var random = new Random(12345);
        var keyset = new Keyset();

        Assert.Equal(0, keyset.Size);
        Assert.True(keyset.Empty);
        Assert.Equal(0, keyset.TotalLength);

        var keys = new List<byte[]> { U8("apple"), U8("orange"), U8("banana") };

        long totalLength = 0;
        for (int i = 0; i < keys.Count; ++i)
        {
            keyset.PushBack(keys[i]);
            Assert.Equal(i + 1, keyset.Size);
            Assert.False(keyset.Empty);

            totalLength += keys[i].Length;
            Assert.Equal(totalLength, keyset.TotalLength);

            Assert.Equal(keys[i].Length, keyset[i].Length);
            Assert.True(keyset[i].Span.SequenceEqual(keys[i]));
            Assert.Equal(1.0F, keyset[i].Weight);
        }

        keyset.Clear();
        totalLength = 0;
        // Same thing again, but now with a weight.
        for (int i = 0; i < keys.Count; ++i)
        {
            keyset.PushBack(keys[i], 2.0F);
            Assert.Equal(i + 1, keyset.Size);
            Assert.False(keyset.Empty);

            totalLength += keys[i].Length;
            Assert.Equal(totalLength, keyset.TotalLength);

            Assert.Equal(keys[i].Length, keyset[i].Length);
            Assert.Equal(keys[i].Length, keyset[i].Span.Length);
            Assert.True(keyset[i].Span.SequenceEqual(keys[i]));
            Assert.Equal(2.0F, keyset[i].Weight);
        }

        keyset.Clear();

        var key = default(Key);

        key.SetStr("123");
        keyset.PushBack(key);
        Assert.Equal(3, keyset[0].Length);
        Assert.True(keyset[0].Span.SequenceEqual("123"u8));

        key.SetStr("456");
        keyset.PushBack(key, (byte)'\0');
        Assert.Equal(3, keyset[1].Length);
        Assert.True(keyset[1].Span.SequenceEqual("456"u8));
        Assert.True(ExtendedSpan(keyset[1], 1).SequenceEqual("456\0"u8));

        key.SetStr("789");
        keyset.PushBack(key, (byte)'0');
        Assert.Equal(3, keyset[2].Length);
        Assert.True(keyset[2].Span.SequenceEqual("789"u8));
        Assert.True(ExtendedSpan(keyset[2], 1).SequenceEqual("7890"u8));

        Assert.Equal(3, keyset.Size);

        keyset.Clear();

        Assert.Equal(0, keyset.Size);
        Assert.Equal(0, keyset.TotalLength);

        var randomKeys = new byte[1000][];
        var weights = new float[randomKeys.Length];

        totalLength = 0;
        for (int i = 0; i < randomKeys.Length; ++i)
        {
            randomKeys[i] = new byte[random.Next(Keyset.ExtraBlockSize * 2)];
            random.NextBytes(randomKeys[i]);
            double weight = 100.0 * random.NextDouble();
            weights[i] = (float)weight;

            keyset.PushBack(randomKeys[i], weights[i]);
            totalLength += randomKeys[i].Length;
            Assert.Equal(totalLength, keyset.TotalLength);
        }

        Assert.Equal(randomKeys.Length, keyset.Size);
        for (int i = 0; i < randomKeys.Length; ++i)
        {
            Assert.Equal(randomKeys[i].Length, keyset[i].Length);
            Assert.True(keyset[i].Span.SequenceEqual(randomKeys[i]));
            Assert.Equal(weights[i], keyset[i].Weight);
        }

        keyset.Reset();

        Assert.Equal(0, keyset.Size);
        Assert.Equal(0, keyset.TotalLength);

        totalLength = 0;
        for (int i = 0; i < randomKeys.Length; ++i)
        {
            randomKeys[i] = new byte[random.Next(Keyset.ExtraBlockSize * 2)];
            random.NextBytes(randomKeys[i]);
            double weight = 100.0 * random.NextDouble();
            weights[i] = (float)weight;

            keyset.PushBack(randomKeys[i], weights[i]);
            totalLength += randomKeys[i].Length;
            Assert.Equal(totalLength, keyset.TotalLength);
        }

        Assert.Equal(randomKeys.Length, keyset.Size);
        for (int i = 0; i < randomKeys.Length; ++i)
        {
            Assert.Equal(randomKeys[i].Length, keyset[i].Length);
            Assert.True(keyset[i].Span.SequenceEqual(randomKeys[i]));
            Assert.Equal(weights[i], keyset[i].Weight);
        }
    }

    [Fact]
    public void TestQuery()
    {
        var query = default(Query);

        Assert.True(query.Memory.IsEmpty);
        Assert.Equal(0, query.Length);
        Assert.Equal(0, query.Id);

        byte[] str = U8("apple");
        query.SetStr(str);

        Assert.True(query.Span.SequenceEqual(str));
        Assert.Equal(str.Length, query.Length);

        query.SetStr(str.AsMemory(0, 3));

        Assert.True(query.Span.SequenceEqual(str.AsSpan(0, 3)));
        Assert.Equal(3, query.Length);

        byte[] view = U8("orange");
        query.SetStr(view);

        Assert.Equal(6, query.Length);
        Assert.True(query.Span.SequenceEqual("orange"u8));

        query.SetId(100);

        Assert.Equal(100, query.Id);

        query.Clear();

        Assert.True(query.Memory.IsEmpty);
        Assert.Equal(0, query.Length);
        Assert.Equal(0, query.Id);
    }

    [Fact]
    public void TestAgent()
    {
        var agent = new Agent();

        Assert.True(agent.Query.Memory.IsEmpty);
        Assert.Equal(0, agent.Query.Length);
        Assert.Equal(0, agent.Query.Id);

        Assert.True(agent.Key.Memory.IsEmpty);
        Assert.Equal(0, agent.Key.Length);

        Assert.False(agent.HasState);

        byte[] queryStr = U8("query");
        byte[] keyStr = U8("key");

        agent.SetQuery(queryStr);
        agent.SetQuery(123);
        agent.SetKey(keyStr);
        agent.SetKey(234);

        Assert.True(agent.Query.Span.SequenceEqual(queryStr));
        Assert.Equal(queryStr.Length, agent.Query.Length);
        Assert.Equal(123, agent.Query.Id);

        Assert.True(agent.Key.Span.SequenceEqual(keyStr));
        Assert.Equal(keyStr.Length, agent.Key.Length);
        Assert.Equal(234, agent.Key.Id);

        agent.SetQuery("query2"u8);
        agent.SetKey(U8("key2"));

        Assert.Equal(6, agent.Query.Length);
        // Compare contents, emphasizing that it is not a pointer comparison.
        Assert.True(agent.Query.Span.SequenceEqual("query2"u8));

        Assert.Equal(4, agent.Key.Length);
        Assert.True(agent.Key.Span.SequenceEqual("key2"u8));

        agent.SetQuery("query3");
        Assert.True(agent.Query.Span.SequenceEqual("query3"u8));

        agent.InitState();

        Assert.True(agent.HasState);

        Assert.Throws<InvalidOperationException>(() => agent.InitState());

        agent.Clear();

        Assert.True(agent.Query.Memory.IsEmpty);
        Assert.Equal(0, agent.Query.Length);
        Assert.Equal(0, agent.Query.Id);

        Assert.True(agent.Key.Memory.IsEmpty);
        Assert.Equal(0, agent.Key.Length);

        Assert.False(agent.HasState);
    }

    // The key's memory extended by `extra` bytes (to check the end marker).
    private static ReadOnlySpan<byte> ExtendedSpan(Key key, int extra)
    {
        Assert.True(System.Runtime.InteropServices.MemoryMarshal.TryGetArray(key.Memory, out ArraySegment<byte> segment));
        return segment.Array.AsSpan(segment.Offset, segment.Count + extra);
    }
}
