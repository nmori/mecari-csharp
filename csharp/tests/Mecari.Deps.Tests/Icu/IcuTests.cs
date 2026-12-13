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

// Tests of the ICU native interop layer (no C++ counterpart).

using System.Text;
using Mecari.Deps.Icu;
using IcuLib = Mecari.Deps.Icu.Icu;

namespace Mecari.Deps.Tests.Icu;

public class IcuLibraryTest
{
    [Fact]
    public void LoadsAndReportsVersion()
    {
        IcuLib.EnsureAvailable();
        Version v = IcuLib.Version;
        Assert.True(v.Major >= 50, "ICU version " + v);
        Assert.True(IcuLib.UnicodeVersion.Major >= 6);
        Assert.False(string.IsNullOrEmpty(IcuLib.LibraryName));
    }

    [Fact]
    public void ErrorNames()
    {
        Assert.Equal("U_ZERO_ERROR", IcuLib.ErrorName(UErrorCode.ZeroError));
        Assert.Equal("U_ILLEGAL_ARGUMENT_ERROR", IcuLib.ErrorName(UErrorCode.IllegalArgumentError));
        Assert.Equal("U_INVALID_ID", IcuLib.ErrorName(UErrorCode.InvalidId));
        Assert.True(IcuLib.Success(UErrorCode.ZeroError));
        Assert.True(IcuLib.Failure(UErrorCode.IllegalArgumentError));
    }

    [Fact]
    public void EnumValuesMatchIcu()
    {
        Assert.Equal(17, (int)UScriptCode.Han);
        Assert.Equal(20, (int)UScriptCode.Hiragana);
        Assert.Equal(22, (int)UScriptCode.Katakana);
        Assert.Equal(25, (int)UScriptCode.Latin);
        Assert.Equal(62, (int)UBlockCode.Hiragana);
        Assert.Equal(63, (int)UBlockCode.Katakana);
        Assert.Equal(1, (int)UCharCategory.UppercaseLetter);
        Assert.Equal(4106, (int)UProperty.Script);
    }
}

public class UCharTest
{
    [Fact]
    public void Properties()
    {
        Assert.Equal(UCharCategory.UppercaseLetter, UChar.CharType('A'));
        Assert.Equal(UCharCategory.OtherLetter, UChar.CharType('あ'));
        Assert.Equal(UCharCategory.DecimalDigitNumber, UChar.CharType('５'));
        Assert.NotEqual(0u, UChar.GetCategoryMask('a') & UGcMask.L);
        Assert.Equal(0u, UChar.GetCategoryMask('1') & UGcMask.L);
        Assert.NotEqual(0u, UChar.GetCategoryMask('1') & UGcMask.N);
        Assert.True(UChar.IsUWhiteSpace(0x3000));
        Assert.True(UChar.IsUWhiteSpace(' '));
        Assert.False(UChar.IsUWhiteSpace('a'));
        Assert.True(UChar.IsDigit('7'));
        Assert.True(UChar.IsPrint('a'));
        Assert.False(UChar.IsPrint(0x07));
        Assert.True(UChar.HasBinaryProperty('A', UProperty.Uppercase));
        Assert.False(UChar.HasBinaryProperty('a', UProperty.Uppercase));
        Assert.True(UChar.HasBinaryProperty('a', UProperty.CaseSensitive));
        Assert.Equal('a', UChar.FoldCase('A'));
        Assert.Equal(0x131, UChar.FoldCase('I', UStringOptions.FoldCaseExcludeSpecialI));
        Assert.Equal('A', UChar.ToUpper('a'));
    }

    [Fact]
    public void Blocks()
    {
        Assert.Equal(UBlockCode.Hiragana, UChar.GetBlockCode('あ'));
        Assert.Equal(UBlockCode.Katakana, UChar.GetBlockCode('ア'));
        Assert.Equal(UBlockCode.HalfwidthAndFullwidthForms, UChar.GetBlockCode('Ａ'));
        Assert.Equal("Hiragana", UChar.GetPropertyValueName(UProperty.Block, (int)UBlockCode.Hiragana,
                                                            UPropertyNameChoice.ShortPropertyName));
    }

