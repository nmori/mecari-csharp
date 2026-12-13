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

// C# port of mecari/importers/make_mozc_compound_counterexamples_main.cc
// (logic: Mecari.Importers.MakeMozcCompoundCounterexamplesMain).

using Mecari.Importers;

namespace Mecari.Cli.Commands;

public static class MakeMozcCompoundCounterexamplesCommand
{
    public static Command Create() => new(
        "make_mozc_compound_counterexamples", "mecari/importers/make_mozc_compound_counterexamples_main.cc",
        "Makes counterexamples for Mozc compound entries with a base model.",
        (f, ctx) =>
        {
            var model = f.String("model", "", "base model file.");
            var input = f.String("input", "", "input corpus");
            var output = f.String("output", "", "output corpus");
            return _ =>
            {
                MakeMozcCompoundCounterexamplesMain.Run(new MakeMozcCompoundCounterexamplesMain.Options
                {
                    Model = model,
                    Input = input,
                    Output = output,
                });
                return 0;
            };
        });
}
