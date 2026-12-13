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


// C# port of mecari/counter_suffix/suffix_word_verbalizer.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.Unicode;
using static Mecari.CounterSuffix.SuffixWordVerbalizerRulesUtil;
using Fb = global::mecari.counter_suffix;

namespace Mecari.CounterSuffix;

// Background of this module:
// Pronunciations of Japanese numbers and counter suffixes change depending
// on the combinations of numbers and counter suffix.
// Example: 8本 (はち ほん => はっ ぽん)
//
// This module implements the logic introduced in the following site:
// http://www.bl.mmtr.or.jp/~idu230/his/kyouzai/kabetu/josusi.htm
//
// === Basic Algorithm to obtain pronunciation-changes of numbers and suffix ===
//
// Input: number, number_reading_last_word, suffix, suffix_reading, and
// suffix_feature
//  `number`: raw number string e.g., "8"
//  `suffix`: raw suffix string e.g., "本"
//  `number_reading_last_word`: default reading of "8", e.g., "はち".
//  `suffix_reading`: default reading of "本", e.g., "ほん"
//
// Output: new_number_reading_last_word, new_suffix_reading.
//
// Step 1: Get a suffix category from the tuple.
//         [suffix, suffix_reading]
//         This step corresponds to specifying the row of the table in
//         http://www.bl.mmtr.or.jp/~idu230/his/kyouzai/kabetu/josusi.htm
//
// suffix_category = GetSuffixCategory(suffix, suffix_reading);
//
// Currently, GetSuffixCategory is implemented in a simple decision list.
//
// We assume that suffixes having the same `suffix_category` behave in
// the same manner and have the same rewrite pattern.
//
// Step 2: Obtain a rule for `suffix_category` from a predefined table.
//
//   rule = number_rewrite_rules[suffix_category].
//
// Step 3: Rewrite number reading and suffix reading. A rule have a list of
//         tuple.  [number_reading_pattern, number_output, suffix_output].
// e.g.,
//    rule = [ [ "いち$", "いっ", "UNVOICED" ]
//             [ "さん$, "さん", "VOICED" ]
//             [ "よん$, "よっ", "VOICED" ]
//             [ "(じゅう|じゅー)$, "じゅっ", "*" ],
//
// A number reading which matches `number_reading_pattern` is rewritten into
// `number_output`. suffix_output is either "UNVOICED", "VOICED",
// "*" or any literal.
//
// *: Keep the original sound (は => は).
// VOICED: Change the first character to VOICED_SOUND. (は => ば).
// UNVOICED: Change the first character to UNVOICED_SOUND. (は => ぱ).
// てすと: Change the suffix reading to "てすと"

/// <summary>
/// Number / counter suffix sandhi. Thread-safe; holds views into the
/// <c>SuffixWordVerbalizerData</c> flatbuffer, whose buffer must stay alive.
/// </summary>
public sealed class SuffixWordVerbalizer
{
    private readonly Fb.SuffixWordMapData _suffixWordMap;
    private readonly Fb.SuffixWordVerbalizerRules _rules;
    private readonly StatusException? _status;

    // The given `data` must outlive this object (the buffer it views).
    public SuffixWordVerbalizer(Fb.SuffixWordVerbalizerData? data)
    {
        try
        {
            Init(data, out _suffixWordMap, out _rules);
        }
        catch (StatusException e)
        {
            _status = e;
        }
    }

    // C++ `status()`.
    public StatusException? Error => _status;

    // Throws the error status, if any.
    public void CheckStatus()
    {
        if (_status is { } e) throw e;
    }

    private static void Init(Fb.SuffixWordVerbalizerData? data, out Fb.SuffixWordMapData suffixWordMap,
                             out Fb.SuffixWordVerbalizerRules rules)
    {
        suffixWordMap = default;
        rules = default;
        Status.RetCheck(data is not null, "data != nullptr");
        Fb.SuffixWordMapData? map = data.Value.SuffixWordMap;
        Status.RetCheck(map is not null, "data->suffix_word_map() != nullptr");
        suffixWordMap = map.Value;
        // C++ also RET_CHECKs `suffix_word_map()->entries() != nullptr`; the
        // generated C# API cannot tell an absent vector from an empty one, and
        // an absent one behaves as empty here.
        Fb.SuffixWordVerbalizerRules? r = data.Value.VerbalizerRules;
        Status.RetCheck(r is not null, "rules != nullptr");
        rules = r.Value;
    }