    [Fact]
    public void EastAsianWidth()
    {
        Assert.Equal((int)UEastAsianWidth.Wide, UChar.GetIntPropertyValue('あ', UProperty.EastAsianWidth));
        Assert.Equal((int)UEastAsianWidth.Fullwidth, UChar.GetIntPropertyValue('Ａ', UProperty.EastAsianWidth));
        Assert.Equal((int)UEastAsianWidth.Narrow, UChar.GetIntPropertyValue('a', UProperty.EastAsianWidth));
    }

    [Fact]
    public void PropertyValueEnum()
    {
        Assert.Equal((int)UScriptCode.Han, UChar.GetPropertyValueEnum(UProperty.Script, "Han"));
        Assert.Equal((int)UScriptCode.Han, UChar.GetPropertyValueEnum(UProperty.Script, "Hani"));
        Assert.Equal(-1, UChar.GetPropertyValueEnum(UProperty.Script, "NoSuchScript"));
        Assert.Equal("Hani", UChar.GetPropertyValueName(UProperty.Script, (int)UScriptCode.Han,
                                                        UPropertyNameChoice.ShortPropertyName));
        Assert.Equal(UProperty.Script, UChar.GetPropertyEnum("Script"));
    }
}

public class UScriptTest
{
    [Fact]
    public void Scripts()
    {
        Assert.Equal(UScriptCode.Hiragana, UScript.GetScript('あ'));
        Assert.Equal(UScriptCode.Katakana, UScript.GetScript('ア'));
        Assert.Equal(UScriptCode.Han, UScript.GetScript('漢'));
        Assert.Equal(UScriptCode.Latin, UScript.GetScript('a'));
        Assert.Equal(UScriptCode.Common, UScript.GetScript('1'));
        Assert.Equal(UScriptCode.Common, UScript.GetScript('ー'));
        Assert.True(UScript.HasScript('ー', UScriptCode.Hiragana));
        Assert.True(UScript.HasScript('ー', UScriptCode.Katakana));
        Assert.False(UScript.HasScript('a', UScriptCode.Katakana));
        Assert.Contains(UScriptCode.Hiragana, UScript.GetScriptExtensions('ー'));
        Assert.Equal("Hiragana", UScript.GetName(UScriptCode.Hiragana));
        Assert.Equal("Hira", UScript.GetShortName(UScriptCode.Hiragana));
    }
}

public class UCaseMapTest
{
    [Fact]
    public void FoldAndUpper()
    {
        Assert.Equal("strasse", UCaseMap.FoldCase("STRAßE"));
        Assert.Equal("ı", UCaseMap.FoldCase("I", UStringOptions.FoldCaseExcludeSpecialI));
        Assert.Equal("ABC", UCaseMap.ToUpper("abc", "ja"));
        Assert.Equal("abc", UCaseMap.ToLower("ABC", null));
        Assert.Equal("ss", UCaseMap.FullFoldCodePoint(0xDF));
        Assert.Null(UCaseMap.FullFoldCodePoint('a'));
        Assert.Equal("\U00010428", UCaseMap.FullFoldCodePoint(0x10400));
    }

    [Fact]
    public void LongTextBufferGrowth()
    {
        string text = new('ß', 1000);
        Assert.Equal(new string('s', 2000), UCaseMap.FoldCase(text));
    }
}

public class Normalizer2Test
{
    [Fact]
    public void Normalize()
    {
        Assert.Equal("\u00E9", Normalizer2.Nfc.Normalize("e\u0301"));
        Assert.Equal("e\u0301", Normalizer2.Nfd.Normalize("\u00E9"));
        Assert.Equal("ア", Normalizer2.Nfkc.Normalize("ｱ"));
        Assert.Equal("a", Normalizer2.NfkcCasefold.Normalize("Ａ"));
        Assert.Equal(Encoding.UTF8.GetBytes("\u00E9"), Normalizer2.Nfc.NormalizeUtf8(Encoding.UTF8.GetBytes("e\u0301")));
    }

