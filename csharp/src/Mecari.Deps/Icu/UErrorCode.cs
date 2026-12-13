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

// ICU enum UErrorCode from ICU 78 unicode/utypes.h; numeric values are identical to ICU's.
// Member names are the ICU constant names without the "U_" prefix, in PascalCase.

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UErrorCode</c>.</summary>
public enum UErrorCode : int
{
    /// <summary><c>U_USING_FALLBACK_WARNING</c></summary>
    UsingFallbackWarning = -128,
    /// <summary><c>U_ERROR_WARNING_START</c></summary>
    ErrorWarningStart = -128,
    /// <summary><c>U_USING_DEFAULT_WARNING</c></summary>
    UsingDefaultWarning = -127,
    /// <summary><c>U_SAFECLONE_ALLOCATED_WARNING</c></summary>
    SafecloneAllocatedWarning = -126,
    /// <summary><c>U_STATE_OLD_WARNING</c></summary>
    StateOldWarning = -125,
    /// <summary><c>U_STRING_NOT_TERMINATED_WARNING</c></summary>
    StringNotTerminatedWarning = -124,
    /// <summary><c>U_SORT_KEY_TOO_SHORT_WARNING</c></summary>
    SortKeyTooShortWarning = -123,
    /// <summary><c>U_AMBIGUOUS_ALIAS_WARNING</c></summary>
    AmbiguousAliasWarning = -122,
    /// <summary><c>U_DIFFERENT_UCA_VERSION</c></summary>
    DifferentUcaVersion = -121,
    /// <summary><c>U_PLUGIN_CHANGED_LEVEL_WARNING</c></summary>
    PluginChangedLevelWarning = -120,
    /// <summary><c>U_ERROR_WARNING_LIMIT</c></summary>
    ErrorWarningLimit = -119,
    /// <summary><c>U_ZERO_ERROR</c></summary>
    ZeroError = 0,
    /// <summary><c>U_ILLEGAL_ARGUMENT_ERROR</c></summary>
    IllegalArgumentError = 1,
    /// <summary><c>U_MISSING_RESOURCE_ERROR</c></summary>
    MissingResourceError = 2,
    /// <summary><c>U_INVALID_FORMAT_ERROR</c></summary>
    InvalidFormatError = 3,
    /// <summary><c>U_FILE_ACCESS_ERROR</c></summary>
    FileAccessError = 4,
    /// <summary><c>U_INTERNAL_PROGRAM_ERROR</c></summary>
    InternalProgramError = 5,
    /// <summary><c>U_MESSAGE_PARSE_ERROR</c></summary>
    MessageParseError = 6,
    /// <summary><c>U_MEMORY_ALLOCATION_ERROR</c></summary>
    MemoryAllocationError = 7,
    /// <summary><c>U_INDEX_OUTOFBOUNDS_ERROR</c></summary>
    IndexOutofboundsError = 8,
    /// <summary><c>U_PARSE_ERROR</c></summary>
    ParseError = 9,
    /// <summary><c>U_INVALID_CHAR_FOUND</c></summary>
    InvalidCharFound = 10,
    /// <summary><c>U_TRUNCATED_CHAR_FOUND</c></summary>
    TruncatedCharFound = 11,
    /// <summary><c>U_ILLEGAL_CHAR_FOUND</c></summary>
    IllegalCharFound = 12,
    /// <summary><c>U_INVALID_TABLE_FORMAT</c></summary>
    InvalidTableFormat = 13,
    /// <summary><c>U_INVALID_TABLE_FILE</c></summary>
    InvalidTableFile = 14,
    /// <summary><c>U_BUFFER_OVERFLOW_ERROR</c></summary>
    BufferOverflowError = 15,
    /// <summary><c>U_UNSUPPORTED_ERROR</c></summary>
    UnsupportedError = 16,
    /// <summary><c>U_RESOURCE_TYPE_MISMATCH</c></summary>
    ResourceTypeMismatch = 17,
    /// <summary><c>U_ILLEGAL_ESCAPE_SEQUENCE</c></summary>
    IllegalEscapeSequence = 18,
    /// <summary><c>U_UNSUPPORTED_ESCAPE_SEQUENCE</c></summary>
    UnsupportedEscapeSequence = 19,
    /// <summary><c>U_NO_SPACE_AVAILABLE</c></summary>
    NoSpaceAvailable = 20,
    /// <summary><c>U_CE_NOT_FOUND_ERROR</c></summary>
    CeNotFoundError = 21,
    /// <summary><c>U_PRIMARY_TOO_LONG_ERROR</c></summary>
    PrimaryTooLongError = 22,
    /// <summary><c>U_STATE_TOO_OLD_ERROR</c></summary>
    StateTooOldError = 23,
    /// <summary><c>U_TOO_MANY_ALIASES_ERROR</c></summary>
    TooManyAliasesError = 24,
    /// <summary><c>U_ENUM_OUT_OF_SYNC_ERROR</c></summary>
    EnumOutOfSyncError = 25,
    /// <summary><c>U_INVARIANT_CONVERSION_ERROR</c></summary>
    InvariantConversionError = 26,
    /// <summary><c>U_INVALID_STATE_ERROR</c></summary>
    InvalidStateError = 27,
    /// <summary><c>U_COLLATOR_VERSION_MISMATCH</c></summary>
    CollatorVersionMismatch = 28,
    /// <summary><c>U_USELESS_COLLATOR_ERROR</c></summary>
    UselessCollatorError = 29,
    /// <summary><c>U_NO_WRITE_PERMISSION</c></summary>
    NoWritePermission = 30,
    /// <summary><c>U_INPUT_TOO_LONG_ERROR</c></summary>
    InputTooLongError = 31,
    /// <summary><c>U_STANDARD_ERROR_LIMIT</c></summary>
    StandardErrorLimit = 32,
    /// <summary><c>U_BAD_VARIABLE_DEFINITION</c></summary>
    BadVariableDefinition = 65536,
    /// <summary><c>U_PARSE_ERROR_START</c></summary>
    ParseErrorStart = 65536,
    /// <summary><c>U_MALFORMED_RULE</c></summary>
    MalformedRule = 65537,
    /// <summary><c>U_MALFORMED_SET</c></summary>
    MalformedSet = 65538,
    /// <summary><c>U_MALFORMED_SYMBOL_REFERENCE</c></summary>
    MalformedSymbolReference = 65539,
    /// <summary><c>U_MALFORMED_UNICODE_ESCAPE</c></summary>
    MalformedUnicodeEscape = 65540,
    /// <summary><c>U_MALFORMED_VARIABLE_DEFINITION</c></summary>
    MalformedVariableDefinition = 65541,
    /// <summary><c>U_MALFORMED_VARIABLE_REFERENCE</c></summary>
    MalformedVariableReference = 65542,
    /// <summary><c>U_MISMATCHED_SEGMENT_DELIMITERS</c></summary>
    MismatchedSegmentDelimiters = 65543,
    /// <summary><c>U_MISPLACED_ANCHOR_START</c></summary>
    MisplacedAnchorStart = 65544,
    /// <summary><c>U_MISPLACED_CURSOR_OFFSET</c></summary>
    MisplacedCursorOffset = 65545,
    /// <summary><c>U_MISPLACED_QUANTIFIER</c></summary>
    MisplacedQuantifier = 65546,
    /// <summary><c>U_MISSING_OPERATOR</c></summary>
    MissingOperator = 65547,
    /// <summary><c>U_MISSING_SEGMENT_CLOSE</c></summary>
    MissingSegmentClose = 65548,
    /// <summary><c>U_MULTIPLE_ANTE_CONTEXTS</c></summary>
    MultipleAnteContexts = 65549,
    /// <summary><c>U_MULTIPLE_CURSORS</c></summary>
    MultipleCursors = 65550,
    /// <summary><c>U_MULTIPLE_POST_CONTEXTS</c></summary>
    MultiplePostContexts = 65551,
    /// <summary><c>U_TRAILING_BACKSLASH</c></summary>
    TrailingBackslash = 65552,
    /// <summary><c>U_UNDEFINED_SEGMENT_REFERENCE</c></summary>
    UndefinedSegmentReference = 65553,
    /// <summary><c>U_UNDEFINED_VARIABLE</c></summary>
    UndefinedVariable = 65554,
    /// <summary><c>U_UNQUOTED_SPECIAL</c></summary>
    UnquotedSpecial = 65555,
    /// <summary><c>U_UNTERMINATED_QUOTE</c></summary>
    UnterminatedQuote = 65556,
    /// <summary><c>U_RULE_MASK_ERROR</c></summary>
    RuleMaskError = 65557,
    /// <summary><c>U_MISPLACED_COMPOUND_FILTER</c></summary>
    MisplacedCompoundFilter = 65558,
    /// <summary><c>U_MULTIPLE_COMPOUND_FILTERS</c></summary>
    MultipleCompoundFilters = 65559,
    /// <summary><c>U_INVALID_RBT_SYNTAX</c></summary>
    InvalidRbtSyntax = 65560,
    /// <summary><c>U_INVALID_PROPERTY_PATTERN</c></summary>
    InvalidPropertyPattern = 65561,
    /// <summary><c>U_MALFORMED_PRAGMA</c></summary>
    MalformedPragma = 65562,
    /// <summary><c>U_UNCLOSED_SEGMENT</c></summary>
    UnclosedSegment = 65563,
    /// <summary><c>U_ILLEGAL_CHAR_IN_SEGMENT</c></summary>
    IllegalCharInSegment = 65564,
    /// <summary><c>U_VARIABLE_RANGE_EXHAUSTED</c></summary>
    VariableRangeExhausted = 65565,
    /// <summary><c>U_VARIABLE_RANGE_OVERLAP</c></summary>
    VariableRangeOverlap = 65566,
    /// <summary><c>U_ILLEGAL_CHARACTER</c></summary>
    IllegalCharacter = 65567,
    /// <summary><c>U_INTERNAL_TRANSLITERATOR_ERROR</c></summary>
    InternalTransliteratorError = 65568,
    /// <summary><c>U_INVALID_ID</c></summary>
    InvalidId = 65569,
    /// <summary><c>U_INVALID_FUNCTION</c></summary>
    InvalidFunction = 65570,
    /// <summary><c>U_PARSE_ERROR_LIMIT</c></summary>
    ParseErrorLimit = 65571,
    /// <summary><c>U_UNEXPECTED_TOKEN</c></summary>
    UnexpectedToken = 65792,
    /// <summary><c>U_FMT_PARSE_ERROR_START</c></summary>
    FmtParseErrorStart = 65792,
    /// <summary><c>U_MULTIPLE_DECIMAL_SEPARATORS</c></summary>
    MultipleDecimalSeparators = 65793,
    /// <summary><c>U_MULTIPLE_DECIMAL_SEPERATORS</c></summary>
    MultipleDecimalSeperators = 65793,
    /// <summary><c>U_MULTIPLE_EXPONENTIAL_SYMBOLS</c></summary>
    MultipleExponentialSymbols = 65794,
    /// <summary><c>U_MALFORMED_EXPONENTIAL_PATTERN</c></summary>
    MalformedExponentialPattern = 65795,
    /// <summary><c>U_MULTIPLE_PERCENT_SYMBOLS</c></summary>
    MultiplePercentSymbols = 65796,
    /// <summary><c>U_MULTIPLE_PERMILL_SYMBOLS</c></summary>
    MultiplePermillSymbols = 65797,
    /// <summary><c>U_MULTIPLE_PAD_SPECIFIERS</c></summary>
    MultiplePadSpecifiers = 65798,
    /// <summary><c>U_PATTERN_SYNTAX_ERROR</c></summary>
    PatternSyntaxError = 65799,
    /// <summary><c>U_ILLEGAL_PAD_POSITION</c></summary>
    IllegalPadPosition = 65800,
    /// <summary><c>U_UNMATCHED_BRACES</c></summary>
    UnmatchedBraces = 65801,
    /// <summary><c>U_UNSUPPORTED_PROPERTY</c></summary>
    UnsupportedProperty = 65802,
    /// <summary><c>U_UNSUPPORTED_ATTRIBUTE</c></summary>
    UnsupportedAttribute = 65803,
    /// <summary><c>U_ARGUMENT_TYPE_MISMATCH</c></summary>
    ArgumentTypeMismatch = 65804,
    /// <summary><c>U_DUPLICATE_KEYWORD</c></summary>
    DuplicateKeyword = 65805,
    /// <summary><c>U_UNDEFINED_KEYWORD</c></summary>
    UndefinedKeyword = 65806,
    /// <summary><c>U_DEFAULT_KEYWORD_MISSING</c></summary>
    DefaultKeywordMissing = 65807,
    /// <summary><c>U_DECIMAL_NUMBER_SYNTAX_ERROR</c></summary>
    DecimalNumberSyntaxError = 65808,
    /// <summary><c>U_FORMAT_INEXACT_ERROR</c></summary>
    FormatInexactError = 65809,
    /// <summary><c>U_NUMBER_ARG_OUTOFBOUNDS_ERROR</c></summary>
    NumberArgOutofboundsError = 65810,
    /// <summary><c>U_NUMBER_SKELETON_SYNTAX_ERROR</c></summary>
    NumberSkeletonSyntaxError = 65811,
    /// <summary><c>U_MF_UNRESOLVED_VARIABLE_ERROR</c></summary>
    MfUnresolvedVariableError = 65812,
    /// <summary><c>U_MF_SYNTAX_ERROR</c></summary>
    MfSyntaxError = 65813,
    /// <summary><c>U_MF_UNKNOWN_FUNCTION_ERROR</c></summary>
    MfUnknownFunctionError = 65814,
    /// <summary><c>U_MF_VARIANT_KEY_MISMATCH_ERROR</c></summary>
    MfVariantKeyMismatchError = 65815,
    /// <summary><c>U_MF_FORMATTING_ERROR</c></summary>
    MfFormattingError = 65816,
    /// <summary><c>U_MF_NONEXHAUSTIVE_PATTERN_ERROR</c></summary>
    MfNonexhaustivePatternError = 65817,
    /// <summary><c>U_MF_DUPLICATE_OPTION_NAME_ERROR</c></summary>
    MfDuplicateOptionNameError = 65818,
    /// <summary><c>U_MF_SELECTOR_ERROR</c></summary>
    MfSelectorError = 65819,
    /// <summary><c>U_MF_MISSING_SELECTOR_ANNOTATION_ERROR</c></summary>
    MfMissingSelectorAnnotationError = 65820,
    /// <summary><c>U_MF_DUPLICATE_DECLARATION_ERROR</c></summary>
    MfDuplicateDeclarationError = 65821,
    /// <summary><c>U_MF_OPERAND_MISMATCH_ERROR</c></summary>
    MfOperandMismatchError = 65822,
    /// <summary><c>U_MF_DUPLICATE_VARIANT_ERROR</c></summary>
    MfDuplicateVariantError = 65823,
    /// <summary><c>U_MF_BAD_OPTION</c></summary>
    MfBadOption = 65824,
    /// <summary><c>U_FMT_PARSE_ERROR_LIMIT</c></summary>
    FmtParseErrorLimit = 65825,
    /// <summary><c>U_BRK_INTERNAL_ERROR</c></summary>
    BrkInternalError = 66048,
    /// <summary><c>U_BRK_ERROR_START</c></summary>
    BrkErrorStart = 66048,
    /// <summary><c>U_BRK_HEX_DIGITS_EXPECTED</c></summary>
    BrkHexDigitsExpected = 66049,
    /// <summary><c>U_BRK_SEMICOLON_EXPECTED</c></summary>
    BrkSemicolonExpected = 66050,
    /// <summary><c>U_BRK_RULE_SYNTAX</c></summary>
    BrkRuleSyntax = 66051,
    /// <summary><c>U_BRK_UNCLOSED_SET</c></summary>
    BrkUnclosedSet = 66052,
    /// <summary><c>U_BRK_ASSIGN_ERROR</c></summary>
    BrkAssignError = 66053,
    /// <summary><c>U_BRK_VARIABLE_REDFINITION</c></summary>
    BrkVariableRedfinition = 66054,
    /// <summary><c>U_BRK_MISMATCHED_PAREN</c></summary>
    BrkMismatchedParen = 66055,
    /// <summary><c>U_BRK_NEW_LINE_IN_QUOTED_STRING</c></summary>
    BrkNewLineInQuotedString = 66056,
    /// <summary><c>U_BRK_UNDEFINED_VARIABLE</c></summary>
    BrkUndefinedVariable = 66057,
    /// <summary><c>U_BRK_INIT_ERROR</c></summary>
    BrkInitError = 66058,
    /// <summary><c>U_BRK_RULE_EMPTY_SET</c></summary>
    BrkRuleEmptySet = 66059,
    /// <summary><c>U_BRK_UNRECOGNIZED_OPTION</c></summary>
    BrkUnrecognizedOption = 66060,
    /// <summary><c>U_BRK_MALFORMED_RULE_TAG</c></summary>
    BrkMalformedRuleTag = 66061,
    /// <summary><c>U_BRK_ERROR_LIMIT</c></summary>
    BrkErrorLimit = 66062,
    /// <summary><c>U_REGEX_INTERNAL_ERROR</c></summary>
    RegexInternalError = 66304,
    /// <summary><c>U_REGEX_ERROR_START</c></summary>
    RegexErrorStart = 66304,
    /// <summary><c>U_REGEX_RULE_SYNTAX</c></summary>
    RegexRuleSyntax = 66305,
    /// <summary><c>U_REGEX_INVALID_STATE</c></summary>
    RegexInvalidState = 66306,
    /// <summary><c>U_REGEX_BAD_ESCAPE_SEQUENCE</c></summary>
    RegexBadEscapeSequence = 66307,
    /// <summary><c>U_REGEX_PROPERTY_SYNTAX</c></summary>
    RegexPropertySyntax = 66308,
    /// <summary><c>U_REGEX_UNIMPLEMENTED</c></summary>
    RegexUnimplemented = 66309,
    /// <summary><c>U_REGEX_MISMATCHED_PAREN</c></summary>
    RegexMismatchedParen = 66310,
    /// <summary><c>U_REGEX_NUMBER_TOO_BIG</c></summary>
    RegexNumberTooBig = 66311,
    /// <summary><c>U_REGEX_BAD_INTERVAL</c></summary>
    RegexBadInterval = 66312,
    /// <summary><c>U_REGEX_MAX_LT_MIN</c></summary>
    RegexMaxLtMin = 66313,
    /// <summary><c>U_REGEX_INVALID_BACK_REF</c></summary>
    RegexInvalidBackRef = 66314,
    /// <summary><c>U_REGEX_INVALID_FLAG</c></summary>
    RegexInvalidFlag = 66315,
    /// <summary><c>U_REGEX_LOOK_BEHIND_LIMIT</c></summary>
    RegexLookBehindLimit = 66316,
    /// <summary><c>U_REGEX_SET_CONTAINS_STRING</c></summary>
    RegexSetContainsString = 66317,
    /// <summary><c>U_REGEX_OCTAL_TOO_BIG</c></summary>
    RegexOctalTooBig = 66318,
    /// <summary><c>U_REGEX_MISSING_CLOSE_BRACKET</c></summary>
    RegexMissingCloseBracket = 66319,
    /// <summary><c>U_REGEX_INVALID_RANGE</c></summary>
    RegexInvalidRange = 66320,
    /// <summary><c>U_REGEX_STACK_OVERFLOW</c></summary>
    RegexStackOverflow = 66321,
    /// <summary><c>U_REGEX_TIME_OUT</c></summary>
    RegexTimeOut = 66322,
    /// <summary><c>U_REGEX_STOPPED_BY_CALLER</c></summary>
    RegexStoppedByCaller = 66323,
    /// <summary><c>U_REGEX_PATTERN_TOO_BIG</c></summary>
    RegexPatternTooBig = 66324,
    /// <summary><c>U_REGEX_INVALID_CAPTURE_GROUP_NAME</c></summary>
    RegexInvalidCaptureGroupName = 66325,
    /// <summary><c>U_REGEX_ERROR_LIMIT</c></summary>
    RegexErrorLimit = 66326,
    /// <summary><c>U_IDNA_PROHIBITED_ERROR</c></summary>
    IdnaProhibitedError = 66560,
    /// <summary><c>U_IDNA_ERROR_START</c></summary>
    IdnaErrorStart = 66560,
    /// <summary><c>U_IDNA_UNASSIGNED_ERROR</c></summary>
    IdnaUnassignedError = 66561,
    /// <summary><c>U_IDNA_CHECK_BIDI_ERROR</c></summary>
    IdnaCheckBidiError = 66562,
    /// <summary><c>U_IDNA_STD3_ASCII_RULES_ERROR</c></summary>
    IdnaStd3AsciiRulesError = 66563,
    /// <summary><c>U_IDNA_ACE_PREFIX_ERROR</c></summary>
    IdnaAcePrefixError = 66564,
    /// <summary><c>U_IDNA_VERIFICATION_ERROR</c></summary>
    IdnaVerificationError = 66565,
    /// <summary><c>U_IDNA_LABEL_TOO_LONG_ERROR</c></summary>
    IdnaLabelTooLongError = 66566,
    /// <summary><c>U_IDNA_ZERO_LENGTH_LABEL_ERROR</c></summary>
    IdnaZeroLengthLabelError = 66567,
    /// <summary><c>U_IDNA_DOMAIN_NAME_TOO_LONG_ERROR</c></summary>
    IdnaDomainNameTooLongError = 66568,
    /// <summary><c>U_IDNA_ERROR_LIMIT</c></summary>
    IdnaErrorLimit = 66569,
    /// <summary><c>U_STRINGPREP_PROHIBITED_ERROR</c></summary>
    StringprepProhibitedError = 66560,
    /// <summary><c>U_STRINGPREP_UNASSIGNED_ERROR</c></summary>
    StringprepUnassignedError = 66561,
    /// <summary><c>U_STRINGPREP_CHECK_BIDI_ERROR</c></summary>
    StringprepCheckBidiError = 66562,
    /// <summary><c>U_PLUGIN_ERROR_START</c></summary>
    PluginErrorStart = 66816,
    /// <summary><c>U_PLUGIN_TOO_HIGH</c></summary>
    PluginTooHigh = 66816,
    /// <summary><c>U_PLUGIN_DIDNT_SET_LEVEL</c></summary>
    PluginDidntSetLevel = 66817,
    /// <summary><c>U_PLUGIN_ERROR_LIMIT</c></summary>
    PluginErrorLimit = 66818,
    /// <summary><c>U_ERROR_LIMIT</c></summary>
    ErrorLimit = 66818,
}
