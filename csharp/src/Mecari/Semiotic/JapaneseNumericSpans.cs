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

// C# port of mecari/semiotic/japanese_numeric_spans.h/.cc.
//
// Positions in `NumericSpan.Span` are code point indices into the text, as in
// C++. `NumericSpan` is a class; C++ copies of it only happen where the source
// is not used afterwards, so reference semantics give the same results.

using System.Text;
using Mecari.CharCategory;
using Subako.Nlp.TextMatchers;
using Subako.Nlp.Unicode;
using static Mecari.Semiotic.JapaneseNumberFactorization;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public sealed class NumericSpan
{
    public NumericSpan()
    {
    }

    public NumericSpan(Span span)
    {
        Span = span;
    }

    public Span Span;
    public List<byte> Digits = [];

    public int GroupSeparator;

    public bool HasGroupSeparator => GroupSeparator != 0;

    public bool HasKanjiDigit;
    public bool HasKanjiPower;

    public bool HasKanji => HasKanjiDigit || HasKanjiPower;

    public bool IsDecimalInt;
    public int DecimalQuantityStart = -1;

    public bool IsDecimalFrac => DecimalQuantityStart != -1;

    public bool HasDecimalQuantity => IsDecimalFrac && DecimalQuantityStart != Span.End;

    public bool HasZero => Digits.Contains(0);

    public bool StartsWithZero => Digits.Count != 0 && Digits[0] == 0;

    public bool VerbalizableAsCardinal =>
        Digits.Count != 0 && Digits.Count <= MaxCardinalDigits && (Digits[0] != 0 || Digits.Count == 1);

    public bool IsTwoDigitsWithLeadingZero => Digits.Count == 2 && Digits[0] == 0;

    public bool IsArabicCardinal => !HasKanji && !IsDecimalInt && !IsDecimalFrac && VerbalizableAsCardinal;

    public int PrevCodePoint(in TextSlice text)
    {
        if (Span.Begin == 0) return 0;
        return text.CodePoint((int)Span.Begin - 1);
    }

    public int PrevCodePoint(Text text) => PrevCodePoint(new TextSlice(text));

    public int NextCodePoint(in TextSlice text)
    {
        if (Span.End == text.Size) return 0;
        return text.CodePoint((int)Span.End);
    }

    public int NextCodePoint(Text text) => NextCodePoint(new TextSlice(text));

    public bool IsDecimalPart => IsDecimalInt || IsDecimalFrac;

    public int AsInt()
    {
        int result = 0;
        foreach (byte d in Digits) result = unchecked(result * 10 + d);
        return result;
    }

    public string DebugString(in TextSlice text)
    {
        var result = new StringBuilder();
        result.Append(Encoding.UTF8.GetString(text.Utf8Slice((int)Span.BeginWs, (int)Span.Begin).Span))
            .Append('[')
            .Append(Encoding.UTF8.GetString(text.Utf8Slice((int)Span.Begin, (int)Span.End).Span))
            .Append(']');
        if (Digits.Count != 0)
        {
            result.Append(' ').Append(DigitsExtensions.DigitsToString(Digits.AsDigitsSpan()));
        }
        if (HasGroupSeparator)
        {
            result.Append(" group_separator=[").Append(char.ConvertFromUtf32(GroupSeparator)).Append(']');
        }
        if (HasKanjiDigit) result.Append(" has_kanji_digit");
        if (HasKanjiPower) result.Append(" has_kanji_power");
        if (IsDecimalInt) result.Append(" is_decimal_int");
        if (IsDecimalFrac)
        {
            result.Append(" is_decimal_frac");
            if (HasDecimalQuantity)
            {
                result.Append('(')
                    .Append(Encoding.UTF8.GetString(text.Utf8Slice(DecimalQuantityStart, (int)Span.End).Span))
                    .Append(')');
            }
        }
        return result.ToString();
    }
}

