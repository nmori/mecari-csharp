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

// Tests of the RE2 facade. Expectations follow RE2's documented behavior
// (re2/re2.h, re2/testing/re2_test.cc and parse_test.cc).

using System.Text;
using Mecari.Deps.Re2;

namespace Mecari.Deps.Tests.Re2;

public class Re2SyntaxTest
{
    private static bool Full(string pattern, string text) => Re2Regex.FullMatch(text, new Re2Regex(pattern));

    private static bool Partial(string pattern, string text) => Re2Regex.PartialMatch(text, new Re2Regex(pattern));

    [Fact]
    public void PerlClassesAreAscii()
    {
        Assert.True(Full(@"\d+", "0123456789"));
        Assert.False(Full(@"\d", "５"));  // Fullwidth digit is not \d in RE2.
        Assert.False(Full(@"\d", "٣"));
        Assert.True(Full(@"\w+", "abc_XYZ09"));
        Assert.False(Full(@"\w", "é"));
        Assert.True(Full(@"\s+", " \t\n\f\r"));
        Assert.False(Full(@"\s", "\v"));
        Assert.False(Full(@"\s", "　"));
        Assert.True(Full(@"\D\S\W", "a.!"));
        Assert.True(Full(@"[\d]", "5"));
        Assert.True(Full(@"[^\d]", "あ"));
    }

    [Fact]
    public void PosixClasses()
    {
        Assert.True(Full("[[:alpha:]]+", "abcXYZ"));
        Assert.False(Full("[[:alpha:]]", "é"));
        Assert.True(Full("[[:^alpha:]]", "1"));
        Assert.True(Full("[[:space:]]", "\v"));
        Assert.True(Full("[[:punct:]]+", "!/:@[`{~"));
        Assert.True(Full("[[:xdigit:]]+", "09afAF"));
        Assert.True(Full("[[:word:]]+", "a_1"));
        var re = new Re2Regex("[[:foo:]]");
        Assert.False(re.Ok);
        Assert.Equal(Re2ErrorCode.ErrorBadCharRange, re.ErrorCode);
        Assert.Equal("invalid character class range: [:foo:]", re.Error);
    }

    [Fact]
    public void UnicodeClasses()
    {
        Assert.True(Full(@"^[\p{Hiragana}ー]+$", "ひらがなー"));
        Assert.False(Full(@"^[\p{Hiragana}ー]+$", "カタカナ"));
        Assert.True(Full(@"[\p{Hiragana}\p{Katakana}\p{Han}ー々]+", "漢字かなカナ々"));
        Assert.True(Partial(@"\p{Ll}\p{Lu}", "iPhone"));
        Assert.False(Partial(@"\p{Ll}\p{Lu}", "Iphone"));
        Assert.True(Full(@"\pL+", "abcあ"));
        Assert.True(Full(@"\PL+", "123!"));
        Assert.True(Full(@"\p{^L}+", "123"));
        Assert.True(Full(@"\P{^L}+", "abc"));
        Assert.True(Full(@"\p{Greek}+", "αβγ"));
        Assert.True(Full(@"\p{Any}+", "a\nあ😀"));
        Assert.True(Full(@"\pN+", "1٣５"));
        Assert.True(Full(@"\p{Lu}", "\U0001D400"));  // MATHEMATICAL BOLD CAPITAL A
        var re = new Re2Regex(@"\p{Hira}");  // RE2 accepts only the long script names.
        Assert.False(re.Ok);
        Assert.Equal(@"invalid character class range: \p{Hira}", re.Error);
        Assert.False(new Re2Regex(@"\p{Foo").Ok);
    }

    [Fact]
    public void DotAndNewline()
    {
        Assert.False(Full(".", "\n"));
        Assert.True(Full("(?s).", "\n"));
        Assert.True(Full("[^a]", "\n"));
        Assert.True(Full(".", "😀"));  // One code point, not two UTF-16 units.
        Assert.False(Full("..", "😀"));
        Assert.True(Re2Regex.FullMatch("\n", new Re2Regex(".", Re2Options.Default with { DotNl = true })));
    }

