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


// C# port of mecari/tools/prune_model_weights_main.cc (logic: Mecari.Tools.PruneModelWeights).

using Mecari.Tools;

namespace Mecari.Cli.Commands;

public static class PruneModelWeightsCommand
{
    public static Command Create() => new(
        "prune_model_weights", "mecari/tools/prune_model_weights_main.cc",
        "Prunes the smallest weights of a linear model.",
        (f, ctx) =>
        {
            var model = f.String("model", "", "input model file.");
            var output = f.String("output", "", "output model file.");
            var keep = f.Float("keep", 1.0f, "Ratio of the weights to keep.");
            var jaPitchAccentsKeep = f.Float("ja_pitch_accents_keep", 1.0f,
                "Ratio of the weights to keep in the pitch accents model.");
            return _ =>
            {
                PruneModelWeights.Run(new PruneModelWeightsOptions
                {
                    Model = model,
                    Output = output,
                    Keep = keep,
                    JaPitchAccentsKeep = jaPitchAccentsKeep,
                });
                return 0;
            };
        });
}
