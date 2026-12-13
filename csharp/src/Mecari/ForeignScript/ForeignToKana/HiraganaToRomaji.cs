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

// C# port of mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.ForeignScript.ForeignToKana;

public static class HiraganaToRomajiUtil
{
    private static ReadOnlySpan<byte> SmallTsu => "っ"u8;

    private static ReadOnlySpan<byte> N => "ん"u8;

    // Converts a full Hiragana string to a Romaji string.
    // Handles gemination (っ) by duplicating the consonant of the next mora.
    // Throws a StatusException (InvalidArgument) on unknown input.
    public static byte[] HiraganaToRomaji(ReadOnlySpan<byte> hiragana) =>
        TryHiraganaToRomaji(hiragana, out StatusException? error) ?? throw error!;

    /// <inheritdoc cref="HiraganaToRomaji(ReadOnlySpan{byte})"/>
    public static string HiraganaToRomaji(string hiragana) =>
        Encoding.UTF8.GetString(HiraganaToRomaji(Encoding.UTF8.GetBytes(hiragana)));

    // Like HiraganaToRomaji, but returns null and the (unthrown) error instead
    // of throwing.
    public static byte[]? TryHiraganaToRomaji(ReadOnlySpan<byte> hiragana, out StatusException? error)
    {
        ShortStringPrefixMap trieMap = HiraganaToRomajiData.GetEmbeddedHiraganaToRomajiData();
        var result = new List<byte>(hiragana.Length);
        while (!hiragana.IsEmpty)
        {
            // Find the longest prefix match.
            ShortStringPrefixMap.Match match = trieMap.LongestPrefixMatch(hiragana);
            if (match.KeyLen == 0)
            {
                error = Status.InvalidArgument(
                    "Unknown Hiragana input: " + Encoding.UTF8.GetString(hiragana[..Math.Min(6, hiragana.Length)]));
                return null;
            }
            ReadOnlySpan<byte> bestKey = hiragana[..match.KeyLen];
            if (bestKey.SequenceEqual(SmallTsu))
            {
                // っ: geminate the first consonant of the following mora.
                ReadOnlySpan<byte> rest = hiragana[bestKey.Length..];
                if (!rest.IsEmpty)
                {
                    // Try to find the romaji of the next mora (longest prefix of
                    // rest).
                    ShortStringPrefixMap.Match nextMatch = trieMap.LongestPrefixMatch(rest);
                    if (!nextMatch.Value.IsEmpty)
                    {
                        result.Add(nextMatch.Value.Span[0]);
                        hiragana = hiragana[bestKey.Length..];
                        continue;
                    }
                }
            }

            result.AddRange(match.Value.Span);
            bool isN = bestKey.SequenceEqual(N);
            hiragana = hiragana[bestKey.Length..];

            if (isN)
            {
                // ん: insert '.' before a following vowel, 'y' mora, or at the
                // end.
                if (hiragana.IsEmpty)
                {
                    result.Add((byte)'.');
                }
                else
                {
                    ShortStringPrefixMap.Match nextMatch = trieMap.LongestPrefixMatch(hiragana);
                    if (!nextMatch.Value.IsEmpty)
                    {
                        byte nextFirst = nextMatch.Value.Span[0];
                        if (nextFirst is (byte)'a' or (byte)'i' or (byte)'u' or (byte)'e' or (byte)'o' or (byte)'y')
                        {
                            result.Add((byte)'.');
                        }
                    }
                }
            }
        }
        error = null;
        return [.. result];
    }
}