    [Fact]
    public void Anchors()
    {
        Assert.True(Partial("^abc$", "abc"));
        Assert.False(Partial("^abc$", "abc\n"));  // $ is \z without (?m).
        Assert.True(Partial("(?m)^b$", "a\nb\nc"));
        Assert.False(Partial("^b", "a\nb"));
        Assert.True(Partial(@"\Aa", "ab"));
        Assert.True(Partial(@"b\z", "ab"));
        Assert.True(Partial(@"\bfoo\b", "a foo b"));
        Assert.False(Partial(@"\bfoo\b", "afoo"));
        Assert.True(Partial(@"\Boo", "foo"));
        Assert.False(Partial(@"é\b", "é"));  // \b is ASCII: é is not a word character.
        Assert.False(Partial(@"\bé", " é"));
    }

    [Fact]
    public void CaseFolding()
    {
        Assert.True(Full("(?i)abc", "ABC"));
        Assert.True(Full("(?i)k", "K"));  // KELVIN SIGN
        Assert.True(Full("(?i)σ", "ς"));
        Assert.True(Full("(?i)[a-c]+", "AbC"));
        Assert.False(Full("(?i)[^k]", "K"));
        Assert.False(Full("(?i)[^k]", "K"));
        Assert.True(Full("(?i)\U00010400", "\U00010428"));  // Deseret
        Assert.True(Full("a(?i)b", "aB"));
        Assert.False(Full("a(?i)b", "AB"));
        Assert.True(Full("(?i:a)b", "Ab"));
        Assert.False(Full("(?i:a)b", "AB"));
        Assert.True(Full("(?i)a(?-i)b", "Ab"));
        Assert.False(Full("(?i)a(?-i)b", "AB"));
        Assert.True(Full("(?i)[ap]\\.?[m]\\.?", "P.M."));
        Assert.True(Re2Regex.FullMatch("ABC", new Re2Regex("abc", Re2Options.Default with { CaseSensitive = false })));
    }

    [Fact]
    public void Repetition()
    {
        Assert.True(Full("a{2}", "aa"));
        Assert.True(Full("a{2,}", "aaaa"));
        Assert.True(Full("a{2,3}", "aaa"));
        Assert.False(Full("a{2,3}", "aaaa"));
        Assert.True(Full("a{,2}", "a{,2}"));  // Not a repetition: literal.
        Assert.True(Full("{", "{"));
        Assert.True(Full("x{", "x{"));
        Assert.True(Full("😀+", "😀😀"));  // The repeat applies to the whole code point.
        Assert.True(Full("a{1000}", new string('a', 1000)));
        var re = new Re2Regex("a{1001}");
        Assert.Equal(Re2ErrorCode.ErrorRepeatSize, re.ErrorCode);
        Assert.Equal("invalid repetition size: {1001}", re.Error);
        Assert.Equal(Re2ErrorCode.ErrorRepeatSize, new Re2Regex("a{2,1}").ErrorCode);
        Assert.Equal(Re2ErrorCode.ErrorRepeatSize, new Re2Regex("(a{100}){100}").ErrorCode);
        Assert.True(new Re2Regex("(a{10}){100}").Ok);
    }

    [Fact]
    public void Greediness()
    {
        var group = new Re2Arg<string>();
        Assert.True(Re2Regex.PartialMatch("aaa", new Re2Regex("(a+?)"), group));
        Assert.Equal("a", group.Value);
        Assert.True(Re2Regex.PartialMatch("aaa", new Re2Regex("(?U)(a+)"), group));
        Assert.Equal("a", group.Value);
        Assert.True(Re2Regex.PartialMatch("aaa", new Re2Regex("(?U)(a+?)"), group));
        Assert.Equal("aaa", group.Value);
        // Leftmost-first alternation.
        Assert.True(Re2Regex.PartialMatch("abc", new Re2Regex("(a|ab)"), group));
        Assert.Equal("a", group.Value);
    }