    /// <summary>
    /// Verbalize number and suffix sequence:
    ///
    /// Input:
    ///  <paramref name="number"/>: raw number string e.g., "8"
    ///  <paramref name="suffix"/>: raw suffix string e.g., "本"
    ///  <paramref name="numberReadingLastWord"/>: reading of the last number word,
    ///     e.g. for "18" this should be "はち";
    ///  <paramref name="suffixReading"/>: default reading of "本", e.g. "ほん"
    ///  <paramref name="codePointBefore"/>: The code point before the number.
    ///
    /// Output:
    ///  <paramref name="outNumberReadingLastWord"/>: modified reading of "8". e.g., "はっ"
    ///  <paramref name="outSuffixReading"/>: modified reading of "本". e.g., "ぽん"
    ///
    /// Returns <c>true</c> if readings of the number or the suffix have been modified.
    /// Throws <c>StatusException</c> if the suffix is not valid UTF-8.
    /// </summary>
    public bool Verbalize(ReadOnlySpan<byte> number, ReadOnlySpan<byte> suffix,
                          ReadOnlySpan<byte> numberReadingLastWord, ReadOnlySpan<byte> suffixReading,
                          int numDecimalFractionDigits, ReadOnlySpan<byte> codePointBefore,
                          out byte[] outNumberReadingLastWord, out byte[] outSuffixReading,
                          StringBuilder? diagnostics = null)
    {
        ReadOnlySpan<byte> normalizedSuffixReading = suffixReading;

        // Exceptions:
        if (_rules.ExceptionRulesMapLength != 0)
        {
            int it = LookupExceptionRule(suffix);
            if (it < 0)
            {
                int len = suffix.Length + 1 + suffixReading.Length;
                Span<byte> key = len <= 256 ? stackalloc byte[len] : new byte[len];
                suffix.CopyTo(key);
                key[suffix.Length] = (byte)'\t';
                suffixReading.CopyTo(key[(suffix.Length + 1)..]);
                it = LookupExceptionRule(key);
            }
            if (it >= 0)
            {
                Fb.ExceptionRuleValue rule =
                    _rules.ExceptionRulesValues((int)_rules.ExceptionRulesMap(it)!.Value.ValueIndex)!.Value;
                NumberSuffixEuphony match = ApplyExceptionRule(rule, number, numberReadingLastWord, codePointBefore);
                if (match.Found)
                {
                    if (diagnostics is not null)
                    {
                        diagnostics.Append("Matched exception rule for number ").Append(Str(number))
                            .Append(" (…").Append(Str(numberReadingLastWord)).Append(") and counter ")
                            .Append(Str(suffix)).Append(" (preceding code point is [").Append(Str(codePointBefore))
                            .Append("]):\n");
                    }
                    return SetResult(match, numberReadingLastWord, suffixReading, normalizedSuffixReading,
                                     out outNumberReadingLastWord, out outSuffixReading, diagnostics);
                }
            }
        }

        // UniDic rules (may set `normalizedSuffixReading` even if no rule matches):
        {
            int entry = LookupEntry(suffix);
            Fb.SuffixWordMapWord? word = entry >= 0 ? LookupWord(_suffixWordMap.Entries(entry)!.Value, suffixReading)
                                                    : null;
            if (word is { } w)
            {
                if (w.GetCanonicalPronBytes() is { } canonicalPron)
                {
                    normalizedSuffixReading = canonicalPron.AsSpan();
                    if (diagnostics is not null && !normalizedSuffixReading.SequenceEqual(suffixReading))
                    {
                        diagnostics.Append("Normalized suffix reading from ").Append(Str(suffixReading))
                            .Append(" to ").Append(Str(normalizedSuffixReading)).Append('\n');
                    }
                }
                if (w.GetUnidicCategoryBytes() is { } unidicCategory)
                {
                    int ruleIt = LookupUniDicRule(unidicCategory);
                    if (ruleIt >= 0)
                    {
                        Fb.UniDicCategoryRuleValue rule = _rules.UnidicRulesValues(
                            (int)_rules.UnidicRulesMap(ruleIt)!.Value.ValueIndex)!.Value;
                        NumberSuffixEuphony match = ApplyRule(rule, numDecimalFractionDigits, numberReadingLastWord);
                        if (match.Found)
                        {
                            if (diagnostics is not null)
                            {
                                diagnostics.Append("Matched UniDic rule for category ").Append(Str(unidicCategory))
                                    .Append(" and number reading suffix ").Append(Str(numberReadingLastWord))
                                    .Append(":\n");
                            }
                            return SetResult(match, numberReadingLastWord, suffixReading, normalizedSuffixReading,
                                             out outNumberReadingLastWord, out outSuffixReading, diagnostics);
                        }
                        // If a UniDic category matched, do not fall back to general rules.
                        return DefaultResult(numberReadingLastWord, suffixReading, normalizedSuffixReading,
                                             out outNumberReadingLastWord, out outSuffixReading);
                    }
                }
            }
        }

        // General (fallback) rules:
        if (_rules.GeneralCategoryRulesLength != 0)
        {
            Fb.GeneralCategory category = GetGeneralCounterCategory(suffix, normalizedSuffixReading);
            int it = LookupGeneralCategoryRule(category);
            if (it >= 0)
            {
                NumberSuffixEuphony match = ApplyRule(_rules.GeneralCategoryRules(it)!.Value,
                                                      numDecimalFractionDigits, numberReadingLastWord);
                if (match.Found)
                {
                    if (diagnostics is not null)
                    {
                        diagnostics.Append("Matched fallback rule for category ").Append(category.ToString())
                            .Append(" and suffix ").Append(Str(suffix)).Append(" (")
                            .Append(Str(normalizedSuffixReading)).Append("):\n");
                    }
                    return SetResult(match, numberReadingLastWord, suffixReading, normalizedSuffixReading,
                                     out outNumberReadingLastWord, out outSuffixReading, diagnostics);
                }
            }
        }

        return DefaultResult(numberReadingLastWord, suffixReading, normalizedSuffixReading,
                             out outNumberReadingLastWord, out outSuffixReading);
    }

