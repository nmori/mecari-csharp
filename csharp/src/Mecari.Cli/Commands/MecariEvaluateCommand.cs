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


// C# port of mecari/mecari_evaluate_main.cc (logic: Mecari.MecariEvaluateMain).

namespace Mecari.Cli.Commands;

public static class MecariEvaluateCommand
{
    public static Command Create() => new(
        "mecari_evaluate", "mecari/mecari_evaluate_main.cc",
        "Compares a predicted corpus with an oracle corpus; prints metrics (TSV), optionally diffs.",
        (f, ctx) =>
        {
            var oracle = f.String("oracle", "", "oracle corpus");
            var predicted = f.String("predicted", "", "predicted corpus");
            var diffsPath = f.String("diffs_path", "", "If given, save diffs to the given path");
            var errorSentencesOutputPath = f.String("error_sentences_output_path", "",
                "writes oracle sentences with errors to this file as LTSV");
            var ignoreAccent = f.Bool("ignore_accent", false,
                "Ignore lexical and non-lexical pitch accents when producing the diff");
            return _ =>
            {
                MecariEvaluateMain.Run(new MecariEvaluateMain.Options
                {
                    Oracle = oracle,
                    Predicted = predicted,
                    DiffsPath = diffsPath,
                    ErrorSentencesOutputPath = errorSentencesOutputPath,
                    IgnoreAccent = ignoreAccent,
                }, ctx.Out, ctx.Error);
                return 0;
            };
        });
}
