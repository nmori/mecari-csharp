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

// C# port of subako_nlp/text_lattice/nodes_iterator_test.cc.

using Subako.Nlp.TextLattice;

namespace Subako.Nlp.Tests.TextLattice;

public class TextLatticeNodesIteratorTest
{
    private sealed class TestNode(string id) : TextLatticeNode(ReadOnlyMemory<byte>.Empty, 0, 0)
    {
        public string Id { get; } = id;
    }

    private static List<TestNode>[] MakeNodes(params TestNode[][] input) =>
        [.. input.Select(nodes => new List<TestNode>(nodes))];

    private static TextLatticeNodesArray<TestNode> ToSpan(List<TestNode>[] nodes) => new(nodes);

    private static List<string> Collect(IEnumerable<TestNode> range) => [.. range.Select(node => node.Id)];

    [Fact]
    public void ForwardIterator()
    {
        TestNode a = new("a"), b = new("b"), c = new("c"), d = new("d"), e = new("e"), f = new("f");
        List<TestNode>[] nodes = MakeNodes([], [a, b], [c, d, e], [], [f], []);
        Assert.Equal(["a", "b", "c", "d", "e", "f"], Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes))));
        Assert.Equal(6, new TextLatticeNodesRange<TestNode>(ToSpan(nodes)).Count);
        Assert.Equal(["b", "c", "d", "e", "f"],
                     Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes), skipFirst: true)));
        Assert.Equal(5, new TextLatticeNodesRange<TestNode>(ToSpan(nodes), skipFirst: true).Count);
    }

    [Fact]
    public void ReverseIterator()
    {
        TestNode a = new("a"), b = new("b"), c = new("c"), d = new("d"), e = new("e"), f = new("f");
        List<TestNode>[] nodes = MakeNodes([], [a, b], [c, d, e], [], [f], []);
        Assert.Equal(["f", "e", "d", "c", "b", "a"],
                     Collect(new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes))));
        Assert.Equal(6, new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes)).Count);
        Assert.False(new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes)).IsEmpty);

        Assert.Equal(["f", "e", "d", "c", "b"],
                     Collect(new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes), skipLast: true)));
        Assert.Equal(5, new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes), skipLast: true).Count);

        // The struct enumerator (foreach) yields the same order.
        var viaForeach = new List<string>();
        foreach (TestNode node in new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes)))
        {
            viaForeach.Add(node.Id);
        }
        Assert.Equal(["f", "e", "d", "c", "b", "a"], viaForeach);
    }

    [Fact]
    public void IncrementDecrement()
    {
        TestNode a = new("a"), b = new("b"), c = new("c"), d = new("d"), e = new("e"), f = new("f");
        List<TestNode>[] nodes = MakeNodes([], [a, b], [c, d, e], [], [f], []);
        var range = new TextLatticeNodesRange<TestNode>(ToSpan(nodes));
        TextLatticeNodesIterator<TestNode> it = range.Begin;
        Assert.Equal("a", it.Current.Id);
        it++;
        Assert.Equal("b", it.Current.Id);
        it--;
        Assert.Equal("a", it.Current.Id);
        ++it;
        Assert.Equal("b", it.Current.Id);
        --it;
        Assert.Equal("a", it.Current.Id);
    }

    [Fact]
    public void EmptySpan()
    {
        List<TestNode>[] nodes = [];
        Assert.True(new TextLatticeNodesRange<TestNode>(ToSpan(nodes)).IsEmpty);
        Assert.Empty(Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes))));
        Assert.Empty(Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes), skipFirst: true)));
    }

    [Fact]
    public void EmptyNodes()
    {
        List<TestNode>[] nodes = MakeNodes([], [], []);
        Assert.True(new TextLatticeNodesRange<TestNode>(ToSpan(nodes)).IsEmpty);
        Assert.Empty(Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes))));
        Assert.Empty(Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes), skipFirst: true)));
        Assert.Empty(Collect(new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes))));
        Assert.Empty(Collect(new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes), skipLast: true)));
    }

    [Fact]
    public void EmptyAfterSkipFirst()
    {
        TestNode a = new("a");
        List<TestNode>[] nodes = MakeNodes([a]);
        Assert.Empty(Collect(new TextLatticeNodesRange<TestNode>(ToSpan(nodes), skipFirst: true)));
        Assert.Empty(Collect(new ReverseTextLatticeNodesRange<TestNode>(ToSpan(nodes), skipLast: true)));
    }
}
