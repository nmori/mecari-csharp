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

// C# port of mecari/subnodes_iterator_test.cc.

using System.Text;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests;

public class SubNodesIteratorTest
{
    private static List<string> CollectProns(SubNodesRange<BaseJapaneseSubNode> range)
    {
        var result = new List<string>();
        foreach (ref BaseJapaneseSubNode subnode in range) result.Add(Encoding.UTF8.GetString(subnode.Pron.Span));
        return result;
    }

    private static List<string> CollectProns(ReverseSubNodesRange<BaseJapaneseSubNode> range)
    {
        var result = new List<string>();
        foreach (ref BaseJapaneseSubNode subnode in range) result.Add(Encoding.UTF8.GetString(subnode.Pron.Span));
        return result;
    }

    private static List<Node> MakeNodes()
    {
        var node0 = new Node();
        node0.SetProns("a", "b");
        var node1 = new Node();
        node1.SetProns("c", "d", "e");
        var node2 = new Node();
        node2.SetProns("f");
        return [node0, node1, node2];
    }

    [Fact]
    public void ForwardIteratorTest()
    {
        List<Node> nodes = MakeNodes();
        Assert.Equal(["a", "b", "c", "d", "e", "f"], CollectProns(SubNodesIterators.MakeSubNodesRange(nodes)));
        Assert.Equal(["b", "c", "d", "e", "f"], CollectProns(SubNodesIterators.MakeSubNodesRange(nodes, 1, 1)));
        Assert.Equal(["b", "c", "d"],
                     CollectProns(SubNodesIterators.MakeSubNodesRange(SubNodesIterators.MakeSpan(nodes, 0, 2), 1, 2)));
    }

    [Fact]
    public void ReverseIteratorTest()
    {
        List<Node> nodes = MakeNodes();
        Assert.Equal(["f", "e", "d", "c", "b", "a"], CollectProns(SubNodesIterators.MakeReverseSubNodesRange(nodes)));
        Assert.Equal(["f", "e", "d", "c", "b"],
                     CollectProns(SubNodesIterators.MakeReverseSubNodesRange(nodes, 1, 1)));
        Assert.Equal(["d", "c", "b"],
                     CollectProns(SubNodesIterators.MakeReverseSubNodesRange(SubNodesIterators.MakeSpan(nodes, 0, 2),
                                                                             1, 2)));
    }
}
