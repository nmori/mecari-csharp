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

// C# port of mecari/foreign_script/foreign_to_kana/tools/train_and_eval_main.cc.
//
// Trains the foreign-to-kana G2P model using structured perceptron (AROW+FOBOS)
// and saves the trained model as a FlatBuffer.
//
// Evaluation metrics (word accuracy) are written to a TSV file at
// --metrics_output in the format:
//   metric<TAB>value
//   accuracy<TAB>0.94
//
// Usage:
//   train_and_eval_main \
//     --train_tsv=train.tsv \
//     --test_tsv=test.tsv \
//     --model_output=model/foreign_to_kana_model.fb \
//     --metrics_output=model/metrics.tsv

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public static class TrainAndEvalTool
{
    // Command-line flags (absl flag names in comments).
    public sealed class Options
    {
        // --train_tsv: Training data TSV (surface\tromaji).
        public string TrainTsv { get; set; } = "";

        // --test_tsv: Test data TSV (surface\tromaji).
        public string TestTsv { get; set; } = "";

        // --model_output: Output path for the model FlatBuffer.
        public string ModelOutput { get; set; } = "";

        // --metrics_output: Output path for evaluation metrics TSV.
        public string MetricsOutput { get; set; } = "";

        // --train_errors_tsv: Output path for training errors TSV.
        public string TrainErrorsTsv { get; set; } = "";

        // --test_errors_tsv: Output path for test errors TSV.
        public string TestErrorsTsv { get; set; } = "";

        // --arow: AROW hyperparameter.
        public float Arow { get; set; } = 70.0f;

        // --fobos: FOBOS L1-regularization strength.
        public float Fobos { get; set; } = 0.036f;

        // --margin_bonus: Margin bonus for disallowed nodes.
        public float MarginBonus { get; set; } = 0.1f;

        // --alignment_threshold: Alignment probability threshold.
        public float AlignmentThreshold { get; set; }

        // --prune_keep_ratio: Ratio of weights to keep in the pruned model.
        public float PruneKeepRatio { get; set; } = 0.98f;

        // --quantize: quantized type: fixed8 or fixed16 (see Quantization.ParseFlag).
        public QuantizationType Quantize { get; set; } = QuantizationType.FIXED8;

        // Not a C++ flag: mecari::FuzzyPronEq, see TrainingOptions.FuzzyPronEq.
        public Func<string, string, bool>? FuzzyPronEq { get; set; } = Mecari.FuzzyPron.JapaneseFuzzyPronMatch.FuzzyPronEq;
    }

    private static void Log(string message) => Console.Error.WriteLine(message);

    // Reads (surface, hiragana, alignment) triples from a TSV file
    // and converts them to (surface, romaji, alignment) triples, where romaji is
    // derived from hiragana.
    public static (List<Example> Pairs, List<AlignmentWithEmissions> Alignments) ReadAlignedTsv(string path)
    {
        var pairs = new List<Example>();
        var alignments = new List<AlignmentWithEmissions>();
        using ReadableFile file = Filesystem.NewReadableFileAsStatusOr(path);
        while (file.ReadLine(out string line))
        {
            if (line.Length == 0) continue;
            string[] parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);
            int partIt = 0;
            Status.Check(partIt != parts.Length);
            string surface = parts[partIt++];
            Status.Check(partIt != parts.Length, $"Missing hiragana: {line}");
            string hiragana = parts[partIt++];
            Status.Check(partIt != parts.Length, $"Missing alignment: {line}");
            string alignmentStr = parts[partIt++];
            Status.Check(partIt == parts.Length, $"Extra fields: {line}");

            string romajiFromKana;
            try
            {
                romajiFromKana = HiraganaToRomajiUtil.HiraganaToRomaji(hiragana);
            }
            catch (StatusException e)
            {
                throw new InvalidOperationException($"Failed to convert {hiragana} to romaji: {e}", e);
            }

            AlignmentWithEmissions alignment;
            try
            {
                alignment = TrainAndEval.ParseAlignmentWithProbabilities(alignmentStr);
            }
            catch (StatusException e)
            {
                throw new InvalidOperationException($"Failed to parse alignment: {alignmentStr}", e);
            }

            Status.Check(alignment.Graphemes == surface,
                         $"Graphemes from alignment do not match surface: {alignment.Graphemes} vs {surface}");
            Status.Check(alignment.Romaji == romajiFromKana,
                         $"Romaji from alignment does not match romaji from kana for {surface}: " +
                         $"{alignment.Romaji} vs {romajiFromKana}");

            pairs.Add(new Example(surface, romajiFromKana));
            alignments.Add(alignment);
        }
        file.CheckOk();
        return (pairs, alignments);
    }

    public static List<Example> ReadTsv(string path)
    {
        var pairs = new List<Example>();
        using ReadableFile file = Filesystem.NewReadableFileAsStatusOr(path);
        while (file.ReadLine(out string line))
        {
            string[] parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) continue;
            string romaji;
            try
            {
                romaji = HiraganaToRomajiUtil.HiraganaToRomaji(parts[1]);
            }
            catch (StatusException e)
            {
                throw new InvalidOperationException($"Failed to convert {parts[1]} to romaji: {e}", e);
            }
            pairs.Add(new Example(EMAligner.StripAsciiWhitespace(parts[0]), romaji));
        }
        file.CheckOk();
        return pairs;
    }

    private static void WriteEvalErrors(string path, IReadOnlyList<EvalError> errors)
    {
        using WritableFile output = Filesystem.NewWritableFileAsStatusOr(path);
        foreach (EvalError error in errors)
        {
            if (!output.WriteString($"{error.Surface}\t{error.ExpectedRomaji}\t{error.PredictedRomaji}\n"))
            {
                output.CheckOk();
            }
        }
        output.CheckOk();
    }

    public static void Run(Options options)
    {
        string trainPath = options.TrainTsv;
        string testPath = options.TestTsv;
        Status.Check(trainPath.Length != 0, "--train_tsv is required");
        string modelPath = options.ModelOutput;
        Status.Check(modelPath.Length != 0, "--model_output is required");
        string metricsPath = options.MetricsOutput;
        string trainErrorsPath = options.TrainErrorsTsv;
        string testErrorsPath = options.TestErrorsTsv;

        Log($"Reading training data from {trainPath}");
        (List<Example> trainPairs, List<AlignmentWithEmissions> alignments) = ReadAlignedTsv(trainPath);
        var testPairs = new List<Example>();
        if (testPath.Length != 0)
        {
            Log($"Reading test data from {testPath}");
            testPairs = ReadTsv(testPath);
        }
        Log($"Train: {trainPairs.Count}  Test: {testPairs.Count}");

        var fbb = new FlatBufferBuilder(1024);
        Dictionary<string, HashSet<(string Romaji, float Probability)>> vocabulary =
            TrainAndEval.BuildVocabulary(alignments, options.AlignmentThreshold);
        TrainingResult result = TrainAndEval.RunTrainingAndEval(
            fbb, vocabulary, trainPairs, testPairs,
            new TrainingOptions
            {
                Arow = options.Arow,
                Fobos = options.Fobos,
                MarginBonus = options.MarginBonus,
                PruneKeepRatio = options.PruneKeepRatio,
                Quantization = options.Quantize,
                FuzzyPronEq = options.FuzzyPronEq,
            });
        fbb.Finish(result.Model.Value, "FTK0");

        Log($"Metrics:\n{result.Metrics}");
        if (metricsPath.Length != 0)
        {
            Filesystem.SetContents(metricsPath, result.Metrics);
        }

        if (trainErrorsPath.Length != 0)
        {
            WriteEvalErrors(trainErrorsPath, result.TrainErrors);
            Log($"Wrote eval negatives on the train set to {trainErrorsPath} ({result.TrainErrors.Count} errors)");
        }
        if (testErrorsPath.Length != 0)
        {
            WriteEvalErrors(testErrorsPath, result.TestErrors);
            Log($"Wrote eval negatives on the test set to {testErrorsPath} ({result.TestErrors.Count} errors)");
        }

        byte[] model = fbb.SizedByteArray();
        Filesystem.SetContents(modelPath, model);
        Log($"Saved model to {modelPath} ({model.Length} bytes)");
    }
}
