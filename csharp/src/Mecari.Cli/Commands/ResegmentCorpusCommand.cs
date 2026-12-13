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

// C# port of mecari/importers/resegment_corpus_main.cc (logic: Mecari.Importers.ResegmentCorpusMain).

using Mecari.Importers;

namespace Mecari.Cli.Commands;

public static class ResegmentCorpusCommand
{
    public static Command Create() => new(
        "resegment_corpus", "mecari/importers/resegment_corpus_main.cc",
        "Re-segments corpora with a base model (aligning the annotations).",
        (f, ctx) =>
        {
            var model = f.String("model", "", "base model file trained with base model.");
            var input = f.String("input", "", "Comma-separated list of globs of LTSV or mcorpus paths.");
            var outputPathPrefix = f.String("output_path_prefix", "", "Output path prefix");
            var output = f.String("output", "", "Output path (alternative to --output_path_prefix)");
            var outputFormat = f.String("output_format", "", "Output format: ltsv or mcorpus.");
            var addComment = f.Bool("add_comment", true,
                "Whether to add a comment for each example indicating the source");
            var normalizeInput = f.Bool("normalize_input", false,
                "Whether to normalize the input (mecari::japanese_util::NormalizeInput).");
            var corpusSummaryPrefix = f.String("corpus_summary_prefix", "", "Summary prefix for the output corpus");
            var failOnError = f.Bool("fail_on_error", false,
                "If true, returns a non-zero exit code if alignment errors were present");
            return _ =>
            {
                ResegmentCorpusMain.Run(new ResegmentCorpusMain.Options
                {
                    Model = model,
                    Input = input,
                    OutputPathPrefix = outputPathPrefix,
                    Output = output,
                    OutputFormat = outputFormat,
                    AddComment = addComment,
                    NormalizeInput = normalizeInput,
                    CorpusSummaryPrefix = corpusSummaryPrefix,
                    FailOnError = failOnError,
                });
                return 0;
            };
        });
}
