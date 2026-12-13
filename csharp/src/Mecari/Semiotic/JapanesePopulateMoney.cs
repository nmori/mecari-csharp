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

// C# port of mecari/semiotic/japanese_populate_money.h/.cc.

using Mecari.CharCategory;
using Mecari.Deps.Abseil;
using Subako.Nlp.TextMatchers;
using static Mecari.Semiotic.JapaneseMonetaryVerbalization;
using static Mecari.Semiotic.JapaneseNumberVerbalization;
using static Subako.Nlp.TextMatchers.TextMatcher;
using CCat = Mecari.CharCategory.CharacterCategory;
using Fbs = global::mecari;

namespace Mecari.Semiotic;

public static class JapanesePopulateMoney
{
    public static void PopulateMoney(JapaneseMonetaryData monetaryData, IReadOnlyList<NumericSpan> numericSpans,
                                     SemioticPopulator semioticPopulator) =>
        new MoneyPopulator(monetaryData, semioticPopulator).Populate(numericSpans);

    private static readonly ITextMatcher ThousandMatcher =
        AnyOf(Eq("k"), Eq("THOUSAND"), Eq("Thousand"), Eq("thousand"));

    private static readonly ITextMatcher MillionMatcher =
        Seq(AnyOf(Eq("M"), Eq("m")), Opt(AnyOf(Eq("illion"), Eq("ILLION"))));

    private static readonly ITextMatcher BillionMatcher =
        Seq(AnyOf(Eq("B"), Eq("b")), Opt(AnyOf(Eq("n"), Eq("N"), Eq("illion"), Eq("ILLION"))));

    private static readonly ITextMatcher TrillionMatcher =
        Seq(AnyOf(Eq("T"), Eq("t")), Opt(AnyOf(Eq("n"), Eq("N"), Eq("rillion"), Eq("RILLION"))));

    private static readonly ITextMatcher RangeMarkerMatcher =
        Seq(Opt(Eq(' ')), AnyOf(Eq('-'), Eq('~'), Eq('〜')), Opt(Eq(' ')));

    private static readonly ReadOnlyMemory<byte> QuantityThousandBytes = QuantityThousand.ToArray();
    private static readonly ReadOnlyMemory<byte> QuantityMillionBytes = QuantityMillion.ToArray();
    private static readonly ReadOnlyMemory<byte> QuantityBillionBytes = QuantityBillion.ToArray();
    private static readonly ReadOnlyMemory<byte> QuantityTrillionBytes = QuantityTrillion.ToArray();

    private static readonly PronAndLexAccent RangeFrom = SemioticInternal.P("から", 0);

    private sealed class MoneyPopulator : BasePopulator
    {
        private readonly JapaneseMonetaryData _data;

        public MoneyPopulator(JapaneseMonetaryData monetaryData, SemioticPopulator populator)
            : base(populator)
        {
            _data = monetaryData;
        }

        public void Populate(IReadOnlyList<NumericSpan> numericSpans)
        {
            if (numericSpans.Count == 0) return;
            for (int i = 0; i < numericSpans.Count; ++i)
            {
                if (numericSpans[i].IsDecimalFrac) continue;
                MoneyAmount moneyAmount = MatchMoneyAmount(numericSpans, i);
                SymbolMatch? symbolSpanAfter = FindSymbolAfter(moneyAmount.Span);
                if (symbolSpanAfter.HasValue)
                {
                    PopulateOne(Span.Merge(moneyAmount.Span, symbolSpanAfter.Value.Span), moneyAmount,
                                symbolSpanAfter.Value.SymbolInfo);
                }
                SymbolMatch? symbolSpanBefore = FindSymbolBefore(moneyAmount.Span);
                if (symbolSpanBefore.HasValue && !symbolSpanBefore.Value.SymbolInfo.CurrencyInfo.EurozoneLegacy)
                {
                    PopulateOne(Span.Merge(symbolSpanBefore.Value.Span, moneyAmount.Span), moneyAmount,
                                symbolSpanBefore.Value.SymbolInfo);

                    // Match and populate range, such as $2-3.
                    PopulateRange(numericSpans, i, moneyAmount, symbolSpanBefore.Value);
                }
                if (moneyAmount.FracPart.Count != 0) ++i;
            }
        }

        private struct MoneyAmount
        {
            public Span Span;
            public List<byte> IntPart;
            public List<byte> FracPart;
            public ReadOnlyMemory<byte> Quantity;
        }

