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


// C# port of mecari/input_normalization.h/.cc.

using System.Text;
using Mecari.Deps.Icu;
using Mecari.Deps.Re2;
using Subako.Nlp.Unicode;

namespace Mecari;

public sealed class NormalizeTextOptions
{
    /// <summary>
    /// Whether to apply Braille-specific normalization rules:
    /// - Circled alphanumerics (e.g. ①) are preserved.
    /// - Numbers other than superscripts and subscripts are NFKC-normalized.
    /// - Whitespace is preserved (not collapsed, and trailing whitespace is not
    ///   removed).
    /// </summary>
    public bool ForBraille { get; set; }
}

/// <summary>Analyzer input normalization (port of <c>input_normalization.h</c>).</summary>
public static class InputNormalization
{
    private static bool IsCircleAlphanumeric(int c) =>
        (c >= '①' && c <= '⑳') || (c >= 'Ⓐ' && c <= '⓿') ||
        (c >= 0x1F10B && c <= 0x1F10C) /* 🄋..🄌 */ || (c >= 0x1F12B && c <= 0x1F12F) /* 🄫..🄯 */ ||
        (c >= 0x1F150 && c <= 0x1F169) /* 🅐..🅩 */;

    private static bool IsCjkCompatibilityCodePointWithSuperscript(int c) =>
        c == '㍸' || c == '㍹' || c == '㎟' || c == '㎠' || c == '㎡' ||
        c == '㎢' || c == '㎣' || c == '㎤' || c == '㎥' || c == '㎦' ||
        c == '㎨' || c == '㎯';

    private static bool IsSuperscriptOrSubscript(int c) =>
        c == '²' || c == '³' || c == '¹' ||
        // U+209F will be the highest newly assigned subscript
        // code point in the next Unicode release.
        // https://www.unicode.org/L2/L2024/24221.htm#181-C35
        (c >= '⁰' && c <= 0x209F);

    private static bool IsNormalizableLetterlikeSymbol(int c) =>
        c == 'ℯ' ||
        // Letter-like symbols that are letters:
        ((UChar.GetCategoryMask(c) & UGcMask.L) != 0 &&
         // Marks (currency) symbol
         c != 'ℳ');

    // Whether the code point should be normalized using NFKC instead of NFC.
    private static bool IsCompatibilityNormalizable(bool forBraille, int c)
    {
        UBlockCode block = UChar.GetBlockCode(c);
        uint gcMask = UChar.GetCategoryMask(c);
        if (forBraille && IsCircleAlphanumeric(c)) return false;
        return c == 'ゟ' ||
               (block == UBlockCode.LetterlikeSymbols && IsNormalizableLetterlikeSymbol(c)) ||
               block == UBlockCode.MathematicalAlphanumericSymbols ||
               block == UBlockCode.HalfwidthAndFullwidthForms ||

               // E.g. ㌦. Note that units with superscripts would be normalized
               // without them, e.g. ㎢ -> km2, so we exclude them.
               (block == UBlockCode.CjkCompatibility && !IsCjkCompatibilityCodePointWithSuperscript(c)) ||

               // E.g. "🄰".
               block == UBlockCode.EnclosedAlphanumerics ||
               block == UBlockCode.EnclosedAlphanumericSupplement ||
               block == UBlockCode.EnclosedCjkLettersAndMonths ||
               block == UBlockCode.EnclosedIdeographicSupplement ||

               // Ligatures (like "ﬁ")
               block == UBlockCode.AlphabeticPresentationForms ||
               (forBraille && (gcMask & UGcMask.N) != 0 && !IsSuperscriptOrSubscript(c));
    }

    private static readonly Func<int, bool> CompatibilityNormalizable = c => IsCompatibilityNormalizable(false, c);
    private static readonly Func<int, bool> CompatibilityNormalizableForBraille =
        c => IsCompatibilityNormalizable(true, c);

