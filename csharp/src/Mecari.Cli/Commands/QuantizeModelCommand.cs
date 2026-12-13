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


// C# port of mecari/tools/quantize_model_main.cc (logic: Mecari.Tools.QuantizeModel).

using Mecari.Tools;

namespace Mecari.Cli.Commands;

public static class QuantizeModelCommand
{
    public static Command Create() => new(
        "quantize_model", "mecari/tools/quantize_model_main.cc",
        "Quantizes the weights of a linear model (fixed8 or fixed16).",
        (f, ctx) =>
        {
            var model = f.String("model", "", "model file.");
            var output = f.String("output", "", "quantized model file.");
            var type = CommonFlags.QuantizationTypeFlag(f, "type");
            return _ =>
            {
                QuantizeModel.Run(new QuantizeModelOptions { Model = model, Output = output, Type = type });
                return 0;
            };
        });
}
