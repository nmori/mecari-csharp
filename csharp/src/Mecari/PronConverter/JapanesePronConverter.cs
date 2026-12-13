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


// C# port of mecari/pron_converter/pron_converter.h/.cc
// (C++ namespace mecari::japanese_pron_converter).

using System.Text;
using Mecari.Deps.Re2;
using Mecari.ForeignScript;
using Mecari.Internal;
using Subako.Nlp.Unicode;

namespace Mecari.PronConverter;

public sealed class ToPronConversionOptions
{
    public enum ConversionMode
    {
        ForHyojungoTts,
        ForTenji,
    }

    public ConversionMode Mode { get; init; } = ConversionMode.ForHyojungoTts;

    public static readonly ToPronConversionOptions Default = new();
}

public static class JapanesePronConverter
{
    // The code in this file classifies mora + vowel into 5 groups:
    //
    // Group 0: Any of あかさたなはまやらわがざだばぱぁゃゎ followed by あ.
    // Group 1: Any of いきしちにひみりぎじぢびぴぃ followed by い.
    // Group 2: Any of うくすつぬふむゆるゔぐずづぶぷぅゅ followed by う.
    // Group 3: Any of えけせてねへめれげぜでべぺぇ followed by い or え.
    // Group 4: Any of おこそとのほもよろをごぞどぼぽぉょ followed by う or お.
    //
    // Only groups 2 and 4 are allowed for Tenji elongation.
    // Moreover, in group 4, only the う suffix is allowed.
    private static bool TenjiLongVowelTypesContains(int type) => type == 2 || type == 4;

    private static readonly (byte[] From, byte[] To)[] CommonReplacements = AbslStrings.Utf8Replacements(
        ("ヷ", "わ"),
        ("ゐ", "い"),
        ("ヰ", "い"),
        ("ヸ", "い"),
        ("ゑ", "え"),
        ("ヱ", "え"),
        ("ヹ", "え"));

    private static readonly (byte[] From, byte[] To)[] HyojungoTtsReplacements = AbslStrings.Utf8Replacements(
        ("づ", "ず"),
        ("ぢ", "じ"),
        ("ヲ", "お"),
        ("を", "お"),
        ("ヺ", "お"));

    private static readonly (byte[] From, byte[] To)[] TenjiReplacements = AbslStrings.Utf8Replacements(
        ("ヺ", "を"));

    private static readonly Lazy<Re2Regex>[] KLongVowelRe =
    [
        new(() => new Re2Regex("([あかさたなはまやらわがざだばぱぁゃゎ])あ")),
        new(() => new Re2Regex("([いきしちにひみりぎじぢびぴぃ])い")),
        new(() => new Re2Regex("([うくすつぬふむゆるゔぐずづぶぷぅゅ])う")),
        new(() => new Re2Regex("([えけせてねへめれげぜでべぺぇ])[いえ]")),
        new(() => new Re2Regex("([おこそとのほもよろをごぞどぼぽぉょ])[うお]")),
    ];

    private static readonly Lazy<Re2Regex> KLongVowelReType4ForTenji =
        new(() => new Re2Regex("([おこそとのほもよろをごぞどぼぽぉょ])う"));

    /// <summary>
    /// Heuristically converts Japanese reading to pron.
    /// The conversion is not always perfect.
    /// </summary>
    public static byte[] ToPron(ReadOnlySpan<byte> reading, ToPronConversionOptions? options = null)
    {
        options ??= ToPronConversionOptions.Default;
        byte[] output = JapaneseUtil.ToHiragana(reading);
        output = AbslStrings.StrReplaceAll(output, CommonReplacements);
        switch (options.Mode)
        {
            case ToPronConversionOptions.ConversionMode.ForHyojungoTts:
                output = AbslStrings.StrReplaceAll(output, HyojungoTtsReplacements);
                break;
            case ToPronConversionOptions.ConversionMode.ForTenji:
                output = AbslStrings.StrReplaceAll(output, TenjiReplacements);
                break;
        }
        for (int j = 0; j < 5; ++j)
        {
            if (options.Mode == ToPronConversionOptions.ConversionMode.ForTenji && !TenjiLongVowelTypesContains(j))
            {
                continue;
            }
            Re2Regex.GlobalReplace(
                ref output,
                j == 4 && options.Mode == ToPronConversionOptions.ConversionMode.ForTenji
                    ? KLongVowelReType4ForTenji.Value
                    : KLongVowelRe[j].Value,
                "\\1ー"u8);
        }

        return output;
    }

