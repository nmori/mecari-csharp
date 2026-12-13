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

// Not in C++: `MecariWebDemoEngine` + `WebDemoJson` with the released models
// (csharp/.models, skipped when absent), producing the oracle.js JSON shape.

using System.Text;
using System.Text.Json;
using Mecari.WebDemo;

namespace Mecari.Tests.WebDemo;

public class MecariWebDemoModelTest
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<MecariWebDemoEngine>>
        Engines = new();

    private static MecariWebDemoEngine Engine(string modelId)
    {
        string path = MecariAnalyzerModelTest.ModelPath(modelId + ".bin.xz");
        return Engines.GetOrAdd(modelId, id => new Lazy<MecariWebDemoEngine>(() =>
        {
            var engine = new MecariWebDemoEngine();
            engine.LoadModelFile(id, path);
            return engine;
        })).Value;
    }

    public static TheoryData<string> ModelIds =>
        new("mecari_readings", "mecari_readings_pitch", "mecari_prons", "mecari_prons_pitch", "mecari_tenji");

    private static JsonElement FindToken(JsonElement root, string surface)
    {
        foreach (JsonElement t in root.GetProperty("tokens").EnumerateArray())
        {
            if (t.GetProperty("surface").GetString() == surface) return t;
        }
        throw new Xunit.Sdk.XunitException($"no token {surface} in {root}");
    }

    private static string Prons(JsonElement token) =>
        string.Concat(token.GetProperty("prons").EnumerateArray().Select(p => p.GetProperty("pron").GetString()));

    [Theory]
    [MemberData(nameof(ModelIds))]
    public void ProducesOracleJson(string modelId)
    {
        MecariWebDemoEngine engine = Engine(modelId);
        bool pitch = modelId.EndsWith("_pitch", StringComparison.Ordinal);
        bool readings = modelId.StartsWith("mecari_readings", StringComparison.Ordinal);
        string[] sentences =
        [
            MecariAnalyzerModelTest.Sentence1, MecariAnalyzerModelTest.Sentence2, MecariAnalyzerModelTest.Sentence3,
        ];
        foreach (string sentence in sentences)
        {
            string json = WebDemoJson.AnalyzeToOracleJson(engine, modelId, sentence, includeLattice: true);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            Assert.Equal(["input", "normalized", "tokens", "lattice", "accentLattice"],
                         root.EnumerateObject().Select(p => p.Name));
            Assert.Equal(sentence, root.GetProperty("input").GetString());

            // Leading whitespace + surfaces reconstruct the input.
            var sb = new StringBuilder();
            foreach (JsonElement t in root.GetProperty("tokens").EnumerateArray())
            {
                Assert.Equal(["ws", "surface", "norm", "semiotic", "prons"], t.EnumerateObject().Select(p => p.Name));
                sb.Append(t.GetProperty("ws").GetString()).Append(t.GetProperty("surface").GetString());
                foreach (JsonElement p in t.GetProperty("prons").EnumerateArray())
                {
                    Assert.Equal(["pron", "hasAccent", "phraseStart", "accentType", "foreign"],
                                 p.EnumerateObject().Select(q => q.Name));
                    if (!pitch) Assert.False(p.GetProperty("hasAccent").GetBoolean());
                }
            }
            Assert.Equal(sentence, sb.ToString());
            Assert.NotEqual("", root.GetProperty("lattice").GetString());
            Assert.Equal(pitch, root.GetProperty("accentLattice").GetString() != "");
        }

        using (JsonDocument doc = JsonDocument.Parse(
                   WebDemoJson.AnalyzeToOracleJson(engine, modelId, MecariAnalyzerModelTest.Sentence1)))
        {
            JsonElement tokyo = FindToken(doc.RootElement, "東京");
            Assert.Equal(readings ? "とうきょう" : "とーきょー", Prons(tokyo));
            if (pitch)
            {
                // Known C++ output (mecari_prons_pitch): とーきょー, type 3, phrase start.
                JsonElement p = tokyo.GetProperty("prons")[0];
                Assert.True(p.GetProperty("hasAccent").GetBoolean());
                Assert.True(p.GetProperty("phraseStart").GetBoolean());
                Assert.Equal(3, p.GetProperty("accentType").GetInt32());
            }
            Assert.Equal("いき", Prons(FindToken(doc.RootElement, "行き")));
        }
        using (JsonDocument doc = JsonDocument.Parse(
                   WebDemoJson.AnalyzeToOracleJson(engine, modelId, MecariAnalyzerModelTest.Sentence2)))
        {
            JsonElement amount = FindToken(doc.RootElement, "1,234");
            Assert.True(amount.GetProperty("semiotic").GetBoolean());
            Assert.Equal(readings ? "せんにひゃくさんじゅうよ" : "せんにひゃくさんじゅーよ", Prons(amount));
            Assert.Equal("さん", Prons(FindToken(doc.RootElement, "3")));
        }
        using (JsonDocument doc = JsonDocument.Parse(
                   WebDemoJson.AnalyzeToOracleJson(engine, modelId, MecariAnalyzerModelTest.Sentence3)))
        {
            JsonElement mecari = FindToken(doc.RootElement, "Mecari");
            Assert.Equal("めかり", Prons(mecari));
            Assert.True(mecari.GetProperty("prons")[0].GetProperty("foreign").GetBoolean());
            Assert.Equal("にほん", Prons(FindToken(doc.RootElement, "日本")));
        }
    }

    [Fact]
    public void NormalizationEditsMapBackToRawInput()
    {
        MecariWebDemoEngine engine = Engine("mecari_prons_pitch");
        const string Raw = "　３月１日は㈱Ｇｏｏｇｌｅで  ";
        WebDemoAnalysisResult result = engine.Analyze("mecari_prons_pitch", Raw);
        Assert.True(result.HasNormalizationChanges);
        var sb = new StringBuilder();
        foreach (WebDemoToken t in result.Tokens) sb.Append(t.LeadingWhitespace).Append(t.Surface);
        sb.Append(result.TrailingWhitespace);
        Assert.Equal(Raw, sb.ToString());
        WebDemoToken google = result.Tokens.Single(t => t.Surface == "Ｇｏｏｇｌｅ");
        Assert.Equal("Google", google.NormalizedSurface);
        Assert.True(google.PronParts[0].IsForeignScript);
    }

    [Fact]
    public void WhitespaceOnlyInputHasNoTokens()
    {
        MecariWebDemoEngine engine = Engine("mecari_tenji");
        WebDemoAnalysisResult result = engine.Analyze("mecari_tenji", "  ");
        Assert.Empty(result.Tokens);
        Assert.Equal("  ", result.TrailingWhitespace);
    }
}