    private static byte[] ApplyUnicodeNormalizationForms(bool forBraille, ReadOnlySpan<byte> text, IcuEdits? edits)
    {
        var output = new List<byte>(text.Length);
        IcuEdits? segmentEdits = edits != null ? new IcuEdits() : null;
        foreach (Utf8Segment seg in new Utf8SegmentsByPredicate(
                     text, forBraille ? CompatibilityNormalizableForBraille : CompatibilityNormalizable))
        {
            segmentEdits?.Reset();
            byte[] normalizedSegment = seg.PredicateResult
                ? Utf8Normalize.Utf8NormalizeToNFKC(seg.Utf8, segmentEdits)
                : Utf8Normalize.Utf8NormalizeToNFC(seg.Utf8, segmentEdits);
            output.AddRange(normalizedSegment);
            if (edits != null)
            {
                IcuEdits.AppendEdits(segmentEdits!, edits);
            }
        }
        return [.. output];
    }

    private static void ReplaceCodePoints(Dictionary<int, byte[]> replacements, ref byte[] text, IcuEdits? edits)
    {
        var output = new List<byte>(text.Length);
        var stepEdits = new IcuEdits();
        ReadOnlySpan<byte> str = text;
        for (Utf8CodePointIterator cpIt = Utf8CodePointIterator.Begin(str), cpEnd = Utf8CodePointIterator.End(str);
             cpIt != cpEnd; cpIt.Increment())
        {
            int cp = cpIt.Decode(out ReadOnlySpan<byte> cpUtf8);
            if (replacements.TryGetValue(cp, out byte[]? replacement))
            {
                output.AddRange(replacement);
                if (edits != null)
                {
                    stepEdits.AddReplace(cpUtf8.Length, replacement.Length);
                }
            }
            else
            {
                output.AddRange(cpUtf8);
                if (edits != null)
                {
                    stepEdits.AddUnchanged(cpUtf8.Length);
                }
            }
        }
        if (edits != null)
        {
            edits.CopyFrom(IcuEdits.ComposeEdits(edits, stepEdits));
        }
        text = [.. output];
    }

    private sealed class RegexpRewriter
    {
        private readonly Re2Regex _pattern;
        private readonly byte[] _replacement;

        public RegexpRewriter(string leftContext, string match, string rightContext, string replacement)
        {
            _pattern = Re2TrackedRewrite.CompileContextRegexp(leftContext, match, rightContext);
            _replacement = Encoding.UTF8.GetBytes(replacement);
        }

        public void Rewrite(ref byte[] output, IcuEdits? edits)
        {
            byte[] replacement = _replacement;
            Re2TrackedRewrite.RewriteInContext(
                _pattern,
                (text, matches, outBytes, stepEdits) =>
                {
                    Re2TrackedRewrite.AppendWithBackrefs(replacement, text, matches, outBytes, stepEdits);
                    return true;  // indicate that a replacement was made
                },
                ref output, edits);
        }
    }