        private MoneyAmount? MatchDecimalMoneyAmount(IReadOnlyList<NumericSpan> numericSpans, int i)
        {
            NumericSpan intSpan = numericSpans[i];
            if (!intSpan.IsDecimalInt) return null;
            if (i == numericSpans.Count - 1)
            {
                LogError("Internal error: `decimal_int` not followed by a `decimal_frac`:\n  " +
                         intSpan.DebugString(new TextSlice(Text)) + "\n  (end)");
                return null;
            }
            NumericSpan fracSpan = numericSpans[i + 1];
            if (!fracSpan.IsDecimalFrac)
            {
                LogError("Internal error: `decimal_int` not followed by a `decimal_frac`:\n  " +
                         intSpan.DebugString(new TextSlice(Text)) + "\n. " +
                         fracSpan.DebugString(new TextSlice(Text)));
                return null;
            }
            Span fracSpanWithQuantity = fracSpan.Span;
            Span fracDigitsSpan = fracSpan.Span;
            fracDigitsSpan.End = (uint)fracSpan.DecimalQuantityStart;
            ReadOnlyMemory<byte> quantity;
            if (fracSpan.HasDecimalQuantity)
            {
                quantity = _text.Utf8Slice((int)fracDigitsSpan.End, (int)fracSpan.Span.End);
            }
            else
            {
                quantity = MatchQuantity(ref fracSpanWithQuantity.End);
            }
            return new MoneyAmount
            {
                Span = Span.Merge(intSpan.Span, fracSpanWithQuantity),
                IntPart = intSpan.Digits,
                FracPart = fracSpan.Digits,
                Quantity = quantity,
            };
        }

        private MoneyAmount MatchMoneyAmount(IReadOnlyList<NumericSpan> numericSpans, int i)
        {
            MoneyAmount? decimalMoneyAmount = MatchDecimalMoneyAmount(numericSpans, i);
            if (decimalMoneyAmount.HasValue)
            {
                return decimalMoneyAmount.Value;
            }
            NumericSpan intSpan = numericSpans[i];
            Span intSpanWithQuantity = intSpan.Span;
            ReadOnlyMemory<byte> quantity = MatchQuantity(ref intSpanWithQuantity.End);
            return new MoneyAmount
            {
                Span = intSpanWithQuantity,
                IntPart = intSpan.Digits,
                FracPart = [],
                Quantity = quantity,
            };
        }

        private struct SymbolMatch
        {
            public JapaneseMonetaryData.SymbolInfo SymbolInfo;
            public Span Span;
        }

        private SymbolMatch? FindSymbolBefore(Span span)
        {
            if (span.BeginWs == 0) return null;
            ReadOnlyMemory<byte> suffix = _text.Utf8Slice(0, (int)span.BeginWs);
            JapaneseMonetaryData.SymbolInfo? sym = _data.LongestSymbolSuffix(suffix);
            if (!sym.HasValue) return null;
            var symSpan = new Span();
            symSpan.Begin = (uint)_text.Utf8ToCodePointIndex(suffix.Length - sym.Value.Symbol.Length);
            symSpan.BeginWs = (uint)FindLastPrecedingSpace((int)symSpan.Begin);
            symSpan.End = span.BeginWs;
            if (symSpan.Begin > 0 && !IsValidCurrencyBoundary((int)symSpan.Begin - 1))
            {
                return null;
            }
            return new SymbolMatch { SymbolInfo = sym.Value, Span = symSpan };
        }

        private SymbolMatch? FindSymbolAfter(Span span)
        {
            if (span.End == _len) return null;
            var symSpan = new Span();
            symSpan.BeginWs = span.End;
            ReadOnlyMemory<byte> rest = _text.Utf8Slice((int)span.End);
            ReadOnlyMemory<byte> prefix = JapanesePopulateTimes.StripLeadingAsciiWhitespace(rest);
            JapaneseMonetaryData.SymbolInfo? sym = _data.LongestSymbolPrefix(prefix);
            if (!sym.HasValue) return null;
            int utf8Begin = _text.CodePointToUtf8Index((int)span.End) + (rest.Length - prefix.Length);
            symSpan.Begin = (uint)_text.Utf8ToCodePointIndex(utf8Begin);
            symSpan.End = (uint)_text.Utf8ToCodePointIndex(utf8Begin + sym.Value.Symbol.Length);
            if (symSpan.End < _len && !IsValidCurrencyBoundary((int)symSpan.End))
            {
                return null;
            }
            return new SymbolMatch { SymbolInfo = sym.Value, Span = symSpan };
        }

