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

// C# port of subako_nlp/unicode/utf8_fold_case_test.cc.

using Mecari.Deps.Icu;
using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class Utf8FoldCaseTest
{
    private static string Fold(string input, IcuEdits? edits = null) =>
        Str(Utf8CaseFolding.Utf8FoldCase(U8(input), edits));

    private static string Fold(uint options, string input, IcuEdits? edits = null) =>
        Str(Utf8CaseFolding.Utf8FoldCase(options, U8(input), edits));

    [Fact]
    public void BasicAscii()
    {
        Assert.Equal("", Fold(""));
        Assert.Equal("hello world", Fold("HELLO WORLD"));
        Assert.Equal("hello world", Fold("hello world"));
        Assert.Equal("hello world", Fold("HeLLo WoRLd"));
        Assert.Equal("12345 !@#$%^&*()_+ \t\n", Fold("12345 !@#$%^&*()_+ \t\n"));
    }

    [Fact]
    public void UnicodeAccentsAndScripts()
    {
        // Accented Latin.
        Assert.Equal("élève", Fold("ÉLÈVE"));
        Assert.Equal("café", Fold("CAFÉ"));
        Assert.Equal("naïve", Fold("NAÏVE"));
        Assert.Equal("ångström", Fold("ÅNGSTRÖM"));

        // German sharp S (both small and capital).
        // In Unicode full case folding, U+00DF ('ß') folds to "ss".
        Assert.Equal("strasse", Fold("STRAßE"));
        Assert.Equal("gross", Fold("GROß"));
        Assert.Equal("gross", Fold("GROSS"));

        // U+1E9E (capital sharp S 'ẞ') also folds to "ss".
        Assert.Equal("ss", Fold("ẞ"));

        // Greek: Both capital sigma 'Σ' (U+03A3) and final sigma 'ς' (U+03C2) fold
        // to small sigma 'σ' (U+03C3) for caseless matching.
        Assert.Equal("σιγμα", Fold("ΣΙΓΜΑ"));
        Assert.Equal("ὀδυσσεύσ", Fold("ὈΔΥΣΣΕΎΣ"));
        Assert.Equal("σ", Fold("ς"));
        Assert.Equal("σ", Fold("Σ"));
        Assert.Equal("ω", Fold("Ω"));

        // Cyrillic.
        Assert.Equal("москва", Fold("МОСКВА"));
        Assert.Equal("привет, мир!", Fold("Привет, Мир!"));

        // Ligatures.
        // U+FB01 ('ﬁ') folds to "fi", U+FB02 ('ﬂ') folds to "fl".
        Assert.Equal("fi", Fold("ﬁ"));
        Assert.Equal("fl", Fold("ﬂ"));

        // Non-cased scripts (CJK, Arabic, Hebrew, Emoji) remain unchanged.
        Assert.Equal("你好世界", Fold("你好世界"));
        Assert.Equal("こんにちは", Fold("こんにちは"));
        Assert.Equal("שלום", Fold("שלום"));
        Assert.Equal("مرحبا", Fold("مرحبا"));
        Assert.Equal("😀🎉🚀", Fold("😀🎉🚀"));

        // Mixed scripts.
        Assert.Equal("hello 世界! strasse #1 🚀", Fold("HELLO 世界! STRAßE #1 🚀"));
    }

    [Fact]
    public void OptionsTurkic()
    {
        // Under U_FOLD_CASE_DEFAULT:
        // 'I' folds to 'i', 'İ' (U+0130, capital I with dot) folds to 'i̇'.
        Assert.Equal("i", Fold(UStringOptions.FoldCaseDefault, "I"));
        Assert.Equal("i̇", Fold(UStringOptions.FoldCaseDefault, "İ"));

        // Under U_FOLD_CASE_EXCLUDE_SPECIAL_I:
        // Uppercase 'I' maps to lowercase dotless 'ı' (U+0131 Latin Small Letter
        // Dotless I), and 'İ' maps to 'i'.
        Assert.Equal("ı", Fold(UStringOptions.FoldCaseExcludeSpecialI, "I")); // U+0131
        Assert.Equal("i", Fold(UStringOptions.FoldCaseExcludeSpecialI, "İ"));
    }

    [Fact]
    public void InPlaceOverload()
    {
        byte[] text = U8("HELLO WORLD");
        Utf8CaseFolding.Utf8FoldCase(ref text);
        Assert.Equal("hello world", Str(text));

        // In-place expanding transformation ("ß" -> "ss").
        text = U8("STRAß");
        Utf8CaseFolding.Utf8FoldCase(ref text);
        Assert.Equal("strass", Str(text));

        // In-place with options.
        text = U8("I");
        Utf8CaseFolding.Utf8FoldCase(UStringOptions.FoldCaseExcludeSpecialI, ref text);
        Assert.Equal("ı", Str(text)); // U+0131 Latin Small Letter Dotless I
    }

    [Fact]
    public void AliasingSameBuffer()
    {
        // Exact same string passed as input and output.
        byte[] text = U8("HELLO WORLD");
        text = Utf8CaseFolding.Utf8FoldCase(text);
        Assert.Equal("hello world", Str(text));

        // Substring aliased with destination string.
        text = U8("PREFIX_HELLO_WORLD_SUFFIX");
        ReadOnlySpan<byte> sub = text.AsSpan(7, 11); // "HELLO_WORLD"
        text = Utf8CaseFolding.Utf8FoldCase(sub);
        Assert.Equal("hello_world", Str(text));
    }

    [Fact]
    public void EditsTrackingUnchanged()
    {
        var edits = new IcuEdits();
        Assert.Equal("hello world", Fold("hello world", edits));
        Assert.False(edits.HasChanges);
        Assert.Equal(0, edits.LengthDelta);
    }

    [Fact]
    public void EditsTrackingSameLengthChanges()
    {
        var edits = new IcuEdits();
        Assert.Equal("abc", Fold("ABC", edits));
        Assert.True(edits.HasChanges);
        Assert.Equal(0, edits.LengthDelta);

        IcuEdits.Iterator it = edits.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(it, 0));
        Assert.Equal(1, IcuEdits.MapForward(it, 1));
        Assert.Equal(2, IcuEdits.MapForward(it, 2));
        Assert.Equal(3, IcuEdits.MapForward(it, 3));

        Assert.Equal(0, IcuEdits.MapBack(it, 0));
        Assert.Equal(1, IcuEdits.MapBack(it, 1));
        Assert.Equal(2, IcuEdits.MapBack(it, 2));
        Assert.Equal(3, IcuEdits.MapBack(it, 3));
    }

    [Fact]
    public void EditsTrackingLengthChanging()
    {
        // Capital sharp S 'ẞ' (U+1E9E) is 3 bytes in UTF-8 (0xE1, 0xBA, 0x9E).
        // Case folding maps it to "ss" (2 bytes).
        var edits = new IcuEdits();
        Assert.Equal("assb", Fold("AẞB", edits));
        Assert.True(edits.HasChanges);
        Assert.Equal(-1, edits.LengthDelta);

        // Input byte offsets:
        // [0..1): 'A'
        // [1..4): 'ẞ' (3 bytes)
        // [4..5): 'B'
        // Output byte offsets:
        // [0..1): 'a'
        // [1..3): "ss" (2 bytes)
        // [3..4): 'b'
        IcuEdits.Iterator it = edits.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(it, 0));
        Assert.Equal(1, IcuEdits.MapForward(it, 1));
        Assert.Equal(3, IcuEdits.MapForward(it, 4));
        Assert.Equal(4, IcuEdits.MapForward(it, 5));

        Assert.Equal(0, IcuEdits.MapBack(it, 0));
        Assert.Equal(1, IcuEdits.MapBack(it, 1));
        Assert.Equal(4, IcuEdits.MapBack(it, 3));
        Assert.Equal(5, IcuEdits.MapBack(it, 4));
    }

    [Fact]
    public void InPlaceWithEdits()
    {
        byte[] text = U8("HELLO");
        var edits = new IcuEdits();
        Utf8CaseFolding.Utf8FoldCase(ref text, edits);
        Assert.Equal("hello", Str(text));
        Assert.True(edits.HasChanges);
        Assert.Equal(0, edits.LengthDelta);

        // In-place with options and edits: 'I' -> 'ı' (1 byte -> 2 bytes)
        // 'ı' is U+0131 Latin Small Letter Dotless I.
        text = U8("I");
        edits.Reset();
        Utf8CaseFolding.Utf8FoldCase(UStringOptions.FoldCaseExcludeSpecialI, ref text, edits);
        Assert.Equal("ı", Str(text)); // U+0131 Latin Small Letter Dotless I
        Assert.True(edits.HasChanges);
        Assert.Equal(1, edits.LengthDelta);

        // In-place unchanged: 'ı' (U+0131 Latin Small Letter Dotless I) is already
        // case-folded under Turkic options.
        edits.Reset();
        Utf8CaseFolding.Utf8FoldCase(UStringOptions.FoldCaseExcludeSpecialI, ref text, edits);
        Assert.Equal("ı", Str(text)); // U+0131 Latin Small Letter Dotless I
        Assert.False(edits.HasChanges);
    }

    [Fact]
    public void OptionsWithEdits()
    {
        var edits = new IcuEdits();
        Assert.Equal("hello", Fold(UStringOptions.FoldCaseExcludeSpecialI, "HELLO", edits));
        Assert.True(edits.HasChanges);

        edits.Reset();
        Assert.Equal("ı", Fold(UStringOptions.FoldCaseExcludeSpecialI, "ı", edits)); // U+0131
        Assert.False(edits.HasChanges);
    }
}
