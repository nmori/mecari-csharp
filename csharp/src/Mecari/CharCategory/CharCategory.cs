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


// C# port of mecari/char_category/char_category.h.
//
// C++ `char` category values are ASCII bytes ('A' + enum value); they are
// `byte` here so that category strings can be used as UTF-8 feature keys.

using System.Runtime.CompilerServices;

namespace Mecari.CharCategory;

public static class CharCategories
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte CharacterCategoryAsChar(int n) => (byte)('A' + n);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte CharacterCategoryAsChar(CharacterCategory n) => (byte)('A' + (int)n);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CharacterCategoryAsEnum(byte c) => c - 'A';

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetCharacterCategoryAsEnum(int c)
    {
        if ((uint)c < 65536)
        {
            return CharCategoryBmpTable.TableArray[c];
        }
        return CharCategoryInternal.ComputeCharacterCategoryWithIcu(c);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte GetCharacterCategoryAsChar(int c) => CharacterCategoryAsChar(GetCharacterCategoryAsEnum(c));

    /// <summary>Whether the category-as-char is a Unicode <c>L</c> category.</summary>
    public static bool CharCategoryIsLetter(byte c) =>
        c == CharacterCategoryAsChar(CharacterCategory.U_Latin_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_Han_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_Hangul_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_Hiragana_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_Katakana_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_Cyrillic_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_Greek_L) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_L);

    /// <summary>Whether the category-as-char is a Unicode <c>P</c> category.</summary>
    public static bool CharCategoryIsPunct(byte c) =>
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Pc) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Pd) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Pe) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Pf) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Pi) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Po) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Ps);

    /// <summary>Whether the category-as-char is a Unicode <c>S</c> category.</summary>
    public static bool CharCategoryIsSymbol(byte c) =>
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Sc) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Sk) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_Sm) ||
        c == CharacterCategoryAsChar(CharacterCategory.U_General_So);
}
