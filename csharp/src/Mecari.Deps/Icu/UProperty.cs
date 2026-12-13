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

// ICU enum UProperty from ICU 78 unicode/uchar.h; numeric values are identical to ICU's.
// Member names are the ICU constant names without the "UCHAR_" prefix, in PascalCase.

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UProperty</c>.</summary>
public enum UProperty : int
{
    /// <summary><c>UCHAR_ALPHABETIC</c></summary>
    Alphabetic = 0,
    /// <summary><c>UCHAR_BINARY_START</c></summary>
    BinaryStart = 0,
    /// <summary><c>UCHAR_ASCII_HEX_DIGIT</c></summary>
    AsciiHexDigit = 1,
    /// <summary><c>UCHAR_BIDI_CONTROL</c></summary>
    BidiControl = 2,
    /// <summary><c>UCHAR_BIDI_MIRRORED</c></summary>
    BidiMirrored = 3,
    /// <summary><c>UCHAR_DASH</c></summary>
    Dash = 4,
    /// <summary><c>UCHAR_DEFAULT_IGNORABLE_CODE_POINT</c></summary>
    DefaultIgnorableCodePoint = 5,
    /// <summary><c>UCHAR_DEPRECATED</c></summary>
    Deprecated = 6,
    /// <summary><c>UCHAR_DIACRITIC</c></summary>
    Diacritic = 7,
    /// <summary><c>UCHAR_EXTENDER</c></summary>
    Extender = 8,
    /// <summary><c>UCHAR_FULL_COMPOSITION_EXCLUSION</c></summary>
    FullCompositionExclusion = 9,
    /// <summary><c>UCHAR_GRAPHEME_BASE</c></summary>
    GraphemeBase = 10,
    /// <summary><c>UCHAR_GRAPHEME_EXTEND</c></summary>
    GraphemeExtend = 11,
    /// <summary><c>UCHAR_GRAPHEME_LINK</c></summary>
    GraphemeLink = 12,
    /// <summary><c>UCHAR_HEX_DIGIT</c></summary>
    HexDigit = 13,
    /// <summary><c>UCHAR_HYPHEN</c></summary>
    Hyphen = 14,
    /// <summary><c>UCHAR_ID_CONTINUE</c></summary>
    IdContinue = 15,
    /// <summary><c>UCHAR_ID_START</c></summary>
    IdStart = 16,
    /// <summary><c>UCHAR_IDEOGRAPHIC</c></summary>
    Ideographic = 17,
    /// <summary><c>UCHAR_IDS_BINARY_OPERATOR</c></summary>
    IdsBinaryOperator = 18,
    /// <summary><c>UCHAR_IDS_TRINARY_OPERATOR</c></summary>
    IdsTrinaryOperator = 19,
    /// <summary><c>UCHAR_JOIN_CONTROL</c></summary>
    JoinControl = 20,
    /// <summary><c>UCHAR_LOGICAL_ORDER_EXCEPTION</c></summary>
    LogicalOrderException = 21,
    /// <summary><c>UCHAR_LOWERCASE</c></summary>
    Lowercase = 22,
    /// <summary><c>UCHAR_MATH</c></summary>
    Math = 23,
    /// <summary><c>UCHAR_NONCHARACTER_CODE_POINT</c></summary>
    NoncharacterCodePoint = 24,
    /// <summary><c>UCHAR_QUOTATION_MARK</c></summary>
    QuotationMark = 25,
    /// <summary><c>UCHAR_RADICAL</c></summary>
    Radical = 26,
    /// <summary><c>UCHAR_SOFT_DOTTED</c></summary>
    SoftDotted = 27,
    /// <summary><c>UCHAR_TERMINAL_PUNCTUATION</c></summary>
    TerminalPunctuation = 28,
    /// <summary><c>UCHAR_UNIFIED_IDEOGRAPH</c></summary>
    UnifiedIdeograph = 29,
    /// <summary><c>UCHAR_UPPERCASE</c></summary>
    Uppercase = 30,
    /// <summary><c>UCHAR_WHITE_SPACE</c></summary>
    WhiteSpace = 31,
    /// <summary><c>UCHAR_XID_CONTINUE</c></summary>
    XidContinue = 32,
    /// <summary><c>UCHAR_XID_START</c></summary>
    XidStart = 33,
    /// <summary><c>UCHAR_CASE_SENSITIVE</c></summary>
    CaseSensitive = 34,
    /// <summary><c>UCHAR_S_TERM</c></summary>
    STerm = 35,
    /// <summary><c>UCHAR_VARIATION_SELECTOR</c></summary>
    VariationSelector = 36,
    /// <summary><c>UCHAR_NFD_INERT</c></summary>
    NfdInert = 37,
    /// <summary><c>UCHAR_NFKD_INERT</c></summary>
    NfkdInert = 38,
    /// <summary><c>UCHAR_NFC_INERT</c></summary>
    NfcInert = 39,
    /// <summary><c>UCHAR_NFKC_INERT</c></summary>
    NfkcInert = 40,
    /// <summary><c>UCHAR_SEGMENT_STARTER</c></summary>
    SegmentStarter = 41,
    /// <summary><c>UCHAR_PATTERN_SYNTAX</c></summary>
    PatternSyntax = 42,
    /// <summary><c>UCHAR_PATTERN_WHITE_SPACE</c></summary>
    PatternWhiteSpace = 43,
    /// <summary><c>UCHAR_POSIX_ALNUM</c></summary>
    PosixAlnum = 44,
    /// <summary><c>UCHAR_POSIX_BLANK</c></summary>
    PosixBlank = 45,
    /// <summary><c>UCHAR_POSIX_GRAPH</c></summary>
    PosixGraph = 46,
    /// <summary><c>UCHAR_POSIX_PRINT</c></summary>
    PosixPrint = 47,
    /// <summary><c>UCHAR_POSIX_XDIGIT</c></summary>
    PosixXdigit = 48,
    /// <summary><c>UCHAR_CASED</c></summary>
    Cased = 49,
    /// <summary><c>UCHAR_CASE_IGNORABLE</c></summary>
    CaseIgnorable = 50,
    /// <summary><c>UCHAR_CHANGES_WHEN_LOWERCASED</c></summary>
    ChangesWhenLowercased = 51,
    /// <summary><c>UCHAR_CHANGES_WHEN_UPPERCASED</c></summary>
    ChangesWhenUppercased = 52,
    /// <summary><c>UCHAR_CHANGES_WHEN_TITLECASED</c></summary>
    ChangesWhenTitlecased = 53,
    /// <summary><c>UCHAR_CHANGES_WHEN_CASEFOLDED</c></summary>
    ChangesWhenCasefolded = 54,
    /// <summary><c>UCHAR_CHANGES_WHEN_CASEMAPPED</c></summary>
    ChangesWhenCasemapped = 55,
    /// <summary><c>UCHAR_CHANGES_WHEN_NFKC_CASEFOLDED</c></summary>
    ChangesWhenNfkcCasefolded = 56,
    /// <summary><c>UCHAR_EMOJI</c></summary>
    Emoji = 57,
    /// <summary><c>UCHAR_EMOJI_PRESENTATION</c></summary>
    EmojiPresentation = 58,
    /// <summary><c>UCHAR_EMOJI_MODIFIER</c></summary>
    EmojiModifier = 59,
    /// <summary><c>UCHAR_EMOJI_MODIFIER_BASE</c></summary>
    EmojiModifierBase = 60,
    /// <summary><c>UCHAR_EMOJI_COMPONENT</c></summary>
    EmojiComponent = 61,
    /// <summary><c>UCHAR_REGIONAL_INDICATOR</c></summary>
    RegionalIndicator = 62,
    /// <summary><c>UCHAR_PREPENDED_CONCATENATION_MARK</c></summary>
    PrependedConcatenationMark = 63,
    /// <summary><c>UCHAR_EXTENDED_PICTOGRAPHIC</c></summary>
    ExtendedPictographic = 64,
    /// <summary><c>UCHAR_BASIC_EMOJI</c></summary>
    BasicEmoji = 65,
    /// <summary><c>UCHAR_EMOJI_KEYCAP_SEQUENCE</c></summary>
    EmojiKeycapSequence = 66,
    /// <summary><c>UCHAR_RGI_EMOJI_MODIFIER_SEQUENCE</c></summary>
    RgiEmojiModifierSequence = 67,
    /// <summary><c>UCHAR_RGI_EMOJI_FLAG_SEQUENCE</c></summary>
    RgiEmojiFlagSequence = 68,
    /// <summary><c>UCHAR_RGI_EMOJI_TAG_SEQUENCE</c></summary>
    RgiEmojiTagSequence = 69,
    /// <summary><c>UCHAR_RGI_EMOJI_ZWJ_SEQUENCE</c></summary>
    RgiEmojiZwjSequence = 70,
    /// <summary><c>UCHAR_RGI_EMOJI</c></summary>
    RgiEmoji = 71,
    /// <summary><c>UCHAR_IDS_UNARY_OPERATOR</c></summary>
    IdsUnaryOperator = 72,
    /// <summary><c>UCHAR_ID_COMPAT_MATH_START</c></summary>
    IdCompatMathStart = 73,
    /// <summary><c>UCHAR_ID_COMPAT_MATH_CONTINUE</c></summary>
    IdCompatMathContinue = 74,
    /// <summary><c>UCHAR_MODIFIER_COMBINING_MARK</c></summary>
    ModifierCombiningMark = 75,
    /// <summary><c>UCHAR_BINARY_LIMIT</c></summary>
    BinaryLimit = 76,
    /// <summary><c>UCHAR_BIDI_CLASS</c></summary>
    BidiClass = 4096,
    /// <summary><c>UCHAR_INT_START</c></summary>
    IntStart = 4096,
    /// <summary><c>UCHAR_BLOCK</c></summary>
    Block = 4097,
    /// <summary><c>UCHAR_CANONICAL_COMBINING_CLASS</c></summary>
    CanonicalCombiningClass = 4098,
    /// <summary><c>UCHAR_DECOMPOSITION_TYPE</c></summary>
    DecompositionType = 4099,
    /// <summary><c>UCHAR_EAST_ASIAN_WIDTH</c></summary>
    EastAsianWidth = 4100,
    /// <summary><c>UCHAR_GENERAL_CATEGORY</c></summary>
    GeneralCategory = 4101,
    /// <summary><c>UCHAR_JOINING_GROUP</c></summary>
    JoiningGroup = 4102,
    /// <summary><c>UCHAR_JOINING_TYPE</c></summary>
    JoiningType = 4103,
    /// <summary><c>UCHAR_LINE_BREAK</c></summary>
    LineBreak = 4104,
    /// <summary><c>UCHAR_NUMERIC_TYPE</c></summary>
    NumericType = 4105,
    /// <summary><c>UCHAR_SCRIPT</c></summary>
    Script = 4106,
    /// <summary><c>UCHAR_HANGUL_SYLLABLE_TYPE</c></summary>
    HangulSyllableType = 4107,
    /// <summary><c>UCHAR_NFD_QUICK_CHECK</c></summary>
    NfdQuickCheck = 4108,
    /// <summary><c>UCHAR_NFKD_QUICK_CHECK</c></summary>
    NfkdQuickCheck = 4109,
    /// <summary><c>UCHAR_NFC_QUICK_CHECK</c></summary>
    NfcQuickCheck = 4110,
    /// <summary><c>UCHAR_NFKC_QUICK_CHECK</c></summary>
    NfkcQuickCheck = 4111,
    /// <summary><c>UCHAR_LEAD_CANONICAL_COMBINING_CLASS</c></summary>
    LeadCanonicalCombiningClass = 4112,
    /// <summary><c>UCHAR_TRAIL_CANONICAL_COMBINING_CLASS</c></summary>
    TrailCanonicalCombiningClass = 4113,
    /// <summary><c>UCHAR_GRAPHEME_CLUSTER_BREAK</c></summary>
    GraphemeClusterBreak = 4114,
    /// <summary><c>UCHAR_SENTENCE_BREAK</c></summary>
    SentenceBreak = 4115,
    /// <summary><c>UCHAR_WORD_BREAK</c></summary>
    WordBreak = 4116,
    /// <summary><c>UCHAR_BIDI_PAIRED_BRACKET_TYPE</c></summary>
    BidiPairedBracketType = 4117,
    /// <summary><c>UCHAR_INDIC_POSITIONAL_CATEGORY</c></summary>
    IndicPositionalCategory = 4118,
    /// <summary><c>UCHAR_INDIC_SYLLABIC_CATEGORY</c></summary>
    IndicSyllabicCategory = 4119,
    /// <summary><c>UCHAR_VERTICAL_ORIENTATION</c></summary>
    VerticalOrientation = 4120,
    /// <summary><c>UCHAR_IDENTIFIER_STATUS</c></summary>
    IdentifierStatus = 4121,
    /// <summary><c>UCHAR_INDIC_CONJUNCT_BREAK</c></summary>
    IndicConjunctBreak = 4122,
    /// <summary><c>UCHAR_INT_LIMIT</c></summary>
    IntLimit = 4123,
    /// <summary><c>UCHAR_GENERAL_CATEGORY_MASK</c></summary>
    GeneralCategoryMask = 8192,
    /// <summary><c>UCHAR_MASK_START</c></summary>
    MaskStart = 8192,
    /// <summary><c>UCHAR_MASK_LIMIT</c></summary>
    MaskLimit = 8193,
    /// <summary><c>UCHAR_NUMERIC_VALUE</c></summary>
    NumericValue = 12288,
    /// <summary><c>UCHAR_DOUBLE_START</c></summary>
    DoubleStart = 12288,
    /// <summary><c>UCHAR_DOUBLE_LIMIT</c></summary>
    DoubleLimit = 12289,
    /// <summary><c>UCHAR_AGE</c></summary>
    Age = 16384,
    /// <summary><c>UCHAR_STRING_START</c></summary>
    StringStart = 16384,
    /// <summary><c>UCHAR_BIDI_MIRRORING_GLYPH</c></summary>
    BidiMirroringGlyph = 16385,
    /// <summary><c>UCHAR_CASE_FOLDING</c></summary>
    CaseFolding = 16386,
    /// <summary><c>UCHAR_ISO_COMMENT</c></summary>
    IsoComment = 16387,
    /// <summary><c>UCHAR_LOWERCASE_MAPPING</c></summary>
    LowercaseMapping = 16388,
    /// <summary><c>UCHAR_NAME</c></summary>
    Name = 16389,
    /// <summary><c>UCHAR_SIMPLE_CASE_FOLDING</c></summary>
    SimpleCaseFolding = 16390,
    /// <summary><c>UCHAR_SIMPLE_LOWERCASE_MAPPING</c></summary>
    SimpleLowercaseMapping = 16391,
    /// <summary><c>UCHAR_SIMPLE_TITLECASE_MAPPING</c></summary>
    SimpleTitlecaseMapping = 16392,
    /// <summary><c>UCHAR_SIMPLE_UPPERCASE_MAPPING</c></summary>
    SimpleUppercaseMapping = 16393,
    /// <summary><c>UCHAR_TITLECASE_MAPPING</c></summary>
    TitlecaseMapping = 16394,
    /// <summary><c>UCHAR_UNICODE_1_NAME</c></summary>
    Unicode1Name = 16395,
    /// <summary><c>UCHAR_UPPERCASE_MAPPING</c></summary>
    UppercaseMapping = 16396,
    /// <summary><c>UCHAR_BIDI_PAIRED_BRACKET</c></summary>
    BidiPairedBracket = 16397,
    /// <summary><c>UCHAR_STRING_LIMIT</c></summary>
    StringLimit = 16398,
    /// <summary><c>UCHAR_SCRIPT_EXTENSIONS</c></summary>
    ScriptExtensions = 28672,
    /// <summary><c>UCHAR_OTHER_PROPERTY_START</c></summary>
    OtherPropertyStart = 28672,
    /// <summary><c>UCHAR_IDENTIFIER_TYPE</c></summary>
    IdentifierType = 28673,
    /// <summary><c>UCHAR_OTHER_PROPERTY_LIMIT</c></summary>
    OtherPropertyLimit = 28674,
    /// <summary><c>UCHAR_INVALID_CODE</c></summary>
    InvalidCode = -1,
}
