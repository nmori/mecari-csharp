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

// C# port of subako_nlp/text_lattice/lattice_viz_test.cc.

using System.Text;
using Subako.Nlp.TextLattice;

namespace Subako.Nlp.Tests.TextLattice;

public class LatticeVizTest
{
    private sealed class TestLattice : TextLattice<TextLatticeNode>
    {
    }

    private sealed class TestNodeWithConstraints : TextLatticeNode
    {
    }

    private sealed class TestConstrainedLattice : TextLatticeWithPrevConstraints<TestNodeWithConstraints>
    {
    }

    // Custom node with DebugAttributes to test default node tooltip.
    private sealed class NodeWithDebugAttributes : TextLatticeNode
    {
        public override void DebugAttributes(StringBuilder output)
        {
            output.Append(" ATTR1 ATTR2");
        }
    }

    private sealed class LatticeWithDebugAttributes : TextLattice<NodeWithDebugAttributes>
    {
    }

    private sealed class TestDisallowedLattice : TextLattice<TextLatticeNode>
    {
        public override bool IsNodeAllowed(TextLatticeNode node) => node.Begin == 0;
    }

    [Fact]
    public void BasicLattice()
    {
        var lattice = new TestLattice();
        lattice.SetText("abc");
        TextLatticeNode n0 = lattice.Insert(0, 1);  // [0, 1) "a"
        lattice.Insert(0, 2);                       // [0, 2) "ab"
        TextLatticeNode n2 = lattice.Insert(1, 2);  // [1, 2) "b"
        TextLatticeNode n3 = lattice.Insert(2, 3);  // [2, 3) "c"

        List<TextLatticeNode> bestPath = [n0, n2, n3];

        var options = new LatticeToVizOptions<TextLatticeNode>();
        string json = LatticeViz.LatticeToVizJson(lattice, bestPath, options);

        // Compact JSON has no formatting spaces after colons.
        Assert.Contains("\"text\":\"abc\"", json);
        // TestLattice has no constraints, so it is automatically fully connected.
        Assert.Contains("\"fullyConnected\":true", json);

        // Node verification: Surface should be used as default label.
        Assert.Contains("\"begin\":0,\"end\":1,\"label\":\"a\"", json);
        Assert.Contains("\"begin\":1,\"end\":2,\"label\":\"b\"", json);
        Assert.Contains("\"begin\":2,\"end\":3,\"label\":\"c\"", json);
        Assert.Contains("\"cssClasses\":[\"selected\"]", json);

        // Default tooltip contains begin and end.
        Assert.Contains("\"tooltip\":\"begin: 0 end: 1\"", json);

        // Check BOS and EOS are not included as nodes.
        Assert.DoesNotContain("\"label\":\"BOS\"", json);
        Assert.DoesNotContain("\"label\":\"EOS\"", json);

        // Selected edges are emitted in fully-connected mode.
        Assert.Contains("\"from\":", json);
        Assert.Contains("\"to\":", json);
    }

    [Fact]
    public void AutomaticallyDetectsNotFullyConnected()
    {
        var lattice = new TestConstrainedLattice();
        lattice.SetText("abc");
        TestNodeWithConstraints n0a = lattice.Insert(0, 1);
        lattice.Insert(0, 1);
        TestNodeWithConstraints n1 = lattice.Insert(1, 2);
        TestNodeWithConstraints n2 = lattice.Insert(2, 3);

        // Add constraint on n1 so it only accepts n0a, not n0b.
        lattice.AddConstraint(n0a, n1);

        List<TestNodeWithConstraints> bestPath = [n0a, n1, n2];
        string json = LatticeViz.LatticeToVizJson(lattice, bestPath);

        // Since not all nodes have full connectivity from the left, fullyConnected is
        // omitted.
        Assert.DoesNotContain("\"fullyConnected\"", json);
        // In non-fully-connected mode, all valid edges are emitted.
        Assert.Contains("\"edges\":[", json);
    }

    [Fact]
    public void CustomOptionsAndEscaping()
    {
        var lattice = new TestLattice();
        lattice.SetText("test \"quote\"\nnewline & 日本語");
        TextLatticeNode n0 = lattice.Insert(0, 4);

        var options = new LatticeToVizOptions<TextLatticeNode>
        {
            Text = "custom \"text\" 'single'\noverride\u0001hex",
            ShowEdgeLabels = "always",
            NodeLabel = node => "label \"with quotes\"\nand newline",
            NodeTooltip = node => "tip \"1\" <2>",
            NodeCssClasses = node => ["custom-node-class"],
        };

        string json = LatticeViz.LatticeToVizJson(lattice, [n0], options);

        Assert.Contains("\"text\":\"custom \\\"text\\\" 'single'\\noverride\\u0001hex\"", json);
        Assert.Contains("\"showEdgeLabels\":\"always\"", json);
        Assert.Contains("\"label\":\"label \\\"with quotes\\\"\\nand newline\"", json);
        Assert.Contains("\"cssClasses\":[\"selected\",\"custom-node-class\"]", json);
    }

    [Fact]
    public void CustomEdgeOptions()
    {
        var lattice = new TestLattice();
        lattice.SetText("ab");
        TextLatticeNode n0 = lattice.Insert(0, 1);
        TextLatticeNode n1 = lattice.Insert(1, 2);

        var options = new LatticeToVizOptions<TextLatticeNode>
        {
            ShowEdgeLabels = "hover",
            EdgeLabel = (from, to) => "edge_0_1",
            EdgeTooltip = (from, to) => "edge_tooltip_0_1",
            EdgeCssClasses = (from, to) => ["custom-edge-class"],
        };

        string json = LatticeViz.LatticeToVizJson(lattice, [n0, n1], options);

        Assert.Contains("\"label\":\"edge_0_1\"", json);
        Assert.Contains("\"tooltip\":\"edge_tooltip_0_1\"", json);
        Assert.Contains("\"cssClasses\":[\"selected\",\"custom-edge-class\"]", json);
    }

