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

// Not in C++: checks of C#-specific behavior of the node/lattice layer
// (node reuse by the lattice allocator, by-reference sub-node access, debug
// strings of japanese_node_debug.h which has no C++ test).

using System.Text;
using Mecari.MecabMozc;

namespace Mecari.Tests;

public class JapaneseNodeLayerPortTest
{
    [Fact]
    public void NodesAreClearedWhenReused()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("ab");
        JapaneseNodeMecari node = lattice.Insert(0, 1);
        node.SetPron("あ", 1);
        node.Score = 3;
        node.AddAttribute(JapaneseNodeAttribute.UnkNode);

        lattice.SetText("cd");
        JapaneseNodeMecari reused = lattice.Insert(0, 2);
        Assert.True(reused.SubNodes.IsEmpty);
        Assert.Equal(0, reused.Score);
        Assert.Equal(JapaneseNodeAttribute.None, reused.Attribute);
        Assert.Equal("cd", Encoding.UTF8.GetString(reused.Surface.Span));
    }

    [Fact]
    public void SubNodesAreMutableByReference()
    {
        var node = new JapaneseNodeMecab();
        node.SetPron("かき");
        node.SubNodes[0].SetOracleAccent(beginGroup: true, type: 1);
        Assert.Equal("^か!き", JapaneseNodeDebug.NodeOracleAccentsDebugString(node));
        Assert.Equal("^か!き", JapaneseNodeDebug.NodeAccentsDebugString(node));
        Assert.Null(node.SubNodes[0].PredictedAccent);
        Assert.Equal("かき", node.DebugString().Split(' ')[1]);
    }

    [Fact]
    public void LongestNodes()
    {
        var lattice = new JapaneseLatticePopulatorOnly();
        lattice.SetText("abc");
        JapaneseNodePopulatorOnly a = lattice.Insert(0, 1);
        JapaneseNodePopulatorOnly ab = lattice.Insert(0, 2);
        JapaneseNodePopulatorOnly b = lattice.Insert(1, 2);
        Assert.Same(ab, lattice.LongestBeginNode(0));
        Assert.Same(a, lattice.LongestEndNode(1));
        Assert.Same(ab, lattice.LongestEndNode(2));
        Assert.Same(lattice.BosNode, lattice.LongestEndNode(0));
        Assert.Same(lattice.EosNode, lattice.LongestBeginNode(3));

        lattice.DeleteNodes([ab]);
        Assert.Same(a, lattice.LongestBeginNode(0));
        Assert.Same(b, lattice.LongestEndNode(2));
    }
}