public static class JapaneseNumericSpans
{
    // Returns the next span of Arabic digits and/or Kanji numbers.
    private static NumericSpan FindNextNumber(in TextSlice text, JapaneseCharacterCategories charCategories,
                                              int from, bool allowKanji)
    {
        var result = new NumericSpan();
        int len = text.Size;
        int begin = -1;
        for (int i = from; i < len; ++i)
        {
            int codePoint = text.CodePoint(i);
            if (IsArabicDigit(codePoint) || (allowKanji && IsKanjiDigit(codePoint)))
            {
                begin = i;
                break;
            }
            else if (allowKanji)
            {
                int power = ToKanjiPower(codePoint);
                // Powers greater than 4 without preceding numbers are not allowed.
                if (power != -1 && power < 4)
                {
                    begin = i;
                    break;
                }
            }
        }
        if (begin == -1) return result;
        result.Span.Begin = (uint)begin;
        result.Span.BeginWs = (uint)charCategories.FindLastPrecedingSpace(begin);

        bool hasArabicDigit = false;
        for (int i = begin; i < len; ++i)
        {
            int codePoint = text.CodePoint(i);
            if (IsArabicDigit(codePoint))
            {
                if (result.HasKanjiDigit)
                {
                    // Arabic digits are not allowed after kanji digits.
                    result.Span.End = (uint)i;
                    return result;
                }
                hasArabicDigit = true;
                continue;
            }
            if (allowKanji && IsKanjiDigit(codePoint) && (!hasArabicDigit || result.HasKanjiDigit))
            {
                result.HasKanjiDigit = true;
            }
            else if (allowKanji && IsKanjiPower(codePoint))
            {
                result.HasKanjiPower = true;
            }
            else
            {
                result.Span.End = (uint)i;
                return result;
            }
        }
        result.Span.End = (uint)len;
        return result;
    }

    // Whether `a` is immediately followed by a single code point and then `b`.
    private static bool AreConsecutiveWithSeparator(NumericSpan a, NumericSpan b) => a.Span.End + 1 == b.Span.Begin;

    // Returns true if the given spans (all consecutive modulo a separator code
    // point) form a single number.
    private static bool DigitGroupSeparatorsAreValid(in TextSlice text, List<NumericSpan> spans, int begin, int end)
    {
        if (ToDigitArabicOrKanji(text.CodePoint((int)spans[begin].Span.Begin)) == 0)
        {
            return false;
        }
        bool precedingSpanHasKanjiDigit = spans[begin].HasKanjiDigit;
        if (spans[begin].Span.Size > 4) return false;
        for (int i = begin + 1; i < end; ++i)
        {
            NumericSpan numSpan = spans[i];
            int size = numSpan.Span.Size;
            if (size != 3 && size != 4) return false;

            // Do not treat spans such as "三、100" as a single group.
            if (precedingSpanHasKanjiDigit)
            {
                if (!numSpan.HasKanji) return false;
            }
            else
            {
                precedingSpanHasKanjiDigit = numSpan.HasKanjiDigit;
            }
        }
        return true;
    }

    private static NumericSpan MergeSpans(List<NumericSpan> spans, int begin, int end)
    {
        var result = new NumericSpan(Span.Merge(spans[begin].Span, spans[end - 1].Span));
        for (int i = begin; i < end; ++i)
        {
            result.HasKanjiDigit |= spans[i].HasKanjiDigit;
            result.HasKanjiPower |= spans[i].HasKanjiPower;
        }
        return result;
    }

    private static int CompareSpans(NumericSpan a, NumericSpan b)
    {
        int c = a.Span.End.CompareTo(b.Span.End);
        return c != 0 ? c : a.Span.BeginWs.CompareTo(b.Span.BeginWs);
    }

    // C++ uses `absl::c_sort`; a stable sort is used here (see PORTING.md).
    private static void SortSpans(List<NumericSpan> spans)
    {
        // Insertion sort (stable); the number of spans in a sentence is small.
        for (int i = 1; i < spans.Count; ++i)
        {
            NumericSpan x = spans[i];
            int j = i - 1;
            while (j >= 0 && CompareSpans(spans[j], x) > 0)
            {
                spans[j + 1] = spans[j];
                --j;
            }
            spans[j + 1] = x;
        }
    }