    /// <summary>
    /// Same as above but modifies <paramref name="numberReadingLastWord"/> and
    /// <paramref name="suffixReading"/> in-place (only if modified).
    /// </summary>
    public bool Verbalize(ReadOnlySpan<byte> number, ReadOnlySpan<byte> suffix,
                          ref byte[] numberReadingLastWord, ref byte[] suffixReading,
                          int numDecimalFractionDigits, ReadOnlySpan<byte> codePointBefore,
                          StringBuilder? diagnostics = null)
    {
        bool modified = Verbalize(number, suffix, numberReadingLastWord, suffixReading, numDecimalFractionDigits,
                                  codePointBefore, out byte[] outNumberReadingLastWord,
                                  out byte[] outSuffixReading, diagnostics);
        if (modified)
        {
            numberReadingLastWord = outNumberReadingLastWord;
            suffixReading = outSuffixReading;
        }
        return modified;
    }

    private static bool SetResult(NumberSuffixEuphony match, ReadOnlySpan<byte> numberReadingLastWord,
                                  ReadOnlySpan<byte> suffixReading, ReadOnlySpan<byte> normalizedSuffixReading,
                                  out byte[] outNumberReadingLastWord, out byte[] outSuffixReading,
                                  StringBuilder? diagnostics)
    {
        if (!match.NumberSuffixReplacement.IsEmpty)
        {
            int keep = numberReadingLastWord.Length - match.NumberSuffixToReplace.Length;
            outNumberReadingLastWord = [.. numberReadingLastWord[..keep], .. match.NumberSuffixReplacement];
        }
        else
        {
            outNumberReadingLastWord = numberReadingLastWord.ToArray();
        }
        outSuffixReading = Internal.RewriteSuffixReading(normalizedSuffixReading, match.CounterChange);
        if (diagnostics is not null)
        {
            if (!outNumberReadingLastWord.AsSpan().SequenceEqual(numberReadingLastWord))
            {
                diagnostics.Append("  number: ").Append(Str(numberReadingLastWord)).Append(" -> ")
                    .Append(Str(outNumberReadingLastWord)).Append('\n');
            }
            if (!outSuffixReading.AsSpan().SequenceEqual(suffixReading))
            {
                diagnostics.Append("  counter: ").Append(Str(suffixReading)).Append(" -> ")
                    .Append(Str(outSuffixReading));
            }
        }
        return !outNumberReadingLastWord.AsSpan().SequenceEqual(numberReadingLastWord) ||
               !outSuffixReading.AsSpan().SequenceEqual(suffixReading);
    }

