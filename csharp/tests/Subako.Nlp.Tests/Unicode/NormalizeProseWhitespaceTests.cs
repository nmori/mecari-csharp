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

// C# port of subako_nlp/unicode/normalize_prose_whitespace_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class NormalizeProseWhitespaceTest
{
    // Runs NormalizeProseWhitespace on `input` with edits pre-initialized to
    // `=input.size()` and checks the output text and edits debug string.
    private static void Check(string input, string expectedText, string expectedEdits)
    {
        byte[] text = U8(input);
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(ref text, edits);
        Assert.Equal(expectedText, Str(text));
        Assert.Equal(expectedEdits, IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void AsciiWhitespace()
    {
        Check("a b  c", "a b c", "{icu::Edits: =3 2->1 =1}");
    }

    [Fact]
    public void TrimWhitespace()
    {
        Check("  a b ", " a b ", "{icu::Edits: 2->1 =4}");
    }

    [Fact]
    public void OnlyWhitespace()
    {
        Check("  ", " ", "{icu::Edits: 2->1}");
    }

    [Fact]
    public void EmptyString()
    {
        byte[] text = U8("");
        var edits = new IcuEdits();
        ProseWhitespace.NormalizeProseWhitespace(ref text, edits);
        Assert.Equal("", Str(text));
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits:}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void NonAsciiWhitespace()
    {
        //  : No-Break Space
        //  : Medium Mathematical Space
        //  : Thin Space
        Check("a  b c", "a b c", "{icu::Edits: =1 5->1 =1 3->1 =1}");
    }

    [Fact]
    public void IdeographicSpace()
    {
        // 　: Ideographic space (fullwidth space, 3 bytes in UTF-8)
        Check("hello　world", "hello world", "{icu::Edits: =5 3->1 =5}");
    }

    [Fact]
    public void SingleNewlinePreservedWhenAtEndOfWhitespace()
    {
        Check("hello \nworld", "hello\nworld", "{icu::Edits: =5 2->1 =5}");
    }

    [Fact]
    public void SingleNewlinePreservedWhenSurroundedBySpaces()
    {
        Check("hello \n world", "hello\nworld", "{icu::Edits: =5 3->1 =5}");
    }

    [Fact]
    public void SingleNewlinePreservedWhenFollowedBySpace()
    {
        Check("hello\n world", "hello\nworld", "{icu::Edits: =5 2->1 =5}");
    }

    [Fact]
    public void DoubleNewlinePreservedWhenAtEndOfWhitespace()
    {
        Check("para1  \n\npara2", "para1\n\npara2", "{icu::Edits: =5 4->2 =5}");
    }

    [Fact]
    public void MultipleNewlinesSeparatedBySpacesCollapsedToDouble()
    {
        Check("para1 \n \n para2", "para1\n\npara2", "{icu::Edits: =5 5->2 =5}");
    }

    [Fact]
    public void TripleNewlineCollapsedToDouble()
    {
        Check("para1\n\n\npara2", "para1\n\npara2", "{icu::Edits: =5 3->2 =5}");
    }

    [Fact]
    public void TrailingNewlinePreserved()
    {
        byte[] text = U8("text\n");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(ref text, edits);
        Assert.Equal("text\n", Str(text));
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits: =5}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void TrailingDoubleNewlinePreserved()
    {
        byte[] text = U8("text\n\n");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(ref text, edits);
        Assert.Equal("text\n\n", Str(text));
        Assert.False(edits.HasChanges);
        Assert.Equal("{icu::Edits: =6}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void TrailingWhitespaceAfterNewlineCollapsed()
    {
        Check("text\n  ", "text\n", "{icu::Edits: =4 3->1}");
    }

    [Fact]
    public void TrailingWhitespaceBeforeNewlineCollapsed()
    {
        Check("text  \n", "text\n", "{icu::Edits: =4 3->1}");
    }

    [Fact]
    public void TrailingWhitespaceSurroundingDoubleNewlineCollapsed()
    {
        Check("text  \n\n  ", "text\n\n", "{icu::Edits: =4 6->2}");
    }

    [Fact]
    public void NullEditsPointer()
    {
        byte[] text = U8("hello   world");
        ProseWhitespace.NormalizeProseWhitespace(ref text, null);
        Assert.Equal("hello world", Str(text));
    }

    [Fact]
    public void InvalidUtf8ReturnsError()
    {
        byte[] invalid1 = Raw("ÿ");
        var e1 = Assert.Throws<StatusException>(() => { ProseWhitespace.NormalizeProseWhitespace(ref invalid1); });
        Assert.Equal(StatusCode.InvalidArgument, e1.Code);
        byte[] invalid2 = Raw("valid \u0080 invalid");
        var e2 = Assert.Throws<StatusException>(() => { ProseWhitespace.NormalizeProseWhitespace(ref invalid2); });
        Assert.Equal(StatusCode.InvalidArgument, e2.Code);
    }

    [Fact]
    public void UninitializedEditsReturnsError()
    {
        byte[] text = U8("hello   world");
        var uninitializedEdits = new IcuEdits();
        var e = Assert.Throws<StatusException>(() =>
        {
            ProseWhitespace.NormalizeProseWhitespace(ref text, uninitializedEdits);
        });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }

    [Fact]
    public void ComposesWithPreExistingEdits()
    {
        // Simulate an earlier step changing "greetings" (9 bytes) -> "hi" (2 bytes).
        // Initial string: "greetings   world" (17 bytes).
        // Intermediate text: "hi   world" (10 bytes).
        // Step 1 edits: 9->2 =8 (maps original 17 bytes to intermediate 10 bytes).
        var edits = new IcuEdits();
        edits.AddReplace(9, 2);
        edits.AddUnchanged(8);

        byte[] text = U8("hi   world");
        ProseWhitespace.NormalizeProseWhitespace(ref text, edits);
        Assert.Equal("hi world", Str(text));
        // Step 2 edits on "hi   world": =2 3->1 =5.
        // Composed edits from original "greetings   world" (17 bytes) to "hi world"
        // (8 bytes): "greetings" (9) -> "hi" (2) "   " (3) -> " " (1) "world" (5)
        // unchanged (=5)
        Assert.Equal("{icu::Edits: 9->2 3->1 =5}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void NoChangesPreservesPreExistingEdits()
    {
        // Simulate an earlier step replacing "hello" (5) -> "hi" (2).
        // Initial string: "hello world" (11 bytes).
        // Intermediate text: "hi world" (8 bytes).
        // Step 1 edits: 5->2 =6.
        var edits = new IcuEdits();
        edits.AddReplace(5, 2);
        edits.AddUnchanged(6);

        byte[] text = U8("hi world");
        ProseWhitespace.NormalizeProseWhitespace(ref text, edits);
        Assert.Equal("hi world", Str(text));
        Assert.Equal("{icu::Edits: 5->2 =6}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void RemoveLeadingWhitespace()
    {
        byte[] text = U8("  hello  world  ");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(new NormalizeProseWhitespaceOptions { RemoveLeading = true },
            ref text, edits);
        Assert.Equal("hello world ", Str(text));
        // "  " (-2), "hello" (=5), "  " (2->1), "world" (=5), "  " (2->1)
        Assert.Equal("{icu::Edits: -2 =5 2->1 =5 2->1}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void RemoveTrailingWhitespace()
    {
        byte[] text = U8("  hello  world  ");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(new NormalizeProseWhitespaceOptions { RemoveTrailing = true },
            ref text, edits);
        Assert.Equal(" hello world", Str(text));
        // "  " (2->1), "hello" (=5), "  " (2->1), "world" (=5), "  " (-2)
        Assert.Equal("{icu::Edits: 2->1 =5 2->1 =5 -2}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void RemoveLeadingAndTrailingWhitespace()
    {
        byte[] text = U8("  hello  world  ");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(
            new NormalizeProseWhitespaceOptions { RemoveLeading = true, RemoveTrailing = true }, ref text, edits);
        Assert.Equal("hello world", Str(text));
        // "  " (-2), "hello" (=5), "  " (2->1), "world" (=5), "  " (-2)
        Assert.Equal("{icu::Edits: -2 =5 2->1 =5 -2}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void RemoveLeadingAndTrailingWithNewlines()
    {
        byte[] text = U8("\n\nhello\nworld\n\n");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(
            new NormalizeProseWhitespaceOptions { RemoveLeading = true, RemoveTrailing = true }, ref text, edits);
        Assert.Equal("hello\nworld", Str(text));
        // "\n\n" (-2), "hello\nworld" (=11), "\n\n" (-2)
        Assert.Equal("{icu::Edits: -2 =11 -2}", IcuEdits.EditsDebugString(edits));
    }

    [Fact]
    public void WhitespaceOnlyStringWithRemoveLeadingOrTrailing()
    {
        {
            byte[] text = U8("   ");
            ProseWhitespace.NormalizeProseWhitespace(new NormalizeProseWhitespaceOptions { RemoveLeading = true },
                ref text);
            Assert.Equal("", Str(text));
        }
        {
            byte[] text = U8("   ");
            ProseWhitespace.NormalizeProseWhitespace(new NormalizeProseWhitespaceOptions { RemoveTrailing = true },
                ref text);
            Assert.Equal("", Str(text));
        }
        {
            byte[] text = U8("   ");
            ProseWhitespace.NormalizeProseWhitespace(
                new NormalizeProseWhitespaceOptions { RemoveLeading = true, RemoveTrailing = true }, ref text);
            Assert.Equal("", Str(text));
        }
    }

    [Fact]
    public void CustomIsWhitespace()
    {
        byte[] text = U8("a_b__c");
        var edits = new IcuEdits();
        edits.AddUnchanged(text.Length);
        ProseWhitespace.NormalizeProseWhitespace(new NormalizeProseWhitespaceOptions { IsWhitespace = c => c == '_' },
            ref text, edits);
        Assert.Equal("a b c", Str(text));
    }

    [Fact]
    public void DefaultIsWhitespace()
    {
        Assert.True(ProseWhitespace.CodePointHasWhiteSpaceProperty(' '));
        Assert.True(ProseWhitespace.CodePointHasWhiteSpaceProperty('\t'));
        Assert.True(ProseWhitespace.CodePointHasWhiteSpaceProperty('\n'));
        Assert.True(ProseWhitespace.CodePointHasWhiteSpaceProperty(0x3000)); // Ideographic space
        Assert.False(ProseWhitespace.CodePointHasWhiteSpaceProperty('a'));
    }
}
