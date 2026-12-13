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

// C# port of subako_nlp/text_lattice/viterbi_decoder_test.cc.
//
// Float literals are written as `(float)<double literal>` to reproduce the C++
// double -> float conversions exactly.

using System.Text;
using Subako.Nlp.TextLattice;

namespace Subako.Nlp.Tests.TextLattice;

file class TestNode : TextLatticeViterbiDecoderNodeData
{
    public string Pron = "";
    public float Score;

    // Decoding control attributes.
    public bool AnnotationMismatch;
    public bool AnnotationInserted;

    public bool IsAnnotationMismatch() => AnnotationMismatch;

    public bool IsAnnotationInserted() => AnnotationInserted;

    public override void Clear()
    {
        base.Clear();
        Pron = "";
        Score = 0;
        AnnotationMismatch = AnnotationInserted = false;
    }

    public override string DebugString() =>
        $"TestNode({Begin}, {End}, {Encoding.UTF8.GetString(Surface.Span)}, {Pron})";

    public override string ToString() => DebugString();
}

file sealed class TestNodeWithPrevConstraints : TestNode
{
}

file class TestLattice : TextLattice<TestNode>
{
    public TestNode Insert(int begin, int end, string pron, float score)
    {
        TestNode result = Insert(begin, end);
        result.Pron = pron;
        result.Score = score;
        return result;
    }

    public void SetAnnotationMismatchAllowed(bool value) => AnnotationMismatchAllowed = value;

    public void SetAnnotationInsertedAllowed(bool value) => AnnotationInsertedAllowed = value;

    public override bool IsNodeAllowed(TestNode node) =>
        !((!AnnotationMismatchAllowed && node.IsAnnotationMismatch()) ||
          (!AnnotationInsertedAllowed && node.IsAnnotationInserted()));

    public bool AnnotationMismatchAllowed;
    public bool AnnotationInsertedAllowed = true;
}

file sealed class TestLatticeWithPrevConstraints : TextLatticeWithPrevConstraints<TestNodeWithPrevConstraints>
{
}

file sealed class CustomEdgeConstraintLattice : TextLatticeWithCustomEdgeConstraint<TestNode>
{
    protected override bool HasCustomEdge(TestNode lnode, TestNode rnode)
    {
        if (lnode == BosNode || rnode == EosNode)
        {
            return true;
        }
        return lnode.Pron == rnode.Pron;
    }

    public TestNode Insert(int begin, int end, string pron, float score)
    {
        TestNode result = Insert(begin, end);
        result.Pron = pron;
        result.Score = score;
        return result;
    }
}

file readonly record struct TestConstraintState(int Value) : ITextLatticeConstraintState
{
    public bool IsClosedSetEligible => true;
}

// C++ tracks how many instances are alive; in C# all instances are equal and
// the number of states held by the search is observed through the decoder's
// diagnostics (hypothesis pool capacity + closed set size).
file readonly struct LiveCountedState : ITextLatticeConstraintState, IEquatable<LiveCountedState>
{
    public bool IsClosedSetEligible => true;

    public bool Equals(LiveCountedState other) => true;

    public override bool Equals(object? obj) => obj is LiveCountedState;

    public override int GetHashCode() => 0;
}

file static class Helpers
{
    public static float RightNodeScore(TestNode lnode, TestNode rnode) => rnode.Score;

    public static float RightNodeScore(TestNodeWithPrevConstraints lnode, TestNodeWithPrevConstraints rnode) =>
        rnode.Score;

    // Returns nodes exactly at the span of [begin, end).
    public static List<TNode> GetNodes<TNode>(ReadOnlyTextLattice<TNode> lattice, int begin, int end)
        where TNode : TextLatticeNode
    {
        var results = new List<TNode>();
        foreach (TNode node in lattice.BeginNodes(begin))
        {
            if (node.End == end)
            {
                results.Add(node);
            }
        }
        return results;
    }

    public static string Surface(TextLatticeNode node) => Encoding.UTF8.GetString(node.Surface.Span);

    // The live-state count of the C++ tests: one state per pooled hypothesis
    // slot plus the closed set entries.
    public static int MaxLiveStates() =>
        TextLatticeViterbiDecoderDiagnostics.LastHypothesisPoolCapacity +
        TextLatticeViterbiDecoderDiagnostics.LastClosedSetSize;
}

