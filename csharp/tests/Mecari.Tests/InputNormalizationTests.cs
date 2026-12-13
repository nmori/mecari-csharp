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


// C# port of mecari/input_normalization_test.cc.

using Subako.Nlp.Unicode;

namespace Mecari.Tests;

public class InputNormalizationTest
{
    [Fact]
    public void NormalizeTextEmptyAndAscii()
    {
        Assert.Equal("", InputNormalization.NormalizeText(""));
        Assert.Equal("abc", InputNormalization.NormalizeText("abc"));
        Assert.Equal("ABC", InputNormalization.NormalizeText("ABC"));
        Assert.Equal("123", InputNormalization.NormalizeText("123"));
        Assert.Equal("Hello, World!", InputNormalization.NormalizeText("Hello, World!"));
    }

    [Fact]
    public void NormalizeTextWhitespace()
    {
        Assert.Equal("ab c", InputNormalization.NormalizeText(" ab   c "));
        Assert.Equal("a b", InputNormalization.NormalizeText("  a  b  "));
        Assert.Equal("1 2 3", InputNormalization.NormalizeText("1 2 3"));
        Assert.Equal("π ι κ", InputNormalization.NormalizeText("π ι κ"));
        Assert.Equal("Google Play", InputNormalization.NormalizeText("Google Play"));
        Assert.Equal("グーグル プレイ", InputNormalization.NormalizeText("グーグル プレイ"));
        Assert.Equal("ぐーぐる ぷれい", InputNormalization.NormalizeText("ぐーぐる ぷれい"));
        Assert.Equal("ガッツ 石松", InputNormalization.NormalizeText("ガッツ 石松"));
        Assert.Equal("東京 ドーム", InputNormalization.NormalizeText("東京 ドーム"));
        Assert.Equal("般゜若", InputNormalization.NormalizeText("般゜若"));

        // Fullwidth ideographic space U+3000 collapsed and converted to halfwidth
        Assert.Equal("A B", InputNormalization.NormalizeText("Ａ　Ｂ"));

        // Only whitespace input produces empty string because trailing whitespace is
        // stripped
        Assert.Equal("", InputNormalization.NormalizeText("   \t  \n  "));
    }

    [Fact]
    public void NormalizeTextFullwidthAndHalfwidth()
    {
        Assert.Equal("ABC", InputNormalization.NormalizeText("ＡＢＣ"));
        Assert.Equal("123", InputNormalization.NormalizeText("１２３"));
        Assert.Equal("キター", InputNormalization.NormalizeText("ｷﾀｰ"));
        Assert.Equal("!@()*", InputNormalization.NormalizeText("！＠()＊"));
    }

    [Fact]
    public void NormalizeTextEnclosedAndLigatures()
    {
        Assert.Equal("A", InputNormalization.NormalizeText("🄰"));
        Assert.Equal("fi", InputNormalization.NormalizeText("ﬁ"));
    }

    [Fact]
    public void NormalizeTextFractionsAndWaveDash()
    {
        Assert.Equal("1⅔", InputNormalization.NormalizeText("１⅔"));
        Assert.Equal("あ〜", InputNormalization.NormalizeText("あ〜"));
    }

    [Fact]
    public void NormalizeTextMathematicalAlphanumeric()
    {
        Assert.Equal("ABCDEFGHIJKLMNOPQRSTUVWXYZ", InputNormalization.NormalizeText("𝔸𝔹ℂ𝔻𝔼𝔽𝔾ℍ𝕀𝕁𝕂𝕃𝕄ℕ𝕆ℙℚℝ𝕊𝕋𝕌𝕍𝕎𝕏𝕐ℤ"));
    }

    [Fact]
    public void NormalizeTextLetterlikeSymbols()
    {
        Assert.Equal("e", InputNormalization.NormalizeText("ℯ"));
        // Currency mark ℳ should NOT be normalized
        Assert.Equal("ℳ", InputNormalization.NormalizeText("ℳ"));
        Assert.Equal("™", InputNormalization.NormalizeText("™"));
    }