        private ReadOnlyMemory<byte> MatchQuantity(ref uint end)
        {
            int pos = (int)end;
            while (pos < _len && IsWhitespace(pos)) ++pos;
            if (pos == _len) return ReadOnlyMemory<byte>.Empty;
            ReadOnlyMemory<byte> quantity;
            MatchResult r;
            if ((r = FindMatchFrom(pos, ThousandMatcher)).Ok)
            {
                pos = r.Pos;
                quantity = QuantityThousandBytes;
            }
            else if ((r = FindMatchFrom(pos, MillionMatcher)).Ok)
            {
                pos = r.Pos;
                quantity = QuantityMillionBytes;
            }
            else if ((r = FindMatchFrom(pos, BillionMatcher)).Ok)
            {
                pos = r.Pos;
                quantity = QuantityBillionBytes;
            }
            else if ((r = FindMatchFrom(pos, TrillionMatcher)).Ok)
            {
                pos = r.Pos;
                quantity = QuantityTrillionBytes;
            }
            else
            {
                return ReadOnlyMemory<byte>.Empty;
            }
            if (pos < _len && !IsValidCurrencyBoundary(pos)) return ReadOnlyMemory<byte>.Empty;
            end = (uint)pos;
            return quantity;
        }

        private bool IsValidCurrencyBoundary(int i)
        {
            if (IsWhitespace(i)) return true;
            byte cat = CharacterCategory(i);
            return cat != CharCategories.CharacterCategoryAsChar(CCat.U_Latin_L) &&
                   cat != CharCategories.CharacterCategoryAsChar(CCat.U_Cyrillic_L) &&
                   cat != CharCategories.CharacterCategoryAsChar(CCat.U_Greek_L);
        }

        private readonly record struct VerbalizationOptions(
            JapaneseSemioticType SemioticType,
            Fbs.CurrencyUnitCountryVerbalizationType VerbalizationType,
            bool AllowSubunits);

        private static List<VerbalizationOptions> GetVerbalizationOptions(
            in MoneyAmount moneyAmount, in JapaneseMonetaryData.SymbolInfo symbolInfo, bool allowSubunits = true)
        {
            var result = new List<VerbalizationOptions>(4);

            bool hasIntPart = !IsEmptyOrAllZero(moneyAmount.IntPart.AsDigitsSpan());
            bool hasFracPart = !IsEmptyOrAllZero(moneyAmount.FracPart.AsDigitsSpan());
            if (!hasIntPart && !hasFracPart) hasIntPart = true;

            bool hasSubunits = allowSubunits && hasFracPart && moneyAmount.Quantity.IsEmpty &&
                               GetAsSubunits(symbolInfo.CurrencyInfo, moneyAmount.FracPart.AsDigitsSpan()) != null;

            bool hasUnitCountryPron = symbolInfo.CurrencyInfo.GetUnitPronWithCountryBytes() != null;
            bool hasSubunitCountryPron = symbolInfo.CurrencyInfo.GetSubunitPronWithCountryBytes() != null;

            if (symbolInfo.VerbalizationType != Fbs.CurrencyUnitCountryVerbalizationType.WITH_COUNTRY ||
                !hasUnitCountryPron)
            {
                if (hasSubunits || !hasFracPart)
                {
                    result.Add(new VerbalizationOptions(
                        JapaneseSemioticType.MONEY,
                        Fbs.CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY, true));
                }
                if (hasFracPart)
                {
                    result.Add(new VerbalizationOptions(
                        JapaneseSemioticType.MONEY_AS_DECIMAL,
                        Fbs.CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY, false));
                }
            }

            if (symbolInfo.VerbalizationType != Fbs.CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY)
            {
                if ((hasSubunits && (hasIntPart ? hasUnitCountryPron : hasSubunitCountryPron)) ||
                    (!hasFracPart && hasUnitCountryPron))
                {
                    result.Add(new VerbalizationOptions(
                        JapaneseSemioticType.MONEY_WITH_COUNTRY,
                        Fbs.CurrencyUnitCountryVerbalizationType.WITH_COUNTRY, true));
                }
                if (hasUnitCountryPron && hasFracPart)
                {
                    result.Add(new VerbalizationOptions(
                        JapaneseSemioticType.MONEY_WITH_COUNTRY_AS_DECIMAL,
                        Fbs.CurrencyUnitCountryVerbalizationType.WITH_COUNTRY, false));
                }
            }
            return result;
        }

