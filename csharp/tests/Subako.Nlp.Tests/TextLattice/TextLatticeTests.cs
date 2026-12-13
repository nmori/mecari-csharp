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

// C# port of subako_nlp/text_lattice/text_lattice_test.cc.

using System.Text;
using Subako.Nlp.TextLattice;

namespace Subako.Nlp.Tests.TextLattice;

public class TextLatticeTest
{
    private class TestNode : TextLatticeNode
    {
        public string Id = "";

        public override string DebugString()
        {
            var result = new StringBuilder();
            if (Id.Length != 0)
            {
                result.Append(Id).Append(": ");
            }
            result.Append(base.DebugString());
            return result.ToString();
        }
    }

    private sealed class TestNodeWithPrevConstraints : TestNode
    {
    }

    private sealed class Lattice : TextLattice<TestNode>
    {
    }

    private sealed class LatticeWithPrevConstraints : TextLatticeWithPrevConstraints<TestNodeWithPrevConstraints>
    {
    }

    private sealed class CustomEdgeLattice : TextLatticeWithCustomEdgeConstraint<TestNode>
    {
        protected override bool HasCustomEdge(TestNode lnode, TestNode rnode)
        {
            if (lnode == BosNode || rnode == EosNode)
            {
                return true;
            }
            return lnode.Id == rnode.Id;
        }
    }

    private static List<List<T>> ToLists<T>(TextLatticeNodesArray<T> array)
        where T : class
    {
        var result = new List<List<T>>();
        foreach (ReadOnlySpan<T> nodes in array)
        {
            result.Add([.. nodes]);
        }
        return result;
    }

    [Fact]
    public void Basic()
    {
        var lattice = new Lattice();
        lattice.SetText("ニツ池");
        TestNode node02a = lattice.Insert(0, 2);  // ニツ
        TestNode node02b = lattice.Insert(0, 2);  // ニツ
        TestNode node01 = lattice.Insert(0, 1);   // ニ
        TestNode node12 = lattice.Insert(1, 2);   // ツ
        TestNode node23a = lattice.Insert(2, 3);  // 池
        TestNode node23b = lattice.Insert(2, 3);  // 池
        Assert.Equal(
            [[node02a, node02b, node01], [node12], [node23a, node23b], [lattice.EosNode]],
            ToLists(lattice.BeginNodes()));
        Assert.Equal(
            [[lattice.BosNode], [node01], [node02a, node02b, node12], [node23a, node23b]],
            ToLists(lattice.EndNodes()));
    }

    [Fact]
    public void RemoveEdges()
    {
        var lattice = new LatticeWithPrevConstraints();
        lattice.SetText("ニツ池");
        TestNodeWithPrevConstraints node02a = lattice.Insert(0, 2);  // ニツ
        node02a.Id = "A";
        TestNodeWithPrevConstraints node02b = lattice.Insert(0, 2);  // ニツ
        node02b.Id = "B";
        lattice.Insert(0, 1);                                        // ニ
        lattice.Insert(1, 2);                                        // ツ
        TestNodeWithPrevConstraints node23a = lattice.Insert(2, 3);  // 池
        node23a.Id = "A";
        TestNodeWithPrevConstraints node23b = lattice.Insert(2, 3);  // 池
        node23b.Id = "B";

        HashSet<TestNodeWithPrevConstraints> lnodes = [node02a];
        TestNodeWithPrevConstraints[] rnodes = [node23a];
        lattice.RemoveEdges(lnodes, rnodes);

        Assert.Equal(
            "A: 0, 2, ニツ\n" +
            "B: 0, 2, ニツ\n" +
            "0, 1, ニ\n" +
            "1, 2, ツ\n" +
            "A: 2, 3, 池 <- B: 0, 2, ニツ | 1, 2, ツ\n" +
            "B: 2, 3, 池\n",
            lattice.DebugString());
    }

    [Fact]
    public void CustomEdgeConstraintLattice()
    {
        var lattice = new CustomEdgeLattice();
        lattice.SetText("ニツ池");
        TestNode node02a = lattice.Insert(0, 2);  // ニツ
        node02a.Id = "A";
        TestNode node02b = lattice.Insert(0, 2);  // ニツ
        node02b.Id = "B";
        TestNode node23a = lattice.Insert(2, 3);  // 池
        node23a.Id = "A";
        TestNode node23b = lattice.Insert(2, 3);  // 池
        node23b.Id = "B";

        Assert.True(lattice.HasEdge(lattice.BosNode, node02a));
        Assert.True(lattice.HasEdge(lattice.BosNode, node02b));
        Assert.True(lattice.HasEdge(node02a, node23a));
        Assert.False(lattice.HasEdge(node02a, node23b));
        Assert.False(lattice.HasEdge(node02b, node23a));
        Assert.True(lattice.HasEdge(node02b, node23b));
        Assert.True(lattice.HasEdge(node23a, lattice.EosNode));
        Assert.True(lattice.HasEdge(node23b, lattice.EosNode));

        Assert.Equal([node02a], lattice.PrevNodes(node23a).ToList());
        Assert.Equal([node02b], lattice.PrevNodes(node23b).ToList());
    }
}
