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


// C# port of the library logic of mecari/importers/resegment_corpus_main.cc.
// The C++ LOG(INFO) + (stderr threshold dependent) std::cerr summary line is
// written once to Console.Error.

using Mecari.Deps.Abseil;

namespace Mecari.Importers;

public static class ResegmentCorpusMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--model</c>: base model file trained with base model.</summary>
        public string Model { get; init; } = "";

        /// <summary><c>--input</c>: Comma-separated list of globs of LTSV or mcorpus paths.</summary>
        public string Input { get; init; } = "";

        /// <summary><c>--output_path_prefix</c>: Output path prefix</summary>
        public string OutputPathPrefix { get; init; } = "";

        /// <summary><c>--output</c>: Output path (alternative to --output_path_prefix)</summary>
        public string Output { get; init; } = "";

        /// <summary><c>--output_format</c>: Output format: ltsv or mcorpus.</summary>
        public string OutputFormat { get; init; } = "";

        /// <summary><c>--add_comment</c>: Whether to add a comment for each example indicating the source</summary>
        public bool AddComment { get; init; } = true;

        /// <summary>
        /// <c>--normalize_input</c>: Whether to normalize the input
        /// (mecari::japanese_util::NormalizeInput).
        /// </summary>
        public bool NormalizeInput { get; init; }

        /// <summary><c>--corpus_summary_prefix</c>: Summary prefix for the output corpus</summary>
        public string CorpusSummaryPrefix { get; init; } = "";

        /// <summary>
        /// <c>--fail_on_error</c>: If true, returns a non-zero exit code if
        /// alignment errors were present
        /// </summary>
        public bool FailOnError { get; init; }
    }

    private static string StripSuffix(string s, string suffix) =>
        s.EndsWith(suffix, StringComparison.Ordinal) ? s[..^suffix.Length] : s;

    private static void ReportFailures(string failedOutputPath, TrainingCorpus importFailed, bool failOnError)
    {
        if (failOnError && importFailed.Sentences.Count != 0)
        {
            string contents = Filesystem.GetContents(failedOutputPath, isBinary: true);
            Console.Error.Write("Some sentences in " + failedOutputPath + " failed to align:\n" + contents);
            throw Status.Unknown("Alignment failure");
        }
    }

    private static void WriteOutput(TrainingCorpus outputCorpus, TrainingCorpus importFailed, string outputPath,
                                    CorpusFormat outputFormat, bool failOnError)
    {
        switch (outputFormat)
        {
            case CorpusFormat.Ltsv:
                Io.SaveTrainingCorpusAsLtsv(outputPath, outputCorpus);
                break;
            case CorpusFormat.Mcorpus:
                Io.SaveMcorpus(outputCorpus, outputPath);
                break;
        }
        string failedPath = outputPath;
        failedPath = StripSuffix(failedPath, ".mcorpus");
        failedPath = StripSuffix(failedPath, ".ltsv");
        string failedOutputPath = failedPath + ".ltsv.failed";
        Io.SaveOrDeleteIfEmptyTrainingCorpusAsLtsv(failedOutputPath, importFailed);
        ReportFailures(failedOutputPath, importFailed, failOnError);
    }

    private static void WriteOutputToPathPrefix(TrainingCorpus outputCorpus, TrainingCorpus importFailed,
                                                string basename, string outputPathPrefix, CorpusFormat outputFormat,
                                                bool failOnError)
    {
        string outputBasename = outputPathPrefix + basename;
        switch (outputFormat)
        {
            case CorpusFormat.Ltsv:
                Io.SaveTrainingCorpusAsLtsv(outputBasename + ".ltsv", outputCorpus);
                break;
            case CorpusFormat.Mcorpus:
                Io.SaveMcorpus(outputCorpus, outputBasename + ".mcorpus");
                break;
        }
        string failedOutputPath = outputBasename + ".ltsv.failed";
        Io.SaveOrDeleteIfEmptyTrainingCorpusAsLtsv(failedOutputPath, importFailed);
        ReportFailures(failedOutputPath, importFailed, failOnError);
    }

    public static void Process<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer,
                                                          Options options)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        string inputPath = options.Input;
        if (inputPath.Length == 0) throw Status.InvalidArgument("--input is required");
        string outputPathPrefix = options.OutputPathPrefix;
        string outputPath = options.Output;
        if ((outputPathPrefix.Length == 0) == (outputPath.Length == 0))
        {
            throw Status.InvalidArgument("--output_path_prefix or --output is required (but not both)");
        }
        bool failOnError = options.FailOnError;

        CorpusFormat outputFormat;
        string outputFormatFlag = options.OutputFormat;
        if (outputPath.Length != 0)
        {
            outputFormat = CorpusFormatFlag.CorpusFormatFromFlags(
                "output", outputPath, outputFormatFlag.Length == 0 ? "detect" : outputFormatFlag);
        }
        else
        {
            outputFormat = outputFormatFlag.Length == 0
                ? CorpusFormat.Ltsv
                : CorpusFormatFlag.CorpusFormatFromFlag(outputFormatFlag);
        }

        bool normalizeInput = options.NormalizeInput;

        var outputCorpus = new TrainingCorpus();
        var importFailed = new TrainingCorpus();
        var basenames = new HashSet<string>();
        List<string> inputFiles = Io.GetFilenames(inputPath);
        foreach (string inputFilePath in inputFiles)
        {
            string basename = Filesystem.Basename(inputFilePath);
            int dot = basename.LastIndexOf('.');
            if (dot >= 0) basename = basename[..dot];
            if (!basenames.Add(basename))
            {
                throw Status.InvalidArgument("Duplicate basename: " + basename);
            }

            TrainingCorpus inputCorpus = Io.LoadTrainingCorpusFromFile(inputFilePath);
            if (normalizeInput) ResegmentCorpusUtil.NormalizeCorpus(inputCorpus);

            if (outputPath.Length == 0)
            {
                outputCorpus.Sentences.Clear();
                importFailed.Sentences.Clear();
            }
            ResegmentCorpusUtil.ResegmentCorpus(analyzer, inputCorpus, options.CorpusSummaryPrefix + ":" + basename,
                                                outputCorpus, importFailed);

            if (!options.AddComment)
            {
                foreach (AnnotatedSentence sentence in outputCorpus.Sentences) sentence.Tokens[0].Summary = "";
            }

            Console.Error.WriteLine(basename + ": converted " + outputCorpus.Sentences.Count + ", failed " +
                                    importFailed.Sentences.Count);
            if (outputPath.Length == 0)
            {
                WriteOutputToPathPrefix(outputCorpus, importFailed, basename, outputPathPrefix, outputFormat,
                                        failOnError);
            }
        }
        if (outputPath.Length != 0)
        {
            WriteOutput(outputCorpus, importFailed, outputPath, outputFormat, failOnError);
        }
    }

    public static void Run(Options options)
    {
        if (options.Model.Length == 0) throw Status.InvalidArgument("--model is required");
        JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(options.Model, new Visitor(options));
    }

    private sealed class Visitor(Options options) : IJapaneseAnalyzerVisitor<bool>
    {
        public bool Visit<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
            where TLattice : BaseJapaneseLattice<TNode, TSubNode>
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNodeWithAccent
        {
            Process(analyzer, options);
            return true;
        }
    }
}