public class VirterbiDecoderTest
{
    [Fact]
    public void DecodeTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("家入レオ");

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        Assert.Empty(decoder.Decode(lattice));
        Assert.True(lattice.EachBeginNode().IsEmpty);

        lattice.Insert(0, 1).Score = (float)0.1;
        lattice.Insert(1, 2).Score = (float)0.1;
        lattice.Insert(2, 3).Score = (float)0.1;
        lattice.Insert(3, 4).Score = (float)0.1;
        lattice.Insert(0, 2).Score = (float)1.0;
        lattice.Insert(2, 4).Score = (float)1.0;
        lattice.Insert(0, 3).Score = (float)-1.0;
        lattice.Insert(1, 3).Score = (float)-1.0;

        {
            List<TestNode> v = decoder.Decode(lattice);
            Assert.Equal(2, v.Count);
            Assert.Equal("家入", Helpers.Surface(v[0]));
            Assert.Equal("レオ", Helpers.Surface(v[1]));
        }

        // The node has partial annotation and request a partial decoding.
        lattice.SetAnnotationMismatchAllowed(false);

        {
            Helpers.GetNodes(lattice, 0, 2)[0].AnnotationMismatch = true;
            List<TestNode> v = decoder.Decode(lattice);
            Assert.Equal(3, v.Count);
            Assert.Equal("家", Helpers.Surface(v[0]));
            Assert.Equal("入", Helpers.Surface(v[1]));
            Assert.Equal("レオ", Helpers.Surface(v[2]));
        }

        {
            Helpers.GetNodes(lattice, 2, 4)[0].AnnotationMismatch = true;
            List<TestNode> v = decoder.Decode(lattice);
            Assert.Equal(4, v.Count);
            Assert.Equal("家", Helpers.Surface(v[0]));
            Assert.Equal("入", Helpers.Surface(v[1]));
            Assert.Equal("レ", Helpers.Surface(v[2]));
            Assert.Equal("オ", Helpers.Surface(v[3]));
        }

        {
            Helpers.GetNodes(lattice, 0, 1)[0].AnnotationMismatch = true;
            List<TestNode> v = decoder.Decode(lattice);
            Assert.Equal(2, v.Count);
            Assert.Equal("家入レ", Helpers.Surface(v[0]));
            Assert.Equal("オ", Helpers.Surface(v[1]));
        }

        {
            Helpers.GetNodes(lattice, 0, 3)[0].AnnotationMismatch = true;
            List<TestNode> v = decoder.Decode(lattice);
            Assert.Empty(v);
        }

        // request a full decoding.
        {
            lattice.SetAnnotationMismatchAllowed(true);
            List<TestNode> v = decoder.Decode(lattice);
            Assert.Equal(2, v.Count);
            Assert.Equal("家入", Helpers.Surface(v[0]));
            Assert.Equal("レオ", Helpers.Surface(v[1]));
        }

        // Override scoring function.
        {
            var decoderShorterIsBetter = new TextLatticeViterbiDecoder<TestNode>(
                (lnode, rnode) =>
                {
                    // shorter word is better.
                    if (lnode.SurfaceSize == 3 && rnode.SurfaceSize == 3)
                    {
                        return 10;
                    }
                    return 0;
                });

            List<TestNode> v = decoderShorterIsBetter.Decode(lattice);
            Assert.Equal(4, v.Count);
            Assert.Equal("家", Helpers.Surface(v[0]));
            Assert.Equal("入", Helpers.Surface(v[1]));
            Assert.Equal("レ", Helpers.Surface(v[2]));
            Assert.Equal("オ", Helpers.Surface(v[3]));
        }

