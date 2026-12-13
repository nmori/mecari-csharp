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

// C# port of mecari/pitch_accent/japanese_allowed_accent_labels.h/.cc.

namespace Mecari.PitchAccent;

// Whether a pitch accent phrase must or must not begin here.
public enum JapaneseAccentPhraseBeginRule
{
    Any,
    Required,
    Forbidden,
}

public static class JapaneseAllowedAccentLabels
{
    internal static bool IsSilPron(ReadOnlySpan<byte> pron) =>
        // `UnkPron` is not a pause but we convert it to one in the TTS pipeline,
        // so treat it as a pause here.
        pron.StartsWith(SpecialProns.AnySilUtf8) || pron.SequenceEqual(SpecialProns.UnkPronUtf8);

    internal static bool IsPhraseStartAllowedForNonSilPrevPron(ReadOnlySpan<byte> pron, bool prevPronEndsWithN) =>
        !JapaneseUtil.StartsWithHiraganaYoon(pron) || prevPronEndsWithN;

    internal static bool EndsWithN(ReadOnlySpan<byte> pron) => pron.EndsWith("ん"u8);

    // Whether this subnode can have any type of accent.
    // Accents are disallowed on sils, empty prons, and unknown prons.
    public static bool ShouldConsiderPitchAccent(ReadOnlySpan<byte> subnodePron)
    {
        if (subnodePron.StartsWith(SpecialProns.AnySilUtf8) || subnodePron.SequenceEqual(SpecialProns.UnkPronUtf8) ||
            subnodePron.SequenceEqual(SpecialProns.EmptyPronUtf8))
        {
            return false;
        }

        // `JapaneseAccentState` cannot represent extremely long pronunciations, so we
        // skip accent prediction for them.
        //
        // One source of such abnormally long pronunciations is very long Latin
        // script words that have been transliterated into Japanese.
        const int kUtf8MoraByteSize = 3;
        return subnodePron.Length <= JapaneseAccentState.MaxRepresentableMoraCount * kUtf8MoraByteSize;
    }

    // Whether down-pitch can fall on this mora.
    // Returns false for っ, ー, and ん.
    public static bool IsPossibleDownPitchMora(ReadOnlySpan<byte> mora) =>
        !(mora.SequenceEqual("っ"u8) || mora.SequenceEqual("ー"u8) || mora.SequenceEqual("ん"u8));

    // Whether this pronunciation can be a phrase start.
    // We disallow phrase starts for prons starting with the little mora
    // (ぁぃぅぇぉゃゅょゎ) or choon (ー)  when the yoon can be attached to the
    // preceding pron.
    public static bool IsPhraseStartAllowed(ReadOnlySpan<byte> pron, ReadOnlySpan<byte> prevPron) =>
        // These are the conditions under which the TTS pipeline will attach a yoon
        // to the previous pron, making a boundary here unrepresentable.
        IsSilPron(prevPron) || IsPhraseStartAllowedForNonSilPrevPron(pron, EndsWithN(prevPron));
}

// Decides whether a pitch accent is required or forbidden based on whether
// the previous subnode is a sil (or we're at the start).
//
// C# note: C++ keeps a `string_view` of the previous pron; this struct keeps
// only the two facts about it that are used (non-empty, ends with ん), so
// that it can take spans. `default` is the initial state. Pass it by `ref`.
public struct JapaneseAccentPhraseBeginRuleIterator
{
    private bool _hasPrevPron;
    private bool _prevPronEndsWithN;
    // Inverted C++ `is_prev_sil_` (initially true), so that `default` works.
    private bool _isPrevNonSil;

    // Returns whether the given subnode pron must begin an accent phrase (^).
    public JapaneseAccentPhraseBeginRule Advance(ReadOnlySpan<byte> pron)
    {
        if (pron.SequenceEqual(SpecialProns.EmptyPronUtf8)) return JapaneseAccentPhraseBeginRule.Forbidden;

        bool hasPrevPron = _hasPrevPron;
        bool prevPronEndsWithN = _prevPronEndsWithN;
        _hasPrevPron = !pron.IsEmpty;
        _prevPronEndsWithN = JapaneseAllowedAccentLabels.EndsWithN(pron);

        bool isPrevSil = !_isPrevNonSil;
        _isPrevNonSil = !JapaneseAllowedAccentLabels.IsSilPron(pron);

        if (isPrevSil) return JapaneseAccentPhraseBeginRule.Required;
        if (hasPrevPron && !JapaneseAllowedAccentLabels.IsPhraseStartAllowedForNonSilPrevPron(pron, prevPronEndsWithN))
        {
            return JapaneseAccentPhraseBeginRule.Forbidden;
        }
        return JapaneseAccentPhraseBeginRule.Any;
    }
}
