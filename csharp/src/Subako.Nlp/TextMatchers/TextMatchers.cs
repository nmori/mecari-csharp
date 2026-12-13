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

// C# port of subako_nlp/text_matchers/text_matchers.h/.cc.
//
// Design notes (C++ -> C#):
//
// * Every matcher is a (mutable-layout, but never mutated) struct implementing
//   ITextMatcher. Composite matchers are generic structs over their children
//   (`SeqT<TM1, TM2>`, `OptT<TM>`, ...), so the JIT specializes and inlines the
//   whole tree like the C++ templates: matching allocates nothing and makes no
//   virtual calls.
// * The two C++ evaluators (InclusiveRightEvaluator / ExclusiveLeftEvaluator,
//   visitors over the matcher types) become the two ITextMatcher methods
//   MatchInclusiveRight / MatchExclusiveLeft implemented by each matcher.
// * Positions are code point indices into a UnicodeString(Slice), exactly as in
//   C++ (not byte offsets).
// * A matcher can also be stored as `ITextMatcher` (boxed once, e.g. in a
//   `static readonly ITextMatcher` field): it can still be used everywhere
//   (including as a child of other matchers); only the call into the boxed
//   matcher is an interface call.
// * CodePointIs takes either a delegate (Func<int, bool>,
//   Func<ReadOnlySpan<byte>, bool>, Func<UnicodeStringSlice, int, bool>) or a
//   struct implementing ICodePointPredicate (or ICodePointTextPosPredicate /
//   IUtf8CodePointPredicate through the CodePointIsT / CodePointIsUtf8T
//   constructors). Matchers are copied by value: predicates that need mutable
//   state (C++ lambdas capturing pointers) must keep it in a reference type.

using System.Globalization;
using System.Text;
using Subako.Nlp.Unicode;

namespace Subako.Nlp.TextMatchers;

// A parser combinator library for matching text.
// Matchers are cheap to construct (plain structs).
//
// Matchers can be matched left-to-right or right-left using
// the `MatchFrom`, `MatchAfter`, and `MatchBefore` functions.
//
// NOTE: All matches are greedy. Backtracking is not supported!
//
// Example:
//
//    int end = MatchFrom(
//      text, pos,
//      Seq(Opt(Eq(' ')),
//          AnyOf(Eq("/"), Eq("|")),
//          Opt(Eq(' ')))).Pos;

/// <summary>
/// A text matcher. The methods return the internal representation of a match
/// index (see <see cref="TextMatcherInternal"/>): a non-negative integer is a
/// match at that position; a negative integer <c>-p - 1</c> is a failure at
/// position <c>p</c>.
/// </summary>
public interface ITextMatcher
{
    /// <summary>Matches to the right, including the position itself (C++ InclusiveRightEvaluator).</summary>
    int MatchInclusiveRight(in UnicodeStringSlice text, int pos);

    /// <summary>Matches to the left, excluding the position itself (C++ ExclusiveLeftEvaluator).</summary>
    int MatchExclusiveLeft(in UnicodeStringSlice text, int pos);
}

/// <summary>Predicate on a code point (C++ predicate(char32_t)).</summary>
public interface ICodePointPredicate
{
    bool Test(int c);
}

/// <summary>Predicate on a text position (C++ predicate(const UnicodeStringSlice&amp;, int pos)).</summary>
public interface ICodePointTextPosPredicate
{
    bool Test(in UnicodeStringSlice text, int pos);
}

/// <summary>Predicate on a UTF-8 encoded code point (C++ predicate(string_view)).</summary>
public interface IUtf8CodePointPredicate
{
    bool Test(ReadOnlySpan<byte> c);
}

/// <summary>Internal helpers (C++ namespace text_matchers::internal).</summary>
public static class TextMatcherInternal
{
    // Internal representation of match index:
    // Negative integer: No match up to `-pos - 1` (e.g -2 means no match at 1).
    // Positive integer: Match at `pos`.
    public static int NegateMatch(int pos) => -pos - 1;

    public static int Ret(bool found, int pos) => found ? pos : NegateMatch(pos);