    /// <inheritdoc cref="ToPron(ReadOnlySpan{byte}, ToPronConversionOptions?)"/>
    public static string ToPron(string reading, ToPronConversionOptions? options = null) =>
        Encoding.UTF8.GetString(ToPron(Encoding.UTF8.GetBytes(reading), options));

    private static readonly Lazy<Re2Regex>[] KLongVowelSuffix =
    [
        new(() => new Re2Regex("[あかさたなはまやらわがざだばぱぁゃゎ]$")),
        new(() => new Re2Regex("[いきしちにひみりぎじぢびぴぃ]$")),
        new(() => new Re2Regex("[うくすつぬふむゆるゔぐずづぶぷぅゅ]$")),
        new(() => new Re2Regex("[えけせてねへめれげぜでべぺぇ]$")),
        new(() => new Re2Regex("[おこそとのほもよろをごぞどぼぽぉょ]$")),
    ];

    private static readonly byte[][][] KOriginalVowel =
    [
        ["あ"u8.ToArray()],
        ["い"u8.ToArray()],
        ["う"u8.ToArray()],
        ["い"u8.ToArray(), "え"u8.ToArray()],
        ["う"u8.ToArray(), "お"u8.ToArray()],
    ];

    private static readonly byte[][] KTenjiOriginalVowelType4 = ["う"u8.ToArray()];

    private static readonly Lazy<Re2Regex> KVowelRe = new(() => new Re2Regex("^(あ|い|う|え|お|ア|イ|ウ|エ|オ)$"));

    // Keeps the original reading when the surface isn't Kanji or ASCII.
    private static readonly Lazy<Re2Regex> KAllowRe = new(() => new Re2Regex("^(\\p{Han}+|[a-zA-Z])$"));

    // If surface is in Hiragana, do not make automatic conversion except
    // for the last characters. e.g., 食べよう -> たべよー
    private static readonly Lazy<Re2Regex> KSuffixHiraganaRe =
        new(() => new Re2Regex(".+([\\p{Hiragana}ー]{2,2})$"));

    private static byte[] ToPronInternal(PronAlignerData pronAlignerData, ArraySegment<byte> surface,
                                         ArraySegment<byte> reading, ToPronConversionOptions options)
    {
        if (surface.Count == 0) return ToPron(reading, options);

        ReadOnlySpan<byte> s = surface;
        ReadOnlySpan<byte> r = reading;
        // Some heuristic rules.
        if ((s.SequenceEqual("いう"u8) || s.SequenceEqual("言う"u8) || s.SequenceEqual("云う"u8)) &&
            (r.SequenceEqual("ゆう"u8) || r.SequenceEqual("ゆー"u8)))
        {
            return "いう"u8.ToArray();
        }
        else if (s.SequenceEqual("は"u8) && r.SequenceEqual("は"u8))
        {
            return "わ"u8.ToArray();
        }
        else if (s.SequenceEqual("を"u8) && r.SequenceEqual("を"u8))
        {
            return "お"u8.ToArray();
        }
        else if (s.SequenceEqual("へ"u8) && r.SequenceEqual("へ"u8))
        {
            return "え"u8.ToArray();
        }

        var aligner = new PronAligner(pronAlignerData, surface, reading);
        var alignments = new PronAlignment(aligner.Alignment);

        var keepAsIs = new List<bool>();
        PronExceptions.RewriteAlignmentWithExceptions(alignments, keepAsIs);

        bool MaybeRewrite(int i, int type, byte[] prev, ref byte[] readingOut)
        {
            if (options.Mode == ToPronConversionOptions.ConversionMode.ForTenji &&
                !TenjiLongVowelTypesContains(type))
            {
                return false;
            }
            bool modified = false;
            if (Re2Regex.PartialMatch(prev, KLongVowelSuffix[type].Value))
            {
                long minCost = int.MaxValue;
                byte[][] originalVowels =
                    options.Mode == ToPronConversionOptions.ConversionMode.ForTenji && type == 4
                        ? KTenjiOriginalVowelType4
                        : KOriginalVowel[type];
                foreach (byte[] originalVowel in originalVowels)
                {
                    ReadOnlySpan<byte> second = alignments[i].Pron;
                    byte[] q = [.. originalVowel, .. second[Utf8Decode.FirstUtf8CodePointLen(second)..]];
                    if (PronAligner.GetAlignmentCost(pronAlignerData, alignments[i].Surface, q, out uint cost) &&
                        cost < minCost)
                    {
                        readingOut = q;
                        modified = true;
                        minCost = cost;
                    }
                }
            }
            return modified;
        }

        var output = new List<byte>();
        byte[] prev = [];
        for (int i = 0; i < alignments.Count; ++i)
        {
            byte[] readingI = alignments[i].Pron.ToArray();
            if (keepAsIs[i])
            {
                // Skip to rewrite this token.
            }
            else if (!Re2Regex.PartialMatch(alignments[i].Surface, KAllowRe.Value))
            {
                if (readingI.AsSpan().SequenceEqual("ー"u8) &&
                    Re2Regex.PartialMatch(alignments[i].Surface, KVowelRe.Value))
                {
                    readingI = JapaneseUtil.ToHiragana(alignments[i].Surface);
                }
            }
            else
            {
                if (i > 0 && readingI.AsSpan().StartsWith("ー"u8))
                {
                    for (int type = 0; type < 5; ++type)
                    {
                        if (MaybeRewrite(i, type, prev, ref readingI)) break;
                    }
                }
                readingI = ToPron(readingI, options);
            }
            output.AddRange(readingI);
            prev = readingI;
        }

        byte[] result = [.. output];
        var suffixHiragana1 = new Re2Arg<byte[]>();
        var suffixHiragana2 = new Re2Arg<byte[]>();
        if (Re2Regex.PartialMatch(surface, KSuffixHiraganaRe.Value, suffixHiragana1) &&
            Re2Regex.PartialMatch(result, KSuffixHiraganaRe.Value, suffixHiragana2) &&
            suffixHiragana1.Value.AsSpan().SequenceEqual(suffixHiragana2.Value))
        {
            byte[] suffix = ToPron(suffixHiragana1.Value, options);
            if (!suffixHiragana1.Value.AsSpan().SequenceEqual(suffix))
            {
                result = [.. result.AsSpan(0, result.Length - suffixHiragana1.Value.Length), .. suffix];
            }
        }

        return result;
    }

