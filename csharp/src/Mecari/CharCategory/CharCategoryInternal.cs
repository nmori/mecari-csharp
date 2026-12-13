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


// C# port of mecari/char_category/char_category_internal.h/.cc.

using Mecari.Deps.Icu;

namespace Mecari.CharCategory;

public static class CharCategoryInternal
{
    /// <summary>Computes the character category using ICU.</summary>
    public static int ComputeCharacterCategoryWithIcu(int c)
    {
        // Whitespace: Characters with the Unicode White_Space binary property map to
        // U_White_Space.
        if (UChar.IsUWhiteSpace(c))
        {
            return (int)CharacterCategory.U_White_Space;
        }

        UErrorCode status = UErrorCode.ZeroError;
        UScriptCode script = UScript.GetScript(c, ref status);
        UCharCategory type = UChar.CharType(c);

        bool isLetter =
            type == UCharCategory.UppercaseLetter || type == UCharCategory.LowercaseLetter ||
            type == UCharCategory.TitlecaseLetter || type == UCharCategory.ModifierLetter ||
            type == UCharCategory.OtherLetter;
        bool isNumber = type == UCharCategory.DecimalDigitNumber ||
                        type == UCharCategory.LetterNumber || type == UCharCategory.OtherNumber;

        if (isLetter || isNumber)
        {
            switch (script)
            {
                case UScriptCode.Latin:
                    if (isLetter) return (int)CharacterCategory.U_Latin_L;
                    if (isNumber) return (int)CharacterCategory.U_Latin_N;
                    break;
                case UScriptCode.Han:
                    if (isLetter) return (int)CharacterCategory.U_Han_L;
                    if (isNumber) return (int)CharacterCategory.U_Han_N;
                    break;
                case UScriptCode.Hiragana:
                    if (isLetter) return (int)CharacterCategory.U_Hiragana_L;
                    break;
                case UScriptCode.Katakana:
                    if (isLetter) return (int)CharacterCategory.U_Katakana_L;
                    break;
                case UScriptCode.Hangul:
                    if (isLetter) return (int)CharacterCategory.U_Hangul_L;
                    break;
                case UScriptCode.Greek:
                    if (isLetter) return (int)CharacterCategory.U_Greek_L;
                    if (isNumber) return (int)CharacterCategory.U_Greek_N;
                    break;
                case UScriptCode.Cyrillic:
                    if (isLetter) return (int)CharacterCategory.U_Cyrillic_L;
                    break;
                default:
                    break;
            }
        }

        return (int)(type switch
        {
            UCharCategory.UppercaseLetter or UCharCategory.LowercaseLetter or UCharCategory.TitlecaseLetter =>
                CharacterCategory.U_General_L,
            UCharCategory.ModifierLetter => CharacterCategory.U_General_Lm,
            UCharCategory.OtherLetter => CharacterCategory.U_General_Lo,
            UCharCategory.NonSpacingMark => CharacterCategory.U_General_Mn,
            UCharCategory.CombiningSpacingMark => CharacterCategory.U_General_Mc,
            UCharCategory.EnclosingMark => CharacterCategory.U_General_Me,
            UCharCategory.DecimalDigitNumber => CharacterCategory.U_General_Nd,
            UCharCategory.LetterNumber => CharacterCategory.U_General_Nl,
            UCharCategory.OtherNumber => CharacterCategory.U_General_No,
            UCharCategory.ConnectorPunctuation => CharacterCategory.U_General_Pc,
            UCharCategory.DashPunctuation => CharacterCategory.U_General_Pd,
            UCharCategory.StartPunctuation => CharacterCategory.U_General_Ps,
            UCharCategory.EndPunctuation => CharacterCategory.U_General_Pe,
            UCharCategory.InitialPunctuation => CharacterCategory.U_General_Pi,
            UCharCategory.FinalPunctuation => CharacterCategory.U_General_Pf,
            UCharCategory.OtherPunctuation => CharacterCategory.U_General_Po,
            UCharCategory.ControlChar => CharacterCategory.U_General_Cc,
            UCharCategory.FormatChar => CharacterCategory.U_General_Cf,
            UCharCategory.CurrencySymbol => CharacterCategory.U_General_Sc,
            UCharCategory.ModifierSymbol => CharacterCategory.U_General_Sk,
            UCharCategory.MathSymbol => CharacterCategory.U_General_Sm,
            UCharCategory.OtherSymbol => CharacterCategory.U_General_So,
            UCharCategory.LineSeparator => CharacterCategory.U_General_Zl,
            UCharCategory.ParagraphSeparator => CharacterCategory.U_General_Zp,
            UCharCategory.SpaceSeparator => CharacterCategory.U_White_Space,
            _ => CharacterCategory.U_General_Other,
        });
    }
}