        {
            var decoderLongerIsBetter = new TextLatticeViterbiDecoder<TestNode>(
                (lnode, rnode) =>
                {
                    // longer word is better.
                    if (lnode.SurfaceSize > 3 && rnode.SurfaceSize > 3)
                    {
                        return 10;
                    }
                    return 0;
                });

            List<TestNode> v = decoderLongerIsBetter.Decode(lattice);
            Assert.Equal(2, v.Count);
            Assert.Equal("家入", Helpers.Surface(v[0]));
            Assert.Equal("レオ", Helpers.Surface(v[1]));
        }

        Assert.Equal(8, lattice.EachBeginNode().Count);
    }

    [Fact]
    public void NBestTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("ABC");

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        Assert.Empty(decoder.Decode(lattice));
        Assert.True(lattice.EachBeginNode().IsEmpty);

        lattice.Insert(0, 1).Score = (float)0.1;
        lattice.Insert(1, 2).Score = (float)0.2;
        lattice.Insert(2, 3).Score = (float)0.3;
        lattice.Insert(0, 2).Score = (float)0.1;
        lattice.Insert(1, 3).Score = (float)0.2;
        lattice.Insert(0, 3).Score = (float)0.0;

        {
            List<List<TestNode>> v = decoder.NBest(lattice, 4);
            Assert.Equal(4, v.Count);

            Assert.Equal("A", Helpers.Surface(v[0][0]));
            Assert.Equal("B", Helpers.Surface(v[0][1]));
            Assert.Equal("C", Helpers.Surface(v[0][2]));

            Assert.Equal("AB", Helpers.Surface(v[1][0]));
            Assert.Equal("C", Helpers.Surface(v[1][1]));

            Assert.Equal("A", Helpers.Surface(v[2][0]));
            Assert.Equal("BC", Helpers.Surface(v[2][1]));

            Assert.Equal("ABC", Helpers.Surface(v[3][0]));
        }
    }

    [Fact]
    public void DecodeWithPathConstraintTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("ABC");

        lattice.Insert(0, 1).Score = (float)0.1;
        lattice.Insert(1, 2).Score = (float)0.2;
        lattice.Insert(2, 3).Score = (float)0.3;
        lattice.Insert(0, 2).Score = (float)0.1;
        lattice.Insert(1, 3).Score = (float)0.2;
        lattice.Insert(0, 3).Score = (float)0.0;

        static bool Constraint(ReadOnlySpan<TestNode> path)
        {
            foreach (TestNode node in path)
            {
                if (Helpers.Surface(node) == "AB")
                {
                    return true;
                }
            }
            return false;
        }

        List<TestNode> path = TextLatticeViterbiDecoder<TestNode>.DecodeWithPathConstraint(
            lattice, Helpers.RightNodeScore, Constraint, 10);

        Assert.NotEmpty(path);
        Assert.Equal(2, path.Count);
        Assert.Equal("AB", Helpers.Surface(path[0]));
        Assert.Equal("C", Helpers.Surface(path[1]));
    }

    [Fact]
    public void NBestEdgeConstraintsTest()
    {
        var lattice = new TestLatticeWithPrevConstraints();
        lattice.SetText("ABC");
        lattice.Insert(0, 1).Score = 1;                                 // A
        lattice.Insert(1, 2).Score = 1;                                 // B
        TestNodeWithPrevConstraints abNode = lattice.Insert(0, 2);  // AB
        abNode.Score = 1;
        TestNodeWithPrevConstraints cNode = lattice.Insert(2, 3);  // C
        cNode.Score = 1;
        lattice.AddConstraint(abNode, cNode);

        // There is no A -> B -> C path because there is no edge from C to B.
        var decoder = new TextLatticeViterbiDecoder<TestNodeWithPrevConstraints>(Helpers.RightNodeScore);
        List<List<TestNodeWithPrevConstraints>> paths = decoder.NBest(lattice, 10);

        Assert.Equal([[abNode, cNode]], paths);
    }
}