    // Requires: spans are sorted with `SortSpans`.
    private static void MarkDuplicateSpansForRemoval(List<NumericSpan> spans)
    {
        if (spans.Count < 2) return;
        for (int i = 0; i < spans.Count - 1; ++i)
        {
            if (spans[i].Span.BeginWs == spans[i + 1].Span.BeginWs && spans[i].Span.End == spans[i + 1].Span.End)
            {
                spans[i].Span = Span.NotFound();
            }
        }
    }

    private static void DeleteRemovedSpans(List<NumericSpan> spans) => spans.RemoveAll(numSpan => !numSpan.Span.Found);

    private static void AnalyzeArabicNumericSpan(in TextSlice text, NumericSpan numSpan)
    {
        for (int i = (int)numSpan.Span.Begin; i < numSpan.Span.End; ++i)
        {
            int codePoint = text.CodePoint(i);
            if (IsDigitGroupSeparator(codePoint))
            {
                numSpan.GroupSeparator = codePoint;
                continue;
            }
            int digit = ToArabicDigit(codePoint);
            if (digit != -1) numSpan.Digits.Add((byte)digit);
        }
    }

    private static void AnalyzeMixedKanjiNumericSpan(in TextSlice text, NumericSpan numSpan)
    {
        for (int i = (int)numSpan.Span.Begin; i < numSpan.Span.End; ++i)
        {
            int codePoint = text.CodePoint(i);
            if (IsDigitGroupSeparator(codePoint))
            {
                numSpan.GroupSeparator = codePoint;
                continue;
            }
            int digit = ToArabicDigit(codePoint);
            if (digit == -1)
            {
                digit = ToKanjiDigit(codePoint);
                if (digit != -1) numSpan.HasKanjiDigit = true;
            }
            if (digit == -1) numSpan.HasKanjiPower = true;
        }
        if (JapaneseNumberVerbalization.TryParseMixedKanjiCardinal(
                text.Utf8Slice((int)numSpan.Span.Begin, (int)numSpan.Span.End).Span,
                out List<byte> parsedDigits, out _))
        {
            numSpan.Digits = parsedDigits;
        }
    }

    private static void AnalyzeSpan(in TextSlice text, NumericSpan numSpan)
    {
        if (numSpan.HasKanji)
        {
            AnalyzeMixedKanjiNumericSpan(text, numSpan);
        }
        else
        {
            AnalyzeArabicNumericSpan(text, numSpan);
        }
    }

    private static readonly SeqT<CodePointIsChar32T<FuncCodePointPredicate>, EqCodePoint> DigitDash =
        Seq(CodePointIs((int c) => IsArabicDigit(c)), Eq('-'));

    private static readonly SeqT<EqCodePoint, CodePointIsChar32T<FuncCodePointPredicate>> DashDigit =
        Seq(Eq('-'), CodePointIs((int c) => IsArabicDigit(c)));

    private static readonly CodePointIsChar32T<FuncCodePointPredicate> DigitArabicOrKanji =
        CodePointIs((int c) => IsDigitArabicOrKanji(c));

