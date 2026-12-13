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

// C# port of mecari/foreign_script/foreign_to_kana/tools/analyze_features_main.cc
// (logic: Mecari.ForeignScript.ForeignToKana.Tools.AnalyzeFeatures).

using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.Cli.Commands;

public static class AnalyzeFeaturesCommand
{
    public static Command Create() => new(
        "analyze_features", "mecari/foreign_script/foreign_to_kana/tools/analyze_features_main.cc",
        "foreign_to_kana: reports feature statistics of a trained model on surface words.",
        (f, ctx) =>
        {
            var model = f.String("model", "", "Path to the trained model binary (size-prefixed FlatBuffer).");
            var input = f.String("input", "",
                "Path to a TSV file whose first column contains the surface words to " +
                "analyse (e.g. the aligned training TSV).");
            return _ =>
            {
                AnalyzeFeatures.Run(new AnalyzeFeatures.Options { Model = model, Input = input }, ctx.Out);
                return 0;
            };
        });
}
