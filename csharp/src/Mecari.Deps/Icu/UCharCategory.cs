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

// ICU enum UCharCategory from ICU 78 unicode/uchar.h; numeric values are identical to ICU's.
// Member names are the ICU constant names without the "U_" prefix, in PascalCase.

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UCharCategory</c>.</summary>
public enum UCharCategory : sbyte
{
    /// <summary><c>U_UNASSIGNED</c></summary>
    Unassigned = 0,
    /// <summary><c>U_GENERAL_OTHER_TYPES</c></summary>
    GeneralOtherTypes = 0,
    /// <summary><c>U_UPPERCASE_LETTER</c></summary>
    UppercaseLetter = 1,
    /// <summary><c>U_LOWERCASE_LETTER</c></summary>
    LowercaseLetter = 2,
    /// <summary><c>U_TITLECASE_LETTER</c></summary>
    TitlecaseLetter = 3,
    /// <summary><c>U_MODIFIER_LETTER</c></summary>
    ModifierLetter = 4,
    /// <summary><c>U_OTHER_LETTER</c></summary>
    OtherLetter = 5,
    /// <summary><c>U_NON_SPACING_MARK</c></summary>
    NonSpacingMark = 6,
    /// <summary><c>U_ENCLOSING_MARK</c></summary>
    EnclosingMark = 7,
    /// <summary><c>U_COMBINING_SPACING_MARK</c></summary>
    CombiningSpacingMark = 8,
    /// <summary><c>U_DECIMAL_DIGIT_NUMBER</c></summary>
    DecimalDigitNumber = 9,
    /// <summary><c>U_LETTER_NUMBER</c></summary>
    LetterNumber = 10,
    /// <summary><c>U_OTHER_NUMBER</c></summary>
    OtherNumber = 11,
    /// <summary><c>U_SPACE_SEPARATOR</c></summary>
    SpaceSeparator = 12,
    /// <summary><c>U_LINE_SEPARATOR</c></summary>
    LineSeparator = 13,
    /// <summary><c>U_PARAGRAPH_SEPARATOR</c></summary>
    ParagraphSeparator = 14,
    /// <summary><c>U_CONTROL_CHAR</c></summary>
    ControlChar = 15,
    /// <summary><c>U_FORMAT_CHAR</c></summary>
    FormatChar = 16,
    /// <summary><c>U_PRIVATE_USE_CHAR</c></summary>
    PrivateUseChar = 17,
    /// <summary><c>U_SURROGATE</c></summary>
    Surrogate = 18,
    /// <summary><c>U_DASH_PUNCTUATION</c></summary>
    DashPunctuation = 19,
    /// <summary><c>U_START_PUNCTUATION</c></summary>
    StartPunctuation = 20,
    /// <summary><c>U_END_PUNCTUATION</c></summary>
    EndPunctuation = 21,
    /// <summary><c>U_CONNECTOR_PUNCTUATION</c></summary>
    ConnectorPunctuation = 22,
    /// <summary><c>U_OTHER_PUNCTUATION</c></summary>
    OtherPunctuation = 23,
    /// <summary><c>U_MATH_SYMBOL</c></summary>
    MathSymbol = 24,
    /// <summary><c>U_CURRENCY_SYMBOL</c></summary>
    CurrencySymbol = 25,
    /// <summary><c>U_MODIFIER_SYMBOL</c></summary>
    ModifierSymbol = 26,
    /// <summary><c>U_OTHER_SYMBOL</c></summary>
    OtherSymbol = 27,
    /// <summary><c>U_INITIAL_PUNCTUATION</c></summary>
    InitialPunctuation = 28,
    /// <summary><c>U_FINAL_PUNCTUATION</c></summary>
    FinalPunctuation = 29,
    /// <summary><c>U_CHAR_CATEGORY_COUNT</c></summary>
    CharCategoryCount = 30,
}
