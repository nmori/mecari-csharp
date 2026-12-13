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

// C# port of subako_nlp/text_lattice/ambiguity_calculator_test.cc.

using Subako.Nlp.TextLattice;
using static Subako.Nlp.TextLattice.AmbiguityCalculator;

namespace Subako.Nlp.Tests.TextLattice;

file sealed class Lattice : TextLattice<TextLatticeNode>
{
}

public class Ambiguity
{
    [Fact]
    public void Empty()
    {
        var lattice = new Lattice();
        lattice.SetText("AB");

        Assert.Equal([0, 0], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Empty(AmbiguousSpans(lattice));
    }

    [Fact]
    public void Unambiguous()
    {
        var lattice = new Lattice();
        lattice.SetText("AB");
        lattice.Insert(0, 1);  // A
        lattice.Insert(1, 2);  // B

        Assert.Equal([1, 1], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Empty(AmbiguousSpans(lattice));
    }

    [Fact]
    public void SlightlyAmbiguous()
    {
        var lattice = new Lattice();
        lattice.SetText("AB");
        lattice.Insert(0, 1);  // A
        lattice.Insert(1, 2);  // B1
        lattice.Insert(1, 2);  // B2

        Assert.Equal([1, 2], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Equal([(1, 2)], AmbiguousSpans(lattice));
    }

    [Fact]
    public void OverlappingAmbiguity()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 1);  // A
        lattice.Insert(1, 2);  // B
        lattice.Insert(1, 3);  // BC
        lattice.Insert(2, 3);  // C

        Assert.Equal([1, 2, 2], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Equal([(1, 3)], AmbiguousSpans(lattice));
    }

    [Fact]
    public void InternalAmbiguity()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 1);  // A
        lattice.Insert(1, 2);  // B1
        lattice.Insert(1, 2);  // B2
        lattice.Insert(2, 3);  // C

        Assert.Equal([1, 2, 1], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Equal([(1, 2)], AmbiguousSpans(lattice));
    }

    [Fact]
    public void InvalidNode()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 2);  // AB
        lattice.Insert(1, 3);  // BC -- this node is unreachable
        lattice.Insert(2, 3);  // C

        Assert.Equal([1, 1, 1], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Empty(AmbiguousSpans(lattice));
    }

    [Fact]
    public void SausageAmbiguity()
    {
        var lattice = new Lattice();
        lattice.SetText("AB");
        lattice.Insert(0, 1);  // A1
        lattice.Insert(0, 1);  // A2
        lattice.Insert(1, 2);  // B1
        lattice.Insert(1, 2);  // B2

        Assert.Equal([2, 2], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Equal([(0, 1), (1, 2)], AmbiguousSpans(lattice));
    }

    [Fact]
    public void TangledAmbiguity()
    {
        var lattice = new Lattice();
        lattice.SetText("AB");
        lattice.Insert(0, 1);  // A
        lattice.Insert(1, 2);  // B
        lattice.Insert(0, 2);  // AB

        Assert.Equal([2, 2], AmbiguityCalculator.Ambiguity(lattice));
        Assert.Equal([(0, 2)], AmbiguousSpans(lattice));
    }

    [Fact]
    public void NoUncoveredSpans()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 2);  // A
        lattice.Insert(1, 3);  // BC

        Assert.Empty(UncoveredSpans(lattice));
    }

    [Fact]
    public void SingleUncoveredSpan()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 1);  // A
        lattice.Insert(2, 3);  // C

        Assert.Equal([(1, 2)], UncoveredSpans(lattice));
    }

    [Fact]
    public void UncoveredSpanAtBeginning()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(1, 2);  // B
        lattice.Insert(2, 3);  // C

        Assert.Equal([(0, 1)], UncoveredSpans(lattice));
    }

    [Fact]
    public void UncoveredSpanAtEnd()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 1);  // A
        lattice.Insert(1, 2);  // B

        Assert.Equal([(2, 3)], UncoveredSpans(lattice));
    }
}

// The C++ test suite name FindCutPoints is shared with cut_points_test.cc.
public partial class FindCutPoints
{
    [Fact]
    public void AmbiguousWithUnreachable()
    {
        var lattice = new Lattice();
        lattice.SetText("ABCD");
        lattice.Insert(0, 2);  // AB
        lattice.Insert(2, 4);  // CD
        lattice.Insert(1, 3);  // BC (unreachable)
        lattice.Insert(2, 4);  // CD
        Assert.Equal([(2, 4)], AmbiguousSpans(lattice));
    }

    [Fact]
    public void UnambiguousWithDisconnected()
    {
        var lattice = new Lattice();
        lattice.SetText("ABC");
        lattice.Insert(0, 3);
        lattice.Insert(0, 1);  // Not connected to the end node.
        Assert.Empty(AmbiguousSpans(lattice));
    }
}