        private void PopulateOne(Span span, MoneyAmount moneyAmount, JapaneseMonetaryData.SymbolInfo symbolInfo)
        {
            PronType pronType = PronType;
            foreach (VerbalizationOptions options in GetVerbalizationOptions(moneyAmount, symbolInfo))
            {
                try
                {
                    AddOrUpdate(options.SemioticType, span,
                                () => VerbalizeMonetary(
                                    symbolInfo.CurrencyInfo, options.VerbalizationType,
                                    RemoveLeadingZeroes(moneyAmount.IntPart.AsDigitsSpan()),
                                    moneyAmount.FracPart.AsDigitsSpan(), moneyAmount.Quantity.Span,
                                    options.AllowSubunits, allowNonCountryStandaloneSubunits: true, pronType));
                }
                catch (StatusException e)
                {
                    LogWarning(e.Message);
                }
            }
        }

        private void PopulateRange(IReadOnlyList<NumericSpan> numericSpans, int i, MoneyAmount rangeBeginAmount,
                                   SymbolMatch symbolSpanBefore)
        {
            if (rangeBeginAmount.Span.End == _len) return;
            int nextI = rangeBeginAmount.FracPart.Count == 0 ? i + 1 : i + 2;
            if (nextI >= numericSpans.Count) return;

            MatchResult rangeSymMatch = FindMatchFrom((int)rangeBeginAmount.Span.End, RangeMarkerMatcher);
            if (!rangeSymMatch.Ok) return;
            if (numericSpans[nextI].Span.Begin != rangeSymMatch.Pos) return;

            MoneyAmount rangeEndAmount = MatchMoneyAmount(numericSpans, nextI);
            Span rangeSpan = Span.Merge(symbolSpanBefore.Span, rangeEndAmount.Span);

            // E.g. $3-4M
            if (!rangeEndAmount.Quantity.IsEmpty && rangeBeginAmount.Quantity.IsEmpty)
                rangeBeginAmount.Quantity = rangeEndAmount.Quantity;

            List<PronAndLexAccent> rangeBeginVerbalization;
            try
            {
                rangeBeginVerbalization = VerbalizeDecimalFromDigits(
                    rangeBeginAmount.IntPart.AsDigitsSpan(), rangeBeginAmount.FracPart.AsDigitsSpan(),
                    rangeBeginAmount.Quantity.Span, omitNilFracPart: false, omitTrailingFracPartZeroes: false,
                    PronType);
            }
            catch (StatusException e)
            {
                // Get a detailed error message as C++ (AddOrUpdate with a non-OK StatusOr).
                LogWarning(WithSpanContext(e, rangeSpan).Message);
                return;
            }

            var verbalization = new List<PronAndLexAccent>(
                JapaneseNumberFactorization.MaxCardinalDigits + MonetaryVerbalizationInlineParts + 1);

            foreach (VerbalizationOptions options in GetVerbalizationOptions(
                         rangeEndAmount, symbolSpanBefore.SymbolInfo, allowSubunits: false))
            {
                verbalization.Clear();
                verbalization.AddRange(rangeBeginVerbalization);

                verbalization.Add(RangeFrom);

                List<PronAndLexAccent> rangeEndVerbalization;
                try
                {
                    rangeEndVerbalization = VerbalizeMonetary(
                        symbolSpanBefore.SymbolInfo.CurrencyInfo, options.VerbalizationType,
                        RemoveLeadingZeroes(rangeEndAmount.IntPart.AsDigitsSpan()),
                        rangeEndAmount.FracPart.AsDigitsSpan(), rangeEndAmount.Quantity.Span,
                        options.AllowSubunits, allowNonCountryStandaloneSubunits: true, PronType);
                }
                catch (StatusException e)
                {
                    // Get a detailed error message as C++ (AddOrUpdate with a non-OK StatusOr).
                    LogWarning(WithSpanContext(e, rangeSpan).Message);
                    continue;
                }
                verbalization.AddRange(rangeEndVerbalization);
                AddOrUpdate(options.SemioticType, rangeSpan, verbalization);
            }
        }
    }
}