    private static bool DefaultResult(ReadOnlySpan<byte> numberReadingLastWord, ReadOnlySpan<byte> suffixReading,
                                      ReadOnlySpan<byte> normalizedSuffixReading,
                                      out byte[] outNumberReadingLastWord, out byte[] outSuffixReading)
    {
        outNumberReadingLastWord = numberReadingLastWord.ToArray();
        outSuffixReading = normalizedSuffixReading.ToArray();
        return !normalizedSuffixReading.SequenceEqual(suffixReading);
    }

    public bool IsCounterSuffix(ReadOnlySpan<byte> suffix, ReadOnlySpan<byte> suffixReading)
    {
        int entry = LookupEntry(suffix);
        if (entry < 0) return false;
        return LookupWord(_suffixWordMap.Entries(entry)!.Value, suffixReading) is not null;
    }

    /// <summary>
    /// Gets the type of the counter suffix as a string.
    /// For exception-type counter suffixes, returns the suffix itself.
    /// For counter suffixes with a defined UniDic category, returns that category.
    /// Otherwise, returns the general category.
    ///
    /// Returns false for C++ <c>std::nullopt</c>. Throws <c>StatusException</c> if
    /// the suffix is not valid UTF-8.
    /// </summary>
    public bool TryGetCounterSuffixType(ReadOnlySpan<byte> suffix, ReadOnlySpan<byte> suffixReading,
                                        out ReadOnlySpan<byte> type)
    {
        type = default;
        if (LookupExceptionRule(suffix) >= 0)
        {
            type = suffix;
            return true;
        }
        int entry = LookupEntry(suffix);
        if (entry < 0) return false;
        Fb.SuffixWordMapWord? info = LookupWord(_suffixWordMap.Entries(entry)!.Value, suffixReading);
        if (info is not { } i) return false;
        if (i.GetUnidicCategoryBytes() is { } unidicCategory)
        {
            type = unidicCategory.AsSpan();
            return true;
        }

        Fb.GeneralCategory generalCategory = GetGeneralCounterCategory(suffix, suffixReading);
        type = GeneralCategoryName(generalCategory);
        return true;
    }

    // C++ `EnumNameGeneralCategory` as UTF-8.
    private static readonly byte[][] KGeneralCategoryNames =
        [.. Enumerable.Range(0, 13).Select(i => Encoding.UTF8.GetBytes(((Fb.GeneralCategory)i).ToString()))];

    private static ReadOnlySpan<byte> GeneralCategoryName(Fb.GeneralCategory category) =>
        (int)category < KGeneralCategoryNames.Length ? KGeneralCategoryNames[(int)category] : [];

    private static string Str(ReadOnlySpan<byte> utf8) => Encoding.UTF8.GetString(utf8);

    // ===== Flatbuffers `LookupByKey` (bytewise key order, as in C++) =====

    private int LookupExceptionRule(ReadOnlySpan<byte> key) =>
        BinarySearch(_rules, _rules.ExceptionRulesMapLength,
                     static (r, i) => r.ExceptionRulesMap(i)!.Value.GetSufBytes(), key);

