// Not in C++: compares the C# port against golden output of the official
// Mecari web demo (C++ compiled to WASM), produced by csharp/.oracle/oracle.js:
//
//   node oracle.js <model_id> tests/Mecari.Tests/TestData/Oracle/sentences.txt \
//     > tests/Mecari.Tests/TestData/Oracle/<model_id>.jsonl
//
// Each golden line is one JSON object in the oracle.js shape. Lines are
// compared structurally (JSON values, not text), and every mismatching
// sentence is reported in a single failure. Skipped when the model or the
// golden file is absent.

using System.Text;
using System.Text.Json.Nodes;
using Mecari.Deps.Testing;
using Mecari.WebDemo;

namespace Mecari.Tests.WebDemo;

public class OracleComparisonTest
{
    private const string OracleDir = "csharp/tests/Mecari.Tests/TestData/Oracle";

    public static TheoryData<string> ModelIds =>
        new("mecari_readings", "mecari_readings_pitch", "mecari_prons", "mecari_prons_pitch", "mecari_tenji");

    [Theory]
    [MemberData(nameof(ModelIds))]
    public void MatchesOfficialWebDemo(string modelId)
    {
        string goldenPath = RepoPaths.Resolve($"{OracleDir}/{modelId}.jsonl");
        Assert.SkipUnless(File.Exists(goldenPath), $"no golden output {goldenPath}");
        string modelPath = MecariAnalyzerModelTest.ModelPath(modelId + ".bin.xz");

        var engine = new MecariWebDemoEngine();
        engine.LoadModelFile(modelId, modelPath);

        var failures = new StringBuilder();
        int compared = 0, mismatched = 0;
        foreach (string goldenLine in File.ReadLines(goldenPath, Encoding.UTF8))
        {
            if (goldenLine.Length == 0) continue;
            JsonNode golden = JsonNode.Parse(goldenLine)!;
            string input = golden["input"]!.GetValue<string>();
            string actualLine = WebDemoJson.AnalyzeToOracleJson(engine, modelId, input, includeLattice: false);
            JsonNode actual = JsonNode.Parse(actualLine)!;
            compared++;
            if (!JsonNode.DeepEquals(golden, actual))
            {
                mismatched++;
                if (mismatched <= 20)
                {
                    failures.Append("\n--- ").Append(input)
                        .Append("\n  expected: ").Append(Summarize(golden))
                        .Append("\n  actual:   ").Append(Summarize(actual));
                }
            }
        }
        Assert.True(compared > 0, "golden file is empty");
        Assert.True(mismatched == 0,
            $"{modelId}: {mismatched}/{compared} sentences differ from the official web demo:{failures}");
    }

    // Compact "surface/pron^type ..." form; falls back to raw JSON for errors.
    private static string Summarize(JsonNode result)
    {
        if (result["tokens"] is not JsonArray tokens) return result.ToJsonString();
        var sb = new StringBuilder();
        foreach (JsonNode? t in tokens)
        {
            if (sb.Length > 0) sb.Append(' ');
            string ws = t!["ws"]!.GetValue<string>();
            if (ws.Length > 0) sb.Append('[').Append(ws.Replace("\t", "\\t")).Append(']');
            sb.Append(t["surface"]!.GetValue<string>());
            if (t["norm"]!.GetValue<string>() != t["surface"]!.GetValue<string>())
                sb.Append('{').Append(t["norm"]!.GetValue<string>()).Append('}');
            if (t["semiotic"]!.GetValue<bool>()) sb.Append('#');
            sb.Append('/');
            bool first = true;
            foreach (JsonNode? p in (JsonArray)t["prons"]!)
            {
                if (!first) sb.Append('+');
                first = false;
                sb.Append(p!["pron"]!.GetValue<string>());
                if (p["foreign"]!.GetValue<bool>()) sb.Append('*');
                if (p["hasAccent"]!.GetValue<bool>())
                {
                    if (p["phraseStart"]!.GetValue<bool>()) sb.Append('^');
                    sb.Append(p["accentType"]!.GetValue<int>());
                }
            }
        }
        string norm = result["normalized"]?.GetValue<string>() ?? "";
        if (norm != result["input"]!.GetValue<string>()) sb.Append("  (normalized: ").Append(norm).Append(')');
        return sb.ToString();
    }
}
