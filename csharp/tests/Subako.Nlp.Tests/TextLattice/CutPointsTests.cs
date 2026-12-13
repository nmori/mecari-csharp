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

// C# port of subako_nlp/text_lattice/cut_points_test.cc.
// (BM_FindCutPoints is a benchmark and is not ported.)

using Subako.Nlp.TextLattice;

namespace Subako.Nlp.Tests.TextLattice;

file sealed class Node : TextLatticeNode
{
}

file sealed class Lattice : TextLatticeWithPrevConstraints<Node>
{
}

// The C++ test suite name FindCutPoints is shared with
// ambiguity_calculator_test.cc, hence "partial".
public partial class FindCutPoints
{
    [Fact]
    public void NoOverlapTest1()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");
        lattice.Insert(0, 1);
        lattice.Insert(1, 2);
        lattice.Insert(2, 3);
        Assert.Equal([0, 1, 2, 3], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void NoOverlapTest2()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");
        lattice.Insert(0, 2);
        lattice.Insert(2, 3);
        Assert.Equal([0, 2, 3], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void NoOverlapTest3()
    {
        var lattice = new Lattice();
        lattice.SetText("abcdef");
        lattice.Insert(0, 2);
        lattice.Insert(2, 6);
        Assert.Equal([0, 2, 6], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void OverlapTest1()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");
        lattice.Insert(0, 1);
        lattice.Insert(1, 2);
        lattice.Insert(0, 2);
        lattice.Insert(2, 3);
        Assert.Equal([0, 2, 3], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void OverlapTest2()
    {
        var lattice = new Lattice();
        lattice.SetText("I.don't");
        lattice.Insert(0, 1);  // I
        lattice.Insert(0, 2);  // I.
        lattice.Insert(1, 2);  // .
        lattice.Insert(1, 5);  // .don
        lattice.Insert(2, 5);  // don
        lattice.Insert(2, 7);  // don't
        lattice.Insert(5, 6);  // '
        lattice.Insert(6, 7);  // t
        Assert.Equal([0, 7], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void EmptyLatticeTest()
    {
        var lattice = new Lattice();
        lattice.SetText("");
        Assert.Equal([0], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void NotFullyConnectedTest1()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");
        lattice.Insert(0, 1);
        lattice.Insert(1, 2);
        lattice.Insert(2, 3);
        lattice.AddConstraint(lattice.Insert(0, 1), lattice.Insert(1, 2));
        Assert.Equal([0, 2, 3], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void NotFullyConnectedTest2()
    {
        var lattice = new Lattice();
        lattice.SetText("1 本");
        lattice.Insert(0, 1);
        lattice.Insert(0, 1);
        Node a = lattice.Insert(0, 1);
        lattice.Insert(1, 3);
        Node c = lattice.Insert(1, 3);
        lattice.AddConstraint(a, c);
        Assert.Equal([0, 3], CutPoints.FindCutPoints(lattice));
    }

    [Fact]
    public void NotFullyConnectedTest3()
    {
        var lattice = new Lattice();
        lattice.SetText("1 本");
        Node a = lattice.Insert(0, 1);
        lattice.Insert(0, 1);
        Node b = lattice.Insert(1, 2);
        lattice.Insert(1, 2);
        Node c = lattice.Insert(2, 3);
        lattice.AddConstraint(a, b);
        lattice.AddConstraint(b, c);
        Assert.Equal([0, 3], CutPoints.FindCutPoints(lattice));
    }
}