    // absl::Utf8SafeCHexEscape.
    internal static string Utf8SafeCHexEscape(ReadOnlySpan<byte> src)
    {
        const string kHexChar = "0123456789abcdef";
        var dest = new List<byte>(src.Length);
        foreach (byte c in src)
        {
            switch (c)
            {
                case (byte)'\n': dest.Add((byte)'\\'); dest.Add((byte)'n'); break;
                case (byte)'\r': dest.Add((byte)'\\'); dest.Add((byte)'r'); break;
                case (byte)'\t': dest.Add((byte)'\\'); dest.Add((byte)'t'); break;
                case (byte)'"': dest.Add((byte)'\\'); dest.Add((byte)'"'); break;
                case (byte)'\'': dest.Add((byte)'\\'); dest.Add((byte)'\''); break;
                case (byte)'\\': dest.Add((byte)'\\'); dest.Add((byte)'\\'); break;
                default:
                    if (c < 0x80 && !(c >= 0x20 && c < 0x7f))
                    {
                        dest.Add((byte)'\\');
                        dest.Add((byte)'x');
                        dest.Add((byte)kHexChar[c / 16]);
                        dest.Add((byte)kHexChar[c % 16]);
                    }
                    else
                    {
                        dest.Add(c);
                    }
                    break;
            }
        }
        return Encoding.UTF8.GetString(dest.ToArray());
    }
}

/// <summary>Match beginning or end of sentence.</summary>
public struct IsAnchor : ITextMatcher
{
    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos) =>
        TextMatcherInternal.Ret(pos == text.Size, pos);

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos) => TextMatcherInternal.Ret(pos == 0, pos);

    public override string ToString() => "IsAnchor()";
}

/// <summary>Match a string exactly.</summary>
public struct EqString(ReadOnlyMemory<byte> value) : ITextMatcher
{
    private ReadOnlyMemory<byte> _value = value;

    public ReadOnlyMemory<byte> Value => _value;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int len = text.Size;
        ReadOnlySpan<byte> suffix = text.Utf8Slice(pos, len).Span;
        ReadOnlySpan<byte> value = _value.Span;
        if (suffix.Length < value.Length) return TextMatcherInternal.NegateMatch(len);
        return TextMatcherInternal.Ret(
            suffix.StartsWith(value),
            text.Utf8ToCodePointIndex(text.CodePointToUtf8Index(pos) + value.Length));
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        ReadOnlySpan<byte> prefix = text.Utf8Slice(0, pos).Span;
        ReadOnlySpan<byte> value = _value.Span;
        if (prefix.Length < value.Length) return TextMatcherInternal.NegateMatch(0);
        return TextMatcherInternal.Ret(prefix.EndsWith(value),
                                       text.Utf8ToCodePointIndex(prefix.Length - value.Length));
    }

    public override string ToString() => "Eq(\"" + TextMatcherInternal.Utf8SafeCHexEscape(_value.Span) + "\")";
}

/// <summary>Match a single code point.</summary>
public struct EqCodePoint(int value) : ITextMatcher
{
    private int _value = value;

    public int Value => _value;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int len = text.Size;
        if (pos == len) return TextMatcherInternal.NegateMatch(len);
        return TextMatcherInternal.Ret(text.CodePoint(pos) == _value, pos + 1);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        if (pos == 0) return TextMatcherInternal.NegateMatch(0);
        return TextMatcherInternal.Ret(text.CodePoint(pos - 1) == _value, pos - 1);
    }

    public override string ToString() =>
        "Eq(U'\\x" + ((uint)_value).ToString("x", CultureInfo.InvariantCulture) + "')";
}

/// <summary>
/// Match a single code point based on the given predicate(UnicodeStringSlice
/// text, int pos) value.
/// </summary>
public struct CodePointIsT<TPred>(TPred fn) : ITextMatcher
    where TPred : ICodePointTextPosPredicate
{
    private TPred _fn = fn;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        if (pos == text.Size) return TextMatcherInternal.NegateMatch(pos);
        return TextMatcherInternal.Ret(_fn.Test(text, pos), pos + 1);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        if (pos == 0) return TextMatcherInternal.NegateMatch(0);
        return TextMatcherInternal.Ret(_fn.Test(text, pos - 1), pos - 1);
    }

    public override string ToString() => "CodePointIs(" + typeof(TPred).Name + ")";
}

/// <summary>Match a single code point based on the given predicate(code point) value.</summary>
public struct CodePointIsChar32T<TPred>(TPred fn) : ITextMatcher
    where TPred : ICodePointPredicate
{
    private TPred _fn = fn;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        if (pos == text.Size) return TextMatcherInternal.NegateMatch(pos);
        return TextMatcherInternal.Ret(_fn.Test(text.CodePoint(pos)), pos + 1);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        if (pos == 0) return TextMatcherInternal.NegateMatch(0);
        return TextMatcherInternal.Ret(_fn.Test(text.CodePoint(pos - 1)), pos - 1);
    }

    public override string ToString() => "CodePointIs(" + typeof(TPred).Name + ")";
}

