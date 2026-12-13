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


// C# port of mecari/detokenizer.h/.cc.

using System.Text;
using Mecari.CharCategory;
using Subako.Nlp.Unicode;
using static Mecari.CharCategory.CharacterCategory;

namespace Mecari;

public static class Detokenizer
{
    private static bool IsSpaceCategory(int type) =>
        type == (int)U_General_Zl || type == (int)U_White_Space || type == (int)U_General_Zp;

    private static bool IsPunctCategory(int type) =>
        type == (int)U_General_Pe || type == (int)U_General_Ps || type == (int)U_General_Po;

    private static bool IsNoSpaceAroundCategory(int type)
    {
        var t = (CharacterCategory)type;
        return t == U_Han_L || t == U_Han_N || t == U_Hiragana_L ||
               t == U_Hangul_L || t == U_Katakana_L || t == U_General_Sc ||
               t == U_General_Sk || t == U_General_Sm || t == U_General_So ||
               t == U_General_Pc || t == U_General_Pd || t == U_General_Pe ||
               t == U_General_Pf || t == U_General_Pi || t == U_General_Po ||
               t == U_General_Ps;
    }

    /// <summary>
    /// Makes the user-visible sentence from word sequences in
    /// <paramref name="sentence"/>. token.HasPrecedingSpace field is used.
    /// </summary>
    public static string Detokenize(AnnotatedSentence sentence)
    {
        if (sentence.Tokens.Count == 0) return "";

        var result = new StringBuilder();
        foreach (Token token in sentence.Tokens)
        {
            if (token.HasPrecedingSpace) result.Append(' ');
            result.Append(token.Surface);
        }

        return result.ToString();
    }

    /// <summary>Returns true if we need to put white space between <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static bool HasPrecedingSpace(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        if (left.IsEmpty || right.IsEmpty) return false;

        int cpA = Utf8Decode.UnsafeLastUtf8CodePoint(left);
        int catA = CharCategories.GetCharacterCategoryAsEnum(cpA);
        int cpB = Utf8Decode.UnsafeFirstUtf8CodePoint(right);
        int catB = CharCategories.GetCharacterCategoryAsEnum(cpB);

        if ((cpA == ',' || cpA == '.' || cpA == ';' || cpA == '?' || cpA == '!') &&
            !(IsSpaceCategory(catB) || IsPunctCategory(catB)))
        {
            return true;
        }

        return !IsNoSpaceAroundCategory(catA) && !IsNoSpaceAroundCategory(catB);
    }

    /// <inheritdoc cref="HasPrecedingSpace(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public static bool HasPrecedingSpace(string left, string right) =>
        HasPrecedingSpace(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));
}