    private static void MergeDigitSeparatorGroups(in TextSlice text, List<NumericSpan> spans)
    {
        if (spans.Count <= 1) return;

        // Merge consecutive spans if the digit group separator positions seem valid.
        void ProcessConsecutive(in TextSlice text, int begin, int end, int separator, int prevSeparator)
        {
            if (begin + 1 == end) return;

            // If it's preceded by the same type of separator (except space),
            // then it is highly unlikely to be a digits group.
            if (separator != ' ' && spans[begin].PrevCodePoint(text) == separator) return;

            // If surrounded by \d-...-\d, then the group separator most likely denotes
            // a list, e.g. of telephone numbers.
            uint spansBegin = spans[begin].Span.Begin;
            uint spansEnd = spans[end - 1].Span.End;
            if (spansBegin >= 2 && spansEnd <= (uint)(text.Size - 2) &&
                MatchBefore(text, (int)spansBegin, DigitDash).Ok &&
                MatchFrom(text, (int)spansEnd, DashDigit).Ok)
            {
                return;
            }

            if (!DigitGroupSeparatorsAreValid(text, spans, begin, end)) return;
            NumericSpan mergedSpan = MergeSpans(spans, begin, end);
            AnalyzeSpan(text, mergedSpan);
            if (mergedSpan.Digits.Count == 0) return;

            // Preserve existing spans for ambiguous cases.
            // 1. Space-separated digit groups.
            // 2. Groups immediately preceded by a different non-space separator,
            // e.g.
            //    10:20、2018
            if (separator == ' ' ||
                (prevSeparator != 0 && prevSeparator != ' ' && prevSeparator != separator))
            {
                // Insert at the end to avoid quadratic behaviour (sorted later).
                spans.Add(MergeSpans(spans, begin, end));
            }
            else
            {
                NumericSpan merged = MergeSpans(spans, begin, end);
                for (int i = begin + 1; i < end; ++i) spans[i].Span = Span.NotFound();
                spans[begin] = merged;
            }
        }

        // Find consecutive spans separated by the same digit separator.
        int begin = 0;
        int separator = spans[0].NextCodePoint(text);
        int prevSeparator = 0;
        // Note: as in C++, the bound is re-evaluated, so spans appended by
        // `ProcessConsecutive` are also visited.
        for (int end = 1; end < spans.Count; ++end)
        {
            int nextSeparator = spans[end - 1].NextCodePoint(text);
            bool areConsecutive = AreConsecutiveWithSeparator(spans[end - 1], spans[end]);
            if (!areConsecutive || separator != nextSeparator || !IsDigitGroupSeparator(separator))
            {
                ProcessConsecutive(text, begin, end, separator, prevSeparator);
                prevSeparator = areConsecutive ? nextSeparator : 0;
                begin = end;
                if (!areConsecutive || nextSeparator != '.')
                {
                    // Allow a different separator.
                    separator = spans[end].NextCodePoint(text);
                }
            }
        }
        ProcessConsecutive(text, begin, spans.Count, separator, prevSeparator);
        DeleteRemovedSpans(spans);
    }

    // Returns the position of decimal quantity start.
    // Returns numSpan.Span.End if the span does not contain a decimal quantity.
    // Returns -1 if the span is not a valid fraction span.
    private static int ValidateDecimalFractionAndFindQuantity(in TextSlice text, NumericSpan numSpan)
    {
        if (numSpan.HasGroupSeparator) return -1;
        Span span = numSpan.Span;
        if (!numSpan.HasKanjiPower) return (int)span.End;

        // A sequence of kanji or arabic digits optionally followed by quantity.
        int firstKanjiPower = -1;
        int firstKanjiPowerPos = -1;
        if (IsArabicDigit(text.CodePoint((int)span.Begin)))
        {
            for (int i = (int)span.Begin + 1; i < span.End; ++i)
            {
                int codePoint = text.CodePoint(i);
                int power = ToKanjiPower(codePoint);
                if (power == -1)
                {
                    if (!IsArabicDigit(codePoint)) return -1;
                }
                else
                {
                    firstKanjiPower = power;
                    firstKanjiPowerPos = i;
                    break;
                }
            }
        }
        else if (IsKanjiDigit(text.CodePoint((int)span.Begin)))
        {
            for (int i = (int)span.Begin + 1; i < span.End; ++i)
            {
                int codePoint = text.CodePoint(i);
                int power = ToKanjiPower(codePoint);
                if (power == -1)
                {
                    if (!IsKanjiDigit(codePoint)) return -1;
                }
                else
                {
                    firstKanjiPower = power;
                    firstKanjiPowerPos = i;
                    break;
                }
            }
        }
        else
        {
            return -1;
        }

        // Up to 2 decimal quantity kanji.
        if (firstKanjiPowerPos == -1) return (int)span.End;
        if (firstKanjiPower == 1) return -1;
        if (firstKanjiPowerPos == span.End - 1 ||
            (firstKanjiPowerPos == span.End - 2 &&
             ToKanjiPower(text.CodePoint((int)span.End - 1)) > firstKanjiPower))
        {
            return firstKanjiPowerPos;
        }
        return -1;
    }