public class ViterbiDecoderTest
{
    [Fact]
    public void NBest2RegressionTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("岐阜県幼児遊び場");
        TestNode gifu = lattice.Insert(0, 2, "ぎふ", (float)-4.14205);         // 岐阜
        TestNode ken = lattice.Insert(2, 3, "けん", (float)-1.30315);          // 県
        TestNode agata = lattice.Insert(2, 3, "あがた", (float)-2.80418);      // 県
        TestNode youji = lattice.Insert(3, 5, "ようじ", (float)-5.35886);      //  幼児
        TestNode asobiba = lattice.Insert(5, 8, "あそびば", (float)-7.40105);  // 遊び場

        lattice.Insert(0, 1, "き", (float)-4.65334);      // 岐
        lattice.Insert(0, 1, "ふなど", (float)-5.59771);  // 岐
        lattice.Insert(1, 2, "おか", (float)-5.35142);    // 阜

        lattice.Insert(3, 4, "よう", (float)-5.19911);    // 幼
        lattice.Insert(3, 4, "おさな", (float)-5.01844);  // 幼
        lattice.Insert(4, 5, "こ", (float)-4.76795);      // 児
        lattice.Insert(4, 5, "ご", (float)-5.12166);      // 児
        lattice.Insert(4, 5, "じ", (float)-4.51186);      // 児

        lattice.Insert(5, 7, "あそび", (float)-5.59536);  // 遊び
        lattice.Insert(5, 7, "すさび", (float)-8.19654);  // 遊び
        lattice.Insert(5, 6, "ゆう", (float)-4.51805);    // 遊
        lattice.Insert(6, 7, "び", (float)-6.47713);      // び

        lattice.Insert(7, 8, "ば", (float)-4.87376);      // 場
        lattice.Insert(7, 8, "じょう", (float)-6.38137);  // 場

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        Assert.Equal([[gifu, ken, youji, asobiba], [gifu, agata, youji, asobiba]], decoder.NBest(lattice, 2));
    }
}

public class LatticeTest
{
    [Fact]
    public void DecodeFromIncompleteLatticeTest()
    {
        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        {
            var lattice = new TestLattice();
            lattice.SetText("ABC");
            Assert.Empty(decoder.Decode(lattice));

            lattice.Insert(0, 1);
            Assert.Empty(decoder.Decode(lattice));

            lattice.Insert(1, 2);
            lattice.Insert(2, 3);
            Assert.NotEmpty(decoder.Decode(lattice));
        }

        {
            var lattice = new TestLattice();
            lattice.SetText("ABC");
            Assert.Empty(decoder.Decode(lattice));

            // [1,2) is incomplete, but there is at least one path
            // from bos to eos.
            lattice.Insert(0, 2);
            lattice.Insert(1, 2);
            lattice.Insert(2, 3);
            Assert.NotEmpty(decoder.Decode(lattice));
        }
    }

    [Fact]
    public void DecodeDisconnectedFromBosTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("The");

