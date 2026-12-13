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


// C# port of mecari/mecari_evaluate_main.cc (library form; the command-line
// front end is `mecari-cli mecari_evaluate`).

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron;
using SubakoNlp.Evaluation;

namespace Mecari;

public static class MecariEvaluateMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--oracle</c>: oracle corpus.</summary>
        public string Oracle { get; init; } = "";

        /// <summary><c>--predicted</c>: predicted corpus.</summary>
        public string Predicted { get; init; } = "";

        /// <summary><c>--diffs_path</c>: If given, save diffs to the given path.</summary>
        public string DiffsPath { get; init; } = "";

        /// <summary><c>--error_sentences_output_path</c>: writes oracle sentences with errors to this file as LTSV.</summary>
        public string ErrorSentencesOutputPath { get; init; } = "";

        /// <summary><c>--ignore_accent</c>: Ignore lexical and non-lexical pitch accents when producing the diff.</summary>
        public bool IgnoreAccent { get; init; }
    }

    /// <summary>
    /// C++ <c>Run()</c>. The metrics TSV (C++ <c>std::cout</c>) is written to
    /// <paramref name="stdout"/> (default <see cref="Console.Out"/>), the
    /// informational message (C++ <c>std::cerr</c>) to
    /// <paramref name="stderr"/> (default <see cref="Console.Error"/>).
    /// Throws <see cref="StatusException"/>.
    /// </summary>
    public static void Run(Options options, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        stdout ??= Console.Out;
        stderr ??= Console.Error;
        var oracle = new TrainingCorpus();
        var predicted = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(options.Oracle, oracle);
        Io.LoadTrainingCorpusFromFile(options.Predicted, predicted);
        if (oracle.Sentences.Count != predicted.Sentences.Count)
        {
            // C++ QCHECK_EQ.
            throw Status.InvalidArgument(
                "Check failed: oracle.sentences_size() == predicted.sentences_size() (" +
                oracle.Sentences.Count + " vs. " + predicted.Sentences.Count + ")");
        }

        Metrics metrics = Evaluator.Evaluate(oracle, predicted);
        stdout.Write(MetricUtil.MetricsToTSV(metrics));
        stdout.Flush();

        bool ignoreAccent = options.IgnoreAccent;
        string errorSentencesOutputPath = options.ErrorSentencesOutputPath;

        string diffsPath = options.DiffsPath;
        if (diffsPath.Length != 0)
        {
            string diff = Evaluator.Diff(oracle, predicted, ignoreAccent);
            Filesystem.SetContents(diffsPath, diff);
        }

        if (errorSentencesOutputPath.Length != 0)
        {
            TrainingCorpus mispredicted = Evaluator.MispredictedOracleSentences(oracle, predicted, ignoreAccent);
            Io.SaveTrainingCorpusAsLtsv(errorSentencesOutputPath, mispredicted);
            stderr.WriteLine("Mis-predicted oracle sentences saved to:\n" + errorSentencesOutputPath);
        }
    }
}
