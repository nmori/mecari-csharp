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


// C# port of mecari/output_annotation/non_trivial_spans.h/.cc
// (C++ namespace mecari).
//
// Text spans are `ArraySegment<byte>` slices of the input text (C++
// `absl::string_view`); pronunciations are UTF-8 `byte[]` (C++ `std::string`).

using System.Text;
using Mecari.Deps.Re2;
using Mecari.FuzzyPron;
using Mecari.PronConverter;

namespace Mecari.OutputAnnotation;

/// <summary>C++ <c>KanaToPronunciationComparisonConfig</c> (a <c>std::variant</c>).</summary>
public abstract record KanaToPronunciationComparisonConfig;

/// <summary>
/// Compare kana text to the hiragana pronunciation exactly.
/// Katakana text is converted to hiragana before comparison.
/// </summary>
public sealed record ExactKanaToPronunciationComparison : KanaToPronunciationComparisonConfig;

/// <summary>
/// Use `FuzzyPronEq` to compare kana to the hiragana pronunciation.
/// Katakana text is converted to hiragana before comparison.
/// </summary>
public sealed record FuzzyKanaToPronunciationComparison : KanaToPronunciationComparisonConfig;

/// <summary>
/// Compare kana to the hiragana pronunciation exactly, with some optional
/// special cases.
/// Katakana text is converted to hiragana before comparison.
/// </summary>
public sealed record CustomKanaToPronunciationComparison : KanaToPronunciationComparisonConfig
{
    /// <summary>If true, ー = {あいうえお}.</summary>
    public bool VowelEqChoonpu { get; init; }

    /// <summary>If true, は = わ.</summary>
    public bool HaEqWa { get; init; }

    /// <summary>If true,  へ = え.</summary>
    public bool HeEqE { get; init; }

    /// <summary>If true, を = お.</summary>
    public bool WoEqO { get; init; }

    /// <summary>
    /// If true, this config is equivalent to `ExactKanaToPronunciationComparison`.
    ///
    /// Used internally to switch to `ExactKanaToPronunciationComparison`
    /// when `IsExact` is `true` because the exact comparison is faster.
    /// </summary>
    public bool IsExact() => !VowelEqChoonpu && !HaEqWa && !HeEqE && !WoEqO;
}

public sealed record AlignPronunciationAndOmitTrivialSpansConfig
{
    /// <summary>Defaults to <see cref="ExactKanaToPronunciationComparison"/> (the first variant alternative).</summary>
    public KanaToPronunciationComparisonConfig PronComparisonConfig { get; init; } =
        new ExactKanaToPronunciationComparison();

    /// <summary>If true, consecutive trivial spans are merged.</summary>
    public bool MergeTrivialSpans { get; init; } = true;

    /// <summary>
    /// If `merge_trivial_spans`, this setting controls whether
    /// trivial katakana spans are merged with the adjacent hiragana spans.
    /// </summary>
    public bool MergeTrivialKatakanaWithHiragana { get; init; }

    /// <summary>If true, consecutive non-trivial spans are merged.</summary>
    public bool MergeNonTrivialSpans { get; init; }
}

public sealed class AlignedPronunciationSpan
{
    public enum SpanType
    {
        NonTrivial,
        TrivialHiragana,
        TrivialKatakana,
        TrivialChoonpu,
    }

    public ArraySegment<byte> Text { get; set; }

    public byte[] Pronunciation { get; set; } = [];

    public SpanType Type { get; set; }

    public bool IsTrivial() => Type != SpanType.NonTrivial;

    public string TextString => Encoding.UTF8.GetString(Text);

    public string PronunciationString => Encoding.UTF8.GetString(Pronunciation);
}

public static class NonTrivialSpans
{
    private static bool KanaEqualsPronunciation(ReadOnlySpan<byte> text, ReadOnlySpan<byte> hiraganaPronunciation,
                                                ExactKanaToPronunciationComparison _) =>
        text.SequenceEqual(hiraganaPronunciation) ||
        JapaneseUtil.ToHiragana(text).AsSpan().SequenceEqual(hiraganaPronunciation);