        TestNode theNode = lattice.Insert(0, 3);  // The
        lattice.Insert(1, 3);                     // he

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        Assert.Equal([theNode], decoder.Decode(lattice));
    }

    [Fact]
    public void DecodeDisconnectedFromBosOutOfOrderTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("The");

        lattice.Insert(1, 3);                     // he
        TestNode theNode = lattice.Insert(0, 3);  // The

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        Assert.Equal([theNode], decoder.Decode(lattice));
    }

    [Fact]
    public void PrevConstraintsTest()
    {
        var lattice = new TestLatticeWithPrevConstraints();
        lattice.SetText("ABCD");
        TestNodeWithPrevConstraints bestLnode = lattice.Insert(0, 1);
        bestLnode.Score = 10;

        TestNodeWithPrevConstraints allowedLnode = lattice.Insert(0, 1);
        allowedLnode.Score = 1;

        TestNodeWithPrevConstraints rnode = lattice.Insert(1, 4);

        var decoder = new TextLatticeViterbiDecoder<TestNodeWithPrevConstraints>(Helpers.RightNodeScore);

        // Without constraints, best_lnode has a better score
        Assert.Equal([bestLnode, rnode], decoder.Decode(lattice));

        // When best_lnode is disallowed, we choose allowed_lnode instead.
        lattice.AddConstraint(allowedLnode, rnode);
        Assert.Equal([allowedLnode, rnode], decoder.Decode(lattice));
    }

    [Fact]
    public void PrevConstraintsEosTest()
    {
        var lattice = new TestLatticeWithPrevConstraints();
        lattice.SetText("A");
        TestNodeWithPrevConstraints bestLnode = lattice.Insert(0, 1);
        bestLnode.Score = 10;

        TestNodeWithPrevConstraints allowedLnode = lattice.Insert(0, 1);
        allowedLnode.Score = 1;

        // Without constraints, best_lnode has a better score
        var decoder = new TextLatticeViterbiDecoder<TestNodeWithPrevConstraints>(Helpers.RightNodeScore);
        Assert.Equal([bestLnode], decoder.Decode(lattice));

        // When best_lnode is disallowed, we choose allowed_lnode instead.
        lattice.AddConstraint(allowedLnode, lattice.EosNode);
        Assert.Equal([allowedLnode], decoder.Decode(lattice));
    }

    [Fact]
    public void AnnotationInsertedAllowedTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("A");
        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        {
            TestNode node = lattice.Insert(0, 1);
            node.AnnotationInserted = true;
            Assert.NotEmpty(decoder.Decode(lattice));
            lattice.SetAnnotationInsertedAllowed(false);
            Assert.Empty(decoder.Decode(lattice));
        }

        // Setting a new sentence should not reset decoding settings.
        lattice.SetText("B");
        {
            TestNode node = lattice.Insert(0, 1);
            node.AnnotationInserted = true;
            Assert.Empty(decoder.Decode(lattice));
        }
    }
}

public class CustomEdgeConstraintLatticeTest
{
    [Fact]
    public void DecodeTest()
    {
        var lattice = new CustomEdgeConstraintLattice();
        lattice.SetText("ABC");

        // Group X (pron = "X"):
        TestNode node01X = lattice.Insert(0, 1, "X", (float)10.0);
        TestNode node12X = lattice.Insert(1, 2, "X", (float)10.0);
        TestNode node23X = lattice.Insert(2, 3, "X", (float)1.0);

        // Group Y (pron = "Y"):
        TestNode node01Y = lattice.Insert(0, 1, "Y", (float)5.0);
        TestNode node12Y = lattice.Insert(1, 2, "Y", (float)5.0);
        TestNode node23Y = lattice.Insert(2, 3, "Y", (float)20.0);

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);

        // Under custom edge constraint, the best valid path must be Y -> Y -> Y.
        // The higher scoring mismatched paths (e.g. X -> X -> Y with score 40.0)
        // are not allowed.
        Assert.Equal([node01Y, node12Y, node23Y], decoder.Decode(lattice));

        // We can also verify NBest returns paths in the correct order:
        // 1st: Y -> Y -> Y (score = 30)
        // 2nd: X -> X -> X (score = 21)
        List<List<TestNode>> paths = decoder.NBest(lattice, 2);
        Assert.Equal(2, paths.Count);
        Assert.Equal([node01Y, node12Y, node23Y], paths[0]);
        Assert.Equal([node01X, node12X, node23X], paths[1]);
    }
}

