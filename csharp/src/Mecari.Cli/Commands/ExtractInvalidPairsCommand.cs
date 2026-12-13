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

// C# port of mecari/foreign_script/foreign_to_kana/tools/extract_invalid_pairs_main.cc
// (logic: Mecari.ForeignScript.ForeignToKana.Tools.ExtractInvalidPairs).
// The C++ binary does not parse flags: it takes a single positional argument.

using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.Cli.Commands;

public static class ExtractInvalidPairsCommand
{
    public static Command Create() => new(
        "extract_invalid_pairs", "mecari/foreign_script/foreign_to_kana/tools/extract_invalid_pairs_main.cc",
        "foreign_to_kana: prints the invalid romaji bigram table header (arg: hiragana_to_romaji.tsv).",
        (f, ctx) => args =>
        {
            if (args.Count != 1)
            {
                throw new CliUsageException("Check failed: argc == 2 (" + (args.Count + 1) +
                                            " vs. 2) Expected a single argument (path to hiragana_to_romaji.tsv).");
            }
            ctx.Out.Write(ExtractInvalidPairs.Run(new ExtractInvalidPairs.Options { Input = args[0] }));
            return 0;
        })
    {
        Usage = "Usage: mecari-cli extract_invalid_pairs <path/to/hiragana_to_romaji.tsv>",
        RawArguments = true,
        InitGoogle = false,
    };
}
