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

// C# port of the genrule-generated
// mecari/foreign_script/foreign_to_kana/invalid_romaji_bigrams.h
// (`kInvalidBigrams[26][26]`), computed lazily at runtime from the embedded
// hiragana_to_romaji.tsv with the ported generator (tools/extract_invalid_pairs).

using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.ForeignScript.ForeignToKana;

public static class InvalidRomajiBigrams
{
    private static readonly Lazy<bool[]> Table = new(() =>
    {
        bool[,] invalid = ExtractInvalidPairs.Compute(EmbeddedData.HiraganaToRomajiTsv);
        var flat = new bool[26 * 26];
        for (int i = 0; i < 26; ++i)
        {
            for (int j = 0; j < 26; ++j)
            {
                flat[i * 26 + j] = invalid[i, j];
            }
        }
        return flat;
    });

    // kInvalidBigrams[a][b], a and b in [0, 26).
    public static bool IsInvalid(int a, int b) => Table.Value[a * 26 + b];
}
