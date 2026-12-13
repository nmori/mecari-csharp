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

// C# port of mecari/foreign_script/foreign_to_kana/tools/debug_lattice_main.cc.
//
// Debugs the lattice for a given input string using a trained model.
//
// Prints all nodes in the lattice, their scores, and the features that fired.
// Marks the nodes that belong to the best (viterbi) path.
//
// Usage:
//   debug_lattice_main \
//     --model=/path/to/foreign_to_kana.bin \
//     --input="surface_word"

using System.Globalization;
using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.Unicode;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public static class DebugLattice
{
    // Command-line flags (absl flag names in comments).
    public sealed class Options
    {
        // --model: Path to the trained model binary (size-prefixed FlatBuffer).
        public string Model { get; set; } = "";

        // --input: Input string (surface word) to debug.
        public string Input { get; set; } = "";
    }

    private static string Str(ReadOnlySpan<byte> s) => Encoding.UTF8.GetString(s);

    private static string F(double d, string format) => d.ToString(format, CultureInfo.InvariantCulture);

    // printf("%W.Pf"): right-aligned in at least W characters.
    private static string Fw(double d, int width, int precision) => F(d, "F" + precision).PadLeft(width);

    // Writes the report to `output` (stdout by default).
    public static void Run(Options options, TextWriter? output = null)
    {
        output ??= Console.Out;
        string modelPath = options.Model;
        string input = options.Input;
        Status.Check(modelPath.Length != 0, "--model is required");
        Status.Check(input.Length != 0, "--input is required");

        // Load model.
        byte[] modelData = Filesystem.GetBinaryContents(modelPath);

        // Create converter.
        ForeignToKanaConverter converter = ForeignToKanaConverter.Create(modelData);

        // Normalize input.
        byte[] normalized = ForeignToKanaConverter.NormalizeSurface(Encoding.UTF8.GetBytes(input));
        output.Write($"Normalized input: {Str(normalized)}\n");

        List<ReadOnlyMemory<byte>> clusters = GraphemeClusters.SplitGraphemeClusters(normalized);

        output.Write("Grapheme clusters: ");
        foreach (ReadOnlyMemory<byte> c in clusters)
        {
            output.Write($"[{Str(c.Span)}] ");
        }
        output.Write("\n\n");

        var lattice = new G2PLattice();
        converter.PopulateAndScoreLattice(lattice, normalized, clusters, debug: true, includeAllInDebug: true);

        // Decode.
        List<G2PNode> path = converter.Decode(lattice);

        var pathSet = new HashSet<G2PNode>(path, ReferenceEqualityComparer.Instance);

        output.Write("Decoding result: ");
        if (path.Count == 0)
        {
            output.Write("FAILED\n");
        }
        else
        {
            output.Write(Str(G2PLatticeUtil.GetRomajiFromPath(path)) + "\n");
        }
        output.Write("\nLattice Nodes:\n");

        float[] graphemeWeights = converter.GraphemeEdgeWeights;
        uint numGraphemes = converter.Vocabulary.NumSpellings;
        for (int i = 0; i < lattice.Size; ++i)
        {
            foreach (G2PNode node in lattice.BeginNodes(i))
            {
                bool isOnPath = pathSet.Contains(node);
                output.Write("--------------------------------------------------\n");
                output.Write(isOnPath ? "[SELECTED] " : "           ");
                // As in C++, the code point range of the node is used as a byte
                // range of the normalized input (std::string::substr semantics).
                int textBegin = Math.Min(node.Begin, normalized.Length);
                int textLen = Math.Min(node.End - node.Begin, normalized.Length - textBegin);
                output.Write(
                    $"Node: [{node.Begin}, {node.End}) Text: \"{Str(normalized.AsSpan(textBegin, textLen))}\" " +
                    $"Romaji: \"{Str(node.Romaji)}\" Score: {FormatUtil.SixDigits(node.Score)}\n");

                output.Write("  Features:\n");
                if (node.DebugFeatureVector != null)
                {
                    foreach (DebugFeature feat in node.DebugFeatureVector)
                    {
                        string key = Str(feat.Key);
                        output.Write(
                            $"    {key + new string(' ', Math.Max(0, 40 - feat.Key.Length))} " +
                            $"val={Fw(feat.Value, 5, 2)} w={Fw(feat.Score, 7, 4)} " +
                            $"score={Fw(feat.Value * feat.Score, 7, 4)}\n");
                    }
                }

                // Print outgoing edges.
                output.Write($"  Node end: {node.End} Lattice size: {lattice.Size}\n");
                output.Write("  Outgoing Edges:\n");
                foreach (G2PNode nextNode in lattice.BeginNodes(node.End))
                {
                    // As in C++, the row stride is num_spellings (the weight
                    // matrix is (num_spellings + 1)^2).
                    float gWeight = graphemeWeights[node.GraphemeTrieId * numGraphemes + nextNode.GraphemeTrieId];

                    output.Write(
                        $"    -> Node: [{nextNode.Begin}, {nextNode.End}) Romaji: \"{Str(nextNode.Romaji)}\" " +
                        $"EdgeScore: {FormatUtil.SixDigits(gWeight)} (G={FormatUtil.SixDigits(gWeight)})\n");
                }
            }
        }
        output.Write("--------------------------------------------------\n");
    }
}