    private static byte[]? MatchPronPrefixIgnoringLongVowels(ReadOnlySpan<byte> pronPrefix, ReadOnlySpan<byte> pron)
    {
        if (pron.StartsWith(pronPrefix)) return pronPrefix.ToArray();
        ReadOnlySpan<byte> prefixRemaining = pronPrefix;
        ReadOnlySpan<byte> pronRemaining = pron;
        while (!prefixRemaining.IsEmpty)
        {
            if (pronRemaining.IsEmpty)
            {
                if (prefixRemaining.SequenceEqual("ー"u8))
                {
                    return pron[..(pron.Length - pronRemaining.Length)].ToArray();
                }
                return null;
            }
            int prefixCp = Utf8Decode.DecodeUtf8(prefixRemaining, out int prefixCpLen);
            int pronCp = Utf8Decode.DecodeUtf8(pronRemaining, out int pronCpLen);
            if (pronCp == prefixCp)
            {
                prefixRemaining = prefixRemaining[prefixCpLen..];
                pronRemaining = pronRemaining[pronCpLen..];
            }
            else if (prefixCp == 'ー')
            {
                prefixRemaining = prefixRemaining[prefixCpLen..];
            }
            else if (pronCp == 'ー')
            {
                pronRemaining = pronRemaining[pronCpLen..];
            }
            else
            {
                return null;
            }
        }
        return pron[..(pron.Length - pronRemaining.Length)].ToArray();
    }