/// <summary>Match a single code point based on the given predicate(UTF-8 bytes) value.</summary>
public struct CodePointIsUtf8T<TPred>(TPred fn) : ITextMatcher
    where TPred : IUtf8CodePointPredicate
{
    private TPred _fn = fn;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        if (pos == text.Size) return TextMatcherInternal.NegateMatch(pos);
        return TextMatcherInternal.Ret(_fn.Test(text.Utf8CodePoint(pos).Span), pos + 1);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        if (pos == 0) return TextMatcherInternal.NegateMatch(0);
        return TextMatcherInternal.Ret(_fn.Test(text.Utf8CodePoint(pos - 1).Span), pos - 1);
    }

    public override string ToString() => "CodePointIs(" + typeof(TPred).Name + ")";
}

/// <summary>ICodePointPredicate wrapping a delegate.</summary>
public readonly struct FuncCodePointPredicate(Func<int, bool> fn) : ICodePointPredicate
{
    public bool Test(int c) => fn(c);
}

/// <summary>ICodePointTextPosPredicate wrapping a delegate.</summary>
public readonly struct FuncCodePointTextPosPredicate(Func<UnicodeStringSlice, int, bool> fn)
    : ICodePointTextPosPredicate
{
    public bool Test(in UnicodeStringSlice text, int pos) => fn(text, pos);
}

/// <summary>IUtf8CodePointPredicate wrapping a delegate.</summary>
public readonly struct FuncUtf8CodePointPredicate(Func<ReadOnlySpan<byte>, bool> fn) : IUtf8CodePointPredicate
{
    public bool Test(ReadOnlySpan<byte> c) => fn(c);
}

/// <summary>Match without advancing the position, aka lookahead.</summary>
public struct PeekT<TM>(TM matcher) : ITextMatcher
    where TM : ITextMatcher
{
    private TM _matcher = matcher;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos) =>
        _matcher.MatchInclusiveRight(text, pos) >= 0 ? pos : TextMatcherInternal.NegateMatch(pos);

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos) =>
        _matcher.MatchExclusiveLeft(text, pos) >= 0 ? pos : TextMatcherInternal.NegateMatch(pos);

    public override string ToString() => "Peek(" + _matcher + ")";
}

/// <summary>
/// Negate match.
/// NOTE: Not('a') matches an empty string (unlike [^a] in regular expressions).
/// </summary>
public struct NotT<TM>(TM matcher) : ITextMatcher
    where TM : ITextMatcher
{
    private TM _matcher = matcher;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos) =>
        TextMatcherInternal.NegateMatch(_matcher.MatchInclusiveRight(text, pos));

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos) =>
        TextMatcherInternal.NegateMatch(_matcher.MatchExclusiveLeft(text, pos));

    public override string ToString() => "Not(" + _matcher + ")";
}

/// <summary>Optional match.</summary>
public struct OptT<TM>(TM matcher) : ITextMatcher
    where TM : ITextMatcher
{
    private TM _matcher = matcher;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int match = _matcher.MatchInclusiveRight(text, pos);
        return match >= 0 ? match : pos;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int match = _matcher.MatchExclusiveLeft(text, pos);
        return match >= 0 ? match : pos;
    }

    public override string ToString() => "Opt(" + _matcher + ")";
}

/// <summary>Star match: Zero or more.</summary>
public struct StarT<TM>(TM matcher) : ITextMatcher
    where TM : ITextMatcher
{
    private TM _matcher = matcher;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int prevMatch = pos;
        int match;
        while ((match = _matcher.MatchInclusiveRight(text, prevMatch)) >= 0)
        {
            prevMatch = match;
        }
        return prevMatch;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int prevMatch = pos;
        int match;
        while ((match = _matcher.MatchExclusiveLeft(text, prevMatch)) >= 0)
        {
            prevMatch = match;
        }
        return prevMatch;
    }

    public override string ToString() => "Star(" + _matcher + ")";
}

/// <summary>Plus match: One or more.</summary>
public struct PlusT<TM>(TM matcher) : ITextMatcher
    where TM : ITextMatcher
{
    private TM _matcher = matcher;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int prevMatch = pos;
        int match;
        while ((match = _matcher.MatchInclusiveRight(text, prevMatch)) >= 0)
        {
            prevMatch = match;
        }
        return prevMatch == pos ? match : prevMatch;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int prevMatch = pos;
        int match;
        while ((match = _matcher.MatchExclusiveLeft(text, prevMatch)) >= 0)
        {
            prevMatch = match;
        }
        return prevMatch == pos ? match : prevMatch;
    }

    public override string ToString() => "Plus(" + _matcher + ")";
}

