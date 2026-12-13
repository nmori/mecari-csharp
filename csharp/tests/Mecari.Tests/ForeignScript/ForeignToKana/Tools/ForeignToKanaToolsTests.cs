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

// Not in C++: smoke tests of the ported tool entry points (the C++ *_main.cc
// binaries have no tests).

using System.Text;
using Mecari.ForeignScript.ForeignToKana;
using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.Tests.ForeignScript.ForeignToKana.Tools;

public sealed class ForeignToKanaToolsTest : IDisposable
{
    private readonly string _tempDir =
        Path.Combine(Path.GetTempPath(), "mecari-foreign-tools-test-" + Guid.NewGuid().ToString("N"));

    public ForeignToKanaToolsTest()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string TempPath(string name) => Path.Combine(_tempDir, name);

    [Fact]
    public void ExtractInvalidPairsFromHiraganaToRomaji()
    {
        byte[] tsv = ForeignToKanaTestData.ReadLf("mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.tsv");
        bool[,] invalid = ExtractInvalidPairs.Compute(tsv);
        Assert.True(invalid['b' - 'a', 'r' - 'a']);
        Assert.False(invalid['k' - 'a', 'y' - 'a']);
        Assert.False(invalid['s' - 'a', 'h' - 'a']);
        Assert.False(invalid['t' - 'a', 't' - 'a']);
        for (int a = 0; a < 26; ++a)
        {
            for (int b = 0; b < 26; ++b)
            {
                Assert.Equal(invalid[a, b], InvalidRomajiBigrams.IsInvalid(a, b));
            }
        }

        string path = TempPath("hiragana_to_romaji.tsv");
        File.WriteAllBytes(path, tsv);
        string header = ExtractInvalidPairs.Run(new ExtractInvalidPairs.Options { Input = path });
        Assert.StartsWith("#ifndef MECARI_FOREIGN_SCRIPT_FOREIGN_TO_KANA_INVALID_ROMAJI_BIGRAMS_H_\n", header);
        Assert.Contains("inline constexpr bool kInvalidBigrams[26][26] = {\n", header);
        Assert.Equal(ExtractInvalidPairs.GenerateHeader(invalid), header);
    }

    [Fact]
    public void BuildShortStringPrefixMapDataRun()
    {
        string input = TempPath("prefix_map.tsv");
        string output = TempPath("prefix_map.bin");
        byte[] tsv = ForeignToKanaTestData.ReadLf("mecari/foreign_script/foreign_to_kana/testdata/prefix_map_test.tsv");
        File.WriteAllBytes(input, tsv);
        BuildShortStringPrefixMapData.Run(new BuildShortStringPrefixMapData.Options { Input = input, Output = output });
        Assert.Equal(BuildShortStringPrefixMapData.Build(tsv, inverse: false), File.ReadAllBytes(output));
    }

    [Fact]
    public void AlignThenTrainAndEval()
    {
        string trainTsv = TempPath("train.tsv");
        File.WriteAllText(trainTsv, "world\tわーるど\nword\tわーど\nlord\tろーど\n", new UTF8Encoding(false));
        string alignedTsv = TempPath("aligned.tsv");
        AlignTrainingData.Run(new AlignTrainingData.Options
        {
            Input = trainTsv,
            Output = alignedTsv,
            Iterations = 5,
            LengthPenalty = 0.0,
        });
        string[] aligned = File.ReadAllText(alignedTsv).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, aligned.Length);
        Assert.StartsWith("world\tわーるど\t", aligned[0]);

        string modelPath = TempPath("model.bin");
        string metricsPath = TempPath("metrics.tsv");
        string trainErrorsPath = TempPath("train_errors.tsv");
        TrainAndEvalTool.Run(new TrainAndEvalTool.Options
        {
            TrainTsv = alignedTsv,
            TestTsv = trainTsv,
            ModelOutput = modelPath,
            MetricsOutput = metricsPath,
            TrainErrorsTsv = trainErrorsPath,
            PruneKeepRatio = 1.0f,
            Quantize = Subako.Nlp.StructuredPerceptron.Trainer.QuantizationType.NONE,
        });
        string metrics = File.ReadAllText(metricsPath);
        Assert.StartsWith("metric\tvalue\ntrain_accuracy_unconstrained\t", metrics);
        Assert.Contains("\ntrain_size\t3\n", metrics);
        Assert.Contains("\ntest_size\t3\n", metrics);
        Assert.True(File.Exists(trainErrorsPath));

        var converter = ForeignToKanaConverter.Create(File.ReadAllBytes(modelPath));
        List<WordResult> results = converter.Convert("world");
        Assert.Single(results);
        Assert.True(results[0].Ok, results[0].Error?.ToString());
    }

    [Fact]
    public void DebugLatticeWithReleasedModel()
    {
        ForeignToKanaTestModels.LoadReleasedModelOrSkip();
        var output = new StringWriter();
        DebugLattice.Run(
            new DebugLattice.Options { Model = ForeignToKanaTestModels.ReleasedModelPath, Input = "Google" }, output);
        string text = output.ToString();
        Assert.Contains("Normalized input: google\n", text);
        Assert.Contains("Grapheme clusters: [g] [o] [o] [g] [l] [e] \n", text);
        Assert.Contains("Decoding result: gu-guru\n", text);
        Assert.Contains("[SELECTED] Node: [0, ", text);
    }

    [Fact]
    public void AnalyzeFeaturesWithReleasedModel()
    {
        ForeignToKanaTestModels.LoadReleasedModelOrSkip();
        string input = TempPath("words.tsv");
        File.WriteAllText(input, "google\tx\ncomputer\ny\n", new UTF8Encoding(false));
        var output = new StringWriter();
        AnalyzeFeatures.Run(
            new AnalyzeFeatures.Options { Model = ForeignToKanaTestModels.ReleasedModelPath, Input = input }, output);
        string[] lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("category ", lines[0]);
        Assert.Equal(new string('-', 80), lines[1]);
        Assert.True(lines.Length > 3);
    }
}