    /// <summary>
    /// Given any pron/reading-ish representation for surface,
    /// returns the canonical pronunciation form.
    /// The conversion is not fast. This function uses PronAligner
    /// to find character-to-mora alignments to to prevent invalid
    /// conversions. For example:
    ///   武井 -> たけい (not たけー).
    ///   女王 -> じょおー (not じょーう)
    ///
    /// If `for_tenji` is true, the conversion will be different from the
    /// conversion used for speech.
    ///
    /// For example:
    /// Spelling | Reading   | Speech   | Tenji
    /// ---------|-----------|----------|-----------
    /// 東京      | とうきょう | とーきょー | とーきょー (same as speech)
    /// 平成      | へいせい   | へーせー  | へいせい (tenji pron is not elongated)
    /// </summary>
    public static byte[] ToPron(PronAlignerData pronAlignerData, ArraySegment<byte> surface,
                                ReadOnlySpan<byte> reading, ToPronConversionOptions? options = null)
    {
        options ??= ToPronConversionOptions.Default;
        var normalized = new List<byte>();
        var nonhiragana = new List<byte[]>();

        // Remove Non-hiragana part from `reading`.
        {
            ReadOnlySpan<byte> input = reading;
            while (!input.IsEmpty)
            {
                int c = Utf8Decode.DecodeUtf8(input, out int mblen);
                if (c == 0x30FC || (c >= 0x3041 && c <= 0x309F))
                {
                    // hiragana
                    normalized.AddRange(input[..mblen]);
                    nonhiragana.Add([]);
                }
                else
                {
                    nonhiragana.Add(input[..mblen].ToArray());
                }
                input = input[mblen..];
            }
        }

        byte[] output = ToPronInternal(pronAlignerData, surface, normalized.ToArray(), options);

        // Restores escaped non-Hiragana part.
        var result = new List<byte>();
        ReadOnlySpan<byte> pron = output;
        foreach (byte[] v in nonhiragana)
        {
            if (v.Length == 0)
            {
                // NOTE: C++ reads past the end (UB) when `pron` is exhausted;
                // here nothing is appended in that case.
                int mblen = pron.IsEmpty ? 0 : Math.Min(Utf8Decode.FirstUtf8CodePointLen(pron), pron.Length);
                result.AddRange(pron[..mblen]);
                pron = pron[mblen..];
            }
            else
            {
                result.AddRange(v);
            }
        }
        result.AddRange(pron);

        return [.. result];
    }

    /// <inheritdoc cref="ToPron(PronAlignerData, ArraySegment{byte}, ReadOnlySpan{byte}, ToPronConversionOptions?)"/>
    public static string ToPron(PronAlignerData pronAlignerData, string surface, string reading,
                                ToPronConversionOptions? options = null) =>
        Encoding.UTF8.GetString(ToPron(pronAlignerData, Encoding.UTF8.GetBytes(surface),
                                       Encoding.UTF8.GetBytes(reading), options));

    private static readonly (byte[] Surface, byte[] Pron)[] KRemovePrefixes =
    [
        ("99"u8.ToArray(), "ないんてぃないん"u8.ToArray()),
        ("007"u8.ToArray(), "ぜろぜろせぶん"u8.ToArray()),
        ("007"u8.ToArray(), "だぶるおーせぶん"u8.ToArray()),
    ];

    private static readonly Lazy<Re2Regex> KValidFollowingSurface = new(() => new Re2Regex(@"^\p{Han}"));

    private static readonly (byte[] From, byte[] To)[] CleanSurfaceReplacements =
        AbslStrings.Utf8Replacements((" ", ""), ("・", ""));

    /// <summary>
    /// Heuristically replace は with わ in the reading.
    /// は is used instead of わ in IME input and sometimes in readings.
    /// </summary>
    public static byte[] HeuristicallyReplaceHaWithWa(PronAlignerData pronAlignerData, ReadOnlySpan<byte> surface,
                                                      ReadOnlySpan<byte> reading)
    {
        if (reading.IndexOf("は"u8) < 0) return reading.ToArray();

        // Remove some known prefixes to help alignment.
        var result = new List<byte>();
        bool removedKnownPrefix = false;
        foreach ((byte[] surfacePrefix, byte[] pronPrefix) in KRemovePrefixes)
        {
            if (surface.StartsWith(surfacePrefix) && reading.StartsWith(pronPrefix))
            {
                surface = surface[surfacePrefix.Length..];
                reading = reading[pronPrefix.Length..];
                result.AddRange(pronPrefix);
                removedKnownPrefix = true;
                break;
            }
        }

        // Remove some non-pronounced characters from the surface to help alignment.
        byte[] cleanedSurface = AbslStrings.StrReplaceAll(surface, CleanSurfaceReplacements);

        var aligner = new PronAligner(pronAlignerData, cleanedSurface, reading.ToArray());

        bool IsExcluded(ArraySegment<byte> surfacePart)
        {
            ReadOnlySpan<byte> surfaceBefore = cleanedSurface.AsSpan(0, surfacePart.Offset);

            // よなは is an Okinawan last name, often written in Hiragana.
            // NB: We already know at this point that the surface after this starts
            // with a kanji (see `kValidFollowingSurface`).
            return surfaceBefore.EndsWith("よな"u8);
        }

        PronAlignment alignments = aligner.Alignment;
        for (int i = 0; i < alignments.Count; ++i)
        {
            if (!(alignments[i].Surface.AsSpan().SequenceEqual("は"u8) &&
                  alignments[i].Pron.AsSpan().SequenceEqual("は"u8)) ||
                (i == 0 && !removedKnownPrefix) || i == alignments.Count - 1 ||
                !Re2Regex.PartialMatch(alignments[i + 1].Surface, KValidFollowingSurface.Value) ||
                IsExcluded(alignments[i].Surface))
            {
                result.AddRange(alignments[i].Pron);
            }
            else
            {
                result.AddRange("わ"u8);
            }
        }
        return [.. result];
    }