    private static bool KanaEqualsPronunciation(ReadOnlySpan<byte> text, ReadOnlySpan<byte> hiraganaPronunciation,
                                                CustomKanaToPronunciationComparison config)
    {
        ReadOnlySpan<byte> hiragana = JapaneseUtil.ToHiragana(text);
        if (config.VowelEqChoonpu && hiraganaPronunciation.SequenceEqual("ー"u8) &&
            (hiragana.SequenceEqual("あ"u8) || hiragana.SequenceEqual("い"u8) || hiragana.SequenceEqual("う"u8) ||
             hiragana.SequenceEqual("え"u8) || hiragana.SequenceEqual("お"u8)))
        {
            return true;
        }
        if (config.HaEqWa && hiragana.SequenceEqual("は"u8) && hiraganaPronunciation.SequenceEqual("わ"u8))
        {
            return true;
        }
        if (config.HeEqE && hiragana.SequenceEqual("へ"u8) && hiraganaPronunciation.SequenceEqual("え"u8))
        {
            return true;
        }
        if (config.WoEqO && hiragana.SequenceEqual("を"u8) && hiraganaPronunciation.SequenceEqual("お"u8))
        {
            return true;
        }
        return hiragana.SequenceEqual(hiraganaPronunciation);
    }

    private static bool CanMergeSpans(AlignedPronunciationSpan.SpanType type1, AlignedPronunciationSpan.SpanType type2,
                                      bool mergeTrivialKatakanaWithHiragana)
    {
        if (type1 == type2 ||
            type1 == AlignedPronunciationSpan.SpanType.TrivialChoonpu ||
            type2 == AlignedPronunciationSpan.SpanType.TrivialChoonpu)
        {
            return true;
        }
        return type1 != AlignedPronunciationSpan.SpanType.NonTrivial &&
               type2 != AlignedPronunciationSpan.SpanType.NonTrivial &&
               mergeTrivialKatakanaWithHiragana;
    }

    private static void AppendResult(bool merge, bool mergeTrivialKatakanaWithHiragana, ArraySegment<byte> surface,
                                     ArraySegment<byte> pron, AlignedPronunciationSpan.SpanType type,
                                     List<AlignedPronunciationSpan> result)
    {
        if (!merge || result.Count == 0 ||
            !CanMergeSpans(result[^1].Type, type, mergeTrivialKatakanaWithHiragana) ||
            !IsDirectlyFollowedBy(result[^1].Text, surface))
        {
            result.Add(new AlignedPronunciationSpan { Text = surface, Pronunciation = pron.ToArray(), Type = type });
        }
        else
        {
            AlignedPronunciationSpan back = result[^1];
            back.Text = new ArraySegment<byte>(back.Text.Array!, back.Text.Offset, back.Text.Count + surface.Count);
            back.Pronunciation = [.. back.Pronunciation, .. pron];
            if (back.Type == AlignedPronunciationSpan.SpanType.TrivialChoonpu)
            {
                back.Type = type;
            }
        }
    }

    // C++: `&a.data()[a.size()] == b.data()`.
    private static bool IsDirectlyFollowedBy(ArraySegment<byte> a, ArraySegment<byte> b) =>
        ReferenceEquals(a.Array, b.Array) && a.Offset + a.Count == b.Offset;

    private static readonly Lazy<Re2Regex> KChoonpuRe = new(() => new Re2Regex("^ー+$"));

    private static bool IsChoonpu(ReadOnlySpan<byte> token) => Re2Regex.FullMatch(token, KChoonpuRe.Value);

    private static readonly Lazy<Re2Regex> KHiraganaRe = new(() => new Re2Regex("^[ー\\p{Hiragana}]+$"));

    private static bool IsHiragana(ReadOnlySpan<byte> token) => Re2Regex.FullMatch(token, KHiraganaRe.Value);