    private static void DetectDecimals(in TextSlice text, List<NumericSpan> numSpans)
    {
        var decimalFracs = new int[numSpans.Count];
        decimalFracs[0] = -1;
        for (int i = 1; i < numSpans.Count; ++i)
        {
            NumericSpan numSpan = numSpans[i];
            int quantityStart = ValidateDecimalFractionAndFindQuantity(text, numSpan);

            // 1. Preceded by an appropriate decimal separator.
            // 2. Not followed by the same decimal separator and a digit.
            int prev = numSpan.PrevCodePoint(text);
            if (quantityStart != -1 &&
                (prev == '.' ||
                 (prev == '・' && (numSpan.HasKanjiDigit || numSpan.NextCodePoint(text) == '%'))) &&
                MatchFrom(text, (int)numSpan.Span.End,
                          AnyOf(Not(Eq(prev)), Seq(AnyCodePoint, Not(DigitArabicOrKanji)))).Ok)
            {
                decimalFracs[i] = quantityStart;
            }
            else
            {
                decimalFracs[i] = -1;
            }
        }

        for (int i = 0; i < numSpans.Count - 1; ++i)
        {
            NumericSpan numSpan = numSpans[i];
            NumericSpan nextNumSpan = numSpans[i + 1];
            bool isDecimalIntSpan =
                numSpan.VerbalizableAsCardinal &&
                // Is not a decimal fraction span:
                decimalFracs[i] == -1 &&
                // Followed by a decimal fraction span:
                decimalFracs[i + 1] != -1 &&
                AreConsecutiveWithSeparator(numSpan, nextNumSpan) &&
                // Not preceded by the same decimal separator:
                numSpan.PrevCodePoint(text) != numSpan.NextCodePoint(text);
            if (isDecimalIntSpan)
            {
                numSpan.IsDecimalInt = true;
                nextNumSpan.DecimalQuantityStart = decimalFracs[i + 1];

                // By default, numbers are parsed as cardinals. Here, we re-parse
                // the fractional part.
                //
                // This has 2 effects:
                // 1. The quantity (if any) is not included in `Digits`.
                // 2. Leading zeroes are allowed.
                if (JapaneseNumberVerbalization.TryParseDecimalFractionalPart(
                        text.Utf8Slice((int)nextNumSpan.Span.Begin, nextNumSpan.DecimalQuantityStart).Span,
                        ToDigitArabicOrKanji, out List<byte> digits, out _))
                {
                    nextNumSpan.Digits = digits;
                }
            }
        }
    }

    // Removes spans that have a decimal span as a prefix.
    // For example, consider the input "1 99.8 104.3".
    // Here, [8 104] is added as a cardinal. However, it is unreachable because
    // [99.8] is only added as a decimal, so we remove [8 104].
    private static void RemoveSpansStartingWithDecimalFraction(List<NumericSpan> spans)
    {
        for (int i = 0; i < spans.Count; ++i)
        {
            while (spans[i].IsDecimalFrac)
            {
                uint begin = spans[i].Span.BeginWs;
                uint end = spans[i].Span.End;
                while (true)
                {
                    if (++i == spans.Count) return;
                    if (spans[i].Span.BeginWs != begin || spans[i].Span.End < end) break;
                    spans[i].Span = Span.NotFound();
                }
            }
        }
    }

    private static void DeleteSpansStartingWithDecimalFraction(List<NumericSpan> spans)
    {
        RemoveSpansStartingWithDecimalFraction(spans);
        DeleteRemovedSpans(spans);
    }