    /// <inheritdoc cref="HeuristicallyReplaceHaWithWa(PronAlignerData, ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public static string HeuristicallyReplaceHaWithWa(PronAlignerData pronAlignerData, string surface,
                                                      string reading) =>
        Encoding.UTF8.GetString(HeuristicallyReplaceHaWithWa(pronAlignerData, Encoding.UTF8.GetBytes(surface),
                                                             Encoding.UTF8.GetBytes(reading)));

    // absl::ByAnyChar(" -.:·") splits on any of these *bytes* (· is 2 bytes).
    private static readonly byte[] RomajiWordDelimiters = Encoding.UTF8.GetBytes(" -.:·");

    /// <summary>
    /// Converts a romaji reading to pronunciation while respecting word boundaries.
    ///
    /// Example:
    /// {"SEKAI NO OWARI", "せかいのおわり"} => "せかいのおわり" (unchanged)
    /// Conversion that does not respect word boundaries would produce
    /// "せかいのーわり" (wrong).
    ///
    /// Handles unmarked long vowels, e.g.:
    /// {"tohoku", "とうほく"} => "とーほく"
    /// </summary>
    public static byte[]? RomajiReadingToPron(ReadOnlySpan<byte> surface, ReadOnlySpan<byte> reading)
    {
        ReadOnlySpan<byte> kChoonpu = "ー"u8;
        var result = new List<byte>();
        ReadOnlySpan<byte> remaining = reading;
        bool prevPartChoonpu = false;
        ReadOnlySpan<byte> rest = surface;
        while (true)
        {
            // absl::StrSplit(..., absl::ByAnyChar(...), absl::SkipEmpty()).
            int delim = rest.IndexOfAny(RomajiWordDelimiters);
            ReadOnlySpan<byte> word = delim < 0 ? rest : rest[..delim];
            bool last = delim < 0;
            if (!last) rest = rest[(delim + 1)..];
            if (!word.IsEmpty)
            {
                if (remaining.IsEmpty) return null;
                byte[]? wordPron = RomajiToHiraganaPron.Convert(word);
                if (wordPron is null) return null;
                byte[] longvowelizedWordPron = ToPron(wordPron);
                byte[] remainingPron = ToPron(remaining);
                byte[]? pronPrefix = MatchPronPrefixIgnoringLongVowels(longvowelizedWordPron, remainingPron);
                if (pronPrefix is null && prevPartChoonpu)
                {
                    // Try to match without the leading ー.
                    remaining = remaining[kChoonpu.Length..];
                    remainingPron = ToPron(remaining);
                    pronPrefix = MatchPronPrefixIgnoringLongVowels(longvowelizedWordPron, remainingPron);
                    result.AddRange(kChoonpu);
                }
                if (pronPrefix is null) return null;
                result.AddRange(pronPrefix);
                remaining = remaining[pronPrefix.Length..];
                ReadOnlySpan<byte> remainingPronRest = remainingPron.AsSpan(pronPrefix.Length);
                if (remainingPronRest.SequenceEqual(kChoonpu))
                {
                    // Final ー.
                    result.AddRange(kChoonpu);
                    remaining = remaining[kChoonpu.Length..];
                }
                prevPartChoonpu = remainingPronRest.StartsWith(kChoonpu);
            }
            if (last) break;
        }
        if (!remaining.IsEmpty) return null;
        return [.. result];
    }

    /// <inheritdoc cref="RomajiReadingToPron(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public static string? RomajiReadingToPron(string surface, string reading) =>
        RomajiReadingToPron(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(reading)) is { } r
            ? Encoding.UTF8.GetString(r)
            : null;
}
