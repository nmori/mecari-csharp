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

// C# port of mecari/semiotic/japanese_fraction_verbalization.h/.cc.

using Mecari.Deps.Abseil;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

public static class JapaneseFractionVerbalization
{
    private static readonly PronAndLexAccent And = P("と", 0);
    private static readonly PronAndLexAccent Bun = P("ぶん", 0, "分");
    private static readonly PronAndLexAccent No = P("の", 0);

    public static List<PronAndLexAccent> VerbalizeFraction(ReadOnlySpan<byte> intPart, ReadOnlySpan<byte> numerator,
                                                           ReadOnlySpan<byte> denominator, PronType pronType)
    {
        if (numerator.IsEmpty || denominator.IsEmpty)
        {
            throw Status.InvalidArgument("numerator and denominator cannot be empty.");
        }
        List<byte> intPartDigits = [];
        if (!intPart.IsEmpty)
        {
            intPartDigits = ParseArabicCardinal(intPart);
        }
        List<byte> numeratorDigits = ParseArabicCardinal(numerator);
        List<byte> denominatorDigits = ParseArabicCardinal(denominator);
        return VerbalizeFractionFromDigits(intPartDigits.AsDigitsSpan(), numeratorDigits.AsDigitsSpan(),
                                           denominatorDigits.AsDigitsSpan(), pronType);
    }

    /// <summary>C++ overload taking <c>Digits</c>.</summary>
    public static List<PronAndLexAccent> VerbalizeFraction(List<byte> intPart, List<byte> numerator,
                                                           List<byte> denominator, PronType pronType) =>
        VerbalizeFractionFromDigits(intPart.AsDigitsSpan(), numerator.AsDigitsSpan(), denominator.AsDigitsSpan(),
                                    pronType);

    /// <summary>C++ overload taking <c>Digits</c> (an empty <paramref name="intPart"/> is omitted).</summary>
    public static List<PronAndLexAccent> VerbalizeFractionFromDigits(ReadOnlySpan<byte> intPart,
                                                                     ReadOnlySpan<byte> numerator,
                                                                     ReadOnlySpan<byte> denominator,
                                                                     PronType pronType)
    {
        if (numerator.IsEmpty || denominator.IsEmpty)
        {
            throw Status.InvalidArgument("numerator and denominator cannot be empty.");
        }

        List<PronAndLexAccent> numeratorWords = VerbalizeCardinalFromDigits(numerator, zeroRei: false, pronType);
        List<PronAndLexAccent> denominatorWords = VerbalizeCardinalFromDigits(denominator, zeroRei: false, pronType);
        int numWords = numeratorWords.Count + denominatorWords.Count + 2;

        List<PronAndLexAccent> intWords = [];
        if (!intPart.IsEmpty)
        {
            intWords = VerbalizeCardinalFromDigits(intPart, zeroRei: false, pronType);
            numWords += intWords.Count + 1;
        }
        var result = new List<PronAndLexAccent>(numWords);

        if (intWords.Count != 0)
        {
            result.AddRange(intWords);
            result.Add(And);
        }
        result.AddRange(denominatorWords);
        result.Add(Bun);
        result.Add(No);
        result.AddRange(numeratorWords);

        return result;
    }
}
