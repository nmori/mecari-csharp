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


// C# port of mecari/tools/fixup_corpus_prons_main.cc (logic: Mecari.Tools.FixupCorpusPronsMain).

using Mecari.Tools;

namespace Mecari.Cli.Commands;

public static class FixupCorpusPronsCommand
{
    public static Command Create() => new(
        "fixup_corpus_prons", "mecari/tools/fixup_corpus_prons_main.cc",
        "Fixes up the pronunciations of a corpus; converts between LTSV and mcorpus.",
        (f, ctx) =>
        {
            var input = f.String("input", "/dev/stdin", "Input path.");
            var inputFormat = f.String("input_format", "detect", "Input format: ltsv or mcorpus.");
            var output = f.String("output", "/dev/stdout", "Output path.");
            var outputFormat = f.String("output_format", "detect", "Output format: ltsv or mcorpus.");
            var insertSpaces = f.Bool("insert_spaces", false,
                "If true, heuristically insert spaces between tokens. Use for " +
                "corpora without whitespace information");
            var addLineSummary = f.Bool("add_line_summary", false,
                "If true, will add annotate each sentence with the " +
                "source file and line number.");
            return _ =>
            {
                FixupCorpusPronsMain.Run(new FixupCorpusPronsMain.Options
                {
                    Input = input,
                    InputFormat = inputFormat,
                    Output = output,
                    OutputFormat = outputFormat,
                    InsertSpaces = insertSpaces,
                    AddLineSummary = addLineSummary,
                });
                return 0;
            };
        });
}
