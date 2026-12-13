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

// C# port of subako_nlp/text_matchers/text_matchers.h/.cc: the variadic
// matchers SeqT / AnyOfT / AllOfT (C++ std::tuple<Matchers...>), unrolled for
// 1 to 8 child matchers. Nest them for more children: nesting is
// semantically identical (sequence, first-match and all-match evaluation are
// associative).

using Subako.Nlp.Unicode;

namespace Subako.Nlp.TextMatchers;

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1>(TM1 m1) : ITextMatcher
    where TM1 : ITextMatcher
{
    private TM1 _m1 = m1;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        return _m1.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2>(TM1 m1, TM2 m2) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m2.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2, TM3>(TM1 m1, TM2 m2, TM3 m3) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m3.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m3.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ", " + _m3 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2, TM3, TM4>(TM1 m1, TM2 m2, TM3 m3, TM4 m4) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m4.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m4.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2, TM3, TM4, TM5>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m5.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m5.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2, TM3, TM4, TM5, TM6>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m5.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m6.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m6.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m5.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2, TM3, TM4, TM5, TM6, TM7>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
    where TM7 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;
    private TM7 _m7 = m7;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m5.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m6.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m7.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m7.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m6.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m5.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ", " + _m7 + ")";
}

/// <summary>Matches a sequence.</summary>
public struct SeqT<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7, TM8 m8) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
    where TM7 : ITextMatcher
    where TM8 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;
    private TM7 _m7 = m7;
    private TM8 _m8 = m8;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m1.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m5.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m6.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        if ((curPos = _m7.MatchInclusiveRight(text, curPos)) < 0) return curPos;
        return _m8.MatchInclusiveRight(text, curPos);
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int curPos = pos;
        if ((curPos = _m8.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m7.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m6.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m5.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m4.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m3.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        if ((curPos = _m2.MatchExclusiveLeft(text, curPos)) < 0) return curPos;
        return _m1.MatchExclusiveLeft(text, curPos);
    }

    public override string ToString() => "Seq(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ", " + _m7 + ", " + _m8 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1>(TM1 m1) : ITextMatcher
    where TM1 : ITextMatcher
{
    private TM1 _m1 = m1;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2>(TM1 m1, TM2 m2) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2, TM3>(TM1 m1, TM2 m2, TM3 m3) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ", " + _m3 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2, TM3, TM4>(TM1 m1, TM2 m2, TM3 m3, TM4 m4) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2, TM3, TM4, TM5>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2, TM3, TM4, TM5, TM6>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m6.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m6.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
    where TM7 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;
    private TM7 _m7 = m7;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m6.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m7.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m6.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m7.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ", " + _m7 + ")";
}

/// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
public struct AnyOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7, TM8 m8) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
    where TM7 : ITextMatcher
    where TM8 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;
    private TM7 _m7 = m7;
    private TM8 _m8 = m8;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m6.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m7.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        if ((matched = _m8.MatchInclusiveRight(text, pos)) >= 0) return matched;
        if (matched < longestFail) longestFail = matched;
        return longestFail;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestFail = TextMatcherInternal.NegateMatch(pos);
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m6.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m7.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        if ((matched = _m8.MatchExclusiveLeft(text, pos)) >= 0) return matched;
        if (matched > longestFail) longestFail = matched;
        return longestFail;
    }

    public override string ToString() => "AnyOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ", " + _m7 + ", " + _m8 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1>(TM1 m1) : ITextMatcher
    where TM1 : ITextMatcher
{
    private TM1 _m1 = m1;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2>(TM1 m1, TM2 m2) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2, TM3>(TM1 m1, TM2 m2, TM3 m3) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ", " + _m3 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2, TM3, TM4>(TM1 m1, TM2 m2, TM3 m3, TM4 m4) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2, TM3, TM4, TM5>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2, TM3, TM4, TM5, TM6>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m6.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m6.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
    where TM7 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;
    private TM7 _m7 = m7;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m6.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m7.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m6.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m7.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ", " + _m7 + ")";
}

/// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
public struct AllOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7, TM8 m8) : ITextMatcher
    where TM1 : ITextMatcher
    where TM2 : ITextMatcher
    where TM3 : ITextMatcher
    where TM4 : ITextMatcher
    where TM5 : ITextMatcher
    where TM6 : ITextMatcher
    where TM7 : ITextMatcher
    where TM8 : ITextMatcher
{
    private TM1 _m1 = m1;
    private TM2 _m2 = m2;
    private TM3 _m3 = m3;
    private TM4 _m4 = m4;
    private TM5 _m5 = m5;
    private TM6 _m6 = m6;
    private TM7 _m7 = m7;
    private TM8 _m8 = m8;

    public int MatchInclusiveRight(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m2.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m3.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m4.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m5.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m6.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m7.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        if ((matched = _m8.MatchInclusiveRight(text, pos)) < 0) return matched;
        if (matched > longestOk) longestOk = matched;
        return longestOk;
    }

    public int MatchExclusiveLeft(in UnicodeStringSlice text, int pos)
    {
        int longestOk = pos;
        int matched;
        if ((matched = _m1.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m2.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m3.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m4.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m5.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m6.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m7.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        if ((matched = _m8.MatchExclusiveLeft(text, pos)) < 0) return matched;
        if (matched < longestOk) longestOk = matched;
        return longestOk;
    }

    public override string ToString() => "AllOf(" + _m1 + ", " + _m2 + ", " + _m3 + ", " + _m4 + ", " + _m5 + ", " + _m6 + ", " + _m7 + ", " + _m8 + ")";
}

public static partial class TextMatcher
{
    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1> Seq<TM1>(TM1 m1)
        where TM1 : ITextMatcher
        => new(m1);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2> Seq<TM1, TM2>(TM1 m1, TM2 m2)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        => new(m1, m2);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2, TM3> Seq<TM1, TM2, TM3>(TM1 m1, TM2 m2, TM3 m3)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        => new(m1, m2, m3);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2, TM3, TM4> Seq<TM1, TM2, TM3, TM4>(TM1 m1, TM2 m2, TM3 m3, TM4 m4)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        => new(m1, m2, m3, m4);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2, TM3, TM4, TM5> Seq<TM1, TM2, TM3, TM4, TM5>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        => new(m1, m2, m3, m4, m5);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2, TM3, TM4, TM5, TM6> Seq<TM1, TM2, TM3, TM4, TM5, TM6>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2, TM3, TM4, TM5, TM6, TM7> Seq<TM1, TM2, TM3, TM4, TM5, TM6, TM7>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        where TM7 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6, m7);

    /// <summary>Matches a sequence.</summary>
    public static SeqT<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8> Seq<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7, TM8 m8)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        where TM7 : ITextMatcher
        where TM8 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6, m7, m8);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1> AnyOf<TM1>(TM1 m1)
        where TM1 : ITextMatcher
        => new(m1);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2> AnyOf<TM1, TM2>(TM1 m1, TM2 m2)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        => new(m1, m2);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2, TM3> AnyOf<TM1, TM2, TM3>(TM1 m1, TM2 m2, TM3 m3)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        => new(m1, m2, m3);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2, TM3, TM4> AnyOf<TM1, TM2, TM3, TM4>(TM1 m1, TM2 m2, TM3 m3, TM4 m4)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        => new(m1, m2, m3, m4);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2, TM3, TM4, TM5> AnyOf<TM1, TM2, TM3, TM4, TM5>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        => new(m1, m2, m3, m4, m5);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2, TM3, TM4, TM5, TM6> AnyOf<TM1, TM2, TM3, TM4, TM5, TM6>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7> AnyOf<TM1, TM2, TM3, TM4, TM5, TM6, TM7>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        where TM7 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6, m7);

    /// <summary>Succeeds if any of the given matchers succeed (the first one that does).</summary>
    public static AnyOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8> AnyOf<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7, TM8 m8)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        where TM7 : ITextMatcher
        where TM8 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6, m7, m8);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1> AllOf<TM1>(TM1 m1)
        where TM1 : ITextMatcher
        => new(m1);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2> AllOf<TM1, TM2>(TM1 m1, TM2 m2)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        => new(m1, m2);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2, TM3> AllOf<TM1, TM2, TM3>(TM1 m1, TM2 m2, TM3 m3)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        => new(m1, m2, m3);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2, TM3, TM4> AllOf<TM1, TM2, TM3, TM4>(TM1 m1, TM2 m2, TM3 m3, TM4 m4)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        => new(m1, m2, m3, m4);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2, TM3, TM4, TM5> AllOf<TM1, TM2, TM3, TM4, TM5>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        => new(m1, m2, m3, m4, m5);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2, TM3, TM4, TM5, TM6> AllOf<TM1, TM2, TM3, TM4, TM5, TM6>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7> AllOf<TM1, TM2, TM3, TM4, TM5, TM6, TM7>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        where TM7 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6, m7);

    /// <summary>Succeeds if all of the given matchers succeed. Longest-width.</summary>
    public static AllOfT<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8> AllOf<TM1, TM2, TM3, TM4, TM5, TM6, TM7, TM8>(TM1 m1, TM2 m2, TM3 m3, TM4 m4, TM5 m5, TM6 m6, TM7 m7, TM8 m8)
        where TM1 : ITextMatcher
        where TM2 : ITextMatcher
        where TM3 : ITextMatcher
        where TM4 : ITextMatcher
        where TM5 : ITextMatcher
        where TM6 : ITextMatcher
        where TM7 : ITextMatcher
        where TM8 : ITextMatcher
        => new(m1, m2, m3, m4, m5, m6, m7, m8);
}
