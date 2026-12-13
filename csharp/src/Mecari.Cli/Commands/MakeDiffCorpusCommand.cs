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


// C# port of mecari/tools/make_diff_corpus_main.cc (logic: Mecari.Tools.MakeDiffCorpusMain).

using Mecari.Tools;

namespace Mecari.Cli.Commands;

public static class MakeDiffCorpusCommand
{
    public static Command Create() => new(
        "make_diff_corpus", "mecari/tools/make_diff_corpus_main.cc",
        "Makes an mcorpus of the differences between corpora A and B (prons from B).",
        (f, ctx) =>
        {
            var inputA = f.String("input_a", "", "Path to corpus A");
            var inputB = f.String("input_b", "", "Path to corpus B");
            var maxDiffs = f.Size("max_diffs", 1,
                "Maximum number of non-consecutive diffs allowed per sentence. If " +
                "there are more than this many diffs, the sentence is skipped.");
            var output = f.String("output", "/dev/stdout",
                "Produces an mcorpus with only the diffs between A and B, annotated " +
                "with pron from B.");
            return _ =>
            {
                MakeDiffCorpusMain.Run(new MakeDiffCorpusMain.Options
                {
                    InputA = inputA,
                    InputB = inputB,
                    MaxDiffs = maxDiffs,
                    Output = output,
                });
                return 0;
            };
        });
}
