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

// C# port of mecari/foreign_script/foreign_to_kana/tools/extract_invalid_pairs_main.cc.
//
// Extracts invalid romaji bigrams from hiragana_to_romaji.tsv and prints a C++
// header defining `inline constexpr bool kInvalidBigrams[26][26]`.
//
// The C++ build runs this tool in a genrule to produce
// `invalid_romaji_bigrams.h`; the C# port computes the same table at runtime
// (`Compute`, used by InvalidRomajiBigrams). `Run` is the library part of the
// command-line tool.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public static class ExtractInvalidPairs
{
    private const string GeminateConsonants = "bcdfghjkmprstvwz";

    public sealed class Options
    {
        // Path to hiragana_to_romaji.tsv (the single positional argument).
        public string Input { get; set; } = "";
    }

    // Main entry point: returns the generated header text (C++ prints it to
    // stdout).
    public static string Run(Options options)
    {
        Status.Check(options.Input.Length != 0, "Expected a single argument (path to hiragana_to_romaji.tsv).");
        Status.Check(File.Exists(options.Input), $"Failed to open input: {options.Input}");
        return GenerateHeader(Compute(Filesystem.GetBinaryContents(options.Input)));
    }

    // Returns invalid[c1 - 'a', c2 - 'a'] for the bigrams of the TSV contents.
    public static bool[,] Compute(ReadOnlySpan<byte> tsv)
    {
        var romajiSet = new SortedSet<string>(StringComparer.Ordinal);
        foreach (Range lineRange in tsv.Split((byte)'\n'))
        {
            string trimmed = Encoding.UTF8.GetString(tsv[lineRange]).Trim(' ', '\t', '\n', '\v', '\f', '\r');
            if (trimmed.Length == 0) continue;
            string[] parts = trimmed.Split('\t');
            if (parts.Length == 2 && parts[1] != "'" && parts[1] != "-")
            {
                romajiSet.Add(parts[1]);
            }
        }

        var validBigrams = new HashSet<string>(StringComparer.Ordinal);
        foreach (string r in romajiSet)
        {
            for (int i = 0; i + 1 < r.Length; ++i)
            {
                validBigrams.Add(r.Substring(i, 2));
            }
        }
        foreach (string r1 in romajiSet)
        {
            foreach (string r2 in romajiSet)
            {
                validBigrams.Add(new string([r1[^1], r2[0]]));
            }
        }
        foreach (char c in GeminateConsonants)
        {
            validBigrams.Add(new string(c, 2));
        }

        var invalid = new bool[26, 26];
        for (int i = 0; i < 26; ++i)
        {
            char c1 = (char)('a' + i);
            for (int j = 0; j < 26; ++j)
            {
                char c2 = (char)('a' + j);
                invalid[i, j] = !validBigrams.Contains(new string([c1, c2]));
            }
        }
        return invalid;
    }

    // Formats the table as the C++ header written by the tool.
    public static string GenerateHeader(bool[,] invalid)
    {
        var sb = new StringBuilder();
        sb.Append("#ifndef MECARI_FOREIGN_SCRIPT_FOREIGN_TO_KANA_INVALID_ROMAJI_BIGRAMS_H_\n")
          .Append("#define MECARI_FOREIGN_SCRIPT_FOREIGN_TO_KANA_INVALID_ROMAJI_BIGRAMS_H_\n\n")
          .Append("inline constexpr bool kInvalidBigrams[26][26] = {\n");
        for (int i = 0; i < 26; ++i)
        {
            sb.Append("  {");
            for (int j = 0; j < 26; ++j)
            {
                sb.Append(invalid[i, j] ? "true" : "false");
                if (j < 25) sb.Append(", ");
            }
            sb.Append('}').Append(i < 25 ? ",\n" : "\n");
        }
        sb.Append("};\n\n")
          .Append("#endif  // MECARI_FOREIGN_SCRIPT_FOREIGN_TO_KANA_INVALID_ROMAJI_BIGRAMS_H_\n");
        return sb.ToString();
    }
}