/// <summary>
/// Repeat between <c>Min</c> and <c>Max</c> times (inclusive). <c>Max ==
/// NoMax</c> means no upper bound. (C++ uses std::size_t counts.)
/// </summary>
public struct RepeatT<TM>(int min, int max, TM matcher) : ITextMatcher
    where TM : ITextMatcher
{
    public const int NoMax = int.MaxValue;

    private TM _matcher = matcher;

    public int Min { get; } = min;

    public int Max { get; } = max;

    public bool HasMax => Max != NoMax;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int prevMatch = pos;
        int match;

        int numMatches = 0;
        while ((match = _matcher.MatchInclusiveRight(text, prevMatch)) >= 0)
        {
            prevMatch = match;
            ++numMatches;
            if (HasMax && numMatches == Max) break;
        }
        return numMatches >= Min ? prevMatch : match;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int prevMatch = pos;
        int match;

        int numMatches = 0;
        while ((match = _matcher.MatchExclusiveLeft(text, prevMatch)) >= 0)
        {
            prevMatch = match;
            ++numMatches;
            if (HasMax && numMatches == Max) break;
        }
        return numMatches >= Min ? prevMatch : match;
    }

    // Verbatim port of the C++ operator<< (no separators).
    public override string ToString()
    {
        if (HasMax)
        {
            if (Min == Max)
            {
                return "RepeatN(" + Max.ToString(CultureInfo.InvariantCulture) + _matcher + ")";
            }
            else
            {
                return "Repeat(" + Min.ToString(CultureInfo.InvariantCulture) +
                       Max.ToString(CultureInfo.InvariantCulture) + _matcher + ")";
            }
        }
        else
        {
            return "AtLeast(" + Min.ToString(CultureInfo.InvariantCulture) + _matcher + ")";
        }
    }
}

/// <summary>The result of a match.</summary>
public struct MatchResult
{
    /// <summary>A failed match result (C++ default: <c>pos = -1</c>).</summary>
    public MatchResult()
    {
        Pos = -1;
    }

    public MatchResult(int pos)
    {
        Pos = pos;
    }

    /// <summary>Non-negative only if the match was successful.</summary>
    public int Pos { get; set; }

    public readonly bool Ok => Pos >= 0;

    /// <summary>Returns the first position that wasn't checked when matching.</summary>
    public readonly int NextPos => Pos >= 0 ? Pos : TextMatcherInternal.NegateMatch(Pos);

    public readonly MatchResult Negate() => new(TextMatcherInternal.NegateMatch(Pos));

    public override readonly string ToString() => $"MatchResult{{pos={Pos}}}";
}

/// <summary>Factories and entry points (free functions of C++ text_matchers).</summary>
public static partial class TextMatcher
{
    /// <summary>Exact match (string, UTF-8).</summary>
    public static EqString Eq(ReadOnlyMemory<byte> value) => new(value);

    /// <summary>Exact match (string, UTF-8).</summary>
    public static EqString Eq(byte[] value) => new(value);

    /// <summary>Exact match (string, UTF-8). Copies <paramref name="value"/>.</summary>
    public static EqString Eq(ReadOnlySpan<byte> value) => new(value.ToArray());

    /// <summary>Exact match (string, encoded as UTF-8).</summary>
    public static EqString Eq(string value) => new(Encoding.UTF8.GetBytes(value));

    /// <summary>Exact match (code point). A C# <c>char</c> converts implicitly.</summary>
    public static EqCodePoint Eq(int value) => new(value);

    /// <summary>Match a single code point based on the given predicate(code point) value.</summary>
    public static CodePointIsChar32T<FuncCodePointPredicate> CodePointIs(Func<int, bool> fn) => new(new(fn));

    /// <summary>Match a single code point based on the given predicate(code point) value.</summary>
    public static CodePointIsChar32T<TPred> CodePointIs<TPred>(TPred fn)
        where TPred : ICodePointPredicate => new(fn);

    /// <summary>Match a single code point based on the given predicate(text, pos) value.</summary>
    public static CodePointIsT<FuncCodePointTextPosPredicate> CodePointIs(Func<UnicodeStringSlice, int, bool> fn) =>
        new(new(fn));