public class TextLatticeViterbiDecoderTest
{
    [Fact]
    public void DecodeWithConstrainedSearchTest()
    {
        var lattice = new TestLattice();
        lattice.SetText("ABC");

        // Path 1 (high score, but violates constraint): Insert A (score 10),
        // Insert A (score 10) -> total 20
        lattice.Insert(0, 1, "A", (float)10.0);
        lattice.Insert(1, 3, "A", (float)10.0);

        // Path 2 (lower score, but satisfies constraint): node_0_2_c (score 5),
        // node_2_3_d (score 5) -> total 10
        TestNode node02C = lattice.Insert(0, 2, "C", (float)5.0);
        TestNode node23D = lattice.Insert(2, 3, "C", (float)5.0);

        // Constraint search: require the path to have exactly two nodes,
        // where the first node ends at 2 (spanning [0, 2]).
        // TState is an integer representing how many nodes remain to be matched from
        // the right: 2, then 1, then 0.
        var initialState = new TestConstraintState(2);

        static bool Transition(TestNode lnode, TextLatticeViterbiPathToEnd<TestNode, TestConstraintState> pathToEnd,
                               out TestConstraintState newState)
        {
            TestConstraintState state = pathToEnd.Front.State;
            newState = default;
            if (state.Value == 2)
            {
                if (lnode.Begin == 2 && lnode.End == 3)
                {
                    newState = new(1);
                    return true;
                }
                return false;
            }
            if (state.Value == 1)
            {
                if (lnode.Begin == 0 && lnode.End == 2)
                {
                    newState = new(0);
                    return true;
                }
                return false;
            }
            if (state.Value == 0)
            {
                if (lnode.End == 0)
                {
                    newState = new(0);
                    return true;
                }
                return false;
            }
            return false;
        }

        List<TestNode> path = TextLatticeViterbiDecoder<TestNode>.DecodeWithConstrainedSearch(
            lattice, Helpers.RightNodeScore, initialState, Transition, state => state.Value == 0);

        Assert.Equal([node02C, node23D], path);
    }

    [Fact]
    public void DecodeWithConstrainedSearchPassesPathToEnd()
    {
        var lattice = new TestLattice();
        lattice.SetText("ABC");

        lattice.Insert(0, 1, "A", (float)10.0);
        lattice.Insert(1, 3, "B", (float)10.0);
        TestNode node02C = lattice.Insert(0, 2, "C", (float)5.0);
        TestNode node23D = lattice.Insert(2, 3, "D", (float)5.0);

        // Transition function uses `pathToEnd` to inspect the predecessor node.
        // Constrain the search to choose path 2 by checking that when transitioning
        // to a node ending at 2, its predecessor in `pathToEnd` is node_2_3_d.
        bool Transition(TestNode lnode, TextLatticeViterbiPathToEnd<TestNode, TestConstraintState> pathToEnd,
                        out TestConstraintState newState)
        {
            TestConstraintState state = pathToEnd.Front.State;
            newState = default;
            if (state.Value == 2)
            {
                if (lnode == node23D)
                {
                    newState = new(1);
                    return true;
                }
                return false;
            }
            if (state.Value == 1)
            {
                if (lnode == node02C && !pathToEnd.IsEmpty && pathToEnd.Front.Node == node23D)
                {
                    // Also verify range-for iteration yields the expected nodes and states.
                    var visitedNodes = new List<TestNode>();
                    foreach (TextLatticeViterbiPathToEnd<TestNode, TestConstraintState>.PathState s in pathToEnd)
                    {
                        visitedNodes.Add(s.Node);
                    }
                    Assert.NotEmpty(visitedNodes);
                    Assert.Same(node23D, visitedNodes[0]);

                    foreach (TextLatticeViterbiPathToEnd<TestNode, TestConstraintState>.PathState s in pathToEnd)
                    {
                        Assert.NotNull(s.Node);
                        Assert.True(s.State.Value >= 0);
                    }
                    newState = new(0);
                    return true;
                }
                return false;
            }
            if (state.Value == 0)
            {
                if (lnode.End == 0)
                {
                    newState = new(0);
                    return true;
                }
                return false;
            }
            return false;
        }

        List<TestNode> path = TextLatticeViterbiDecoder<TestNode>.DecodeWithConstrainedSearch(
            lattice, Helpers.RightNodeScore, new TestConstraintState(2), Transition, state => state.Value == 0);

        Assert.Equal([node02C, node23D], path);
    }

