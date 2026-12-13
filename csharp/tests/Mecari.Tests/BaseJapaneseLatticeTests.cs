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

// C# port of mecari/base_japanese_lattice_test.cc.

using System.Text;
using Mecari.Lexicon;
using Mecari.Semiotic;
using static Mecari.Tests.Testing.LatticeTesting;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests;

public class BaseJapaneseLatticeTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static string Str(ReadOnlyMemory<byte> s) => Encoding.UTF8.GetString(s.Span);

    [Fact]
    public void SetTextTest()
    {
        var lattice = new Lattice();

        Assert.Equal(0, lattice.Size);
        Assert.Equal(0, lattice.Utf8Size);

        lattice.SetText("");
        Assert.Equal(0, lattice.Size);
        Assert.Equal(0, lattice.Utf8Size);
        Assert.Equal("", Str(lattice.Utf8Text));

        lattice.SetText("test");
        Assert.Equal(4, lattice.Size);
        Assert.Equal(4, lattice.Utf8Size);
        Assert.Equal("test", Str(lattice.Utf8Text));
        Assert.Equal("test", Str(lattice.Slice(0)));
        Assert.Equal("est", Str(lattice.Slice(1)));
        Assert.Equal("st", Str(lattice.Slice(2)));
        Assert.Equal("t", Str(lattice.Slice(3)));
        Assert.Equal("t", Str(lattice.Utf8CodePoint(0)));
        Assert.Equal("e", Str(lattice.Utf8CodePoint(1)));
        Assert.Equal("s", Str(lattice.Utf8CodePoint(2)));
        Assert.Equal("t", Str(lattice.Utf8CodePoint(3)));
        Assert.Equal("", Str(lattice.Slice(0, 0)));
        Assert.Equal("t", Str(lattice.Slice(0, 1)));
        Assert.Equal("te", Str(lattice.Slice(0, 2)));
        Assert.Equal("tes", Str(lattice.Slice(0, 3)));
        Assert.Equal("test", Str(lattice.Slice(0, 4)));
        Assert.Equal("", Str(lattice.Slice(1, 1)));
        Assert.Equal("e", Str(lattice.Slice(1, 2)));
        Assert.Equal("es", Str(lattice.Slice(1, 3)));
        Assert.Equal("est", Str(lattice.Slice(1, 4)));
        Assert.Equal("", Str(lattice.Slice(2, 2)));
        Assert.Equal("s", Str(lattice.Slice(2, 3)));
        Assert.Equal("st", Str(lattice.Slice(2, 4)));
        Assert.Equal("", Str(lattice.Slice(3, 3)));
        Assert.Equal("t", Str(lattice.Slice(3, 4)));

        Node bos = lattice.BosNode;
        Node eos = lattice.EosNode;
        Assert.Same(bos, lattice.EndNodes(0)[0]);
        Assert.Same(eos, lattice.BeginNodes(4)[0]);

        lattice.SetText("テストab");
        Assert.Equal(5, lattice.Size);
        Assert.Equal(11, lattice.Utf8Size);
        Assert.Equal("テストab", Str(lattice.Utf8Text));
        Assert.Equal("テストab", Str(lattice.Slice(0)));
        Assert.Equal("ストab", Str(lattice.Slice(1)));
        Assert.Equal("トab", Str(lattice.Slice(2)));
        Assert.Equal("ab", Str(lattice.Slice(3)));
        Assert.Equal("b", Str(lattice.Slice(4)));
        Assert.Equal("テ", Str(lattice.Utf8CodePoint(0)));
        Assert.Equal("ス", Str(lattice.Utf8CodePoint(1)));
        Assert.Equal("ト", Str(lattice.Utf8CodePoint(2)));
        Assert.Equal("a", Str(lattice.Utf8CodePoint(3)));
        Assert.Equal("b", Str(lattice.Utf8CodePoint(4)));
        Assert.Equal("テ", Str(lattice.Slice(0, 1)));
        Assert.Equal("ス", Str(lattice.Slice(1, 2)));
        Assert.Equal("ト", Str(lattice.Slice(2, 3)));
        Assert.Equal("a", Str(lattice.Slice(3, 4)));
        Assert.Equal("b", Str(lattice.Slice(4, 5)));
        Assert.Equal("テスト", Str(lattice.Slice(0, 3)));
        Assert.Equal("スト", Str(lattice.Slice(1, 3)));

        lattice.Clear();
        Assert.Equal(0, lattice.Size);
        Assert.Equal(0, lattice.Utf8Size);
    }

    [Fact]
    public void InsertTest()
    {
        var lattice = new Lattice();
        lattice.SetText("ABあい");

        var node = new Node[7];
        node[0] = lattice.Insert(0, 1);
        node[1] = lattice.Insert(1, 2);
        node[2] = lattice.Insert(2, 3);
        node[3] = lattice.Insert(3, 4);
        node[4] = lattice.Insert(0, 2);
        node[5] = lattice.Insert(1, 3);
        node[6] = lattice.Insert(2, 4);

        for (int repeat = 0; repeat < 2; ++repeat)
        {
            Assert.Equal("A", Str(node[0].Surface));
            Assert.Equal("B", Str(node[1].Surface));
            Assert.Equal("あ", Str(node[2].Surface));
            Assert.Equal("い", Str(node[3].Surface));
            Assert.Equal("AB", Str(node[4].Surface));
            Assert.Equal("Bあ", Str(node[5].Surface));
            Assert.Equal("あい", Str(node[6].Surface));
        }

        Assert.Equal(0, node[0].Begin);
        Assert.Equal(1, node[1].Begin);
        Assert.Equal(2, node[2].Begin);
        Assert.Equal(3, node[3].Begin);
        Assert.Equal(0, node[4].Begin);
        Assert.Equal(1, node[5].Begin);
        Assert.Equal(2, node[6].Begin);

        Assert.Equal(1, node[0].End);
        Assert.Equal(2, node[1].End);
        Assert.Equal(3, node[2].End);
        Assert.Equal(4, node[3].End);
        Assert.Equal(2, node[4].End);
        Assert.Equal(3, node[5].End);
        Assert.Equal(4, node[6].End);

        Assert.Equal(2, lattice.BeginNodes(0).Length);
        Assert.Equal(2, lattice.BeginNodes(1).Length);
        Assert.Equal(2, lattice.BeginNodes(2).Length);
        Assert.Equal(1, lattice.BeginNodes(3).Length);
        Assert.Equal(1, lattice.BeginNodes(4).Length);  // EOS

        Assert.Equal(1, lattice.EndNodes(0).Length);  // BOS
        Assert.Equal(1, lattice.EndNodes(1).Length);
        Assert.Equal(2, lattice.EndNodes(2).Length);
        Assert.Equal(2, lattice.EndNodes(3).Length);
        Assert.Equal(2, lattice.EndNodes(4).Length);

        Assert.Same(node[0], lattice.BeginNodes(0)[0]);
        Assert.Same(node[4], lattice.BeginNodes(0)[1]);
        Assert.Same(node[1], lattice.BeginNodes(1)[0]);
        Assert.Same(node[5], lattice.BeginNodes(1)[1]);
        Assert.Same(node[2], lattice.BeginNodes(2)[0]);
        Assert.Same(node[6], lattice.BeginNodes(2)[1]);
        Assert.Same(node[3], lattice.BeginNodes(3)[0]);
        Assert.Same(lattice.EosNode, lattice.BeginNodes(4)[0]);

        Assert.Same(lattice.BosNode, lattice.EndNodes(0)[0]);
        Assert.Same(node[0], lattice.EndNodes(1)[0]);
        Assert.Same(node[1], lattice.EndNodes(2)[0]);
        Assert.Same(node[4], lattice.EndNodes(2)[1]);
        Assert.Same(node[2], lattice.EndNodes(3)[0]);
        Assert.Same(node[5], lattice.EndNodes(3)[1]);
        Assert.Same(node[3], lattice.EndNodes(4)[0]);
        Assert.Same(node[6], lattice.EndNodes(4)[1]);
    }

    [Fact]
    public void HasNodeTest()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");

        var node = new Node[7];
        node[0] = lattice.Insert(0, 1);
        node[1] = lattice.Insert(0, 2);
        node[2] = lattice.Insert(0, 2);
        node[3] = lattice.Insert(1, 2);
        node[4] = lattice.Insert(1, 3);
        node[5] = lattice.Insert(2, 3);

        {
            List<Node> v = GetNodes(lattice, 0, 1);
            Assert.True(lattice.HasNode(0, 1));
            Assert.Single(v);
            Assert.Same(node[0], v[0]);
        }

        {
            List<Node> v = GetNodes(lattice, 0, 2);
            Assert.True(lattice.HasNode(0, 2));
            Assert.Equal(2, v.Count);
            Assert.Same(node[1], v[0]);
            Assert.Same(node[2], v[1]);
        }

        {
            List<Node> v = GetNodes(lattice, 0, 3);
            Assert.False(lattice.HasNode(0, 3));
            Assert.Empty(v);
        }

        {
            List<Node> v = GetNodes(lattice, 1, 2);
            Assert.True(lattice.HasNode(1, 2));
            Assert.Single(v);
            Assert.Same(node[3], v[0]);
        }
    }

    [Fact]
    public void CloneNodeTest()
    {
        var lattice = new Lattice();
        lattice.SetText(" B");
        Node b = lattice.Insert(0, 1, 2);
        b.AddAttribute(JapaneseNodeAttribute.UnkNode);
        b.AddTag(JapaneseDictionaryTag.Verbatim);
        b.SemioticType = JapaneseSemioticType.DECIMAL;
        Node bClone = lattice.CloneNode(b);
        Assert.Equal(Str(b.Surface), Str(bClone.Surface));
        Assert.True(b.HasAttribute(JapaneseNodeAttribute.UnkNode));
        Assert.True(b.HasTag(JapaneseDictionaryTag.Verbatim));
        Assert.Equal(b.SemioticType, bClone.SemioticType);
    }

    [Fact]
    public void annotation_mismatch_allowed()
    {
        var lattice = new Lattice();
        Assert.False(lattice.AnnotationMismatchAllowed);

        lattice.AnnotationMismatchAllowed = true;
        Assert.True(lattice.AnnotationMismatchAllowed);

        lattice.AnnotationMismatchAllowed = false;
        Assert.False(lattice.AnnotationMismatchAllowed);
    }

    [Fact]
    public void AllocatorTest()
    {
        var lattice = new Lattice();
        var allocator = BaseJapaneseLatticeAllocator.Create<Node>();
        lattice.SetAllocator(allocator);
        Assert.Same(allocator, lattice.MutableAllocator());
    }

    [Fact]
    public void SkipWhitespacesTest()
    {
        var lattice = new Lattice();
        lattice.SetText("AB  C\t D EF");
        Assert.Equal(11, lattice.Size);
        Assert.Equal(0, lattice.SkipWhitespaces(0));    // A
        Assert.Equal(1, lattice.SkipWhitespaces(1));    // B
        Assert.Equal(4, lattice.SkipWhitespaces(2));    // ' '
        Assert.Equal(4, lattice.SkipWhitespaces(3));    // ' '
        Assert.Equal(4, lattice.SkipWhitespaces(4));    // C
        Assert.Equal(7, lattice.SkipWhitespaces(5));    // '\t'
        Assert.Equal(7, lattice.SkipWhitespaces(6));    // ' '
        Assert.Equal(7, lattice.SkipWhitespaces(7));    // D
        Assert.Equal(9, lattice.SkipWhitespaces(8));    // ' '
        Assert.Equal(9, lattice.SkipWhitespaces(9));    // E
        Assert.Equal(10, lattice.SkipWhitespaces(10));  // F

        Assert.Equal(0, lattice.SkipWhitespacesBackward(0));    // A
        Assert.Equal(1, lattice.SkipWhitespacesBackward(1));    // B
        Assert.Equal(1, lattice.SkipWhitespacesBackward(2));    // ' '
        Assert.Equal(1, lattice.SkipWhitespacesBackward(3));    // ' '
        Assert.Equal(4, lattice.SkipWhitespacesBackward(4));    // C
        Assert.Equal(4, lattice.SkipWhitespacesBackward(5));    // '\t'
        Assert.Equal(4, lattice.SkipWhitespacesBackward(6));    // ' '
        Assert.Equal(7, lattice.SkipWhitespacesBackward(7));    // D
        Assert.Equal(7, lattice.SkipWhitespacesBackward(8));    // ' '
        Assert.Equal(9, lattice.SkipWhitespacesBackward(9));    // E
        Assert.Equal(10, lattice.SkipWhitespacesBackward(10));  // F
    }

    [Fact]
    public void Utf8ByteOffsetsTest()
    {
        var lattice = new Lattice();
        lattice.SetText(" Google テスト");

        Node node;

        // " Google"
        node = lattice.Insert(0, 7);
        Assert.Equal(0, lattice.Utf8OffsetBegin(node));
        Assert.Equal(1, lattice.Utf8OffsetBeginExcludingLeadingWhitespace(node));
        Assert.Equal(7, lattice.Utf8OffsetEnd(node));

        // "Google"
        node = lattice.Insert(1, 7);
        Assert.Equal(1, lattice.Utf8OffsetBegin(node));
        Assert.Equal(1, lattice.Utf8OffsetBeginExcludingLeadingWhitespace(node));
        Assert.Equal(7, lattice.Utf8OffsetEnd(node));

        // " テスト"
        node = lattice.Insert(7, 11);
        Assert.Equal(7, lattice.Utf8OffsetBegin(node));
        Assert.Equal(8, lattice.Utf8OffsetBeginExcludingLeadingWhitespace(node));
        Assert.Equal(17, lattice.Utf8OffsetEnd(node));  // 7+3*3+1

        // "テスト"
        node = lattice.Insert(8, 11);
        Assert.Equal(8, lattice.Utf8OffsetBegin(node));
        Assert.Equal(8, lattice.Utf8OffsetBeginExcludingLeadingWhitespace(node));
        Assert.Equal(17, lattice.Utf8OffsetEnd(node));
    }

    [Fact]
    public void FindLongestSemioticNodeBeginAtTest()
    {
        var lattice = new Lattice();
        lattice.SetText("1/3");

        Node node;
        node = lattice.Insert(0, 3);
        Assert.Null(lattice.FindLongestSemioticNodeBeginAt(0));

        node = lattice.Insert(0, 1);
        node.SemioticType = JapaneseSemioticType.INTEGER;
        Assert.Same(node, lattice.FindLongestSemioticNodeBeginAt(0));

        node = lattice.Insert(0, 3);
        node.SemioticType = JapaneseSemioticType.FRACTION;
        Assert.Same(node, lattice.FindLongestSemioticNodeBeginAt(0));
    }

    [Fact]
    public void DeleteNodesTest()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");
        List<Node> nodes =
        [
            lattice.Insert(0, 1), lattice.Insert(0, 2), lattice.Insert(0, 3),
            lattice.Insert(1, 2), lattice.Insert(1, 3), lattice.Insert(2, 3),
        ];
        lattice.DeleteNodes(nodes);
        Assert.Equal("", lattice.DebugString());
    }

    [Fact]
    public void BoudnaryConstraintTest()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");
        Assert.Equal(BoundaryConstraintType.BoundarySplit, lattice.GetBoundaryConstraint(0));
        Assert.Equal(BoundaryConstraintType.BoundaryAny, lattice.GetBoundaryConstraint(1));
        Assert.Equal(BoundaryConstraintType.BoundaryAny, lattice.GetBoundaryConstraint(2));
        Assert.Equal(BoundaryConstraintType.BoundarySplit, lattice.GetBoundaryConstraint(3));

        lattice.SetBoundaryConstraint(1, BoundaryConstraintType.BoundaryJoin);
        lattice.SetBoundaryConstraint(2, BoundaryConstraintType.BoundarySplit);
        Assert.Equal(BoundaryConstraintType.BoundarySplit, lattice.GetBoundaryConstraint(0));
        Assert.Equal(BoundaryConstraintType.BoundaryJoin, lattice.GetBoundaryConstraint(1));
        Assert.Equal(BoundaryConstraintType.BoundarySplit, lattice.GetBoundaryConstraint(2));
        Assert.Equal(BoundaryConstraintType.BoundarySplit, lattice.GetBoundaryConstraint(3));
    }

    [Fact]
    public void RemoveNodesWithInvalidBoundaryTest()
    {
        var lattice = new Lattice();
        lattice.SetText("abc");

        List<Node> nodes =
        [
            lattice.Insert(0, 1), lattice.Insert(0, 2), lattice.Insert(0, 3),
            lattice.Insert(1, 2), lattice.Insert(1, 3), lattice.Insert(2, 3),
        ];

        lattice.SetBoundaryConstraint(1, BoundaryConstraintType.BoundaryJoin);
        lattice.SetBoundaryConstraint(2, BoundaryConstraintType.BoundarySplit);
        lattice.RemoveNodesWithInvalidBoundary();

        Assert.True(nodes[0].HasAttribute(JapaneseNodeAttribute.InvalidNode));
        Assert.False(nodes[1].HasAttribute(JapaneseNodeAttribute.InvalidNode));
        Assert.True(nodes[2].HasAttribute(JapaneseNodeAttribute.InvalidNode));
        Assert.True(nodes[3].HasAttribute(JapaneseNodeAttribute.InvalidNode));
        Assert.True(nodes[4].HasAttribute(JapaneseNodeAttribute.InvalidNode));
        Assert.False(nodes[5].HasAttribute(JapaneseNodeAttribute.InvalidNode));
    }
}
