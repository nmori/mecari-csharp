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

// C# port of mecari/lattice_viz_test.cc.

using System.Text;
using Mecari.Semiotic;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;

namespace Mecari.Tests;

public class LatticeVizTest
{
    [Fact]
    public void BasicLattice()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("abc");
        JapaneseNodeMecari n0 = lattice.Insert(0, 1);  // [0, 1) "a"
        lattice.Insert(0, 2);                          // [0, 2) "ab"
        JapaneseNodeMecari n2 = lattice.Insert(1, 2);  // [1, 2) "b"
        JapaneseNodeMecari n3 = lattice.Insert(2, 3);  // [2, 3) "c"

        List<JapaneseNodeMecari> bestPath = [n0, n2, n3];

        var options = new LatticeToVizOptions<JapaneseNodeMecari>();
        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, bestPath, options);

        // Compact JSON has no formatting spaces after colons.
        Assert.Contains("\"text\":\"abc\"", json);
        // JapaneseLatticeMecari has no constraints, so it is automatically fully
        // connected.
        Assert.Contains("\"fullyConnected\":true", json);

        // Node verification
        Assert.Contains("\"begin\":0,\"end\":1", json);
        Assert.Contains("\"begin\":1,\"end\":2", json);
        Assert.Contains("\"begin\":2,\"end\":3", json);
        Assert.Contains("\"cssClasses\":[\"selected\"]", json);

        // Check BOS and EOS are not included as nodes
        Assert.DoesNotContain("\"label\":\"BOS\"", json);
        Assert.DoesNotContain("\"label\":\"EOS\"", json);

        // Selected edges are emitted in fully-connected mode.
        Assert.Contains("\"from\":", json);
        Assert.Contains("\"to\":", json);
    }

    [Fact]
    public void AutomaticallyDetectsNotFullyConnected()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("abc");
        JapaneseNodeMecari n0a = lattice.Insert(0, 1);
        lattice.Insert(0, 1);
        JapaneseNodeMecari n1 = lattice.Insert(1, 2);
        JapaneseNodeMecari n2 = lattice.Insert(2, 3);

        // Add constraint on n1 so it only accepts n0a, not n0b.
        lattice.AddConstraint(n0a, n1);

        List<JapaneseNodeMecari> bestPath = [n0a, n1, n2];
        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, bestPath);

        // Since not all nodes have full connectivity from the left, fullyConnected is
        // omitted.
        Assert.DoesNotContain("\"fullyConnected\"", json);
        // In non-fully-connected mode, all valid edges are emitted.
        Assert.Contains("\"edges\":[", json);
    }

    [Fact]
    public void CustomOptionsAndEscaping()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("test \"quote\"\nnewline & 日本語");
        JapaneseNodeMecari n0 = lattice.Insert(0, 4);

        var options = new LatticeToVizOptions<JapaneseNodeMecari>
        {
            ShowEdgeLabels = "always",
            NodeLabel = node => "label \"with quotes\"\nand newline",
            NodeTooltip = node => "tip \"1\" <2>",
        };

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, [n0], options);

        Assert.Contains("\"showEdgeLabels\":\"always\"", json);
        Assert.Contains("\\\"quote\\\"\\nnewline", json);
        Assert.Contains("日本語", json);
        Assert.Contains("\"label\":\"label \\\"with quotes\\\"\\nand newline\"", json);
        Assert.Contains("\"tooltip\":\"tip \\\"1\\\" <2>\"", json);
    }

    [Fact]
    public void MecariNodeDefaultCssClassesAndTags()
    {
        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("東京都");

        JapaneseNodeMecari n0 = lattice.Insert(0, 2);  // [0, 2)
        n0.AddPron("とうきょう", "東京");
        n0.SemioticType = JapaneseSemioticType.INTEGER;

        JapaneseNodeMecari n1 = lattice.Insert(2, 3);  // [2, 3)
        n1.AddPron("と", "都");
        n1.AddAttribute(JapaneseNodeAttribute.AnnotationInserted);
        n1.AddAttribute(JapaneseNodeAttribute.Aswd);

        JapaneseNodeMecari n2 = lattice.Insert(0, 3);
        n2.AddPron("とうきょうと", "東京都");
        n2.AddAttribute(JapaneseNodeAttribute.UnkNode);

        List<JapaneseNodeMecari> bestPath = [n0, n1];

        var options = new LatticeToVizOptions<JapaneseNodeMecari>
        {
            NodeCssClasses = node =>
                node.Begin == 0 && node.End == 2 ? new List<string> { "custom-class" } : new List<string>(),
        };

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, bestPath, options);

        // n0 is selected, has semiotic type, and custom class
        Assert.Contains("\"cssClasses\":[\"selected\",\"semiotic\",\"custom-class\"]", json);
        // n0 label should include semiotic type string
        Assert.Contains("INTEGER", json);

        // n1 is selected, has ANNOTATION_INSERTED and ASWD
        Assert.Contains("\"cssClasses\":[\"selected\",\"annotation-inserted\"]", json);
        // n1 label should include ASWD tag
        Assert.Contains("ASWD", json);

        // n2 is not on best path, has UNK_NODE
        Assert.Contains("\"cssClasses\":[\"unk\"]", json);

        // Default nodeBoxStyles are populated
        Assert.Contains("\"nodeBoxStyles\":{", json);
        Assert.Contains("\"semiotic\":\"fill: #e8f5e9; stroke: #34a853;\"", json);
    }

    [Fact]
    public void PopulatesDefaultNodeBoxStyles()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("a");
        lattice.Insert(0, 1);

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice);
        Assert.Contains("\"nodeBoxStyles\":{", json);
        Assert.Contains("\"annotation-inserted\":\"fill: #ffebee; stroke: #ea4335;\"", json);
        Assert.Contains("\"semiotic\":\"fill: #e8f5e9; stroke: #34a853;\"", json);
        Assert.Contains("\"unk\":\"fill: #fffde7; stroke: #fbbc04;\"", json);
    }

    [Fact]
    public void OverridesAndMergesNodeBoxStyles()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("a");
        lattice.Insert(0, 1);

        var options = new LatticeToVizOptions<JapaneseNodeMecari>();
        options.NodeBoxStyles["semiotic"] = "fill: custom;";
        options.NodeBoxStyles["custom-cls"] = "stroke: blue;";

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, options);
        Assert.Contains("\"semiotic\":\"fill: custom;\"", json);
        Assert.Contains("\"custom-cls\":\"stroke: blue;\"", json);
        Assert.Contains("\"annotation-inserted\":\"fill: #ffebee; stroke: #ea4335;\"", json);
        Assert.Contains("\"unk\":\"fill: #fffde7; stroke: #fbbc04;\"", json);
    }

    [Fact]
    public void CustomDisallowedNodeBoxStyle()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("a");
        lattice.Insert(0, 1);

        var options = new LatticeToVizOptions<JapaneseNodeMecari>();
        options.NodeBoxStyles["disallowed"] = "fill: red;";

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, options);
        Assert.Contains("\"disallowed\":\"fill: red;\"", json);
    }

    [Fact]
    public void IsNodeDisplayedAsAllowedForAlignmentFailureLogic()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("abc");
        lattice.AnnotationMismatchAllowed = false;

        JapaneseNodeMecari n0 = lattice.Insert(0, 1);          // [0, 1) normal allowed
        JapaneseNodeMecari n1Invalid = lattice.Insert(0, 1);   // [0, 1) invalid
        n1Invalid.AddAttribute(JapaneseNodeAttribute.InvalidNode);

        Assert.True(JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure(lattice, n0));
        Assert.False(JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure(lattice, n1Invalid));

        // PARTIALLY_ALIGNED_NODE is displayed as allowed even if invalid.
        JapaneseNodeMecari n1Partial = lattice.Insert(0, 1);
        n1Partial.AddAttribute(JapaneseNodeAttribute.InvalidNode);
        n1Partial.AddAttribute(JapaneseNodeAttribute.PartiallyAlignedNode);
        Assert.True(JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure(lattice, n1Partial));

        // PASSTHROUGH_NODE with only invalid/disallowed prev nodes is disallowed.
        JapaneseNodeMecari n2Passthrough = lattice.Insert(1, 2);
        n2Passthrough.AddAttribute(JapaneseNodeAttribute.PassthroughNode);
        // Initially, PrevNodes(n2Passthrough) has {n0, n1Invalid, n1Partial}.
        // n0 is allowed, so n2Passthrough is allowed.
        Assert.True(JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure(lattice, n2Passthrough));

        // Now create a passthrough node connected only to invalid nodes.
        var lattice2 = new JapaneseLatticeMecari();
        lattice2.SetText("ab");
        lattice2.AnnotationMismatchAllowed = false;
        JapaneseNodeMecari prevInvalid = lattice2.Insert(0, 1);
        prevInvalid.AddAttribute(JapaneseNodeAttribute.InvalidNode);
        JapaneseNodeMecari passthrough = lattice2.Insert(1, 2);
        passthrough.AddAttribute(JapaneseNodeAttribute.PassthroughNode);
        Assert.False(JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure(lattice2, passthrough));
    }

    [Fact]
    public void AlignmentFailureWithCustomIsNodeAllowed()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("ab");
        lattice.AnnotationMismatchAllowed = false;

        lattice.Insert(0, 1);                                  // [0, 1) allowed
        JapaneseNodeMecari n1Invalid = lattice.Insert(0, 1);   // [0, 1) disallowed
        n1Invalid.AddAttribute(JapaneseNodeAttribute.InvalidNode);
        JapaneseNodeMecari n2Partial = lattice.Insert(0, 1);   // [0, 1) partially aligned
        n2Partial.AddAttribute(JapaneseNodeAttribute.InvalidNode);
        n2Partial.AddAttribute(JapaneseNodeAttribute.PartiallyAlignedNode);
        lattice.Insert(1, 2);  // [1, 2) allowed

        // Using IsNodeDisplayedAsAllowedForAlignmentFailure as custom
        // IsNodeAllowed:
        var options = new LatticeToVizOptions<JapaneseNodeMecari>
        {
            IsNodeAllowed = JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure,
        };
        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, options);

        // n1Invalid has "disallowed" CSS class.
        Assert.Contains("\"cssClasses\":[\"disallowed\"]", json);

        // Check that edges touching n1Invalid have "disallowed" CSS class.
        Assert.Contains("\"edges\":[", json);
        Assert.Contains("\"cssClasses\":[\"disallowed\"]", json);
    }

    [Fact]
    public void CustomIsNodeAllowedMergesUserCssClasses()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("a");
        lattice.AnnotationMismatchAllowed = false;

        JapaneseNodeMecari n0 = lattice.Insert(0, 1);
        n0.AddAttribute(JapaneseNodeAttribute.InvalidNode);

        var options = new LatticeToVizOptions<JapaneseNodeMecari>
        {
            NodeCssClasses = _ => ["custom-node"],
            IsNodeAllowed = JapaneseLatticeViz.IsNodeDisplayedAsAllowedForAlignmentFailure,
        };

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice, options);
        Assert.Contains("\"cssClasses\":[\"disallowed\",\"custom-node\"]", json);
    }

    [Fact]
    public void OptionsForwarding()
    {
        var lattice = new JapaneseLatticeMecari();
        lattice.SetText("a");
        JapaneseNodeMecari n0 = lattice.Insert(0, 1);

        var options = new LatticeToVizOptions<JapaneseNodeMecari>
        {
            NodeCssClasses = _ => ["speech-custom-node"],
        };

        // 3-arg overload with options.
        string json3 = JapaneseLatticeViz.LatticeToVizJson(lattice, [n0], options);
        Assert.Contains("\"cssClasses\":[\"selected\",\"speech-custom-node\"]", json3);

        // 2-arg overload (lattice, options).
        string json2 = JapaneseLatticeViz.LatticeToVizJson(lattice, options);
        Assert.Contains("\"cssClasses\":[\"speech-custom-node\"]", json2);
    }

    [Fact]
    public void DisplaysNodeFeaturesInTooltip()
    {
        var lattice = new JapaneseLatticeMecari(debug: true);
        lattice.SetText("ab");

        JapaneseNodeMecari n0 = lattice.Insert(0, 1);
        IndexedFloatFeature[] fvec0 = [new(10, 1.0f), new(20, 0.5f)];
        n0.FeatureVector = fvec0;
        lattice.MutableDebugFeatureVector(n0).AddRange(
        [
            new DebugFeature { Key = "low_feat"u8.ToArray(), Value = 0.5f, Index = 20, Score = 0.25f, Fingerprint = 0 },
            new DebugFeature
            {
                Key = "unindexed_feat"u8.ToArray(), Value = 1.0f, Index = IndexedFloatFeature.InvalidIndex,
                Score = 9.0f, Fingerprint = 0,
            },
            new DebugFeature { Key = "high_feat"u8.ToArray(), Value = 1.0f, Index = 10, Score = 1.50f, Fingerprint = 0 },
        ]);

        JapaneseNodeMecari n1 = lattice.Insert(1, 2);
        IndexedFloatFeature[] fvec1 = [new(30, 2.0f)];
        n1.FeatureVector = fvec1;

        Assert.Equal("begin: 0 end: 1\nFeatures:\n" +
                     "1.50\thigh_feat\t1\t10\n" +
                     "0.25\tlow_feat\t0.5\t20",
                     JapaneseLatticeViz.DefaultNodeTooltip(lattice, n0));
        Assert.Equal("begin: 0 end: 1\nFeatures:\n10:1 20:0.5", JapaneseLatticeViz.DefaultNodeTooltip(n0));
        Assert.Equal("begin: 1 end: 2\nFeatures:\n30:2", JapaneseLatticeViz.DefaultNodeTooltip(lattice, n1));

        string json = JapaneseLatticeViz.LatticeToVizJson(lattice);
        Assert.Contains("\"tooltip\":\"begin: 0 end: 1\\nFeatures:\\n" +
                        "1.50\\thigh_feat\\t1\\t10\\n" +
                        "0.25\\tlow_feat\\t0.5\\t20\"", json);
        Assert.Contains("\"tooltip\":\"begin: 1 end: 2\\nFeatures:\\n" +
                        "30:2\"", json);
    }
}
