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

// C# port of mecari/semiotic/japanese_ratio_verbalization.h/.cc.

using Mecari.Deps.Abseil;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

public static class JapaneseRatioVerbalization
{
    private static readonly PronAndLexAccent Tai = P("たい", 1, "対");

    // The numerator follows sandhi with category DEFAULT_8.
    private static void ApplyTaiSokuon(List<PronAndLexAccent> num)
    {
        PronAndLexAccent last = num[^1];
        if (PronIs(last, GetNativeDigitPron(1, PronType.Prons).Pron.Span))
            num[^1] = last with { Pron = U8("いっ") };
        else if (PronIs(last, Ten.Pron.Span))
            num[^1] = last with { Pron = U8("じゅっ") };
    }

    /// <summary>
    /// E.g. VerbalizeRatio("16", "9") => じゅー ろく たい きゅー
    /// Numerator and denominator must be Arabic cardinals.
    /// </summary>
    public static List<PronAndLexAccent> VerbalizeRatio(ReadOnlySpan<byte> numerator, ReadOnlySpan<byte> denominator,
                                                        PronType pronType)
    {
        if (numerator.IsEmpty || denominator.IsEmpty)
        {
            throw Status.InvalidArgument("numerator and denominator cannot be empty.");
        }
        List<byte> numeratorDigits = ParseArabicCardinal(numerator);
        List<byte> denominatorDigits = ParseArabicCardinal(denominator);
        return VerbalizeRatioFromDigits(numeratorDigits.AsDigitsSpan(), denominatorDigits.AsDigitsSpan(), pronType);
    }

    /// <summary>C++ overload taking <c>Digits</c>.</summary>
    public static List<PronAndLexAccent> VerbalizeRatio(List<byte> numerator, List<byte> denominator,
                                                        PronType pronType) =>
        VerbalizeRatioFromDigits(numerator.AsDigitsSpan(), denominator.AsDigitsSpan(), pronType);

    /// <summary>C++ overload taking <c>Digits</c>.</summary>
    public static List<PronAndLexAccent> VerbalizeRatioFromDigits(ReadOnlySpan<byte> numerator,
                                                                  ReadOnlySpan<byte> denominator,
                                                                  PronType pronType)
    {
        if (numerator.IsEmpty || denominator.IsEmpty)
        {
            throw Status.InvalidArgument("numerator and denominator cannot be empty.");
        }
        var result = new List<PronAndLexAccent>(JapaneseNumberFactorization.MaxCardinalDigits * 2 + 1);
        List<PronAndLexAccent> numeratorVerbalization = VerbalizeCardinalFromDigits(numerator, zeroRei: true, pronType);
        ApplyTaiSokuon(numeratorVerbalization);
        result.AddRange(numeratorVerbalization);
        result.Add(Tai);
        result.AddRange(VerbalizeCardinalFromDigits(denominator, zeroRei: true, pronType));
        return result;
    }
}
