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

// C# port of mecari/foreign_script/foreign_to_kana/tools/align_training_data_main.cc
// (logic: Mecari.ForeignScript.ForeignToKana.Tools.AlignTrainingData).

using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.Cli.Commands;

public static class AlignTrainingDataCommand
{
    public static Command Create() => new(
        "align_training_data", "mecari/foreign_script/foreign_to_kana/tools/align_training_data_main.cc",
        "foreign_to_kana: EM-aligns (surface, reading) training pairs.",
        (f, ctx) =>
        {
            var input = f.String("input", "", "Input TSV file (surface\\treading).");
            var output = f.String("output", "", "Output aligned TSV file.");
            var iterations = f.Int32("iterations", 13, "Number of EM iterations.");
            var maxGraphemeSpan = f.Int32("max_grapheme_span", 4, "Max graphemes per node.");
            var maxRomajiSpan = f.Int32("max_romaji_span", 4, "Max romaji characters per node.");
            var lengthPenalty = f.Double("length_penalty", 2.0, "Length penalty for EM aligner.");
            var diagonalBand = f.Int32("diagonal_band", -1,
                "Diagonal band width for monotone alignment constraint. " +
                "Defaults to max_grapheme_span + max_romaji_span.");
            var supervisedTokenWeight = f.Double("supervised_token_weight", 50.0,
                "Virtual count added to each supervised (surface, reading) token " +
                "pair per M-step to prevent pruning (Constrained EM prior).");
            var supervisedAlignments = f.String("supervised_alignments", "", "Path to supervised alignments file.");
            return _ =>
            {
                AlignTrainingData.Run(new AlignTrainingData.Options
                {
                    Input = input,
                    Output = output,
                    Iterations = iterations,
                    MaxGraphemeSpan = maxGraphemeSpan,
                    MaxRomajiSpan = maxRomajiSpan,
                    LengthPenalty = lengthPenalty,
                    DiagonalBand = diagonalBand,
                    SupervisedTokenWeight = supervisedTokenWeight,
                    SupervisedAlignments = supervisedAlignments,
                });
                return 0;
            };
        });
}
