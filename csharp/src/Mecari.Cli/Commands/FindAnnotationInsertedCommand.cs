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


// C# port of mecari/tools/find_annotation_inserted_main.cc (logic: Mecari.Tools.FindAnnotationInsertedMain).

using Mecari.Tools;

namespace Mecari.Cli.Commands;

public static class FindAnnotationInsertedCommand
{
    public static Command Create() => new(
        "find_annotation_inserted", "mecari/tools/find_annotation_inserted_main.cc",
        "Finds annotated tokens that had to be inserted into the lattice (not in the dictionary).",
        (f, ctx) =>
        {
            var model = f.String("model", "", "model file");
            var input = f.String("input", "/dev/stdin", "Input sentences (1 per line)");
            var output = f.String("output", "/dev/stdout", "Analysis output");
            var normalizeInput = f.Bool("normalize_input", false,
                "Whether to normalize the input (mecari::japanese_util::NormalizeInput).");
            var resegmentInput = f.Bool("resegment_input", true, "Whether to re-segment the input.");
            return _ =>
            {
                FindAnnotationInsertedMain.Run(new FindAnnotationInsertedMain.Options
                {
                    Model = model,
                    Input = input,
                    Output = output,
                    NormalizeInput = normalizeInput,
                    ResegmentInput = resegmentInput,
                });
                return 0;
            };
        });
}
