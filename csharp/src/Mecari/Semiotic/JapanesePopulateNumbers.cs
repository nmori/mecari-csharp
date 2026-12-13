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

// C# port of mecari/semiotic/japanese_populate_numbers.h.

using System.Runtime.InteropServices;
using Mecari.Deps.Abseil;
using static Mecari.Semiotic.JapaneseNumberVerbalization;

namespace Mecari.Semiotic;

public static class JapanesePopulateNumbers
{
    public static void PopulateNumbers<TNode, TSubNode>(IReadOnlyList<NumericSpan> numericSpans,
                                                        SemioticLatticePopulator<TNode, TSubNode> semioticPopulator)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        new NumberPopulator<TNode, TSubNode>(semioticPopulator).Populate(numericSpans);
}

internal sealed class NumberPopulator<TNode, TSubNode> : BaseLatticePopulator<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    public NumberPopulator(SemioticLatticePopulator<TNode, TSubNode> semioticLatticePopulator)
        : base(semioticLatticePopulator)
    {
    }

    public void Populate(IReadOnlyList<NumericSpan> numericSpans)
    {
        for (int i = 0; i < numericSpans.Count; ++i)
        {
            NumericSpan span = numericSpans[i];

            if (span.IsDecimalInt)
            {
                if (i == numericSpans.Count - 1)
                {
                    LogError("Internal error: `decimal_int` not followed by a `decimal_frac_span`:\n  " +
                             span.DebugString(new TextSlice(_lattice.Text)) + "\n  (end)");
                    continue;
                }
                NumericSpan fracSpan = numericSpans[i + 1];
                if (!fracSpan.IsDecimalFrac)
                {
                    LogError("Internal error: `decimal_int` not followed by a `decimal_frac_span`:\n  " +
                             span.DebugString(new TextSlice(_lattice.Text)) + "\n. " +
                             fracSpan.DebugString(new TextSlice(_lattice.Text)));
                    continue;
                }
                try
                {
                    PopulateDecimal(span, fracSpan);
                    ++i;
                }
                catch (StatusException e)
                {
                    LogWarning($"Verbalization error: {e}");
                }
            }
            else if (span.Digits.Count != 0)
            {
                if (span.VerbalizableAsCardinal || span.IsTwoDigitsWithLeadingZero)
                {
                    PopulateCardinal(span);
                }
                if (!span.HasKanjiPower && span.GroupSeparator != ' ')
                {
                    PronType pronType = PronType;
                    if (span.Digits.Count > 1)
                    {
                        PopulateDigits(JapaneseSemioticType.DIGITS, JapaneseSemioticType.DIGITS_S, span, Zero,
                                       digit => GetNativeDigitPronLong(digit, pronType));
                    }
                    else if (span.Digits[0] == 2)
                    {
                        AddOrUpdate(JapaneseSemioticType.DIGITS, span.Span, new ReadOnlySpan<PronAndLexAccent>(in TwoLong));
                    }
                    else if (span.Digits[0] == 5)
                    {
                        AddOrUpdate(JapaneseSemioticType.DIGITS, span.Span, new ReadOnlySpan<PronAndLexAccent>(in FiveLong));
                    }
                    if (span.HasZero)
                    {
                        PopulateDigits(JapaneseSemioticType.DIGITS_ZERO_REI, JapaneseSemioticType.DIGITS_ZERO_REI_S,
                                       span, pronType == PronType.Prons ? ZeroRei : ZeroReiReading,
                                       digit => GetNativeDigitPronLong(digit, pronType));
                        PopulateDigits(JapaneseSemioticType.DIGITS_ZERO_MARU, JapaneseSemioticType.DIGITS_ZERO_MARU_S,
                                       span, ZeroMaru, digit => GetNativeDigitPronLong(digit, pronType));
                    }
                    if (!span.HasKanjiDigit && (span.Digits.Count > 1 || span.Digits[0] != 0))
                    {
                        var digits = new List<PronAndLexAccent>(span.Digits.Count);
                        foreach (byte digit in span.Digits) digits.Add(GetEnglishDigitPron(digit));
                        AddOrUpdate(JapaneseSemioticType.DIGITS_EN, span.Span, digits);
                    }
                }
            }
        }
    }

    private void PopulateCardinal(NumericSpan numSpan)
    {
        List<PronAndLexAccent> parts;
        if (numSpan.IsTwoDigitsWithLeadingZero)
        {
            // Two digits with a leading zero.
            parts = UnsafeVerbalizeCardinalFromDigits(numSpan.Digits.AsDigitsSpan()[1..], zeroRei: false, PronType);
        }
        else
        {
            parts = UnsafeVerbalizeCardinalFromDigits(numSpan.Digits.AsDigitsSpan(), zeroRei: false, PronType);
        }
        AddOrUpdate(JapaneseSemioticType.INTEGER, numSpan.Span, parts);
    }

    private void PopulateDigits(JapaneseSemioticType type, JapaneseSemioticType nonElongatedType, NumericSpan span,
                                PronAndLexAccent zero, Func<int, PronAndLexAccent> getPron)
    {
        var digits = new List<PronAndLexAccent>(span.Digits.Count);
        foreach (byte digit in span.Digits)
        {
            digits.Add(digit == 0 ? zero : getPron(digit));
        }
        AddOrUpdateWithOptionalTwoFiveElongation(type, nonElongatedType, span.Span, digits);
    }

    // Throws StatusException on verbalization errors.
    private void PopulateDecimal(NumericSpan intSpan, NumericSpan fracSpan)
    {
        List<PronAndLexAccent> parts = VerbalizeDecimalFromDigits(
            intSpan.Digits.AsDigitsSpan(), fracSpan.Digits.AsDigitsSpan(),
            _lattice.Slice(fracSpan.DecimalQuantityStart, (int)fracSpan.Span.End).Span,
            omitNilFracPart: false, omitTrailingFracPartZeroes: false, PronType);

        // For cases like 0.5, delete the existing ". てん" node.
        // This is to avoid duplicate prons in the lattice.
        foreach (TNode node in _lattice.BeginNodes((int)fracSpan.Span.Begin - 1))
        {
            if (node.Surface.Span.SequenceEqual("."u8) && node.SubNodes.Count == 1 &&
                node.SubNodes[0].Pron.Span.SequenceEqual(DotTenPron.Pron.Span))
            {
                MarkForDeletion(node);
            }
        }

        AddOrUpdateWithOptionalTwoFiveElongation(JapaneseSemioticType.DECIMAL, JapaneseSemioticType.DECIMAL_S,
                                                 Span.Merge(intSpan.Span, fracSpan.Span), parts);
    }

    private void AddOrUpdateWithOptionalTwoFiveElongation(JapaneseSemioticType type,
                                                          JapaneseSemioticType nonElongatedType, Span span,
                                                          List<PronAndLexAccent> parts)
    {
        AddOrUpdate(type, span, parts);
        Span<PronAndLexAccent> partsSpan = CollectionsMarshal.AsSpan(parts);
        if (partsSpan[^1].Pron.Span.SequenceEqual(TwoLong.Pron.Span))
        {
            partsSpan[^1] = TwoShort;
            AddOrUpdate(nonElongatedType, span, parts);
        }
        else if (partsSpan[^1].Pron.Span.SequenceEqual(FiveLong.Pron.Span))
        {
            partsSpan[^1] = FiveShort;
            AddOrUpdate(nonElongatedType, span, parts);
        }
    }
}