    [Fact]
    public void Checks()
    {
        Assert.True(Normalizer2.Nfc.IsNormalized("\u00E9"));
        Assert.False(Normalizer2.Nfc.IsNormalized("e\u0301"));
        Assert.Equal(UNormalizationCheckResult.Maybe, Normalizer2.Nfc.QuickCheck("e\u0301"));
        // "e" may combine with the following mark, so the "yes" span stops before it.
        Assert.Equal(0, Normalizer2.Nfc.SpanQuickCheckYes("e\u0301"));
        Assert.Equal(2, Normalizer2.Nfc.SpanQuickCheckYes("ab"));
        Assert.True(Normalizer2.Nfc.HasBoundaryBefore('a'));
        Assert.False(Normalizer2.Nfc.HasBoundaryBefore(0x301));
        Assert.Equal("e\u0301", Normalizer2.Nfc.GetDecomposition(0xE9));
        Assert.Null(Normalizer2.Nfc.GetDecomposition('a'));
        Assert.Equal(0xE9, Normalizer2.Nfc.ComposePair('e', 0x301));
        Assert.Equal(230, Normalizer2.Nfc.GetCombiningClass(0x301));
        Assert.True(Normalizer2.Nfc.IsInert('!'));
        Assert.False(Normalizer2.Nfc.IsInert('a'));  // 'a' can compose with a following mark.
    }
}

public class UnicodeSetTest
{
    [Fact]
    public void PatternAndContains()
    {
        using var set = new UnicodeSet("[\\p{Hiragana}ー]");
        Assert.True(set.Contains('あ'));
        Assert.True(set.Contains('ー'));
        Assert.False(set.Contains('ア'));
        Assert.True(set.ContainsAll("あいー"));
        Assert.False(set.ContainsAll("あア"));
        Assert.True(set.ContainsAllUtf8(Encoding.UTF8.GetBytes("あいう")));
        Assert.True(set.Size > 80);
    }

    [Fact]
    public void BuildAndRanges()
    {
        using var set = UnicodeSet.CreateEmpty();
        set.AddRange('a', 'c');
        set.Add('x');
        Assert.Equal([('a', 'c'), ('x', 'x')], set.GetRanges().Select(r => ((char)r.Start, (char)r.End)));
        set.Freeze();
        Assert.True(set.IsFrozen);
        using UnicodeSet thawed = set.CloneAsThawed();
        Assert.False(thawed.IsFrozen);
    }

    [Fact]
    public void InvalidPattern()
    {
        var e = Assert.Throws<IcuException>(() => { using var s = new UnicodeSet("[a-"); });
        Assert.True(IcuLib.Failure(e.ErrorCode));
        Assert.False(UnicodeSet.TryCreate("[[:NoSuchProperty:]]", out _, out UErrorCode code));
        Assert.True(IcuLib.Failure(code));
    }
}

public class TransliteratorTest
{
    [Fact]
    public void HiraganaToKatakana()
    {
        using Transliterator t = Transliterator.CreateInstance("Hiragana-Katakana", UTransDirection.Forward);
        Assert.Equal("カタカナ", t.Transliterate("かたかな"));
        using Transliterator fw = Transliterator.CreateInstance("Fullwidth-Halfwidth", UTransDirection.Forward);
        Assert.Equal("ABC", fw.Transliterate("ＡＢＣ"));
    }

    [Fact]
    public void InvalidId()
    {
        Assert.False(Transliterator.TryCreateInstance("No-Such-Transliterator", UTransDirection.Forward, out _,
                                                      out UErrorCode code, out _));
        Assert.Equal(UErrorCode.InvalidId, code);
        Assert.Throws<IcuException>(() => { Transliterator.CreateInstance("No-Such", UTransDirection.Forward); });
    }

    [Fact]
    public void ThreadSafe()
    {
        using Transliterator t = Transliterator.CreateInstance("Hiragana-Katakana", UTransDirection.Forward);
        Parallel.For(0, 200, i => Assert.Equal("アイウ" + i, t.Transliterate("あいう" + i)));
    }
}

public class CharacterBreakIteratorTest
{
    [Fact]
    public void Boundaries()
    {
        Assert.Equal([0, 1, 2], CharacterBreakIterator.GetBoundaries("ab"));
        Assert.Equal([0, 2], CharacterBreakIterator.GetBoundaries("e\u0301"));
        // UTF-8 byte offsets: "が" (3 bytes) + "👍🏽" (8 bytes).
        Assert.Equal([0, 3, 11], CharacterBreakIterator.GetBoundariesUtf8(Encoding.UTF8.GetBytes("が👍🏽")));
        Assert.Equal([0], CharacterBreakIterator.GetBoundariesUtf8([]));
    }
}