    private static void FixupMixedKanjiSpans(in TextSlice fullText, JapaneseCharacterCategories charCategories,
                                             List<NumericSpan> spans)
    {
        int originalSize = spans.Count;
        bool changed = false;
        for (int i = 0; i < originalSize; ++i)
        {
            if (!spans[i].HasKanji || spans[i].Digits.Count != 0 || spans[i].IsDecimalFrac)
                continue;
            // A span with kanji and no digits is not a numeric span but there could be
            // Arabic numeric spans within it.
            TextSlice text = fullText.Slice(0, (int)spans[i].Span.End);
            for (NumericSpan cur = new(Span.Build(0, 0, (int)spans[i].Span.BeginWs));
                 (cur = FindNextNumber(text, charCategories, (int)cur.Span.End, allowKanji: false)).Span.Found;)
            {
                if (cur.Span.End < text.Size)
                {
                    int nextCodePoint = text.CodePoint((int)cur.Span.End);
                    if (Util.IsCombiningMark(nextCodePoint) || Util.IsVariationSelector(nextCodePoint))
                    {
                        continue;
                    }
                }
                // This can introduce duplicate spans but we remove them later.
                spans.Add(cur);
            }
            spans[i].Span = Span.NotFound();
            changed = true;
        }
        if (!changed) return;
        SortSpans(spans);
        // We may have introduced duplicate spans above. Remove them.
        MarkDuplicateSpansForRemoval(spans);
        DeleteRemovedSpans(spans);
        if (spans.Count == 0) return;
        MergeDigitSeparatorGroups(fullText, spans);
        foreach (NumericSpan span in spans)
        {
            if (!span.Span.Found || span.Digits.Count != 0) continue;
            AnalyzeSpan(fullText, span);
        }
        DetectDecimals(fullText, spans);
        DeleteSpansStartingWithDecimalFraction(spans);
        SortSpans(spans);
    }

    private static void SplitOptionalSpans(in TextSlice text, JapaneseCharacterCategories charCategories,
                                           bool allowKanji, List<NumericSpan> spans)
    {
        // The Kei power (京) is also a character frequently used in normal words.
        // Thus, the kei span must be optional.
        int initialSize = spans.Count;
        for (int i = 0; i < initialSize; ++i)
        {
            NumericSpan span = spans[i];
            if (text.CodePoint((int)span.Span.End - 1) != '京') continue;
            NumericSpan newSpan = FindNextNumber(text.Slice(0, (int)span.Span.End - 1), charCategories,
                                                 (int)span.Span.BeginWs, allowKanji);
            if (!newSpan.Span.Found) continue;
            AnalyzeSpan(text, newSpan);
            spans.Add(newSpan);
        }
    }

    public static List<NumericSpan> FindNumericSpans(in TextSlice text, JapaneseCharacterCategories charCategories,
                                                     bool allowKanjiNumbers = true)
    {
        var spans = new List<NumericSpan>();
        for (NumericSpan cur = new();
             (cur = FindNextNumber(text, charCategories, (int)cur.Span.End, allowKanji: allowKanjiNumbers))
             .Span.Found;)
        {
            if (cur.Span.End < text.Size)
            {
                int nextCodePoint = text.CodePoint((int)cur.Span.End);
                if (Util.IsCombiningMark(nextCodePoint) || Util.IsVariationSelector(nextCodePoint))
                {
                    continue;
                }
            }
            spans.Add(cur);
        }
        if (spans.Count == 0) return spans;
        MergeDigitSeparatorGroups(text, spans);
        foreach (NumericSpan span in spans) AnalyzeSpan(text, span);
        SplitOptionalSpans(text, charCategories, allowKanjiNumbers, spans);
        SortSpans(spans);
        DetectDecimals(text, spans);
        DeleteSpansStartingWithDecimalFraction(spans);
        FixupMixedKanjiSpans(text, charCategories, spans);
        return spans;
    }

    public static List<NumericSpan> FindNumericSpans(Text text, JapaneseCharacterCategories charCategories,
                                                     bool allowKanjiNumbers = true) =>
        FindNumericSpans(new TextSlice(text), charCategories, allowKanjiNumbers);

    public static List<NumericSpan> FindNumericSpans(in TextSlice text, bool allowKanjiNumbers = true) =>
        FindNumericSpans(text, new JapaneseCharacterCategories(text), allowKanjiNumbers);

    public static List<NumericSpan> FindNumericSpans(Text text, bool allowKanjiNumbers = true) =>
        FindNumericSpans(new TextSlice(text), allowKanjiNumbers);
}
