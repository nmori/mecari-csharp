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


// C# port of mecari/char_category/char_category_test.cc.

using Mecari.CharCategory;
using static Mecari.CharCategory.CharacterCategory;
using static Mecari.CharCategory.CharCategories;

namespace Mecari.Tests.CharCategory;

public class CharCategoryTest
{
    [Fact]
    public void BasicScripts()
    {
        // Latin
        Assert.Equal((int)U_Latin_L, GetCharacterCategoryAsEnum('A'));
        Assert.Equal((int)U_Latin_L, GetCharacterCategoryAsEnum('z'));
        Assert.Equal((byte)('A' + (int)U_Latin_L), GetCharacterCategoryAsChar('A'));

        // Greek
        Assert.Equal((int)U_Greek_L, GetCharacterCategoryAsEnum('α'));
        Assert.Equal((int)U_Greek_L, GetCharacterCategoryAsEnum('Ω'));

        // Cyrillic
        Assert.Equal((int)U_Cyrillic_L, GetCharacterCategoryAsEnum('я'));
        Assert.Equal((int)U_Cyrillic_L, GetCharacterCategoryAsEnum('Д'));

        // Hiragana
        Assert.Equal((int)U_Hiragana_L, GetCharacterCategoryAsEnum('あ'));
        Assert.Equal((int)U_Hiragana_L, GetCharacterCategoryAsEnum('ん'));

        // Katakana
        Assert.Equal((int)U_Katakana_L, GetCharacterCategoryAsEnum('ア'));
        Assert.Equal((int)U_Katakana_L, GetCharacterCategoryAsEnum('ン'));

        // Han (Kanji)
        Assert.Equal((int)U_Han_L, GetCharacterCategoryAsEnum('漢'));
        Assert.Equal((int)U_Han_L, GetCharacterCategoryAsEnum('字'));

        // Hangul
        Assert.Equal((int)U_Hangul_L, GetCharacterCategoryAsEnum('한'));
        Assert.Equal((int)U_Hangul_L, GetCharacterCategoryAsEnum('글'));
    }


    [Fact]
    public void Numbers()
    {
        // Decimal digits -> U_General_Nd
        Assert.Equal((int)U_General_Nd, GetCharacterCategoryAsEnum('0'));
        Assert.Equal((int)U_General_Nd, GetCharacterCategoryAsEnum('9'));

        // Full-width digits -> U_General_Nd
        Assert.Equal((int)U_General_Nd, GetCharacterCategoryAsEnum('０'));
        Assert.Equal((int)U_General_Nd, GetCharacterCategoryAsEnum('９'));

        // Roman numerals -> Latin_N
        Assert.Equal((int)U_Latin_N, GetCharacterCategoryAsEnum('Ⅰ'));
        Assert.Equal((int)U_Latin_N, GetCharacterCategoryAsEnum('Ⅻ'));

        // Kanji numbers with category Nl/No (e.g. 〇 U+3007)
        Assert.Equal((int)U_Han_N, GetCharacterCategoryAsEnum('〇'));
    }


    [Fact]
    public void Choonpu()
    {
        // KATAKANA-HIRAGANA PROLONGED SOUND MARK (U+30FC):
        // Unicode script is Common, General Category is Lm (Modifier Letter).
        // Must match previous behavior (U_General_Lm).
        Assert.Equal((int)U_General_Lm, GetCharacterCategoryAsEnum('ー'));
        Assert.Equal(CharacterCategoryAsChar(U_General_Lm), GetCharacterCategoryAsChar('ー'));

        // Half-width prolonged sound mark (U+FF70):
        Assert.Equal((int)U_General_Lm, GetCharacterCategoryAsEnum('ｰ'));
        Assert.Equal(CharacterCategoryAsChar(U_General_Lm), GetCharacterCategoryAsChar('ｰ'));
    }


    [Fact]
    public void KanaIterationMarks()
    {
        // Hiragana iteration marks (U+309D, U+309E)
        Assert.Equal((int)U_Hiragana_L, GetCharacterCategoryAsEnum('ゝ'));
        Assert.Equal((int)U_Hiragana_L, GetCharacterCategoryAsEnum('ゞ'));

        // Katakana iteration marks (U+30FD, U+30FE)
        Assert.Equal((int)U_Katakana_L, GetCharacterCategoryAsEnum('ヽ'));
        Assert.Equal((int)U_Katakana_L, GetCharacterCategoryAsEnum('ヾ'));

        // Kanji iteration mark (U+3005)
        Assert.Equal((int)U_Han_L, GetCharacterCategoryAsEnum('々'));
    }


    [Fact]
    public void Whitespace()
    {
        // Standard ASCII whitespace
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum(' '));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\t'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\n'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\v'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\f'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\r'));

        // Unicode space separators and full-width space
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\u3000'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\u00A0'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\u2000'));
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\u2028'));  // Line sep
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\u2029'));  // Para sep
        Assert.Equal((int)U_White_Space, GetCharacterCategoryAsEnum('\u0085'));  // Next line

        // Control characters that are NOT whitespace must be U_General_Cc
        Assert.Equal((int)U_General_Cc, GetCharacterCategoryAsEnum('\a'));
        Assert.Equal((int)U_General_Cc, GetCharacterCategoryAsEnum('\b'));

        // Formatting characters that are NOT whitespace
        Assert.Equal((int)U_General_Cf, GetCharacterCategoryAsEnum('\u200B'));  // Zero-width space
        Assert.Equal((int)U_General_Cf, GetCharacterCategoryAsEnum('\uFEFF'));  // BOM
    }


    [Fact]
    public void NonBmpCharacters()
    {
        // CJK Unified Ideographs Extension B (e.g. U+20000)
        Assert.Equal((int)U_Han_L, GetCharacterCategoryAsEnum(0x20000));

        // Emoji (e.g. U+1F600 GRINNING FACE -> So)
        Assert.Equal((int)U_General_So, GetCharacterCategoryAsEnum(0x1F600));
    }


    [Fact]
    public void HelperPredicates()
    {
        Assert.True(CharCategoryIsLetter(CharacterCategoryAsChar(U_Latin_L)));
        Assert.True(CharCategoryIsLetter(CharacterCategoryAsChar(U_Han_L)));
        Assert.True(CharCategoryIsLetter(CharacterCategoryAsChar(U_Katakana_L)));
        Assert.False(CharCategoryIsLetter(CharacterCategoryAsChar(U_White_Space)));
        Assert.False(CharCategoryIsLetter(CharacterCategoryAsChar(U_General_Nd)));

        Assert.True(CharCategoryIsPunct(CharacterCategoryAsChar(U_General_Po)));
        Assert.True(CharCategoryIsPunct(CharacterCategoryAsChar(U_General_Ps)));
        Assert.False(CharCategoryIsPunct(CharacterCategoryAsChar(U_Latin_L)));

        Assert.True(CharCategoryIsSymbol(CharacterCategoryAsChar(U_General_Sm)));
        Assert.True(CharCategoryIsSymbol(CharacterCategoryAsChar(U_General_Sc)));
        Assert.False(CharCategoryIsSymbol(CharacterCategoryAsChar(U_Latin_L)));
    }
}
