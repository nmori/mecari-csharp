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

// C# port of subako_nlp/unicode/re2_tracked_rewrite_test.cc.
//
// The C++ replacer receives the matches as string_views; the C# replacer
// receives the text and the matches as byte ranges (Re2Group) into it. Where
// the C++ AppendWithBackrefs tests pass independent string_views as matches,
// the C# tests concatenate them into one text buffer and pass offsets.

using Mecari.Deps.Abseil;
using Mecari.Deps.Re2;
using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class Re2TrackedRewriteTest
{
    private static string Rewrite(Re2Regex regexp, RewriteReplacer replacer, string input, IcuEdits? edits = null)
    {
        byte[] text = U8(input);
        Re2TrackedRewrite.RewriteInContext(regexp, replacer, ref text, edits);
        return Str(text);
    }

    [Fact]
    public void CompileContextRegexpValidation()
    {
        // Empty all
        var e = Assert.Throws<StatusException>(() => { Re2TrackedRewrite.CompileContextRegexp("", "", ""); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);

        // Capturing groups in left_context not allowed
        e = Assert.Throws<StatusException>(() => { Re2TrackedRewrite.CompileContextRegexp("(left)", "match", ""); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("Capturing groups are not allowed", e.Message);

        // Capturing groups in right_context not allowed
        e = Assert.Throws<StatusException>(() => { Re2TrackedRewrite.CompileContextRegexp("", "match", "(right)"); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("Capturing groups are not allowed", e.Message);

        // Invalid regex
        e = Assert.Throws<StatusException>(() => { Re2TrackedRewrite.CompileContextRegexp("", "[a-", ""); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);

        // Match starting with '?' not allowed
        e = Assert.Throws<StatusException>(() => { Re2TrackedRewrite.CompileContextRegexp("", "?:foo", ""); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("cannot start with '?'", e.Message);
        e = Assert.Throws<StatusException>(() => { Re2TrackedRewrite.CompileContextRegexp("", "?i:foo", ""); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("cannot start with '?'", e.Message);

        // Valid compilation
        var matcher = Re2TrackedRewrite.CompileContextRegexp("\\s", "a+", "\\s");
        Assert.NotNull(matcher);
    }

    [Fact]
    public void AppendWithBackrefsBasic()
    {
        var output = new List<byte>(U8("prefix_"));
        // matches = {"full_match", "group1", "group2"}
        byte[] text = U8("full_matchgroup1group2");
        Re2Group[] matches = [new(0, 10), new(10, 6), new(16, 6)];
        Re2TrackedRewrite.AppendWithBackrefs("start \\0 middle \\1 end \\2"u8, text, matches, output);
        Assert.Equal("prefix_start full_match middle group1 end group2", Str(output.ToArray()));
    }

    [Fact]
    public void AppendWithBackrefsEscapedBackslash()
    {
        var output = new List<byte>();
        // matches = {"match", "val"}
        byte[] text = U8("matchval");
        Re2Group[] matches = [new(0, 5), new(5, 3)];
        Re2TrackedRewrite.AppendWithBackrefs("dir\\\\\\1"u8, text, matches, output);
        Assert.Equal("dir\\val", Str(output.ToArray()));
    }

    [Fact]
    public void AppendWithBackrefsUnmatchedOptionalGroup()
    {
        var output = new List<byte>();
        // Group 1 has nullptr data (unmatched optional group)
        byte[] text = U8("match");
        Re2Group[] matches = [new(0, 5), Re2Group.Unmatched];
        Re2TrackedRewrite.AppendWithBackrefs("val=[\\1]"u8, text, matches, output);
        Assert.Equal("val=[]", Str(output.ToArray()));
    }

    [Fact]
    public void AppendWithBackrefsErrorCasesRestoreOut()
    {
        var output = new List<byte>(U8("initial"));
        // matches = {"match", "g1"}
        byte[] text = U8("matchg1");
        Re2Group[] matches = [new(0, 5), new(5, 2)];

        // Out-of-bounds group index \2 (matches size is 2, valid groups are \0, \1)
        var e = Assert.Throws<StatusException>(() =>
        {
            Re2TrackedRewrite.AppendWithBackrefs("foo \\2"u8, text, matches, output);
        });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("requests group \\2", e.Message);
        Assert.Equal("initial", Str(output.ToArray()));

        // Trailing backslash
        e = Assert.Throws<StatusException>(() =>
        {
            Re2TrackedRewrite.AppendWithBackrefs("foo\\"u8, text, matches, output);
        });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("not allowed at end", e.Message);
        Assert.Equal("initial", Str(output.ToArray()));

        // Invalid escape character
        e = Assert.Throws<StatusException>(() =>
        {
            Re2TrackedRewrite.AppendWithBackrefs("foo\\a"u8, text, matches, output);
        });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("must be followed by a digit or '\\'", e.Message);
        Assert.Equal("initial", Str(output.ToArray()));
    }

    [Fact]
    public void AppendWithBackrefsGroup1EditsOptimization()
    {
        byte[] text = U8("[target]");
        Re2Group[] matches = [new(0, text.Length), new(1, 6)];
        var output = new List<byte>();
        var edits = new IcuEdits();
        Re2TrackedRewrite.AppendWithBackrefs("\\1"u8, text, matches, output, edits);
        Assert.Equal("target", Str(output.ToArray()));
        // [ is deleted (-1), target is unchanged (=6), ] is deleted (-1)
        Assert.Equal("{icu::Edits: -1 =6 -1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void SimpleRewriteWithoutEdits()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "a", "");

        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            Assert.Equal("a", Str(m[0].Slice(t)));
            o.AddRange("y"u8);
            return true;
        }, "xaz");
        Assert.Equal("xyz", text);
    }

    // Replacer appending `replacement` and recording a replace edit.
    private static RewriteReplacer ReplaceWith(string replacement)
    {
        byte[] r = U8(replacement);
        return (t, m, o, e) =>
        {
            o.AddRange(r);
            e?.AddReplace(m[0].Length, r.Length);
            return true;
        };
    }

    [Fact]
    public void SimpleRewriteWithEdits()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "a", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(3);
        string text = Rewrite(matcher, ReplaceWith("y"), "xaz", edits);
        Assert.Equal("xyz", text);

        Assert.Equal("{icu::Edits: =1 1->1 =1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void RewriteWithContext()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("x", "a", "z");

        var edits = new IcuEdits();
        edits.AddUnchanged(3);
        string text = Rewrite(matcher, ReplaceWith("y"), "xaz", edits);
        Assert.Equal("xyz", text);
        Assert.Equal("{icu::Edits: =1 1->1 =1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void OverlappingContexts()
    {
        // Pattern: "xaxax" -> "xyxyx" when replacing "a" surrounded by "x"
        var matcher = Re2TrackedRewrite.CompileContextRegexp("x", "a", "x");

        var edits = new IcuEdits();
        edits.AddUnchanged(5);
        string text = Rewrite(matcher, ReplaceWith("y"), "xaxax", edits);
        Assert.Equal("xyxyx", text);
        Assert.Equal("{icu::Edits: =1 1->1 =1 1->1 =1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void OverlappingLeftContextsConsumed()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("xx", "", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(5);
        string text = Rewrite(matcher, ReplaceWith("y"), "xxxxx", edits);
        Assert.Equal("xxyxxyx", text);
        Assert.Equal("{icu::Edits: =2 +1 =2 +1 =1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void ReplacerReturnsFalseSkipsReplacement()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "[0-9]+", "");

        const string input = "item 123 and 456";
        var edits = new IcuEdits();
        edits.AddUnchanged(U8(input).Length);
        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            if (m[0].Slice(t).SequenceEqual("123"u8))
            {
                o.AddRange("ONE"u8);
                e?.AddReplace(m[0].Length, 3);
                return true;
            }
            return false; // 456 is skipped
        }, input, edits);
        Assert.Equal("item ONE and 456", text);
        Assert.Equal("{icu::Edits: =5 3->3 =8}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void PartialOutputDiscardedWhenReplacerReturnsFalse()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("x", "abc", "z");

        var edits = new IcuEdits();
        edits.AddUnchanged(5);

        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            o.AddRange("DISCARDED"u8);
            return false;
        }, "xabcz", edits);
        Assert.Equal("xabcz", text);
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits: =5}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void ReplacerReturnsErrorStopsRewriteAndReturnsStatus()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "a", "");

        byte[] text = U8("xaz");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        var e = Assert.Throws<StatusException>(() =>
        {
            Re2TrackedRewrite.RewriteInContext(matcher, (t, m, o, ed) => throw Status.Internal("custom replacer failure"),
                ref text, edits);
        });
        Assert.Equal(StatusCode.Internal, e.Code);
        Assert.Equal("custom replacer failure", e.Message);
        Assert.Equal("xaz", Str(text));
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits: =3}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void BackreferenceExpansion()
    {
        // match: (\w+)\s+(\w+) -> \2 \1
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "(\\w+)\\s+(\\w+)", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(11);
        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            Re2TrackedRewrite.AppendWithBackrefs("\\2 \\1"u8, t, m, o, e);
            return true;
        }, "hello world", edits);
        Assert.Equal("world hello", text);
        Assert.Equal("{icu::Edits: 11->11}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void Group1OptimizationWithFineEdits()
    {
        // match: \[(\w+)\] -> \1
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "\\[(\\w+)\\]", "");

        const string input = "before [target] after";
        var edits = new IcuEdits();
        edits.AddUnchanged(U8(input).Length);
        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            Re2TrackedRewrite.AppendWithBackrefs("\\1"u8, t, m, o, e);
            return true;
        }, input, edits);
        Assert.Equal("before target after", text);
        // [ is deleted (-1), target is unchanged (=6), ] is deleted (-1)
        Assert.Equal("{icu::Edits: =7 -1 =6 -1 =6}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void ChainedRewritesComposingEdits()
    {
        var rule1 = Re2TrackedRewrite.CompileContextRegexp("", "world", "");
        var rule2 = Re2TrackedRewrite.CompileContextRegexp("", "hello", "");

        byte[] text = U8("hello world");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);

        // First rewrite: "hello world" -> "hello earth"
        Re2TrackedRewrite.RewriteInContext(rule1, ReplaceWith("earth"), ref text, edits);
        Assert.Equal("hello earth", Str(text));
        Assert.Equal("{icu::Edits: =6 5->5}", IcuEdits.EditsDebugString(edits));

        // Second rewrite: "hello earth" -> "hi earth"
        Re2TrackedRewrite.RewriteInContext(rule2, ReplaceWith("hi"), ref text, edits);
        Assert.Equal("hi earth", Str(text));

        // Composed edits should map original "hello world" to "hi earth"
        // "hello" (5) -> "hi" (2), " " (1) unchanged, "world" (5) -> "earth" (5)
        Assert.Equal("{icu::Edits: 5->2 =1 5->5}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void NoMatchLeavesEditsAndTextUnmodified()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "not_present", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(5);

        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            o.AddRange("replaced"u8);
            return true;
        }, "hello", edits);
        Assert.Equal("hello", text);
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits: =5}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void UnicodeMultiByteCharacters()
    {
        // Russian text: "привет мир" (each Cyrillic character is 2 bytes in UTF-8)
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "мир", "");

        const string input = "привет мир";
        var edits = new IcuEdits();
        edits.AddUnchanged(U8(input).Length);
        string text = Rewrite(matcher, ReplaceWith("вселенная"), input, edits);
        Assert.Equal("привет вселенная", text);
        // "привет " is 12 bytes + 1 space = 13 bytes
        // "мир" is 6 bytes -> "вселенная" is 18 bytes
        Assert.Equal("{icu::Edits: =13 6->18}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void UninitializedEditsReturnsError()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "a", "");

        byte[] text = U8("xaz");
        var uninitializedEdits = new IcuEdits();
        var e = Assert.Throws<StatusException>(() =>
        {
            Re2TrackedRewrite.RewriteInContext(matcher, ReplaceWith("y"), ref text, uninitializedEdits);
        });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }

    [Fact]
    public void IdentityReplacementTreatedAsNoChanges()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "cat", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(11);

        // Replacer replaces "cat" with identical string "cat"
        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            o.AddRange(m[0].Slice(t));
            e?.AddUnchanged(m[0].Length);
            return true;
        }, "the cat sat", edits);
        Assert.Equal("the cat sat", text);
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits: =11}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void OverlappingMatchAfterReplacerReturnsFalse()
    {
        // Matches any 3 lowercase letters.
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "[a-z]{3}", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(6);

        // First match is "abc" at index 0 (rejected). Advancing by 1 code point
        // allows finding "bcd" at index 1 (which overlaps with "abc").
        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            if (m[0].Slice(t).SequenceEqual("abc"u8))
            {
                return false;
            }
            if (m[0].Slice(t).SequenceEqual("bcd"u8))
            {
                o.AddRange("XYZ"u8);
                e?.AddReplace(m[0].Length, 3);
                return true;
            }
            return false;
        }, "abcdef", edits);
        Assert.Equal("aXYZef", text);
        Assert.Equal("{icu::Edits: =1 3->3 =2}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void OptionalCapturingGroupInMatch()
    {
        var matcher = Re2TrackedRewrite.CompileContextRegexp("", "(a)?b", "");

        var edits = new IcuEdits();
        edits.AddUnchanged(1);

        string text = Rewrite(matcher, (t, m, o, e) =>
        {
            Assert.Equal("b", Str(m[0].Slice(t)));
            Assert.True(m[1].Slice(t).IsEmpty);
            o.AddRange("X"u8);
            e?.AddReplace(m[0].Length, 1);
            return true;
        }, "b", edits);
        Assert.Equal("X", text);
        Assert.Equal("{icu::Edits: 1->1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void NoCapturingGroupsReturnsError()
    {
        var regexp = new Re2Regex("abc");
        Assert.True(regexp.Ok);
        Assert.Equal(0, regexp.NumberOfCapturingGroups);

        byte[] text = U8("abc");
        var e = Assert.Throws<StatusException>(() =>
        {
            Re2TrackedRewrite.RewriteInContext(regexp, (t, m, o, ed) =>
            {
                o.AddRange("X"u8);
                return true;
            }, ref text);
        });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Contains("at least one capturing group", e.Message);
    }
}