    private static AlignedPronunciationSpan.SpanType GetTrivialSurfaceType(ReadOnlySpan<byte> surface)
    {
        if (IsChoonpu(surface))
        {
            return AlignedPronunciationSpan.SpanType.TrivialChoonpu;
        }
        if (IsHiragana(surface))
        {
            return AlignedPronunciationSpan.SpanType.TrivialHiragana;
        }
        return AlignedPronunciationSpan.SpanType.TrivialKatakana;
    }

    // For "exact" and "custom" modes, simply check one span at a time.
    private static List<AlignedPronunciationSpan> DetectTrivialSpans(
        KanaToPronunciationComparisonConfig pronComparisonConfig, bool mergeTrivialSpans,
        bool mergeTrivialKatakanaWithHiragana, bool mergeNonTrivialSpans, PronAlignment alignment)
    {
        if (pronComparisonConfig is FuzzyKanaToPronunciationComparison)
        {
            return DetectTrivialSpansFuzzy(mergeTrivialSpans, mergeTrivialKatakanaWithHiragana, mergeNonTrivialSpans,
                                           alignment);
        }
        var result = new List<AlignedPronunciationSpan>();
        foreach ((ArraySegment<byte> surface, ArraySegment<byte> pron) in alignment)
        {
            if (JapaneseUtil.IsKana(surface) && pronComparisonConfig switch
                {
                    ExactKanaToPronunciationComparison exact => KanaEqualsPronunciation(surface, pron, exact),
                    CustomKanaToPronunciationComparison custom => KanaEqualsPronunciation(surface, pron, custom),
                    _ => throw new ArgumentException("Unknown KanaToPronunciationComparisonConfig"),
                })
            {
                AppendResult(mergeTrivialSpans,
                             /*mergeTrivialKatakanaWithHiragana=*/mergeTrivialKatakanaWithHiragana, surface, pron,
                             GetTrivialSurfaceType(surface), result);
            }
            else
            {
                AppendResult(mergeNonTrivialSpans,
                             /*mergeTrivialKatakanaWithHiragana=*/false, surface, pron,
                             AlignedPronunciationSpan.SpanType.NonTrivial, result);
            }
        }
        return result;
    }

    // Fuzzy matching needs to see up to 3 kana at a time to match,
    // necessitating a specialized implementation that does a maximal match
    // at every kana span.
    private static List<AlignedPronunciationSpan> DetectTrivialSpansFuzzy(
        bool mergeTrivialSpans, bool mergeTrivialKatakanaWithHiragana, bool mergeNonTrivialSpans,
        PronAlignment alignment)
    {
        var result = new List<AlignedPronunciationSpan>();
        // NOTE: C++ dereferences alignment.back() (UB) on an empty alignment.
        if (alignment.Count == 0) return result;

        ArraySegment<byte> first = alignment[0].Surface;
        int alignmentSurfaceEnd = alignment[^1].Surface.Offset + alignment[^1].Surface.Count;
        int alignmentPronEnd = alignment[^1].Pron.Offset + alignment[^1].Pron.Count;

        int length = alignmentSurfaceEnd - first.Offset;
        byte[] hiraganaSurface = JapaneseUtil.ToHiragana(first.Array.AsSpan(first.Offset, length));

        for (int alignmentI = 0; alignmentI < alignment.Count; ++alignmentI)
        {
            (ArraySegment<byte> surface, ArraySegment<byte> pron) = alignment[alignmentI];
            if (!JapaneseUtil.IsKana(surface))
            {
                AppendResult(mergeNonTrivialSpans, mergeTrivialKatakanaWithHiragana, surface, pron,
                             AlignedPronunciationSpan.SpanType.NonTrivial, result);
                continue;
            }

            ReadOnlySpan<byte> hiraganaSurfaceUntilEnd =
                hiraganaSurface.AsSpan(surface.Offset - first.Offset, alignmentSurfaceEnd - surface.Offset);
            ReadOnlySpan<byte> pronUntilEnd = pron.Array.AsSpan(pron.Offset, alignmentPronEnd - pron.Offset);
            if (JapaneseFuzzyPronMatch.FuzzyPronStartsWith(hiraganaSurfaceUntilEnd, pronUntilEnd,
                                                           out int matchLength) == 0 ||
                matchLength < pron.Count)
            {
                AppendResult(mergeNonTrivialSpans, mergeTrivialKatakanaWithHiragana, surface, pron,
                             AlignedPronunciationSpan.SpanType.NonTrivial, result);
                continue;
            }

            AppendResult(mergeTrivialSpans, mergeTrivialKatakanaWithHiragana, surface, pron,
                         GetTrivialSurfaceType(surface), result);
            int pronLen = surface.Count;
            int lastAlignmentI = alignmentI;
            while (lastAlignmentI + 1 < alignment.Count &&
                   pronLen + alignment[lastAlignmentI + 1].Surface.Count <= matchLength)
            {
                ++lastAlignmentI;
                AppendResult(mergeTrivialSpans, mergeTrivialKatakanaWithHiragana,
                             alignment[lastAlignmentI].Surface, alignment[lastAlignmentI].Pron,
                             GetTrivialSurfaceType(alignment[lastAlignmentI].Surface), result);
            }
            alignmentI = lastAlignmentI;
        }
        return result;
    }