    private static readonly Dictionary<int, byte[]> CodePointReplacements = new Dictionary<int, string>
    {
        // These UBLOCK_CJK_COMPATIBILITY code points are not normalized to
        // superscripts with NFKC (NFKC("㎡") = "m2"), so we replace them here
        // instead.
        ['㍸'] = "dm²",
        ['㍹'] = "dm³",
        ['㎟'] = "mm²",
        ['㎠'] = "cm²",
        ['㎡'] = "m²",
        ['㎢'] = "km²",
        ['㎣'] = "mm³",
        ['㎤'] = "cm³",
        ['㎥'] = "m³",
        ['㎦'] = "km³",
        ['㎨'] = "m/s²",
        ['㎯'] = "rad/s²",

        // Remove BiDi marks
        ['‎'] = "",
        ['‏'] = "",
        ['‪'] = "",
        ['‫'] = "",
        ['‬'] = "",
        ['‭'] = "",
        ['‮'] = "",
        ['⁦'] = "",
        ['⁧'] = "",
        ['⁨'] = "",
        ['⁩'] = "",

        // Normalize punctuation
        ['´'] = "'",   // U+00B4 ACUTE ACCENT
        ['‘'] = "'",   // U+2018 LEFT SINGLE QUOTATION MARK
        ['’'] = "'",   // U+2019 RIGHT SINGLE QUOTATION MARK
        ['‚'] = "'",   // U+201A SINGLE LOW-9 QUOTATION MARK
        ['‛'] = "'",   // U+201B SINGLE HIGH-REVERSED-9 QUOTATION MARK
        ['‐'] = "-",   // U+2010 HYPHEN
        ['‑'] = "-",   // U+2011 NON-BREAKING HYPHEN
        ['‒'] = "-",   // U+2012 FIGURE DASH
        ['–'] = "-",   // U+2013 EN DASH
        ['—'] = "-",   // U+2014 EM DASH
        ['―'] = "-",   // U+2015 HORIZONTAL BAR
        ['−'] = "-",   // U+2212 MINUS SIGN
        ['⸺'] = "-",   // U+2E3A TWO-EM DASH
        ['⸻'] = "-",   // U+2E3B THREE-EM DASH
        ['﹣'] = "-",  // U+FE63 SMALL HYPHEN-MINUS
        ['－'] = "-",  // U+FF0D FULLWIDTH HYPHEN-MINUS

        // Soft hyphen (U+00AD) is used to indicate where words may be broken
        // internally for text display, and only affects visual presentation
        // in the line breaking of formatted text. As it can occur
        // word-internally, we unconditionally remove it.
        ['­'] = "",

        // The word joiner (U+2060, WJ) is a format character in Unicode used
        // to indicate that word separation should not occur at a position,
        // when using scripts that do not use explicit spacing.
        //
        // Mecari does not handle this character and the input may not agree
        // with our dictionaries on what constitutes a word, so we remove it.
        //
        // Note that we do NOT remove the zero-width joiner (U+200D) because
        // it is used for Emoji, such as "🧑🏽‍❤‍🧑🏻".
        ['⁠'] = "",

        // Replace some CJK Compatibility Ideographs with CJK Unified
        // Ideographs.
        //  TODO: Add all code points from:
        // https://en.wikipedia.org/wiki/CJK_Unified_Ideographs#CJK_Compatibility_Ideographs
        ['﨑'] = "崎",
    }.ToDictionary(kv => kv.Key, kv => Encoding.UTF8.GetBytes(kv.Value));

    private static readonly NormalizeProseWhitespaceOptions ProseWhitespaceOptions = new()
    {
        RemoveLeading = true,
        RemoveTrailing = true,
        IsWhitespace = Util.IsWhitespace,
    };

    /// <summary>
    /// Normalizes <paramref name="text"/> and applies rewrites according to <paramref name="options"/>.
    ///
    /// Normalization includes:
    /// - NFC or NFKC for each code point, depending on the code point and options.
    /// - Normalizing certain code points according to Mecari-specific mappings.
    /// - Whitespace collapse and normalization.
    /// - Leading and trailing whitespace removal (when <c>ForBraille</c> is false).
    ///
    /// If <paramref name="edits"/> is non-null, the edits corresponding to the
    /// normalization and rewrites are recorded in it.
    ///
    /// Note that the <paramref name="edits"/> are overwritten rather than composed
    /// with existing edits in the <paramref name="edits"/> object.
    /// Throws <see cref="Mecari.Deps.Abseil.StatusException"/> on invalid input.
    /// </summary>
    public static byte[] NormalizeText(NormalizeTextOptions options, ReadOnlySpan<byte> text, IcuEdits? edits = null)
    {
        edits?.Reset();
        byte[] result = ApplyUnicodeNormalizationForms(options.ForBraille, text, edits);
        ReplaceCodePoints(CodePointReplacements, ref result, edits);
        if (!options.ForBraille)
        {
            ProseWhitespace.NormalizeProseWhitespace(ProseWhitespaceOptions, ref result, edits);
        }
        return result;
    }

    /// <summary>Normalizes <paramref name="text"/> using default options.</summary>
    public static byte[] NormalizeText(ReadOnlySpan<byte> text, IcuEdits? edits = null) =>
        NormalizeText(new NormalizeTextOptions(), text, edits);