    [Fact]
    public void Escapes()
    {
        Assert.True(Full(@"\x41\x{3042}\x{1F600}", "Aあ😀"));
        Assert.True(Full(@"\101\0", "A\0"));
        Assert.True(Full(@"\Q.*+\E", ".*+"));
        Assert.True(Full(@"\Qab\E+", "abbb"));
        Assert.True(Full(@"\.\*\_\-\{", ".*_-{"));
        Assert.True(Full(@"\a\f\t\n\r\v", "\a\f\t\n\r\v"));
        Assert.True(Full(@"[\]a]+", "]a"));
        Assert.True(Full(@"[]a]+", "]a"));
        Assert.True(Full(@"[a-]+", "a-"));
        AssertError(@"\q", Re2ErrorCode.ErrorBadEscape, @"invalid escape sequence: \q");
        AssertError(@"\1", Re2ErrorCode.ErrorBadEscape, @"invalid escape sequence: \1");
        AssertError(@"\8", Re2ErrorCode.ErrorBadEscape, @"invalid escape sequence: \8");
        AssertError(@"\x{110000}", Re2ErrorCode.ErrorBadEscape, @"invalid escape sequence: \x{110000");
        AssertError(@"\xg0", Re2ErrorCode.ErrorBadEscape, @"invalid escape sequence: \xg0");
        AssertError(@"ab\", Re2ErrorCode.ErrorTrailingBackslash, @"trailing \");
        AssertError(@"\C", Re2ErrorCode.ErrorBadEscape, @"invalid escape sequence: \C");
    }

    [Fact]
    public void Errors()
    {
        AssertError("(abc", Re2ErrorCode.ErrorMissingParen, "missing ): (abc");
        AssertError("abc)", Re2ErrorCode.ErrorUnexpectedParen, "unexpected ): abc)");
        AssertError("[abc", Re2ErrorCode.ErrorMissingBracket, "missing ]: [abc");
        AssertError("x[a-", Re2ErrorCode.ErrorMissingBracket, "missing ]: [a-");
        AssertError("[z-a]", Re2ErrorCode.ErrorBadCharRange, "invalid character class range: z-a");
        AssertError("*", Re2ErrorCode.ErrorRepeatArgument, "no argument for repetition operator: *");
        AssertError("a|*", Re2ErrorCode.ErrorRepeatArgument, "no argument for repetition operator: *");
        AssertError("a**", Re2ErrorCode.ErrorRepeatOp, "bad repetition operator: **");
        AssertError("a*?+", Re2ErrorCode.ErrorRepeatOp, "bad repetition operator: *?+");
        AssertError("(?=a)", Re2ErrorCode.ErrorBadPerlOp, "invalid perl operator: (?=");
        AssertError("(?<!a)", Re2ErrorCode.ErrorBadPerlOp, "invalid perl operator: (?<!");
        AssertError("(?x)", Re2ErrorCode.ErrorBadPerlOp, "invalid perl operator: (?x");
        AssertError("(?i-)", Re2ErrorCode.ErrorBadPerlOp, "invalid perl operator: (?i-)");
        AssertError("(?P<n>a)(?P<n>b)", Re2ErrorCode.ErrorBadNamedCapture, "invalid named capture group: (?P<n>");
        AssertError("(?P<a-b>x)", Re2ErrorCode.ErrorBadNamedCapture, "invalid named capture group: (?P<a-b>");
        AssertError("(?P=n)", Re2ErrorCode.ErrorBadPerlOp, "invalid perl operator: (?P");
        var bad = new Re2Regex(new byte[] { (byte)'a', 0xFF });
        Assert.Equal(Re2ErrorCode.ErrorBadUTF8, bad.ErrorCode);
        Assert.Equal("invalid UTF-8", bad.Error);
        Assert.Equal(-1, bad.NumberOfCapturingGroups);
        Assert.False(Re2Regex.PartialMatch("a", bad));
    }

    private static void AssertError(string pattern, Re2ErrorCode code, string error)
    {
        var re = new Re2Regex(pattern);
        Assert.False(re.Ok);
        Assert.Equal(code, re.ErrorCode);
        Assert.Equal(error, re.Error);
    }

    [Fact]
    public void Groups()
    {
        var re = new Re2Regex("(?P<first>a)(b)(?<third>c)(?:d)");
        Assert.True(re.Ok);
        Assert.Equal(3, re.NumberOfCapturingGroups);
        Assert.Equal(1, re.NamedCapturingGroups["first"]);
        Assert.Equal(3, re.NamedCapturingGroups["third"]);
        Assert.Equal("third", re.CapturingGroupNames[3]);
        Assert.Equal(2, re.NamedCapturingGroups.Count);
        var never = new Re2Regex("(a)(b)", Re2Options.Default with { NeverCapture = true });
        Assert.Equal(0, never.NumberOfCapturingGroups);
        Assert.True(Re2Regex.FullMatch("ab", never));
    }

    [Fact]
    public void LiteralOption()
    {
        var re = new Re2Regex("a.b*", Re2Options.LiteralPattern);
        Assert.True(Re2Regex.FullMatch("a.b*", re));
        Assert.False(Re2Regex.FullMatch("axb", re));
        Assert.True(Re2Regex.FullMatch("A.B*", new Re2Regex("a.b*", Re2Options.LiteralPattern with { CaseSensitive = false })));
    }

    [Fact]
    public void LongestMatchUnsupported()
    {
        Assert.False(new Re2Regex("a+", Re2Options.Default with { LongestMatch = true }).Ok);
    }
}

public class Re2MatchTest
{
    private static readonly byte[] s_hello = Encoding.UTF8.GetBytes("こんにちは world");

