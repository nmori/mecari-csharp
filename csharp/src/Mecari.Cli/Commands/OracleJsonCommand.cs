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

// Not a C++ binary: the C# equivalent of csharp/.oracle/oracle.js (which runs
// the official WASM web demo under Node.js). Writes one JSON line per
// non-empty input line, via Mecari.WebDemo.WebDemoJson.AnalyzeToOracleJson.

using System.Text;
using Mecari.WebDemo;

namespace Mecari.Cli.Commands;

public static class OracleJsonCommand
{
    public static Command Create() => new(
        "oracle_json", "csharp/.oracle/oracle.js",
        "Not in C++: web demo JSON lines (oracle.js format) for each input line.",
        (f, ctx) =>
        {
            var model = f.String("model", "", "Model file (.bin or .bin.xz).");
            var modelId = f.String("model_id", "",
                "Model id (e.g. mecari_prons_pitch). Default: the model file name without .bin(.xz).");
            var input = f.String("input", "/dev/stdin", "Input text, 1 sentence per line.");
            var output = f.String("output", "/dev/stdout", "Output JSON lines.");
            var lattice = f.Bool("lattice", false, "Include the lattice visualization JSON (oracle.js --lattice).");
            return _ =>
            {
                if (model.Value.Length == 0) throw new CliUsageException("--model is required");
                string id = modelId.Value.Length != 0 ? modelId.Value : DefaultModelId(model.Value);
                using var engine = new MecariWebDemoEngine();
                engine.LoadModelFile(id, model.Value);
                using ReadableFile inputFile = Filesystem.NewReadableFileAsStatusOr(input.Value);
                using WritableFile outputFile = Filesystem.NewWritableFileAsStatusOr(output.Value);
                // oracle.js: contents.split(/\r?\n/), empty lines skipped.
                while (inputFile.ReadLine(out byte[] bytes))
                {
                    string line = Encoding.UTF8.GetString(bytes);
                    if (line.EndsWith('\r')) line = line[..^1];
                    if (line.Length == 0) continue;
                    outputFile.WriteLine(WebDemoJson.AnalyzeToOracleJson(engine, id, line, lattice.Value));
                }
                return 0;
            };
        })
    {
        Usage = "Usage: mecari-cli oracle_json --model=<path> [--model_id=<id>] [--input=file] [--lattice]",
        InitGoogle = false,
    };

    /// <summary><c>.../mecari_prons_pitch.bin.xz</c> → <c>mecari_prons_pitch</c>.</summary>
    public static string DefaultModelId(string modelPath)
    {
        string name = Path.GetFileName(modelPath);
        if (name.EndsWith(".xz", StringComparison.Ordinal)) name = name[..^3];
        if (name.EndsWith(".bin", StringComparison.Ordinal)) name = name[..^4];
        return name;
    }
}