    [Fact]
    public void NodeWithDebugAttributesInTooltip()
    {
        var lattice = new LatticeWithDebugAttributes();
        lattice.SetText("test");
        lattice.Insert(0, 4);

        string json = LatticeViz.LatticeToVizJson(lattice);
        Assert.Contains("\"tooltip\":\"begin: 0 end: 4 ATTR1 ATTR2\"", json);
    }

    [Fact]
    public void TwoArgOverloadWithoutBestPath()
    {
        var lattice = new TestLattice();
        lattice.SetText("abc");
        lattice.Insert(0, 1);
        lattice.Insert(1, 2);

        string json = LatticeViz.LatticeToVizJson(lattice);
        Assert.DoesNotContain("\"selected\"", json);
        Assert.Contains("\"text\":\"abc\"", json);
    }

    [Fact]
    public void NodeBoxStylesSerialization()
    {
        var lattice = new TestLattice();
        lattice.SetText("a");
        lattice.Insert(0, 1);

        var options = new LatticeToVizOptions<TextLatticeNode>();
        options.NodeBoxStyles["semiotic"] = "fill: #e8f5e9; stroke: #34a853;";
        options.NodeBoxStyles["unk"] = "fill: #fffde7;";

        string json = LatticeViz.LatticeToVizJson(lattice, options);
        Assert.Contains(
            "\"nodeBoxStyles\":{\"semiotic\":\"fill: #e8f5e9; stroke: #34a853;\"," +
            "\"unk\":\"fill: #fffde7;\"}",
            json);
    }

    [Fact]
    public void NodePriorityOrdersNodes()
    {
        var lattice = new TestLattice();
        lattice.SetText("a");
        TextLatticeNode n0 = lattice.Insert(0, 1);
        TextLatticeNode n1 = lattice.Insert(0, 1);
        TextLatticeNode n2 = lattice.Insert(0, 1);

        double Score(TextLatticeNode n)
        {
            if (n == n2)
            {
                return 10.0;
            }
            if (n == n0)
            {
                return 5.0;
            }
            return 1.0;
        }

        var options = new LatticeToVizOptions<TextLatticeNode>
        {
            NodeLabel = node =>
            {
                if (node == n0)
                {
                    return "node0";
                }
                if (node == n1)
                {
                    return "node1";
                }
                if (node == n2)
                {
                    return "node2";
                }
                return "unknown";
            },
            // Give priority to n2, then n0, then n1
            NodePriority = (a, b) => Score(a) > Score(b),
        };

        string json = LatticeViz.LatticeToVizJson(lattice, options);
        // Verify that nodes are emitted in order: node2, node0, node1
        int pos2 = json.IndexOf("\"label\":\"node2\"", StringComparison.Ordinal);
        int pos0 = json.IndexOf("\"label\":\"node0\"", StringComparison.Ordinal);
        int pos1 = json.IndexOf("\"label\":\"node1\"", StringComparison.Ordinal);

        Assert.NotEqual(-1, pos2);
        Assert.NotEqual(-1, pos0);
        Assert.NotEqual(-1, pos1);

        Assert.True(pos2 < pos0);
        Assert.True(pos0 < pos1);
    }

    [Fact]
    public void DisallowedNodesAndEdgesGetDisallowedClass()
    {
        var lattice = new TestDisallowedLattice();
        lattice.SetText("abc");
        TextLatticeNode n0 = lattice.Insert(0, 1);
        TextLatticeNode n1 = lattice.Insert(1, 2);
        lattice.Insert(2, 3);

        string json = LatticeViz.LatticeToVizJson(lattice, [n0, n1]);
        // n0 is allowed (begin == 0) -> class "selected"
        Assert.Contains(
            "\"begin\":0,\"end\":1,\"label\":\"a\",\"tooltip\":" +
            "\"begin: 0 end: 1\",\"cssClasses\":[\"selected\"]",
            json);
        // n1 is disallowed (begin == 1) -> class "disallowed", "selected"
        Assert.Contains(
            "\"begin\":1,\"end\":2,\"label\":\"b\",\"tooltip\":\"begin: 1 " +
            "end: 2\",\"cssClasses\":[\"disallowed\",\"selected\"]",
            json);
        // Edge between n0 and n1 connects to a disallowed node, so it has
        // "disallowed".
        Assert.Contains("\"cssClasses\":[\"disallowed\",\"selected\"]", json);
    }

    [Fact]
    public void CustomIsNodeAllowedOption()
    {
        var lattice = new TestLattice();
        lattice.SetText("abc");
        lattice.Insert(0, 1);
        lattice.Insert(1, 2);

        var options = new LatticeToVizOptions<TextLatticeNode>
        {
            IsNodeAllowed = (_, node) => node.Begin != 0,
        };
        string json = LatticeViz.LatticeToVizJson(lattice, options);
        Assert.Contains(
            "\"begin\":0,\"end\":1,\"label\":\"a\",\"tooltip\":" +
            "\"begin: 0 end: 1\",\"cssClasses\":[\"disallowed\"]",
            json);
        Assert.Contains("\"begin\":1,\"end\":2,\"label\":\"b\"", json);
    }
}