    [Fact]
    public void DecodeWithConstrainedSearchUnsatisfiableIsBounded()
    {
        const int kMaxHypotheses = TextLatticeViterbiDecoder<TestNode>.MaxConstrainedSearchHypotheses;

        // Nodes of length 1 and 2 at every position give Fibonacci(60) paths.
        const int kTextLength = 60;
        var lattice = new TestLattice();
        lattice.SetText(new string('a', kTextLength));
        for (int i = 0; i < kTextLength; ++i)
        {
            lattice.Insert(i, i + 1, "a", (float)1.0);
            if (i + 2 <= kTextLength)
            {
                lattice.Insert(i, i + 2, "aa", (float)1.0);
            }
        }

        // The constraint is never satisfied. Past 2 * kMaxHypotheses, every
        // expansion is pruned so that an unbounded search still terminates.
        long numTransitions = 0;
        bool Transition(TestNode lnode, TextLatticeViterbiPathToEnd<TestNode, TestConstraintState> pathToEnd,
                        out TestConstraintState newState)
        {
            newState = default;
            if (++numTransitions > 2L * kMaxHypotheses)
            {
                return false;
            }
            newState = pathToEnd.Front.State;
            return true;
        }

        Assert.Empty(TextLatticeViterbiDecoder<TestNode>.DecodeWithConstrainedSearch(
            lattice, Helpers.RightNodeScore, new TestConstraintState(0), Transition, state => false));
        Assert.True(numTransitions <= kMaxHypotheses);
    }

    [Fact]
    public void DecodeWithConstrainedSearchFreesPrunedHypotheses()
    {
        const int kMaxHypotheses = TextLatticeViterbiDecoder<TestNode>.MaxConstrainedSearchHypotheses;

        const int kTextLength = 60;
        var lattice = new TestLattice();
        lattice.SetText(new string('a', kTextLength));
        for (int i = 0; i < kTextLength; ++i)
        {
            lattice.Insert(i, i + 1, "a", (float)1.0);
            if (i + 2 <= kTextLength)
            {
                lattice.Insert(i, i + 2, "aa", (float)1.0);
            }
        }

        static bool Transition(TestNode lnode, TextLatticeViterbiPathToEnd<TestNode, LiveCountedState> pathToEnd,
                               out LiveCountedState newState)
        {
            newState = pathToEnd.Front.State;
            return true;
        }

        Assert.Empty(TextLatticeViterbiDecoder<TestNode>.DecodeWithConstrainedSearch(
            lattice, Helpers.RightNodeScore, new LiveCountedState(), Transition, state => false));
        // Hypotheses dropped from the agenda must be freed rather than kept until
        // the search ends, which would keep all `kMaxHypotheses` alive.
        Assert.True(Helpers.MaxLiveStates() < kMaxHypotheses / 2);
        // (C++ also checks that no state outlives the search: the pool is
        // garbage collected in C#.)
    }

    [Fact]
    public void DecodeWithConstrainedSearchImmediatelyReclaimsDeadEnds()
    {
        // Construct a lattice where a valid path exists, but many dead-end branches
        // with higher scores are explored first and pruned by transition().
        const int kTextLength = 30;
        var lattice = new TestLattice();
        lattice.SetText(new string('a', kTextLength));
        for (int i = 0; i < kTextLength; ++i)
        {
            lattice.Insert(i, i + 1, "a", (float)1.0);
            // Add parallel candidate edges with higher scores so A* explores them
            // first.
            if (i + 2 <= kTextLength)
            {
                lattice.Insert(i, i + 2, "aa", (float)2.0);
            }
        }

        // Reject all "aa" nodes (span length 2) in transition.
        int deadEnds = 0;
        bool Transition(TestNode lnode, TextLatticeViterbiPathToEnd<TestNode, LiveCountedState> pathToEnd,
                        out LiveCountedState newState)
        {
            newState = default;
            if (lnode.End - lnode.Begin == 2)
            {
                ++deadEnds;
                return false;
            }
            newState = pathToEnd.Front.State;
            return true;
        }

        List<TestNode> path = TextLatticeViterbiDecoder<TestNode>.DecodeWithConstrainedSearch(
            lattice, Helpers.RightNodeScore, new LiveCountedState(), Transition, state => true);

        Assert.Equal(kTextLength, path.Count);
        Assert.True(deadEnds > 20);
        // Because dead-end branches are reaped immediately via intrusive ref counts,
        // hypotheses are recycled from the pool freelist and stay within the initial
        // chunk allocation rather than growing with the total number of dead ends.
        Assert.True(Helpers.MaxLiveStates() <= 1100);
    }