    /// <summary>String convenience overload of <see cref="NormalizeText(ReadOnlySpan{byte}, IcuEdits?)"/>.</summary>
    public static string NormalizeText(string text, IcuEdits? edits = null) =>
        Encoding.UTF8.GetString(NormalizeText(Encoding.UTF8.GetBytes(text), edits));

    /// <summary>String convenience overload of <see cref="NormalizeText(NormalizeTextOptions, ReadOnlySpan{byte}, IcuEdits?)"/>.</summary>
    public static string NormalizeText(NormalizeTextOptions options, string text, IcuEdits? edits = null) =>
        Encoding.UTF8.GetString(NormalizeText(options, Encoding.UTF8.GetBytes(text), edits));

    private static readonly Lazy<RegexpRewriter> ChoonpuBetweenNumbersRewriter =
        new(() => new RegexpRewriter("\\d", "ー", "\\d", "-"));

    private static readonly Lazy<RegexpRewriter> EqualBetweenKatakanaRewriter =
        new(() => new RegexpRewriter("[\\p{Katakana}ー]", "=", "\\p{Katakana}", "・"));

    /// <summary>
    /// Applies rewrites to <paramref name="text"/> to simplify analysis.
    ///
    /// - Replace Choonpu around numbers with half width dash (common typo fix).
    /// - Replace "=" to "・" around Katakana (disambiguate with math equals sign).
    ///
    /// If <paramref name="edits"/> is non-null, the changes to <paramref name="text"/>
    /// are composed onto it. This requires that it has been initialized (e.g. via
    /// <c>edits.AddUnchanged(text.Length)</c>).
    /// </summary>
    public static void ApplyRewrites(ref byte[] text, IcuEdits? edits = null)
    {
        // Replace Choonpu around numbers (common typo) with half width dash.
        ChoonpuBetweenNumbersRewriter.Value.Rewrite(ref text, edits);

        // Replace "=" to "・" around Katakana because "=" can be used as a separator
        // in a foreign name. Normalizing it to "・" avoids confusion with the
        // mathematical usage of "=".
        EqualBetweenKatakanaRewriter.Value.Rewrite(ref text, edits);
    }

    /// <summary>String convenience overload of <see cref="ApplyRewrites(ref byte[], IcuEdits?)"/>.</summary>
    public static void ApplyRewrites(ref string text, IcuEdits? edits = null)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        ApplyRewrites(ref bytes, edits);
        text = Encoding.UTF8.GetString(bytes);
    }

    /// <summary>Calls <see cref="NormalizeText(NormalizeTextOptions, ReadOnlySpan{byte}, IcuEdits?)"/> followed by <see cref="ApplyRewrites(ref byte[], IcuEdits?)"/>.</summary>
    public static byte[] NormalizeAndRewrite(NormalizeTextOptions options, ReadOnlySpan<byte> text,
                                             IcuEdits? edits = null)
    {
        byte[] output = NormalizeText(options, text, edits);
        ApplyRewrites(ref output, edits);
        return output;
    }

    /// <summary>String convenience overload of <see cref="NormalizeAndRewrite(NormalizeTextOptions, ReadOnlySpan{byte}, IcuEdits?)"/>.</summary>
    public static string NormalizeAndRewrite(NormalizeTextOptions options, string text, IcuEdits? edits = null) =>
        Encoding.UTF8.GetString(NormalizeAndRewrite(options, Encoding.UTF8.GetBytes(text), edits));

    /// <summary>Calls <c>NormalizeText</c> with default options followed by <see cref="ApplyRewrites(ref byte[], IcuEdits?)"/>.</summary>
    public static byte[] NormalizeAndRewrite(ReadOnlySpan<byte> text, IcuEdits? edits = null) =>
        NormalizeAndRewrite(new NormalizeTextOptions(), text, edits);

    /// <summary>String convenience overload of <see cref="NormalizeAndRewrite(ReadOnlySpan{byte}, IcuEdits?)"/>.</summary>
    public static string NormalizeAndRewrite(string text, IcuEdits? edits = null) =>
        Encoding.UTF8.GetString(NormalizeAndRewrite(Encoding.UTF8.GetBytes(text), edits));
}
