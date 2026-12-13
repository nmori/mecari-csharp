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

// C# port of mecari/foreign_script/foreign_to_kana/romaji_to_kana.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.ForeignScript.ForeignToKana;

public static class RomajiToKana
{
    private static ReadOnlySpan<byte> SmallTsu => "っ"u8;

    // Appends converted Hiragana to `out` (if not null) and returns true on
    // success. When `out` is null the function only validates that the Romaji
    // can be converted.
    private static bool ConvertRomaji(ReadOnlySpan<byte> romaji, List<byte>? output)
    {
        ShortStringPrefixMap data = RomajiToHiraganaData.GetEmbeddedRomajiToHiraganaData();
        // Strip trailing ' which signals end-of-word abrupt stop (っ).
        bool endsWithSmallTsu = !romaji.IsEmpty && romaji[^1] == '\'';
        if (endsWithSmallTsu) romaji = romaji[..^1];

        while (!romaji.IsEmpty)
        {
            // Skip '.' separators (used by HiraganaToRomaji around ん before
            // vowels).
            if (romaji[0] == '.')
            {
                romaji = romaji[1..];
                continue;
            }

            // Check for consonant gemination first (e.g. "kk" → っ + "k…").
            if (romaji.Length >= 2 && romaji[0] == romaji[1] && RomajiMatchers.IsGeminatable(romaji[0]))
            {
                romaji = romaji[1..];
                ShortStringPrefixMap.Match gemMatch = data.LongestPrefixMatch(romaji);
                if (gemMatch.KeyLen == 0) return false;
                if (output != null)
                {
                    output.AddRange(SmallTsu);
                    output.AddRange(gemMatch.Value.Span);
                }
                romaji = romaji[gemMatch.KeyLen..];
                continue;
            }

            // Try direct longest prefix match.
            ShortStringPrefixMap.Match match = data.LongestPrefixMatch(romaji);

            if (match.KeyLen > 0)
            {
                output?.AddRange(match.Value.Span);
                romaji = romaji[match.KeyLen..];
                continue;
            }

            return false;
        }

        if (output != null && endsWithSmallTsu) output.AddRange(SmallTsu);
        return true;
    }

    // Converts our specific Romaji format to Hiragana.
    // Applies preprocessing to handle macrons and gemination at end of word.
    //
    // This is NOT a general-purpose Romaji-to-Hiragana converter, the "romaji"
    // here is an internal format of the `foreign_to_kana` library.
    //
    // Throws a StatusException (InvalidArgument) on failure.
    public static byte[] RomajiToHiragana(ReadOnlySpan<byte> romaji) =>
        TryRomajiToHiragana(romaji) ??
        throw Status.InvalidArgument("Failed to convert Romaji: " + Encoding.UTF8.GetString(romaji));

    /// <inheritdoc cref="RomajiToHiragana(ReadOnlySpan{byte})"/>
    public static string RomajiToHiragana(string romaji) =>
        Encoding.UTF8.GetString(RomajiToHiragana(Encoding.UTF8.GetBytes(romaji)));

    // Like RomajiToHiragana, but returns null on failure.
    public static byte[]? TryRomajiToHiragana(ReadOnlySpan<byte> romaji)
    {
        var result = new List<byte>(romaji.Length * 3);
        if (!ConvertRomaji(romaji, result)) return null;
        return [.. result];
    }

    // Returns true if and only if `romaji` can be successfully converted by
    // `RomajiToHiragana`.
    public static bool CanConvertRomajiToHiragana(ReadOnlySpan<byte> romaji) => ConvertRomaji(romaji, null);

    /// <inheritdoc cref="CanConvertRomajiToHiragana(ReadOnlySpan{byte})"/>
    public static bool CanConvertRomajiToHiragana(string romaji) =>
        CanConvertRomajiToHiragana(Encoding.UTF8.GetBytes(romaji));
}
