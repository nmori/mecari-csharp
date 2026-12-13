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


// C# port of mecari/mecari_analyze_main.cc (logic: Mecari.MecariAnalyzeMain).

namespace Mecari.Cli.Commands;

public static class MecariAnalyzeCommand
{
    public static Command Create() => new(
        "mecari_analyze", "mecari/mecari_analyze_main.cc",
        "Analyzes plain text (1 sentence per line) or a corpus with a model; writes mcorpus or LTSV.",
        (f, ctx) =>
        {
            var model = f.String("model", "", "model file");
            var input = f.String("input", "/dev/stdin", "Input corpus");
            var inputFormat = f.String("input_format", "detect",
                "\"plain\" or \"corpus\". Plain format is 1 sentence per line. For " +
                "corpus, only the surface is used (pron annotations are ignored)");
            var output = f.String("output", "/dev/stdout", "Analysis output");
            var outputFormat = f.String("output_format", "", "Output format: ltsv or mcorpus.");
            var normalizeInput = f.Bool("normalize_input", true,
                "Whether to normalize the input (mecari::NormalizeText).");
            var predictAccents = f.Bool("predict_accents", true, "Whether to predict pitch accents.");
            var applyMarkupConstraints = f.Bool("apply_markup_constraints", false,
                "Whether to apply the constraints specified in the markup. For use " +
                "with --input_format=corpus");
            var ignoreMarkupPitchAccent = f.Bool("ignore_markup_pitch_accent", false,
                "Ignores pitch accents provided in the markup. For use with " +
                "--apply_markup_constraints=true.");
            return _ =>
            {
                MecariAnalyzeMain.Run(new MecariAnalyzeMain.Options
                {
                    Model = model,
                    Input = input,
                    InputFormat = inputFormat,
                    Output = output,
                    OutputFormat = outputFormat,
                    NormalizeInput = normalizeInput,
                    PredictAccents = predictAccents,
                    ApplyMarkupConstraints = applyMarkupConstraints,
                    IgnoreMarkupPitchAccent = ignoreMarkupPitchAccent,
                });
                return 0;
            };
        });
}