    /// <summary>
    /// Aligns the text and pronunciation, and returns a list of
    /// (text, pronunciation|null) pairs.
    ///
    /// Concatenation of the resulting text spans is always equal to the input text.
    /// Pronunciations are omitted where the text matches the pronunciation,
    /// where matching is determined based on the `config`.
    ///
    /// For example:
    ///
    ///    AlignAndOmitTrivialPronunciationSpans(
    ///      "この話は可笑しい",
    ///      "このはなしわおかしー",
    ///      {CustomKanaToPronunciationComparison{
    ///       .vowel_eq_choonpu = true, .ha_eq_wa = true}},
    ///      pron_aligner_data
    ///    ) → {
    ///      {"この", std::nullopt},
    ///      {"話", "はなし"},
    ///      {"は", std::nullopt},
    ///      {"可", "お"},
    ///      {"笑", "か"},
    ///      {"しい", std::nullopt}
    ///    }
    /// </summary>
    public static List<(ArraySegment<byte> Text, byte[]? Pronunciation)> AlignPronunciationAndOmitTrivialSpans(
        ArraySegment<byte> text, ArraySegment<byte> pronunciation, AlignPronunciationAndOmitTrivialSpansConfig config,
        PronAlignerData pronAlignerData)
    {
        List<AlignedPronunciationSpan> aligned =
            AlignPronunciationAndDetectTrivialSpans(text, pronunciation, config, pronAlignerData);
        var result = new List<(ArraySegment<byte>, byte[]?)>(aligned.Count);
        foreach (AlignedPronunciationSpan span in aligned)
        {
            result.Add((span.Text,
                        span.Type == AlignedPronunciationSpan.SpanType.NonTrivial ? span.Pronunciation : null));
        }
        return result;
    }

    /// <summary>
    /// Similar to `AlignPronunciationAndOmitTrivialSpans` but always returns
    /// the pronunciations, indicating whether they are trivial or not with the
    /// `is_trivial` field.
    /// </summary>
    public static List<AlignedPronunciationSpan> AlignPronunciationAndDetectTrivialSpans(
        ArraySegment<byte> text, ArraySegment<byte> pronunciation, AlignPronunciationAndOmitTrivialSpansConfig config,
        PronAlignerData pronAlignerData)
    {
        PronAlignment alignment = PronAligner.GetPronAlignment(text, pronunciation, pronAlignerData);
        KanaToPronunciationComparisonConfig comparison =
            config.PronComparisonConfig is CustomKanaToPronunciationComparison custom && custom.IsExact()
                ? new ExactKanaToPronunciationComparison()
                : config.PronComparisonConfig;
        return DetectTrivialSpans(comparison, config.MergeTrivialSpans, config.MergeTrivialKatakanaWithHiragana,
                                  config.MergeNonTrivialSpans, alignment);
    }
}
