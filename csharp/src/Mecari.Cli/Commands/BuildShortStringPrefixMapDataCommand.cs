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

// C# port of the main() of
// mecari/foreign_script/foreign_to_kana/build_short_string_prefix_map_data.cc
// (logic: Mecari.ForeignScript.ForeignToKana.BuildShortStringPrefixMapData).

using Mecari.ForeignScript.ForeignToKana;

namespace Mecari.Cli.Commands;

public static class BuildShortStringPrefixMapDataCommand
{
    public static Command Create() => new(
        "build_short_string_prefix_map_data", "mecari/foreign_script/foreign_to_kana/build_short_string_prefix_map_data.cc",
        "Builds a ShortStringPrefixMap FlatBuffer from a key-value TSV.",
        (f, ctx) =>
        {
            var input = f.String("input", "mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.tsv",
                "TSV with key-value mappings");
            var output = f.String("output", "/tmp/short_string_prefix_map_data.bin", "Output binary file");
            var inverse = f.Bool("inverse", false,
                "If true, invert the TSV columns (use column 2 as key, column 1 as " +
                "value)");
            return _ =>
            {
                BuildShortStringPrefixMapData.Run(new BuildShortStringPrefixMapData.Options
                {
                    Input = input,
                    Output = output,
                    Inverse = inverse,
                });
                return 0;
            };
        });
}