    [Fact]
    public void NormalizeTextCjkCompatibility()
    {
        Assert.Equal("トンドル", InputNormalization.NormalizeText("㌧㌦"));
        Assert.Equal("より", InputNormalization.NormalizeText("ゟ"));
    }

    [Fact]
    public void NormalizeTextCjkCompatibilityWithSuperscripts()
    {
        Assert.Equal("m²", InputNormalization.NormalizeText("㎡"));
        Assert.Equal("cm²", InputNormalization.NormalizeText("㎠"));
        Assert.Equal("km²", InputNormalization.NormalizeText("㎢"));
        Assert.Equal("mm²", InputNormalization.NormalizeText("mm²"));
        Assert.Equal("m³", InputNormalization.NormalizeText("㎥"));
        Assert.Equal("km³", InputNormalization.NormalizeText("km³"));
        Assert.Equal("dm²", InputNormalization.NormalizeText("dm²"));
        Assert.Equal("dm³", InputNormalization.NormalizeText("dm³"));
        Assert.Equal("m/s²", InputNormalization.NormalizeText("㎨"));
        Assert.Equal("rad/s²", InputNormalization.NormalizeText("㎯"));
    }

    [Fact]
    public void NormalizeTextBrailleOption()
    {
        // Default: for_braille = false -> circled alphanumerics are normalized
        Assert.Equal("1 2 20 A 0", InputNormalization.NormalizeText("① ② ⑳ Ⓐ ⓪"));

        // for_braille = true -> circled alphanumerics are preserved
        var brailleOpts = new NormalizeTextOptions { ForBraille = true };
        Assert.Equal("① ② ⑳ Ⓐ ⓿", InputNormalization.NormalizeText(brailleOpts, "① ② ⑳ Ⓐ ⓿"));

        // for_braille = true -> numbers with GC_N_MASK other than
        // superscripts/subscripts are normalized with NFKC
        Assert.Equal("123", InputNormalization.NormalizeText(brailleOpts, "１２３"));

        // Superscripts and subscripts are preserved
        Assert.Equal("x² x³ x¹ x⁰", InputNormalization.NormalizeText(brailleOpts, "x² x³ x¹ x⁰"));
    }

    [Fact]
    public void NormalizeTextCodePointReplacements()
    {
        // BiDi marks removed
        Assert.Equal("abc", InputNormalization.NormalizeText("\u200Eabc\u200F"));
        Assert.Equal("test", InputNormalization.NormalizeText("\u202Atest\u202C"));
        Assert.Equal("", InputNormalization.NormalizeText("\u2066\u2067\u2068\u2069"));

        // Punctuation normalized
        Assert.Equal("'single' and 'quote' and 'accent'", InputNormalization.NormalizeText("‘single’ and ‚quote‛ and ´accent´"));
        Assert.Equal("a-b-c-d-e-f-g-h-i-j-k-l", InputNormalization.NormalizeText("a‐b‑c‒d–e—f―g−h⸺i⸻j﹣k－l"));

        // Fraction slash (U+2044) is preserved as-is
        Assert.Equal("2⁄3", InputNormalization.NormalizeText("2⁄3"));
        Assert.Equal("2⁄3", InputNormalization.NormalizeText(new NormalizeTextOptions { ForBraille = true }, "⅔"));

        // Soft hyphen removed
        Assert.Equal("codes", InputNormalization.NormalizeText("co\u00ADdes"));

        // Word joiner (U+2060) removed
        Assert.Equal("wordjoiner", InputNormalization.NormalizeText("word\u2060joiner"));

        // Zero-width joiner (U+200D) preserved for emoji
        Assert.Equal("🧑🏽\u200D❤\u200D🧑🏻", InputNormalization.NormalizeText("🧑🏽\u200D❤\u200D🧑🏻"));

        // CJK compatibility ideograph replaced
        Assert.Equal("山崎", InputNormalization.NormalizeText("山﨑"));
    }

