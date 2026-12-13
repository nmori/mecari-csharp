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

// C# port of mecari/foreign_script/foreign_to_kana/tools/train_and_eval_main.cc
// (logic: Mecari.ForeignScript.ForeignToKana.Tools.TrainAndEvalTool).

using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.Cli.Commands;

public static class TrainAndEvalCommand
{
    public static Command Create() => new(
        "train_and_eval", "mecari/foreign_script/foreign_to_kana/tools/train_and_eval_main.cc",
        "foreign_to_kana: trains and evaluates the G2P model on aligned TSVs.",
        (f, ctx) =>
        {
            var trainTsv = f.String("train_tsv", "", "Training data TSV (surface\\tromaji).");
            var testTsv = f.String("test_tsv", "", "Test data TSV (surface\\tromaji).");
            var modelOutput = f.String("model_output", "", "Output path for the model FlatBuffer.");
            var metricsOutput = f.String("metrics_output", "", "Output path for evaluation metrics TSV.");
            var trainErrorsTsv = f.String("train_errors_tsv", "", "Output path for training errors TSV.");
            var testErrorsTsv = f.String("test_errors_tsv", "", "Output path for test errors TSV.");
            var arow = f.Float("arow", 70.0f, "AROW hyperparameter.");
            var fobos = f.Float("fobos", 0.036f, "FOBOS L1-regularization strength.");
            var marginBonus = f.Float("margin_bonus", 0.1f, "Margin bonus for disallowed nodes.");
            var alignmentThreshold = f.Float("alignment_threshold", 0, "Alignment probability threshold.");
            var pruneKeepRatio = f.Float("prune_keep_ratio", 0.98f, "Ratio of weights to keep in the pruned model.");
            var quantize = CommonFlags.QuantizationTypeFlag(f, "quantize");
            return _ =>
            {
                TrainAndEvalTool.Run(new TrainAndEvalTool.Options
                {
                    TrainTsv = trainTsv,
                    TestTsv = testTsv,
                    ModelOutput = modelOutput,
                    MetricsOutput = metricsOutput,
                    TrainErrorsTsv = trainErrorsTsv,
                    TestErrorsTsv = testErrorsTsv,
                    Arow = arow,
                    Fobos = fobos,
                    MarginBonus = marginBonus,
                    AlignmentThreshold = alignmentThreshold,
                    PruneKeepRatio = pruneKeepRatio,
                    Quantize = quantize,
                });
                return 0;
            };
        });
}
