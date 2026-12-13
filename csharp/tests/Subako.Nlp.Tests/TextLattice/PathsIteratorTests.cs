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

// C# port of subako_nlp/text_lattice/paths_iterator_test.cc.

using Subako.Nlp.TextLattice;

namespace Subako.Nlp.Tests.TextLattice;

public class TextLatticePathIteratorTest
{
    private sealed class TestNode : TextLatticeNode
    {
        public string Id = "";

        public override string DebugString() => Id;
    }

    private sealed class Lattice : TextLattice<TestNode>
    {
    }

    private static List<string> Collect(TextLatticePath<TestNode> path) => [.. path.Select(node => node.Id)];

    private static List<List<string>> Collect(TextLatticePathsRange<TestNode> range) =>
        [.. range.Select(Collect)];

    //  0  1  2  3  4  5
    // ( x  )(     y    )
    // (A)(   B   )(C)(z)
    // (     D    )(E)
    private static Lattice MakeLattice()
    {
        var lattice = new Lattice();
        lattice.SetText("012345");
        lattice.Insert(0, 2).Id = "x";
        lattice.Insert(2, 6).Id = "y";
        lattice.Insert(5, 6).Id = "z";
        lattice.Insert(0, 1).Id = "A";
        lattice.Insert(1, 4).Id = "B";
        lattice.Insert(4, 5).Id = "C";
        lattice.Insert(0, 4).Id = "D";
        lattice.Insert(4, 5).Id = "E";
        return lattice;
    }

    [Fact]
    public void BasicTest()
    {
        Lattice lattice = MakeLattice();

        Assert.Equal(
            [["x", "y"], ["A", "B", "C", "z"], ["A", "B", "E", "z"], ["D", "C", "z"], ["D", "E", "z"]],
            Collect(new TextLatticePathsRange<TestNode>(lattice)));
        Assert.False(new TextLatticePathsRange<TestNode>(lattice).IsEmpty);
        Assert.Equal(5, new TextLatticePathsRange<TestNode>(lattice).Count);

        Assert.Equal(
            [["A", "B", "C"], ["A", "B", "E"], ["D", "C"], ["D", "E"]],
            Collect(new TextLatticePathsRange<TestNode>(lattice, begin: 0, end: 5)));

        Assert.Empty(Collect(new TextLatticePathsRange<TestNode>(lattice, begin: 1, end: 3)));

        Assert.Empty(Collect(new TextLatticePathsRange<TestNode>(lattice, begin: 1, end: 1)));

        var paths = new TextLatticePathsRange<TestNode>(lattice, begin: 0, end: 5);
        TextLatticePathsIterator<TestNode> first = paths.Begin();
        TextLatticePathsIterator<TestNode> second = first.Clone();
        second.Increment();
#pragma warning disable CS1718 // Comparison made to same variable (EXPECT_EQ(first, first)).
        Assert.True(first == first);
#pragma warning restore CS1718
        Assert.True(first != second);
    }

    [Fact]
    public void BasicTestOrderedByLength()
    {
        Lattice lattice = MakeLattice();

        Assert.Equal(
            [["x", "y"], ["D", "C", "z"], ["D", "E", "z"], ["A", "B", "C", "z"], ["A", "B", "E", "z"]],
            Collect(new TextLatticePathsRange<TestNode>(lattice, TextLatticePathOrdering.FromShortestToLongest)));
        Assert.False(new TextLatticePathsRange<TestNode>(lattice).IsEmpty);
        Assert.Equal(5, new TextLatticePathsRange<TestNode>(lattice).Count);

        Assert.Equal(
            [["D", "C"], ["D", "E"], ["A", "B", "C"], ["A", "B", "E"]],
            Collect(new TextLatticePathsRange<TestNode>(
                lattice, begin: 0, end: 5, pathOrdering: TextLatticePathOrdering.FromShortestToLongest)));

        var paths = new TextLatticePathsRange<TestNode>(lattice, 0, 5, TextLatticePathOrdering.FromShortestToLongest);
        TextLatticePathsIterator<TestNode> first = paths.Begin();
        TextLatticePathsIterator<TestNode> second = first.Clone();
        second.Increment();
#pragma warning disable CS1718 // Comparison made to same variable (EXPECT_EQ(first, first)).
        Assert.True(first == first);
#pragma warning restore CS1718
        Assert.True(first != second);
    }

    [Fact]
    public void Increment()
    {
        Lattice lattice = MakeLattice();

        var range = new TextLatticePathsRange<TestNode>(lattice);
        TextLatticePathsIterator<TestNode> it = range.Begin();
        Assert.Equal(["x", "y"], Collect(it.Current));
        it.Increment();
        Assert.Equal(["A", "B", "C", "z"], Collect(it.Current));
        it.Increment();
        Assert.Equal(["A", "B", "E", "z"], Collect(it.Current));
    }

    [Fact]
    public void IncrementOrderedByLength()
    {
        Lattice lattice = MakeLattice();

        var range = new TextLatticePathsRange<TestNode>(lattice, TextLatticePathOrdering.FromShortestToLongest);
        TextLatticePathsIterator<TestNode> it = range.Begin();
        Assert.Equal(["x", "y"], Collect(it.Current));
        it.Increment();
        Assert.Equal(["D", "C", "z"], Collect(it.Current));
        it.Increment();
        Assert.Equal(["D", "E", "z"], Collect(it.Current));
    }

    [Fact]
    public void TextLatticePathOperators()
    {
        var lattice = new Lattice();
        lattice.SetText("01");
        lattice.Insert(0, 1).Id = "A";
        lattice.Insert(1, 2).Id = "B";
        var range = new TextLatticePathsRange<TestNode>(lattice);
        TextLatticePathsIterator<TestNode> it = range.Begin();
        Assert.True(it.Current == range.Begin().Current);
        it.Increment();
        Assert.True(it.Current != range.Begin().Current);
    }

    [Fact]
    public void PathRandomAccess()
    {
        var lattice = new Lattice();
        lattice.SetText("01");
        lattice.Insert(0, 1).Id = "A";
        lattice.Insert(1, 2).Id = "B";
        var range = new TextLatticePathsRange<TestNode>(lattice);
        TextLatticePathsIterator<TestNode> rangeIt = range.Begin();
        TextLatticePath<TestNode>.Iterator it = rangeIt.Current.Begin();
        Assert.Equal((it + 1).Current.Id, it[1].Id);
        Assert.True((it + 1) != it);

        Assert.Equal("A", it.Current.Id);
        ++it;
        Assert.Equal("B", it.Current.Id);
        --it;
        Assert.Equal("A", it.Current.Id);
        it++;
        Assert.Equal("B", it.Current.Id);
        it--;
        Assert.Equal("A", it.Current.Id);
        it += 1;
        Assert.Equal("B", it.Current.Id);
        it -= 1;
        Assert.Equal("A", it.Current.Id);
    }

    [Fact]
    public void PathDebugString()
    {
        var lattice = new Lattice();
        lattice.SetText("01");
        lattice.Insert(0, 1).Id = "A";
        lattice.Insert(1, 2).Id = "B";
        Assert.Equal("A → B", new TextLatticePathsRange<TestNode>(lattice).Begin().Current.ToString());
    }
}