    /// <summary>Match a single code point based on the given predicate(UTF-8 code point) value.</summary>
    public static CodePointIsUtf8T<FuncUtf8CodePointPredicate> CodePointIs(Func<ReadOnlySpan<byte>, bool> fn) =>
        new(new(fn));

    /// <summary>Match without advancing the position, aka lookahead.</summary>
    public static PeekT<TM> Peek<TM>(TM matcher) where TM : ITextMatcher => new(matcher);

    /// <summary>
    /// Negate match.
    /// NOTE: Not('a') matches an empty string (unlike [^a] in regular expressions).
    /// </summary>
    public static NotT<TM> Not<TM>(TM matcher) where TM : ITextMatcher => new(matcher);

    /// <summary>Optional match.</summary>
    public static OptT<TM> Opt<TM>(TM matcher) where TM : ITextMatcher => new(matcher);

    /// <summary>Star match: Zero or more.</summary>
    public static StarT<TM> Star<TM>(TM matcher) where TM : ITextMatcher => new(matcher);

    /// <summary>Plus match: One or more.</summary>
    public static PlusT<TM> Plus<TM>(TM matcher) where TM : ITextMatcher => new(matcher);

    /// <summary>Repeat between <paramref name="min"/> and <paramref name="max"/> times (inclusive).</summary>
    public static RepeatT<TM> Repeat<TM>(int min, int max, TM matcher) where TM : ITextMatcher =>
        new(min, max, matcher);

    /// <summary>Repeat exactly <paramref name="n"/> times.</summary>
    public static RepeatT<TM> RepeatN<TM>(int n, TM matcher) where TM : ITextMatcher => new(n, n, matcher);

    /// <summary>Repeat at least <paramref name="n"/> times.</summary>
    public static RepeatT<TM> AtLeast<TM>(int n, TM matcher) where TM : ITextMatcher =>
        new(n, RepeatT<TM>.NoMax, matcher);

    // Matches context to the left of `pos` (excluding `pos` itself).
    // `pos` is a Unicode code point index.
    //
    // MatchResult `pos` is the start index of the match.
    public static MatchResult MatchBefore<TM>(in UnicodeStringSlice text, int pos, TM m)
        where TM : ITextMatcher => new(m.MatchExclusiveLeft(text, pos));

    public static MatchResult MatchBefore<TM>(UnicodeString text, int pos, TM m)
        where TM : ITextMatcher => MatchBefore(new UnicodeStringSlice(text), pos, m);

    public static bool EndMatches<TM>(in UnicodeStringSlice text, TM m)
        where TM : ITextMatcher => MatchBefore(text, text.Size, m).Ok;

    public static bool EndMatches<TM>(UnicodeString text, TM m)
        where TM : ITextMatcher => EndMatches(new UnicodeStringSlice(text), m);

    // Matches the sentence from the given position, inclusive.
    //
    // MatchResult `pos` is the exclusive end index of the match.
    public static MatchResult MatchFrom<TM>(in UnicodeStringSlice text, int pos, TM m)
        where TM : ITextMatcher => new(m.MatchInclusiveRight(text, pos));

    public static MatchResult MatchFrom<TM>(UnicodeString text, int pos, TM m)
        where TM : ITextMatcher => MatchFrom(new UnicodeStringSlice(text), pos, m);

    public static bool Matches<TM>(in UnicodeStringSlice text, int pos, TM m)
        where TM : ITextMatcher => MatchFrom(text, pos, m).Ok;

    public static bool Matches<TM>(UnicodeString text, int pos, TM m)
        where TM : ITextMatcher => Matches(new UnicodeStringSlice(text), pos, m);

    public static bool Matches<TM>(in UnicodeStringSlice text, TM m)
        where TM : ITextMatcher => MatchFrom(text, 0, m).Ok;

    public static bool Matches<TM>(UnicodeString text, TM m)
        where TM : ITextMatcher => Matches(new UnicodeStringSlice(text), m);

    // Matches context to the right of `pos` (excluding `pos` itself).
    // `pos` is a Unicode code point index.
    //
    // MatchResult `pos` is the inclusive end index of the match.
    public static MatchResult MatchAfter<TM>(in UnicodeStringSlice text, int pos, TM m)
        where TM : ITextMatcher
    {
        var result = MatchFrom(text, pos + 1, m);
        result.Pos -= 1;
        return result;
    }

    public static MatchResult MatchAfter<TM>(UnicodeString text, int pos, TM m)
        where TM : ITextMatcher => MatchAfter(new UnicodeStringSlice(text), pos, m);
}
