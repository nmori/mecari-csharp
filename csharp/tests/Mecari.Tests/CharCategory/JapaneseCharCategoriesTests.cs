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


// C# port of mecari/char_category/japanese_char_categories_test.cc.

using Mecari.CharCategory;
using static Mecari.CharCategory.CharacterCategory;
using static Mecari.CharCategory.CharCategories;

namespace Mecari.Tests.CharCategory;

public class JapaneseCharacterCategoriesTest
{
    [Fact]
    public void Category_Basic()
    {
        Text text = Text.FromUTF8("テストab");
        var categories = new JapaneseCharacterCategories(text);
        Assert.Equal(CharacterCategoryAsChar(U_Katakana_L), categories[0]);
        Assert.Equal(CharacterCategoryAsChar(U_Katakana_L), categories[1]);
        Assert.Equal(CharacterCategoryAsChar(U_Katakana_L), categories[2]);
        Assert.Equal(CharacterCategoryAsChar(U_Latin_L), categories[3]);
        Assert.Equal(CharacterCategoryAsChar(U_Latin_L), categories[4]);
        Assert.Equal(CharacterCategoryAsChar(U_General_Other), categories[5]);
    }

    [Fact]
    public void SkipWhitespaces_Basic()
    {
        Text text = Text.FromUTF8("a  b");
        var categories = new JapaneseCharacterCategories(text);
        const int bIndex = 3;
        Assert.Equal(1, categories.FindLastPrecedingSpace(bIndex));
        Assert.Equal(1, categories.FindLastPrecedingSpace(bIndex - 1));
        Assert.Equal(0, categories.FindLastPrecedingSpace(0));
    }

    [Fact]
    public void SkipWhitespaces_Complex()
    {
        Text text = Text.FromUTF8("AB  C\t D EF");
        var categories = new JapaneseCharacterCategories(text);
        Assert.Equal(11, categories.NumCodePoints);
        Assert.Equal(0, categories.SkipWhitespaces(0));    // A
        Assert.Equal(1, categories.SkipWhitespaces(1));    // B
        Assert.Equal(4, categories.SkipWhitespaces(2));    // ' '
        Assert.Equal(4, categories.SkipWhitespaces(3));    // ' '
        Assert.Equal(4, categories.SkipWhitespaces(4));    // C
        Assert.Equal(7, categories.SkipWhitespaces(5));    // '\t'
        Assert.Equal(7, categories.SkipWhitespaces(6));    // ' '
        Assert.Equal(7, categories.SkipWhitespaces(7));    // D
        Assert.Equal(9, categories.SkipWhitespaces(8));    // ' '
        Assert.Equal(9, categories.SkipWhitespaces(9));    // E
        Assert.Equal(10, categories.SkipWhitespaces(10));  // F

        Assert.Equal(0, categories.SkipWhitespacesBackward(0));    // A
        Assert.Equal(1, categories.SkipWhitespacesBackward(1));    // B
        Assert.Equal(1, categories.SkipWhitespacesBackward(2));    // ' '
        Assert.Equal(1, categories.SkipWhitespacesBackward(3));    // ' '
        Assert.Equal(4, categories.SkipWhitespacesBackward(4));    // C
        Assert.Equal(4, categories.SkipWhitespacesBackward(5));    // '\t'
        Assert.Equal(4, categories.SkipWhitespacesBackward(6));    // ' '
        Assert.Equal(7, categories.SkipWhitespacesBackward(7));    // D
        Assert.Equal(7, categories.SkipWhitespacesBackward(8));    // ' '
        Assert.Equal(9, categories.SkipWhitespacesBackward(9));    // E
        Assert.Equal(10, categories.SkipWhitespacesBackward(10));  // F
    }

    [Fact]
    public void CarriageReturn()
    {
        Text text = Text.FromUTF8("\r");
        var categories = new JapaneseCharacterCategories(text);
        Assert.Equal(1, categories.NumCodePoints);
        Assert.True(categories.IsWhitespace(0));
    }
}
