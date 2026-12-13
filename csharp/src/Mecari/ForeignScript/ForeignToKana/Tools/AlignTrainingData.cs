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

// C# port of mecari/foreign_script/foreign_to_kana/tools/align_training_data_main.cc.
//
// Performs EM-based alignment between grapheme clusters and morae for
// foreign-to-kana training data.
//
// Usage:
//   align_training_data_main \
//     --input=clean_train.tsv \
//     --output=aligned_train.tsv \
//     --iterations=5

using System.Globalization;
using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public static class AlignTrainingData
{
    // Command-line flags (absl flag names in comments).
    public sealed class Options
    {
        // --input: Input TSV file (surface\treading).
        public string Input { get; set; } = "";

        // --output: Output aligned TSV file.
        public string Output { get; set; } = "";

        // --iterations: Number of EM iterations.
        public int Iterations { get; set; } = 13;

        // --max_grapheme_span: Max graphemes per node.
        public int MaxGraphemeSpan { get; set; } = 4;

        // --max_romaji_span: Max romaji characters per node.
        public int MaxRomajiSpan { get; set; } = 4;

        // --length_penalty: Length penalty for EM aligner.
        public double LengthPenalty { get; set; } = 2.0;

        // --diagonal_band: Diagonal band width for monotone alignment constraint.
        // Defaults to max_grapheme_span + max_romaji_span.
        public int DiagonalBand { get; set; } = -1;

        // --supervised_token_weight: Virtual count added to each supervised
        // (surface, reading) token pair per M-step to prevent pruning
        // (Constrained EM prior).
        public double SupervisedTokenWeight { get; set; } = 50.0;

        // --supervised_alignments: Path to supervised alignments file.
        public string SupervisedAlignments { get; set; } = "";
    }

    private static void Log(string message) => Console.Error.WriteLine(message);

    public static List<TrainingPair> ReadTsv(string path)
    {
        var pairs = new List<TrainingPair>();
        using ReadableFile file = Filesystem.NewReadableFileAsStatusOr(path);
        while (file.ReadLine(out string line))
        {
            string[] parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);
            Status.Check(parts.Length == 2, line);
            pairs.Add(new TrainingPair(parts[0], parts[1]));
        }
        file.CheckOk();
        return pairs;
    }

    public static void Run(Options options)
    {
        string inputPath = options.Input;
        string outputPath = options.Output;
        Status.Check(inputPath.Length != 0, "--input must be specified");
        Status.Check(outputPath.Length != 0, "--output must be specified");

        Log($"Reading training data from {inputPath}");
        List<TrainingPair> pairs = ReadTsv(inputPath);
        Log($"Loaded {pairs.Count} pairs.");

        var validPairs = new List<TrainingPair>(pairs.Count);
        foreach (TrainingPair pair in pairs)
        {
            try
            {
                HiraganaToRomajiUtil.HiraganaToRomaji(pair.Hiragana);
            }
            catch (StatusException e)
            {
                throw new StatusException(
                    e.Code, $"{e.Message}; Failed to convert reading for {pair.Surface}: {pair.Hiragana}", e);
            }
            validPairs.Add(pair);
        }
        Log($"Valid pairs: {validPairs.Count}");

        var aligner = new EMAligner(options.MaxGraphemeSpan, options.MaxRomajiSpan, options.Iterations,
                                    options.LengthPenalty, options.DiagonalBand, options.SupervisedTokenWeight);
        if (options.SupervisedAlignments.Length != 0)
        {
            aligner.LoadSupervisedAlignments(options.SupervisedAlignments);
        }
        aligner.Train(validPairs);

        Log("Aligning");
        var alignments = new EMAligner.Alignment[validPairs.Count];
        Parallel.For(0, validPairs.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            i => alignments[i] = aligner.Align(validPairs[i].Surface, validPairs[i].Hiragana));

        Log($"Writing aligned data to {outputPath}");
        using WritableFile output = Filesystem.NewWritableFileAsStatusOr(outputPath);
        ulong numTokens = 0;
        double totalTokenLength = 0.0;
        var uniqueTokens = new HashSet<string>(StringComparer.Ordinal);
        var alignedStr = new StringBuilder(2048);
        for (int i = 0; i < validPairs.Count; ++i)
        {
            (string surface, string hiragana) = validPairs[i];
            EMAligner.Alignment alignment = alignments[i];
            numTokens += (ulong)alignment.Count;
            alignedStr.Clear();
            foreach ((string g, string r) in alignment)
            {
                uniqueTokens.Add(g + "|" + r);
                totalTokenLength += Encoding.UTF8.GetByteCount(r);
                double logprob = aligner.GetLogProb(g, r);
                alignedStr.Append(g).Append('|').Append(r).Append('|')
                    .Append(FormatUtil.SixDigits(Math.Exp(logprob))).Append(' ');
            }
            // Remove trailing space. (C++ pop_back() on an empty string is UB;
            // an empty alignment is written as an empty field here.)
            if (alignedStr.Length > 0) alignedStr.Length--;
            if (!output.WriteString($"{surface}\t{hiragana}\t{alignedStr}\n"))
            {
                output.CheckOk();
            }
        }
        output.CheckOk();

        Log($"Unique tokens: {uniqueTokens.Count.ToString("N0", CultureInfo.InvariantCulture)}");
        Log($"Average token length: {FormatUtil.SixDigits(totalTokenLength / numTokens)}");
    }
}