    [Fact]
    public void ByteOffsets()
    {
        var re = new Re2Regex("(に)(ち)");
        var groups = new Re2Group[3];
        Assert.True(re.Match(s_hello, 0, s_hello.Length, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(6, 6), groups[0]);
        Assert.Equal(new Re2Group(6, 3), groups[1]);
        Assert.Equal(new Re2Group(9, 3), groups[2]);
        Assert.Equal("に"u8.ToArray(), groups[1].Slice(s_hello).ToArray());
    }

    [Fact]
    public void ExtraSubmatchesAreUnmatched()
    {
        var re = new Re2Regex("(a)|(b)");
        var groups = new Re2Group[5];
        Assert.True(re.Match("b"u8, 0, 1, Re2Anchor.Unanchored, groups));
        Assert.False(groups[1].Matched);
        Assert.Equal(new Re2Group(0, 1), groups[2]);
        Assert.False(groups[3].Matched);
        Assert.False(groups[4].Matched);
    }

    [Fact]
    public void StartPosKeepsContext()
    {
        var caret = new Re2Regex("^b");
        Assert.False(caret.Match("ab"u8, 1, 2, Re2Anchor.Unanchored, default));
        var boundary = new Re2Regex(@"\bb");
        Assert.False(boundary.Match("ab"u8, 1, 2, Re2Anchor.Unanchored, default));
        Assert.True(boundary.Match("a b"u8, 1, 3, Re2Anchor.Unanchored, default));
        var groups = new Re2Group[1];
        Assert.True(new Re2Regex("b").Match("abab"u8, 2, 4, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(3, 1), groups[0]);
    }

    [Fact]
    public void Anchoring()
    {
        var re = new Re2Regex("b+");
        Assert.True(re.Match("abb"u8, 0, 3, Re2Anchor.Unanchored, default));
        Assert.False(re.Match("abb"u8, 0, 3, Re2Anchor.AnchorStart, default));
        Assert.True(re.Match("abb"u8, 1, 3, Re2Anchor.AnchorStart, default));
        Assert.True(re.Match("abb"u8, 1, 3, Re2Anchor.AnchorBoth, default));
        Assert.False(re.Match("abba"u8, 1, 4, Re2Anchor.AnchorBoth, default));
        // AnchorBoth backtracks into alternatives to reach the end.
        var groups = new Re2Group[2];
        Assert.True(new Re2Regex("(a|ab)").Match("ab"u8, 0, 2, Re2Anchor.AnchorBoth, groups));
        Assert.Equal(new Re2Group(0, 2), groups[1]);
    }

    [Fact]
    public void EndPos()
    {
        var groups = new Re2Group[1];
        Assert.True(new Re2Regex("a+").Match("aaaa"u8, 0, 2, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(0, 2), groups[0]);
        Assert.False(new Re2Regex("a").Match("aaaa"u8, 3, 2, Re2Anchor.Unanchored, groups));
        Assert.False(new Re2Regex("a").Match("aaaa"u8, 0, 5, Re2Anchor.Unanchored, groups));
    }

    [Fact]
    public void InvalidUtf8IsNeverMatched()
    {
        byte[] text = [(byte)'a', 0xE3, 0x81, (byte)'b', 0xFF, 0xE3, 0x81, 0x82];
        var groups = new Re2Group[1];
        Assert.True(new Re2Regex("b").Match(text, 0, text.Length, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(3, 1), groups[0]);
        Assert.False(new Re2Regex("a.b").Match(text, 0, text.Length, Re2Anchor.Unanchored, groups));
        Assert.False(new Re2Regex("a[^x]+b").Match(text, 0, text.Length, Re2Anchor.Unanchored, groups));
        Assert.True(new Re2Regex("あ").Match(text, 0, text.Length, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(5, 3), groups[0]);
        Assert.True(new Re2Regex(@"b\P{L}*").Match(text, 0, text.Length, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(3, 1), groups[0]);
    }

    [Fact]
    public void StartPosInsideCodePoint()
    {
        // Starting in the middle of "あ": the continuation bytes are ill-formed.
        byte[] text = "あb"u8.ToArray();
        var groups = new Re2Group[1];
        Assert.True(new Re2Regex("b").Match(text, 1, text.Length, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(3, 1), groups[0]);
        Assert.False(new Re2Regex(".b").Match(text, 1, text.Length, Re2Anchor.Unanchored, groups));
    }

    [Fact]
    public void EmptyMatchNotInsideSurrogatePair()
    {
        var groups = new Re2Group[1];
        byte[] text = "a😀"u8.ToArray();
        Assert.True(new Re2Regex(@"\B").Match(text, 0, text.Length, Re2Anchor.Unanchored, groups));
        Assert.Equal(new Re2Group(5, 0), groups[0]);
    }
}

public class Re2ApiTest
{
    [Fact]
    public void FullAndPartialMatchWithArgs()
    {
        var accent = new Re2Arg<int>();
        Assert.True(Re2Regex.PartialMatch("あい_12", new Re2Regex(@"^[^\|]+_(\d+)$"), accent));
        Assert.Equal(12, accent.Value);

        var pre = new Re2Arg<string>();
        var surface = new Re2Arg<string>();
        var pron = new Re2Arg<string>();
        var tail = new Re2Arg<string>();
        Assert.True(Re2Regex.PartialMatch("前{漢字:かんじ}後", new Re2Regex("^([^{]*){([^:}]+):([^}]*)}(.*)$"), pre,
                                          surface, pron, tail));
        Assert.Equal("前", pre.Value);
        Assert.Equal("漢字", surface.Value);
        Assert.Equal("かんじ", pron.Value);
        Assert.Equal("後", tail.Value);

        // More args than groups fails.
        Assert.False(Re2Regex.FullMatch("1", new Re2Regex(@"\d"), new Re2Arg<int>()));
        // Null args skip groups.
        var second = new Re2Arg<string>();
        Assert.True(Re2Regex.FullMatch("ab", new Re2Regex("(a)(b)"), null, second));
        Assert.Equal("b", second.Value);
    }

    [Fact]
    public void NumericArgs()
    {
        var re = new Re2Regex(@"(.*)");
        Assert.True(Parse<int>(re, "-123", out int i) && i == -123);
        Assert.False(Parse<int>(re, " 1", out _));
        Assert.False(Parse<int>(re, "1 ", out _));
        Assert.False(Parse<int>(re, "", out _));
        Assert.False(Parse<int>(re, "2147483648", out _));
        Assert.True(Parse<int>(re, "+7", out i) && i == 7);
        Assert.True(Parse<long>(re, "-9223372036854775808", out long l) && l == long.MinValue);
        Assert.False(Parse<uint>(re, "-1", out _));
        Assert.True(Parse<uint>(re, "4294967295", out uint u) && u == uint.MaxValue);
        Assert.False(Parse<ushort>(re, "65536", out _));
        Assert.True(Parse<short>(re, "-32768", out short s) && s == short.MinValue);
        Assert.True(Parse<int>(re, "000000000000000000000000000000000000000042", out i) && i == 42);
        Assert.True(Parse<double>(re, "1.5e3", out double d) && d == 1500);
        Assert.True(Parse<double>(re, " 2.5", out d) && d == 2.5);
        Assert.False(Parse<double>(re, "1e999", out _));
        Assert.True(Parse<float>(re, "-0.25", out float f) && f == -0.25f);
        Assert.False(Parse<double>(re, "abc", out _));

        var hex = Re2Arg.Hex<int>();
        Assert.True(Re2Regex.FullMatch("ff", re, hex));
        Assert.Equal(255, hex.Value);
        Assert.True(Re2Regex.FullMatch("0x1F", re, hex));
        Assert.Equal(31, hex.Value);
        var oct = Re2Arg.Octal<int>();
        Assert.True(Re2Regex.FullMatch("17", re, oct));
        Assert.Equal(15, oct.Value);
        Assert.False(Re2Regex.FullMatch("8", re, oct));
        var c = Re2Arg.CRadix<int>();
        Assert.True(Re2Regex.FullMatch("0x10", re, c));
        Assert.Equal(16, c.Value);
        Assert.True(Re2Regex.FullMatch("010", re, c));
        Assert.Equal(8, c.Value);
        Assert.True(Re2Regex.FullMatch("10", re, c));
        Assert.Equal(10, c.Value);
    }

    private static bool Parse<T>(Re2Regex re, string text, out T value)
    {
        var arg = new Re2Arg<T>();
        bool ok = Re2Regex.FullMatch(text, re, arg);
        value = arg.Value;
        return ok;
    }

    [Fact]
    public void UnmatchedGroupArgs()
    {
        var s = new Re2Arg<string>();
        Assert.True(Re2Regex.FullMatch("b", new Re2Regex("(a)?b"), s));
        Assert.Equal("", s.Value);
        Assert.False(s.Matched);
        Assert.False(Re2Regex.FullMatch("b", new Re2Regex("(1)?b"), new Re2Arg<int>()));
    }

    [Fact]
    public void ConsumeAndFindAndConsume()
    {
        ReadOnlySpan<byte> input = "a1b22c333"u8;
        var re = new Re2Regex(@"[a-z](\d+)");
        var n = new Re2Arg<int>();
        Assert.True(Re2Regex.Consume(ref input, re, n));
        Assert.Equal(1, n.Value);
        Assert.Equal("b22c333", Encoding.UTF8.GetString(input));
        Assert.True(Re2Regex.Consume(ref input, re, n));
        Assert.Equal(22, n.Value);

        ReadOnlySpan<byte> text = "x=1, y=22, z=333"u8;
        var digits = new Re2Regex(@"(\d+)");
        var sum = 0;
        while (Re2Regex.FindAndConsume(ref text, digits, n)) sum += n.Value;
        Assert.Equal(356, sum);
        ReadOnlySpan<byte> none = "xyz"u8;
        Assert.False(Re2Regex.Consume(ref none, digits));
        Assert.Equal(3, none.Length);
    }

    [Fact]
    public void Replace()
    {
        string s = "hello world";
        Assert.True(Re2Regex.Replace(ref s, new Re2Regex("o"), "0"));
        Assert.Equal("hell0 world", s);
        s = "yabba dabba doo";
        Assert.True(Re2Regex.Replace(ref s, new Re2Regex("b+"), "d"));
        Assert.Equal("yada dabba doo", s);
        s = "abc";
        Assert.False(Re2Regex.Replace(ref s, new Re2Regex("(b)"), @"\2"));
        Assert.False(Re2Regex.Replace(ref s, new Re2Regex("(b)"), @"\x"));
        Assert.Equal("abc", s);
    }

    [Fact]
    public void GlobalReplace()
    {
        string s = "けいせい";
        Assert.Equal(2, Re2Regex.GlobalReplace(ref s, new Re2Regex("([けせてねへめれげぜでべぺぇ])い"), @"\1ー"));
        Assert.Equal("けーせー", s);
        s = "えいがえい";
        Assert.Equal(2, Re2Regex.GlobalReplace(ref s, new Re2Regex("えい([^ち]|$)"), @"えー\1"));
        Assert.Equal("えーがえー", s);
        s = "かき_1,2く_3";
        Assert.Equal(2, Re2Regex.GlobalReplace(ref s, new Re2Regex(@"_\d+(,\d+)*"), ""));
        Assert.Equal("かきく", s);
        s = "abc";
        Assert.Equal(0, Re2Regex.GlobalReplace(ref s, new Re2Regex("x"), "y"));
        Assert.Equal("abc", s);
        s = @"a\b";
        Assert.Equal(1, Re2Regex.GlobalReplace(ref s, new Re2Regex(@"\\"), @"\\\\"));
        Assert.Equal(@"a\\b", s);
    }

    [Fact]
    public void GlobalReplaceEmptyMatches()
    {
        // From re2_test.cc.
        string s = "abc";
        Assert.Equal(3, Re2Regex.GlobalReplace(ref s, new Re2Regex("b*"), "-"));
        Assert.Equal("-a-c-", s);
        s = "ababababab";
        Assert.Equal(6, Re2Regex.GlobalReplace(ref s, new Re2Regex("b*"), "bb"));
        Assert.Equal("bbabbabbabbabbabb", s);
        s = "aééé";
        Assert.Equal(5, Re2Regex.GlobalReplace(ref s, new Re2Regex("x*"), "-"));
        Assert.Equal("-a-é-é-é-", s);
        s = "a😀";
        Assert.Equal(3, Re2Regex.GlobalReplace(ref s, new Re2Regex(""), "-"));
        Assert.Equal("-a-😀-", s);
        byte[] bytes = [(byte)'a', 0xFF, (byte)'b'];
        Assert.Equal(4, Re2Regex.GlobalReplace(ref bytes, new Re2Regex(""), "-"u8));
        Assert.Equal(new byte[] { (byte)'-', (byte)'a', (byte)'-', 0xFF, (byte)'-', (byte)'b', (byte)'-' }, bytes);
    }

    [Fact]
    public void Extract()
    {
        Assert.True(Re2Regex.Extract("boris@kremvax.ru", new Re2Regex("(.*)@([^.]*)"), @"\2!\1", out string o));
        Assert.Equal("kremvax!boris", o);
        Assert.True(Re2Regex.Extract("foo", new Re2Regex(".*"), @"'\0'", out o));
        Assert.Equal("'foo'", o);
        Assert.False(Re2Regex.Extract("baz", new Re2Regex("bar"), @"'\0'", out _));
    }

    [Fact]
    public void QuoteMeta()
    {
        Assert.Equal(@"foo\.bar\*\ \(\)", Re2Regex.QuoteMeta("foo.bar* ()"));
        Assert.Equal("abc_XYZ019", Re2Regex.QuoteMeta("abc_XYZ019"));
        Assert.Equal("ひらがな", Re2Regex.QuoteMeta("ひらがな"));
        Assert.Equal(@"a\x00b", Re2Regex.QuoteMeta("a\0b"));
        foreach (string s in new[] { "1.5-2.0?", "((a|b))", @"\d+$^", "[x]{2}", "a\nb" })
        {
            Assert.True(Re2Regex.FullMatch(s, new Re2Regex(Re2Regex.QuoteMeta(s))), s);
        }
    }

    [Fact]
    public void RewriteHelpers()
    {
        Assert.Equal(0, Re2Regex.MaxSubmatch("foo"u8));
        Assert.Equal(2, Re2Regex.MaxSubmatch(@"\2\1\\9"u8));
        var re = new Re2Regex("(a)(b)");
        Assert.True(re.CheckRewriteString(@"\1\2\\"u8, out _));
        Assert.False(re.CheckRewriteString(@"\3"u8, out string error));
        Assert.Equal("Rewrite schema requests 3 matches, but the regexp only has 2 parenthesized subexpressions.", error);
        Assert.False(re.CheckRewriteString(@"\"u8, out error));
        Assert.Equal(@"Rewrite schema error: '\' not allowed at end.", error);
        Assert.False(re.CheckRewriteString(@"\x"u8, out error));
        Assert.Equal(@"Rewrite schema error: '\' must be followed by a digit or '\'.", error);
    }

    [Fact]
    public void ThreadSafety()
    {
        var re = new Re2Regex(@"(\p{Hiragana}+)");
        Parallel.For(0, 100, i =>
        {
            var arg = new Re2Arg<string>();
            Assert.True(Re2Regex.PartialMatch("abc" + i + "ひらがな", re, arg));
            Assert.Equal("ひらがな", arg.Value);
        });
    }
}

public class Re2SetTest
{
    [Fact]
    public void Unanchored()
    {
        var set = new Re2Set(Re2Options.Default, Re2Anchor.Unanchored);
        Assert.Equal(0, set.Add("foo", out _));
        Assert.Equal(-1, set.Add("(", out string error));
        Assert.Equal("missing ): (", error);
        Assert.Equal(1, set.Add("bar", out _));
        Assert.True(set.Compile());
        var matches = new List<int>();
        Assert.True(set.Match("foobar"u8, matches));
        Assert.Equal([0, 1], matches);
        Assert.True(set.Match("fooba"u8, matches));
        Assert.Equal([0], matches);
        Assert.False(set.Match("oba"u8, matches));
        Assert.Empty(matches);
    }

    [Fact]
    public void AnchorBoth()
    {
        var set = new Re2Set(Re2Options.Default, Re2Anchor.AnchorBoth);
        set.Add("foo", out _);
        set.Add("foo.*", out _);
        set.Compile();
        var matches = new List<int>();
        Assert.True(set.Match("foo"u8, matches));
        Assert.Equal([0, 1], matches);
        Assert.True(set.Match("foobar"u8, matches));
        Assert.Equal([1], matches);
        Assert.False(set.Match("xfoo"u8, null));
    }
}