    [Fact]
    public void NormalizeTextEditsTracking()
    {
        var edits = new IcuEdits();

        // Unchanged text
        Assert.Equal("hello", InputNormalization.NormalizeText("hello", edits));
        Assert.False(edits.HasChanges);

        // Changed text: ＡＢＣ (9 bytes in UTF-8) -> ABC (3 bytes in UTF-8)
        Assert.Equal("ABC", InputNormalization.NormalizeText("ＡＢＣ", edits));
        Assert.True(edits.HasChanges);
        var it = edits.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(it, 0));
        Assert.Equal(1, IcuEdits.MapForward(it, 3));
        Assert.Equal(2, IcuEdits.MapForward(it, 6));
        Assert.Equal(3, IcuEdits.MapForward(it, 9));
    }

    [Fact]
    public void ApplyRewrites()
    {
        // Choonpu between numbers replaced with half width dash
        string s1 = "1ー2ー3";
        InputNormalization.ApplyRewrites(ref s1);
        Assert.Equal("1-2-3", s1);

        string s2 = "123ー456";
        InputNormalization.ApplyRewrites(ref s2);
        Assert.Equal("123-456", s2);

        // Choonpu after katakana should NOT be replaced
        string s3 = "アー";
        InputNormalization.ApplyRewrites(ref s3);
        Assert.Equal("アー", s3);

        // Equals between Katakana replaced with middle dot
        string s4 = "ジャン=マルク・エロー";
        InputNormalization.ApplyRewrites(ref s4);
        Assert.Equal("ジャン・マルク・エロー", s4);

        string s5 = "ジャー=マルク=エロー";
        InputNormalization.ApplyRewrites(ref s5);
        Assert.Equal("ジャー・マルク・エロー", s5);

        // Mathematical equals sign untouched
        string s6 = "1+2=3";
        InputNormalization.ApplyRewrites(ref s6);
        Assert.Equal("1+2=3", s6);
    }

    [Fact]
    public void ApplyRewritesEditsTracking()
    {
        string text = "1ー2";
        var edits = new IcuEdits();
        edits.AddUnchanged(System.Text.Encoding.UTF8.GetByteCount(text));

        InputNormalization.ApplyRewrites(ref text, edits);
        Assert.Equal("1-2", text);
        Assert.True(edits.HasChanges);
        var it = edits.GetFineIterator();
        // "1" (1 byte) + "ー" (3 bytes) + "2" (1 byte) = 5 bytes
        // "1-2" = 3 bytes
        Assert.Equal(0, IcuEdits.MapForward(it, 0));
        Assert.Equal(1, IcuEdits.MapForward(it, 1));
        Assert.Equal(2, IcuEdits.MapForward(it, 4));
        Assert.Equal(3, IcuEdits.MapForward(it, 5));
    }

    [Fact]
    public void NormalizeAndRewrite()
    {
        Assert.Equal("1-2-3", InputNormalization.NormalizeAndRewrite(" １ー２ー３  "));
        Assert.Equal("ジャン・マルク・エロー", InputNormalization.NormalizeAndRewrite("ジャン＝マルク・エロー  "));
        Assert.Equal("ABC 1-2", InputNormalization.NormalizeAndRewrite("ＡＢＣ  1ー2  "));

        // With Braille options: whitespace is preserved
        var brailleOpts = new NormalizeTextOptions { ForBraille = true };
        Assert.Equal("①  1-2 ", InputNormalization.NormalizeAndRewrite(brailleOpts, "①  １ー２ "));

        // With edits tracking
        var edits = new IcuEdits();
        Assert.Equal("1-2", InputNormalization.NormalizeAndRewrite(" １ー２ ", edits));
        Assert.True(edits.HasChanges);
    }
}