    [Fact]
    public void NBestLargeLatticeReclaimsHypotheses()
    {
        const int kTextLength = 20;
        string text = new('a', kTextLength);
        var lattice = new TestLattice();
        lattice.SetText(text);
        for (int i = 0; i < kTextLength; ++i)
        {
            lattice.Insert(i, i + 1, "a", (float)1.0);
            if (i + 2 <= kTextLength)
            {
                lattice.Insert(i, i + 2, "aa", (float)1.5);
            }
        }

        var decoder = new TextLatticeViterbiDecoder<TestNode>(Helpers.RightNodeScore);
        List<List<TestNode>> paths = decoder.NBest(lattice, 50);
        Assert.Equal(50, paths.Count);
    }

    [Fact]
    public void DecodeWithPathConstraintMultipleTries()
    {
        const int kTextLength = 4;
        string text = new('a', kTextLength);
        var lattice = new TestLattice();
        lattice.SetText(text);
        for (int i = 0; i < kTextLength; ++i)
        {
            lattice.Insert(i, i + 1, "a", (float)1.0);
            if (i + 2 <= kTextLength)
            {
                lattice.Insert(i, i + 2, "aa", (float)3.0);
            }
        }

        // Require path to only have nodes of length 1 ("a"), forcing it to reject
        // the higher-scoring "aa" paths across multiple tries before finding
        // the all-"a" path.
        int triesCount = 0;
        bool Constraint(ReadOnlySpan<TestNode> path)
        {
            ++triesCount;
            foreach (TestNode node in path)
            {
                if (Helpers.Surface(node) != "a")
                {
                    return false;
                }
            }
            return true;
        }

        List<TestNode> path = TextLatticeViterbiDecoder<TestNode>.DecodeWithPathConstraint(
            lattice, Helpers.RightNodeScore, Constraint, 10);
        Assert.Equal(kTextLength, path.Count);
        Assert.True(triesCount > 1);
        foreach (TestNode node in path)
        {
            Assert.Equal("a", Helpers.Surface(node));
        }
    }

    [Fact]
    public void DecodeWithConstrainedSearchPrunesDuplicateStates()
    {
        // Construct a diamond lattice where two different branches reach an
        // intermediate node with the same constraint state:
        //   EOS -> [3, 4] -> [2, 3] (branch A, high score) -> [1, 2] -> [0, 1]
        //                 -> [2, 3] (branch B, low score)  -> [1, 2] -> [0, 1]
        var lattice = new TestLattice();
        lattice.SetText("ABCD");

        TestNode node01 = lattice.Insert(0, 1, "A", (float)1.0);
        TestNode node12 = lattice.Insert(1, 2, "B", (float)1.0);
        TestNode node23High = lattice.Insert(2, 3, "C1", (float)20.0);
        lattice.Insert(2, 3, "C2", (float)5.0);
        TestNode node34 = lattice.Insert(3, 4, "D", (float)1.0);

        int node01Transitions = 0;
        bool Transition(TestNode lnode, TextLatticeViterbiPathToEnd<TestNode, TestConstraintState> pathToEnd,
                        out TestConstraintState newState)
        {
            if (lnode == node01)
            {
                ++node01Transitions;
            }
            newState = new(0);
            return true;
        }

        List<TestNode> path = TextLatticeViterbiDecoder<TestNode>.DecodeWithConstrainedSearch(
            lattice, Helpers.RightNodeScore, new TestConstraintState(0), Transition, state => true);

        Assert.Equal([node01, node12, node23High, node34], path);
        // node_1_2 was popped and expanded from branch A; when branch B subsequently
        // reaches node_1_2, it is pruned by the closed set so node_0_1 is not
        // transitioned a second time.
        Assert.Equal(1, node01Transitions);
    }
}
