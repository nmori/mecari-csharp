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

// C# port of mecari/importers/import_unidic_main.cc (logic: Mecari.Importers.ImportUnidicMain).

using Mecari.Importers;

namespace Mecari.Cli.Commands;

public static class ImportUnidicCommand
{
    public static Command Create() => new(
        "import_unidic", "mecari/importers/import_unidic_main.cc",
        "Imports a Unidic dictionary into a Mecari text dictionary.",
        (f, ctx) =>
        {
            var unidicDir = f.String("unidic_dir", "", "Unidic directory.");
            var pronAlignerDataPath = f.String("pron_aligner_data_path", "",
                "Path to pronunciation aligner data FlatBuffer file.");
            var output = f.String("output", "", "output mecari text dictionary file.");
            var pronType = CommonFlags.PronTypeFlag(f);
            return _ =>
            {
                ImportUnidicMain.Run(new ImportUnidicMain.Options
                {
                    UnidicDir = unidicDir,
                    PronAlignerDataPath = pronAlignerDataPath,
                    Output = output,
                    PronType = pronType,
                });
                return 0;
            };
        });
}