    private int LookupUniDicRule(ReadOnlySpan<byte> key) =>
        BinarySearch(_rules, _rules.UnidicRulesMapLength,
                     static (r, i) => r.UnidicRulesMap(i)!.Value.GetCategoryBytes(), key);

    // Looks up `absl::AsciiStrToLower(suffix)`.
    private int LookupEntry(ReadOnlySpan<byte> suffix)
    {
        Span<byte> lower = suffix.Length <= 256 ? stackalloc byte[suffix.Length] : new byte[suffix.Length];
        for (int i = 0; i < suffix.Length; ++i)
        {
            byte c = suffix[i];
            lower[i] = c is >= (byte)'A' and <= (byte)'Z' ? (byte)(c + ('a' - 'A')) : c;
        }
        return BinarySearch(_suffixWordMap, _suffixWordMap.EntriesLength,
                            static (m, i) => m.Entries(i)!.Value.GetSurfaceBytes(), lower);
    }

    private static Fb.SuffixWordMapWord? LookupWord(Fb.SuffixWordMapEntry entry, ReadOnlySpan<byte> pron)
    {
        int i = BinarySearch(entry, entry.WordsLength, static (e, i) => e.Words(i)!.Value.GetPronBytes(), pron);
        return i >= 0 ? entry.Words(i)!.Value : null;
    }

    private int LookupGeneralCategoryRule(Fb.GeneralCategory category)
    {
        int lo = 0, hi = _rules.GeneralCategoryRulesLength;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            Fb.GeneralCategory c = _rules.GeneralCategoryRules(mid)!.Value.Category;
            if (c < category) lo = mid + 1;
            else if (c > category) hi = mid;
            else return mid;
        }
        return -1;
    }

    private static int BinarySearch<TState>(TState state, int length, Func<TState, int, ArraySegment<byte>?> keyAt,
                                            ReadOnlySpan<byte> key)
    {
        int lo = 0, hi = length;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            ArraySegment<byte>? k = keyAt(state, mid);
            int cmp = k is { } seg ? seg.AsSpan().SequenceCompareTo(key) : (key.IsEmpty ? 0 : -1);
            if (cmp < 0) lo = mid + 1;
            else if (cmp > 0) hi = mid;
            else return mid;
        }
        return -1;
    }

    public static class Internal
    {
        private static int ToVoiced(int w)
        {
            if ((w >= 0x304B && w <= 0x3061 && w % 2 == 1) ||  // "か-ち"
                (w >= 0x3064 && w <= 0x3068 && w % 2 == 0) ||  // "つ-と"
                (w >= 0x306F && w <= 0x307B && w % 3 == 0))    // "は-ほ"
            {
                w += 1;
            }
            else if (w == 0x308F)  // "わ" => "ば"
            {
                w = 0x3070;
            }
            return w;
        }

        private static int ToUnvoiced(int w)
        {
            if (w >= 0x306F && w <= 0x307B && w % 3 == 0)  // "は-ほ"
            {
                w += 2;
            }
            else if (w == 0x308F)  // "わ" => "ぱ"
            {
                w = 0x3071;
            }
            return w;
        }

        // Exposed for testing.
        public static byte[] RewriteSuffixReading(ReadOnlySpan<byte> reading, CounterSuffixChange change)
        {
            switch (change.Type)
            {
                case CounterSuffixChangeType.NONE:
                    return reading.ToArray();
                case CounterSuffixChangeType.REPLACE:
                    return change.Replacement.ToArray();
                case CounterSuffixChangeType.VOICE:
                case CounterSuffixChangeType.DEVOICE:
                default:
                {
                    if (reading.IsEmpty) return [];
                    int w = Utf8Decode.DecodeUtf8(reading, out int mblen);
                    Span<byte> wStr = stackalloc byte[4];
                    int wLen = Utf8Encode.UnsafeEncodeUtf8(
                        change.Type == CounterSuffixChangeType.VOICE ? ToVoiced(w) : ToUnvoiced(w), wStr);
                    return [.. wStr[..wLen], .. reading[mblen..]];
                }
            }
        }
    }
}
