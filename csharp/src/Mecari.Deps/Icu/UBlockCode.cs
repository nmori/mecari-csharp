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

// ICU enum UBlockCode from ICU 78 unicode/uchar.h; numeric values are identical to ICU's.
// Member names are the ICU constant names without the "UBLOCK_" prefix, in PascalCase.

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UBlockCode</c>.</summary>
public enum UBlockCode : int
{
    /// <summary><c>UBLOCK_NO_BLOCK</c></summary>
    NoBlock = 0,
    /// <summary><c>UBLOCK_BASIC_LATIN</c></summary>
    BasicLatin = 1,
    /// <summary><c>UBLOCK_LATIN_1_SUPPLEMENT</c></summary>
    Latin1Supplement = 2,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_A</c></summary>
    LatinExtendedA = 3,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_B</c></summary>
    LatinExtendedB = 4,
    /// <summary><c>UBLOCK_IPA_EXTENSIONS</c></summary>
    IpaExtensions = 5,
    /// <summary><c>UBLOCK_SPACING_MODIFIER_LETTERS</c></summary>
    SpacingModifierLetters = 6,
    /// <summary><c>UBLOCK_COMBINING_DIACRITICAL_MARKS</c></summary>
    CombiningDiacriticalMarks = 7,
    /// <summary><c>UBLOCK_GREEK</c></summary>
    Greek = 8,
    /// <summary><c>UBLOCK_CYRILLIC</c></summary>
    Cyrillic = 9,
    /// <summary><c>UBLOCK_ARMENIAN</c></summary>
    Armenian = 10,
    /// <summary><c>UBLOCK_HEBREW</c></summary>
    Hebrew = 11,
    /// <summary><c>UBLOCK_ARABIC</c></summary>
    Arabic = 12,
    /// <summary><c>UBLOCK_SYRIAC</c></summary>
    Syriac = 13,
    /// <summary><c>UBLOCK_THAANA</c></summary>
    Thaana = 14,
    /// <summary><c>UBLOCK_DEVANAGARI</c></summary>
    Devanagari = 15,
    /// <summary><c>UBLOCK_BENGALI</c></summary>
    Bengali = 16,
    /// <summary><c>UBLOCK_GURMUKHI</c></summary>
    Gurmukhi = 17,
    /// <summary><c>UBLOCK_GUJARATI</c></summary>
    Gujarati = 18,
    /// <summary><c>UBLOCK_ORIYA</c></summary>
    Oriya = 19,
    /// <summary><c>UBLOCK_TAMIL</c></summary>
    Tamil = 20,
    /// <summary><c>UBLOCK_TELUGU</c></summary>
    Telugu = 21,
    /// <summary><c>UBLOCK_KANNADA</c></summary>
    Kannada = 22,
    /// <summary><c>UBLOCK_MALAYALAM</c></summary>
    Malayalam = 23,
    /// <summary><c>UBLOCK_SINHALA</c></summary>
    Sinhala = 24,
    /// <summary><c>UBLOCK_THAI</c></summary>
    Thai = 25,
    /// <summary><c>UBLOCK_LAO</c></summary>
    Lao = 26,
    /// <summary><c>UBLOCK_TIBETAN</c></summary>
    Tibetan = 27,
    /// <summary><c>UBLOCK_MYANMAR</c></summary>
    Myanmar = 28,
    /// <summary><c>UBLOCK_GEORGIAN</c></summary>
    Georgian = 29,
    /// <summary><c>UBLOCK_HANGUL_JAMO</c></summary>
    HangulJamo = 30,
    /// <summary><c>UBLOCK_ETHIOPIC</c></summary>
    Ethiopic = 31,
    /// <summary><c>UBLOCK_CHEROKEE</c></summary>
    Cherokee = 32,
    /// <summary><c>UBLOCK_UNIFIED_CANADIAN_ABORIGINAL_SYLLABICS</c></summary>
    UnifiedCanadianAboriginalSyllabics = 33,
    /// <summary><c>UBLOCK_OGHAM</c></summary>
    Ogham = 34,
    /// <summary><c>UBLOCK_RUNIC</c></summary>
    Runic = 35,
    /// <summary><c>UBLOCK_KHMER</c></summary>
    Khmer = 36,
    /// <summary><c>UBLOCK_MONGOLIAN</c></summary>
    Mongolian = 37,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_ADDITIONAL</c></summary>
    LatinExtendedAdditional = 38,
    /// <summary><c>UBLOCK_GREEK_EXTENDED</c></summary>
    GreekExtended = 39,
    /// <summary><c>UBLOCK_GENERAL_PUNCTUATION</c></summary>
    GeneralPunctuation = 40,
    /// <summary><c>UBLOCK_SUPERSCRIPTS_AND_SUBSCRIPTS</c></summary>
    SuperscriptsAndSubscripts = 41,
    /// <summary><c>UBLOCK_CURRENCY_SYMBOLS</c></summary>
    CurrencySymbols = 42,
    /// <summary><c>UBLOCK_COMBINING_MARKS_FOR_SYMBOLS</c></summary>
    CombiningMarksForSymbols = 43,
    /// <summary><c>UBLOCK_LETTERLIKE_SYMBOLS</c></summary>
    LetterlikeSymbols = 44,
    /// <summary><c>UBLOCK_NUMBER_FORMS</c></summary>
    NumberForms = 45,
    /// <summary><c>UBLOCK_ARROWS</c></summary>
    Arrows = 46,
    /// <summary><c>UBLOCK_MATHEMATICAL_OPERATORS</c></summary>
    MathematicalOperators = 47,
    /// <summary><c>UBLOCK_MISCELLANEOUS_TECHNICAL</c></summary>
    MiscellaneousTechnical = 48,
    /// <summary><c>UBLOCK_CONTROL_PICTURES</c></summary>
    ControlPictures = 49,
    /// <summary><c>UBLOCK_OPTICAL_CHARACTER_RECOGNITION</c></summary>
    OpticalCharacterRecognition = 50,
    /// <summary><c>UBLOCK_ENCLOSED_ALPHANUMERICS</c></summary>
    EnclosedAlphanumerics = 51,
    /// <summary><c>UBLOCK_BOX_DRAWING</c></summary>
    BoxDrawing = 52,
    /// <summary><c>UBLOCK_BLOCK_ELEMENTS</c></summary>
    BlockElements = 53,
    /// <summary><c>UBLOCK_GEOMETRIC_SHAPES</c></summary>
    GeometricShapes = 54,
    /// <summary><c>UBLOCK_MISCELLANEOUS_SYMBOLS</c></summary>
    MiscellaneousSymbols = 55,
    /// <summary><c>UBLOCK_DINGBATS</c></summary>
    Dingbats = 56,
    /// <summary><c>UBLOCK_BRAILLE_PATTERNS</c></summary>
    BraillePatterns = 57,
    /// <summary><c>UBLOCK_CJK_RADICALS_SUPPLEMENT</c></summary>
    CjkRadicalsSupplement = 58,
    /// <summary><c>UBLOCK_KANGXI_RADICALS</c></summary>
    KangxiRadicals = 59,
    /// <summary><c>UBLOCK_IDEOGRAPHIC_DESCRIPTION_CHARACTERS</c></summary>
    IdeographicDescriptionCharacters = 60,
    /// <summary><c>UBLOCK_CJK_SYMBOLS_AND_PUNCTUATION</c></summary>
    CjkSymbolsAndPunctuation = 61,
    /// <summary><c>UBLOCK_HIRAGANA</c></summary>
    Hiragana = 62,
    /// <summary><c>UBLOCK_KATAKANA</c></summary>
    Katakana = 63,
    /// <summary><c>UBLOCK_BOPOMOFO</c></summary>
    Bopomofo = 64,
    /// <summary><c>UBLOCK_HANGUL_COMPATIBILITY_JAMO</c></summary>
    HangulCompatibilityJamo = 65,
    /// <summary><c>UBLOCK_KANBUN</c></summary>
    Kanbun = 66,
    /// <summary><c>UBLOCK_BOPOMOFO_EXTENDED</c></summary>
    BopomofoExtended = 67,
    /// <summary><c>UBLOCK_ENCLOSED_CJK_LETTERS_AND_MONTHS</c></summary>
    EnclosedCjkLettersAndMonths = 68,
    /// <summary><c>UBLOCK_CJK_COMPATIBILITY</c></summary>
    CjkCompatibility = 69,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_A</c></summary>
    CjkUnifiedIdeographsExtensionA = 70,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS</c></summary>
    CjkUnifiedIdeographs = 71,
    /// <summary><c>UBLOCK_YI_SYLLABLES</c></summary>
    YiSyllables = 72,
    /// <summary><c>UBLOCK_YI_RADICALS</c></summary>
    YiRadicals = 73,
    /// <summary><c>UBLOCK_HANGUL_SYLLABLES</c></summary>
    HangulSyllables = 74,
    /// <summary><c>UBLOCK_HIGH_SURROGATES</c></summary>
    HighSurrogates = 75,
    /// <summary><c>UBLOCK_HIGH_PRIVATE_USE_SURROGATES</c></summary>
    HighPrivateUseSurrogates = 76,
    /// <summary><c>UBLOCK_LOW_SURROGATES</c></summary>
    LowSurrogates = 77,
    /// <summary><c>UBLOCK_PRIVATE_USE_AREA</c></summary>
    PrivateUseArea = 78,
    /// <summary><c>UBLOCK_PRIVATE_USE</c></summary>
    PrivateUse = 78,
    /// <summary><c>UBLOCK_CJK_COMPATIBILITY_IDEOGRAPHS</c></summary>
    CjkCompatibilityIdeographs = 79,
    /// <summary><c>UBLOCK_ALPHABETIC_PRESENTATION_FORMS</c></summary>
    AlphabeticPresentationForms = 80,
    /// <summary><c>UBLOCK_ARABIC_PRESENTATION_FORMS_A</c></summary>
    ArabicPresentationFormsA = 81,
    /// <summary><c>UBLOCK_COMBINING_HALF_MARKS</c></summary>
    CombiningHalfMarks = 82,
    /// <summary><c>UBLOCK_CJK_COMPATIBILITY_FORMS</c></summary>
    CjkCompatibilityForms = 83,
    /// <summary><c>UBLOCK_SMALL_FORM_VARIANTS</c></summary>
    SmallFormVariants = 84,
    /// <summary><c>UBLOCK_ARABIC_PRESENTATION_FORMS_B</c></summary>
    ArabicPresentationFormsB = 85,
    /// <summary><c>UBLOCK_SPECIALS</c></summary>
    Specials = 86,
    /// <summary><c>UBLOCK_HALFWIDTH_AND_FULLWIDTH_FORMS</c></summary>
    HalfwidthAndFullwidthForms = 87,
    /// <summary><c>UBLOCK_OLD_ITALIC</c></summary>
    OldItalic = 88,
    /// <summary><c>UBLOCK_GOTHIC</c></summary>
    Gothic = 89,
    /// <summary><c>UBLOCK_DESERET</c></summary>
    Deseret = 90,
    /// <summary><c>UBLOCK_BYZANTINE_MUSICAL_SYMBOLS</c></summary>
    ByzantineMusicalSymbols = 91,
    /// <summary><c>UBLOCK_MUSICAL_SYMBOLS</c></summary>
    MusicalSymbols = 92,
    /// <summary><c>UBLOCK_MATHEMATICAL_ALPHANUMERIC_SYMBOLS</c></summary>
    MathematicalAlphanumericSymbols = 93,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_B</c></summary>
    CjkUnifiedIdeographsExtensionB = 94,
    /// <summary><c>UBLOCK_CJK_COMPATIBILITY_IDEOGRAPHS_SUPPLEMENT</c></summary>
    CjkCompatibilityIdeographsSupplement = 95,
    /// <summary><c>UBLOCK_TAGS</c></summary>
    Tags = 96,
    /// <summary><c>UBLOCK_CYRILLIC_SUPPLEMENT</c></summary>
    CyrillicSupplement = 97,
    /// <summary><c>UBLOCK_CYRILLIC_SUPPLEMENTARY</c></summary>
    CyrillicSupplementary = 97,
    /// <summary><c>UBLOCK_TAGALOG</c></summary>
    Tagalog = 98,
    /// <summary><c>UBLOCK_HANUNOO</c></summary>
    Hanunoo = 99,
    /// <summary><c>UBLOCK_BUHID</c></summary>
    Buhid = 100,
    /// <summary><c>UBLOCK_TAGBANWA</c></summary>
    Tagbanwa = 101,
    /// <summary><c>UBLOCK_MISCELLANEOUS_MATHEMATICAL_SYMBOLS_A</c></summary>
    MiscellaneousMathematicalSymbolsA = 102,
    /// <summary><c>UBLOCK_SUPPLEMENTAL_ARROWS_A</c></summary>
    SupplementalArrowsA = 103,
    /// <summary><c>UBLOCK_SUPPLEMENTAL_ARROWS_B</c></summary>
    SupplementalArrowsB = 104,
    /// <summary><c>UBLOCK_MISCELLANEOUS_MATHEMATICAL_SYMBOLS_B</c></summary>
    MiscellaneousMathematicalSymbolsB = 105,
    /// <summary><c>UBLOCK_SUPPLEMENTAL_MATHEMATICAL_OPERATORS</c></summary>
    SupplementalMathematicalOperators = 106,
    /// <summary><c>UBLOCK_KATAKANA_PHONETIC_EXTENSIONS</c></summary>
    KatakanaPhoneticExtensions = 107,
    /// <summary><c>UBLOCK_VARIATION_SELECTORS</c></summary>
    VariationSelectors = 108,
    /// <summary><c>UBLOCK_SUPPLEMENTARY_PRIVATE_USE_AREA_A</c></summary>
    SupplementaryPrivateUseAreaA = 109,
    /// <summary><c>UBLOCK_SUPPLEMENTARY_PRIVATE_USE_AREA_B</c></summary>
    SupplementaryPrivateUseAreaB = 110,
    /// <summary><c>UBLOCK_LIMBU</c></summary>
    Limbu = 111,
    /// <summary><c>UBLOCK_TAI_LE</c></summary>
    TaiLe = 112,
    /// <summary><c>UBLOCK_KHMER_SYMBOLS</c></summary>
    KhmerSymbols = 113,
    /// <summary><c>UBLOCK_PHONETIC_EXTENSIONS</c></summary>
    PhoneticExtensions = 114,
    /// <summary><c>UBLOCK_MISCELLANEOUS_SYMBOLS_AND_ARROWS</c></summary>
    MiscellaneousSymbolsAndArrows = 115,
    /// <summary><c>UBLOCK_YIJING_HEXAGRAM_SYMBOLS</c></summary>
    YijingHexagramSymbols = 116,
    /// <summary><c>UBLOCK_LINEAR_B_SYLLABARY</c></summary>
    LinearBSyllabary = 117,
    /// <summary><c>UBLOCK_LINEAR_B_IDEOGRAMS</c></summary>
    LinearBIdeograms = 118,
    /// <summary><c>UBLOCK_AEGEAN_NUMBERS</c></summary>
    AegeanNumbers = 119,
    /// <summary><c>UBLOCK_UGARITIC</c></summary>
    Ugaritic = 120,
    /// <summary><c>UBLOCK_SHAVIAN</c></summary>
    Shavian = 121,
    /// <summary><c>UBLOCK_OSMANYA</c></summary>
    Osmanya = 122,
    /// <summary><c>UBLOCK_CYPRIOT_SYLLABARY</c></summary>
    CypriotSyllabary = 123,
    /// <summary><c>UBLOCK_TAI_XUAN_JING_SYMBOLS</c></summary>
    TaiXuanJingSymbols = 124,
    /// <summary><c>UBLOCK_VARIATION_SELECTORS_SUPPLEMENT</c></summary>
    VariationSelectorsSupplement = 125,
    /// <summary><c>UBLOCK_ANCIENT_GREEK_MUSICAL_NOTATION</c></summary>
    AncientGreekMusicalNotation = 126,
    /// <summary><c>UBLOCK_ANCIENT_GREEK_NUMBERS</c></summary>
    AncientGreekNumbers = 127,
    /// <summary><c>UBLOCK_ARABIC_SUPPLEMENT</c></summary>
    ArabicSupplement = 128,
    /// <summary><c>UBLOCK_BUGINESE</c></summary>
    Buginese = 129,
    /// <summary><c>UBLOCK_CJK_STROKES</c></summary>
    CjkStrokes = 130,
    /// <summary><c>UBLOCK_COMBINING_DIACRITICAL_MARKS_SUPPLEMENT</c></summary>
    CombiningDiacriticalMarksSupplement = 131,
    /// <summary><c>UBLOCK_COPTIC</c></summary>
    Coptic = 132,
    /// <summary><c>UBLOCK_ETHIOPIC_EXTENDED</c></summary>
    EthiopicExtended = 133,
    /// <summary><c>UBLOCK_ETHIOPIC_SUPPLEMENT</c></summary>
    EthiopicSupplement = 134,
    /// <summary><c>UBLOCK_GEORGIAN_SUPPLEMENT</c></summary>
    GeorgianSupplement = 135,
    /// <summary><c>UBLOCK_GLAGOLITIC</c></summary>
    Glagolitic = 136,
    /// <summary><c>UBLOCK_KHAROSHTHI</c></summary>
    Kharoshthi = 137,
    /// <summary><c>UBLOCK_MODIFIER_TONE_LETTERS</c></summary>
    ModifierToneLetters = 138,
    /// <summary><c>UBLOCK_NEW_TAI_LUE</c></summary>
    NewTaiLue = 139,
    /// <summary><c>UBLOCK_OLD_PERSIAN</c></summary>
    OldPersian = 140,
    /// <summary><c>UBLOCK_PHONETIC_EXTENSIONS_SUPPLEMENT</c></summary>
    PhoneticExtensionsSupplement = 141,
    /// <summary><c>UBLOCK_SUPPLEMENTAL_PUNCTUATION</c></summary>
    SupplementalPunctuation = 142,
    /// <summary><c>UBLOCK_SYLOTI_NAGRI</c></summary>
    SylotiNagri = 143,
    /// <summary><c>UBLOCK_TIFINAGH</c></summary>
    Tifinagh = 144,
    /// <summary><c>UBLOCK_VERTICAL_FORMS</c></summary>
    VerticalForms = 145,
    /// <summary><c>UBLOCK_NKO</c></summary>
    Nko = 146,
    /// <summary><c>UBLOCK_BALINESE</c></summary>
    Balinese = 147,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_C</c></summary>
    LatinExtendedC = 148,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_D</c></summary>
    LatinExtendedD = 149,
    /// <summary><c>UBLOCK_PHAGS_PA</c></summary>
    PhagsPa = 150,
    /// <summary><c>UBLOCK_PHOENICIAN</c></summary>
    Phoenician = 151,
    /// <summary><c>UBLOCK_CUNEIFORM</c></summary>
    Cuneiform = 152,
    /// <summary><c>UBLOCK_CUNEIFORM_NUMBERS_AND_PUNCTUATION</c></summary>
    CuneiformNumbersAndPunctuation = 153,
    /// <summary><c>UBLOCK_COUNTING_ROD_NUMERALS</c></summary>
    CountingRodNumerals = 154,
    /// <summary><c>UBLOCK_SUNDANESE</c></summary>
    Sundanese = 155,
    /// <summary><c>UBLOCK_LEPCHA</c></summary>
    Lepcha = 156,
    /// <summary><c>UBLOCK_OL_CHIKI</c></summary>
    OlChiki = 157,
    /// <summary><c>UBLOCK_CYRILLIC_EXTENDED_A</c></summary>
    CyrillicExtendedA = 158,
    /// <summary><c>UBLOCK_VAI</c></summary>
    Vai = 159,
    /// <summary><c>UBLOCK_CYRILLIC_EXTENDED_B</c></summary>
    CyrillicExtendedB = 160,
    /// <summary><c>UBLOCK_SAURASHTRA</c></summary>
    Saurashtra = 161,
    /// <summary><c>UBLOCK_KAYAH_LI</c></summary>
    KayahLi = 162,
    /// <summary><c>UBLOCK_REJANG</c></summary>
    Rejang = 163,
    /// <summary><c>UBLOCK_CHAM</c></summary>
    Cham = 164,
    /// <summary><c>UBLOCK_ANCIENT_SYMBOLS</c></summary>
    AncientSymbols = 165,
    /// <summary><c>UBLOCK_PHAISTOS_DISC</c></summary>
    PhaistosDisc = 166,
    /// <summary><c>UBLOCK_LYCIAN</c></summary>
    Lycian = 167,
    /// <summary><c>UBLOCK_CARIAN</c></summary>
    Carian = 168,
    /// <summary><c>UBLOCK_LYDIAN</c></summary>
    Lydian = 169,
    /// <summary><c>UBLOCK_MAHJONG_TILES</c></summary>
    MahjongTiles = 170,
    /// <summary><c>UBLOCK_DOMINO_TILES</c></summary>
    DominoTiles = 171,
    /// <summary><c>UBLOCK_SAMARITAN</c></summary>
    Samaritan = 172,
    /// <summary><c>UBLOCK_UNIFIED_CANADIAN_ABORIGINAL_SYLLABICS_EXTENDED</c></summary>
    UnifiedCanadianAboriginalSyllabicsExtended = 173,
    /// <summary><c>UBLOCK_TAI_THAM</c></summary>
    TaiTham = 174,
    /// <summary><c>UBLOCK_VEDIC_EXTENSIONS</c></summary>
    VedicExtensions = 175,
    /// <summary><c>UBLOCK_LISU</c></summary>
    Lisu = 176,
    /// <summary><c>UBLOCK_BAMUM</c></summary>
    Bamum = 177,
    /// <summary><c>UBLOCK_COMMON_INDIC_NUMBER_FORMS</c></summary>
    CommonIndicNumberForms = 178,
    /// <summary><c>UBLOCK_DEVANAGARI_EXTENDED</c></summary>
    DevanagariExtended = 179,
    /// <summary><c>UBLOCK_HANGUL_JAMO_EXTENDED_A</c></summary>
    HangulJamoExtendedA = 180,
    /// <summary><c>UBLOCK_JAVANESE</c></summary>
    Javanese = 181,
    /// <summary><c>UBLOCK_MYANMAR_EXTENDED_A</c></summary>
    MyanmarExtendedA = 182,
    /// <summary><c>UBLOCK_TAI_VIET</c></summary>
    TaiViet = 183,
    /// <summary><c>UBLOCK_MEETEI_MAYEK</c></summary>
    MeeteiMayek = 184,
    /// <summary><c>UBLOCK_HANGUL_JAMO_EXTENDED_B</c></summary>
    HangulJamoExtendedB = 185,
    /// <summary><c>UBLOCK_IMPERIAL_ARAMAIC</c></summary>
    ImperialAramaic = 186,
    /// <summary><c>UBLOCK_OLD_SOUTH_ARABIAN</c></summary>
    OldSouthArabian = 187,
    /// <summary><c>UBLOCK_AVESTAN</c></summary>
    Avestan = 188,
    /// <summary><c>UBLOCK_INSCRIPTIONAL_PARTHIAN</c></summary>
    InscriptionalParthian = 189,
    /// <summary><c>UBLOCK_INSCRIPTIONAL_PAHLAVI</c></summary>
    InscriptionalPahlavi = 190,
    /// <summary><c>UBLOCK_OLD_TURKIC</c></summary>
    OldTurkic = 191,
    /// <summary><c>UBLOCK_RUMI_NUMERAL_SYMBOLS</c></summary>
    RumiNumeralSymbols = 192,
    /// <summary><c>UBLOCK_KAITHI</c></summary>
    Kaithi = 193,
    /// <summary><c>UBLOCK_EGYPTIAN_HIEROGLYPHS</c></summary>
    EgyptianHieroglyphs = 194,
    /// <summary><c>UBLOCK_ENCLOSED_ALPHANUMERIC_SUPPLEMENT</c></summary>
    EnclosedAlphanumericSupplement = 195,
    /// <summary><c>UBLOCK_ENCLOSED_IDEOGRAPHIC_SUPPLEMENT</c></summary>
    EnclosedIdeographicSupplement = 196,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_C</c></summary>
    CjkUnifiedIdeographsExtensionC = 197,
    /// <summary><c>UBLOCK_MANDAIC</c></summary>
    Mandaic = 198,
    /// <summary><c>UBLOCK_BATAK</c></summary>
    Batak = 199,
    /// <summary><c>UBLOCK_ETHIOPIC_EXTENDED_A</c></summary>
    EthiopicExtendedA = 200,
    /// <summary><c>UBLOCK_BRAHMI</c></summary>
    Brahmi = 201,
    /// <summary><c>UBLOCK_BAMUM_SUPPLEMENT</c></summary>
    BamumSupplement = 202,
    /// <summary><c>UBLOCK_KANA_SUPPLEMENT</c></summary>
    KanaSupplement = 203,
    /// <summary><c>UBLOCK_PLAYING_CARDS</c></summary>
    PlayingCards = 204,
    /// <summary><c>UBLOCK_MISCELLANEOUS_SYMBOLS_AND_PICTOGRAPHS</c></summary>
    MiscellaneousSymbolsAndPictographs = 205,
    /// <summary><c>UBLOCK_EMOTICONS</c></summary>
    Emoticons = 206,
    /// <summary><c>UBLOCK_TRANSPORT_AND_MAP_SYMBOLS</c></summary>
    TransportAndMapSymbols = 207,
    /// <summary><c>UBLOCK_ALCHEMICAL_SYMBOLS</c></summary>
    AlchemicalSymbols = 208,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_D</c></summary>
    CjkUnifiedIdeographsExtensionD = 209,
    /// <summary><c>UBLOCK_ARABIC_EXTENDED_A</c></summary>
    ArabicExtendedA = 210,
    /// <summary><c>UBLOCK_ARABIC_MATHEMATICAL_ALPHABETIC_SYMBOLS</c></summary>
    ArabicMathematicalAlphabeticSymbols = 211,
    /// <summary><c>UBLOCK_CHAKMA</c></summary>
    Chakma = 212,
    /// <summary><c>UBLOCK_MEETEI_MAYEK_EXTENSIONS</c></summary>
    MeeteiMayekExtensions = 213,
    /// <summary><c>UBLOCK_MEROITIC_CURSIVE</c></summary>
    MeroiticCursive = 214,
    /// <summary><c>UBLOCK_MEROITIC_HIEROGLYPHS</c></summary>
    MeroiticHieroglyphs = 215,
    /// <summary><c>UBLOCK_MIAO</c></summary>
    Miao = 216,
    /// <summary><c>UBLOCK_SHARADA</c></summary>
    Sharada = 217,
    /// <summary><c>UBLOCK_SORA_SOMPENG</c></summary>
    SoraSompeng = 218,
    /// <summary><c>UBLOCK_SUNDANESE_SUPPLEMENT</c></summary>
    SundaneseSupplement = 219,
    /// <summary><c>UBLOCK_TAKRI</c></summary>
    Takri = 220,
    /// <summary><c>UBLOCK_BASSA_VAH</c></summary>
    BassaVah = 221,
    /// <summary><c>UBLOCK_CAUCASIAN_ALBANIAN</c></summary>
    CaucasianAlbanian = 222,
    /// <summary><c>UBLOCK_COPTIC_EPACT_NUMBERS</c></summary>
    CopticEpactNumbers = 223,
    /// <summary><c>UBLOCK_COMBINING_DIACRITICAL_MARKS_EXTENDED</c></summary>
    CombiningDiacriticalMarksExtended = 224,
    /// <summary><c>UBLOCK_DUPLOYAN</c></summary>
    Duployan = 225,
    /// <summary><c>UBLOCK_ELBASAN</c></summary>
    Elbasan = 226,
    /// <summary><c>UBLOCK_GEOMETRIC_SHAPES_EXTENDED</c></summary>
    GeometricShapesExtended = 227,
    /// <summary><c>UBLOCK_GRANTHA</c></summary>
    Grantha = 228,
    /// <summary><c>UBLOCK_KHOJKI</c></summary>
    Khojki = 229,
    /// <summary><c>UBLOCK_KHUDAWADI</c></summary>
    Khudawadi = 230,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_E</c></summary>
    LatinExtendedE = 231,
    /// <summary><c>UBLOCK_LINEAR_A</c></summary>
    LinearA = 232,
    /// <summary><c>UBLOCK_MAHAJANI</c></summary>
    Mahajani = 233,
    /// <summary><c>UBLOCK_MANICHAEAN</c></summary>
    Manichaean = 234,
    /// <summary><c>UBLOCK_MENDE_KIKAKUI</c></summary>
    MendeKikakui = 235,
    /// <summary><c>UBLOCK_MODI</c></summary>
    Modi = 236,
    /// <summary><c>UBLOCK_MRO</c></summary>
    Mro = 237,
    /// <summary><c>UBLOCK_MYANMAR_EXTENDED_B</c></summary>
    MyanmarExtendedB = 238,
    /// <summary><c>UBLOCK_NABATAEAN</c></summary>
    Nabataean = 239,
    /// <summary><c>UBLOCK_OLD_NORTH_ARABIAN</c></summary>
    OldNorthArabian = 240,
    /// <summary><c>UBLOCK_OLD_PERMIC</c></summary>
    OldPermic = 241,
    /// <summary><c>UBLOCK_ORNAMENTAL_DINGBATS</c></summary>
    OrnamentalDingbats = 242,
    /// <summary><c>UBLOCK_PAHAWH_HMONG</c></summary>
    PahawhHmong = 243,
    /// <summary><c>UBLOCK_PALMYRENE</c></summary>
    Palmyrene = 244,
    /// <summary><c>UBLOCK_PAU_CIN_HAU</c></summary>
    PauCinHau = 245,
    /// <summary><c>UBLOCK_PSALTER_PAHLAVI</c></summary>
    PsalterPahlavi = 246,
    /// <summary><c>UBLOCK_SHORTHAND_FORMAT_CONTROLS</c></summary>
    ShorthandFormatControls = 247,
    /// <summary><c>UBLOCK_SIDDHAM</c></summary>
    Siddham = 248,
    /// <summary><c>UBLOCK_SINHALA_ARCHAIC_NUMBERS</c></summary>
    SinhalaArchaicNumbers = 249,
    /// <summary><c>UBLOCK_SUPPLEMENTAL_ARROWS_C</c></summary>
    SupplementalArrowsC = 250,
    /// <summary><c>UBLOCK_TIRHUTA</c></summary>
    Tirhuta = 251,
    /// <summary><c>UBLOCK_WARANG_CITI</c></summary>
    WarangCiti = 252,
    /// <summary><c>UBLOCK_AHOM</c></summary>
    Ahom = 253,
    /// <summary><c>UBLOCK_ANATOLIAN_HIEROGLYPHS</c></summary>
    AnatolianHieroglyphs = 254,
    /// <summary><c>UBLOCK_CHEROKEE_SUPPLEMENT</c></summary>
    CherokeeSupplement = 255,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_E</c></summary>
    CjkUnifiedIdeographsExtensionE = 256,
    /// <summary><c>UBLOCK_EARLY_DYNASTIC_CUNEIFORM</c></summary>
    EarlyDynasticCuneiform = 257,
    /// <summary><c>UBLOCK_HATRAN</c></summary>
    Hatran = 258,
    /// <summary><c>UBLOCK_MULTANI</c></summary>
    Multani = 259,
    /// <summary><c>UBLOCK_OLD_HUNGARIAN</c></summary>
    OldHungarian = 260,
    /// <summary><c>UBLOCK_SUPPLEMENTAL_SYMBOLS_AND_PICTOGRAPHS</c></summary>
    SupplementalSymbolsAndPictographs = 261,
    /// <summary><c>UBLOCK_SUTTON_SIGNWRITING</c></summary>
    SuttonSignwriting = 262,
    /// <summary><c>UBLOCK_ADLAM</c></summary>
    Adlam = 263,
    /// <summary><c>UBLOCK_BHAIKSUKI</c></summary>
    Bhaiksuki = 264,
    /// <summary><c>UBLOCK_CYRILLIC_EXTENDED_C</c></summary>
    CyrillicExtendedC = 265,
    /// <summary><c>UBLOCK_GLAGOLITIC_SUPPLEMENT</c></summary>
    GlagoliticSupplement = 266,
    /// <summary><c>UBLOCK_IDEOGRAPHIC_SYMBOLS_AND_PUNCTUATION</c></summary>
    IdeographicSymbolsAndPunctuation = 267,
    /// <summary><c>UBLOCK_MARCHEN</c></summary>
    Marchen = 268,
    /// <summary><c>UBLOCK_MONGOLIAN_SUPPLEMENT</c></summary>
    MongolianSupplement = 269,
    /// <summary><c>UBLOCK_NEWA</c></summary>
    Newa = 270,
    /// <summary><c>UBLOCK_OSAGE</c></summary>
    Osage = 271,
    /// <summary><c>UBLOCK_TANGUT</c></summary>
    Tangut = 272,
    /// <summary><c>UBLOCK_TANGUT_COMPONENTS</c></summary>
    TangutComponents = 273,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_F</c></summary>
    CjkUnifiedIdeographsExtensionF = 274,
    /// <summary><c>UBLOCK_KANA_EXTENDED_A</c></summary>
    KanaExtendedA = 275,
    /// <summary><c>UBLOCK_MASARAM_GONDI</c></summary>
    MasaramGondi = 276,
    /// <summary><c>UBLOCK_NUSHU</c></summary>
    Nushu = 277,
    /// <summary><c>UBLOCK_SOYOMBO</c></summary>
    Soyombo = 278,
    /// <summary><c>UBLOCK_SYRIAC_SUPPLEMENT</c></summary>
    SyriacSupplement = 279,
    /// <summary><c>UBLOCK_ZANABAZAR_SQUARE</c></summary>
    ZanabazarSquare = 280,
    /// <summary><c>UBLOCK_CHESS_SYMBOLS</c></summary>
    ChessSymbols = 281,
    /// <summary><c>UBLOCK_DOGRA</c></summary>
    Dogra = 282,
    /// <summary><c>UBLOCK_GEORGIAN_EXTENDED</c></summary>
    GeorgianExtended = 283,
    /// <summary><c>UBLOCK_GUNJALA_GONDI</c></summary>
    GunjalaGondi = 284,
    /// <summary><c>UBLOCK_HANIFI_ROHINGYA</c></summary>
    HanifiRohingya = 285,
    /// <summary><c>UBLOCK_INDIC_SIYAQ_NUMBERS</c></summary>
    IndicSiyaqNumbers = 286,
    /// <summary><c>UBLOCK_MAKASAR</c></summary>
    Makasar = 287,
    /// <summary><c>UBLOCK_MAYAN_NUMERALS</c></summary>
    MayanNumerals = 288,
    /// <summary><c>UBLOCK_MEDEFAIDRIN</c></summary>
    Medefaidrin = 289,
    /// <summary><c>UBLOCK_OLD_SOGDIAN</c></summary>
    OldSogdian = 290,
    /// <summary><c>UBLOCK_SOGDIAN</c></summary>
    Sogdian = 291,
    /// <summary><c>UBLOCK_EGYPTIAN_HIEROGLYPH_FORMAT_CONTROLS</c></summary>
    EgyptianHieroglyphFormatControls = 292,
    /// <summary><c>UBLOCK_ELYMAIC</c></summary>
    Elymaic = 293,
    /// <summary><c>UBLOCK_NANDINAGARI</c></summary>
    Nandinagari = 294,
    /// <summary><c>UBLOCK_NYIAKENG_PUACHUE_HMONG</c></summary>
    NyiakengPuachueHmong = 295,
    /// <summary><c>UBLOCK_OTTOMAN_SIYAQ_NUMBERS</c></summary>
    OttomanSiyaqNumbers = 296,
    /// <summary><c>UBLOCK_SMALL_KANA_EXTENSION</c></summary>
    SmallKanaExtension = 297,
    /// <summary><c>UBLOCK_SYMBOLS_AND_PICTOGRAPHS_EXTENDED_A</c></summary>
    SymbolsAndPictographsExtendedA = 298,
    /// <summary><c>UBLOCK_TAMIL_SUPPLEMENT</c></summary>
    TamilSupplement = 299,
    /// <summary><c>UBLOCK_WANCHO</c></summary>
    Wancho = 300,
    /// <summary><c>UBLOCK_CHORASMIAN</c></summary>
    Chorasmian = 301,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_G</c></summary>
    CjkUnifiedIdeographsExtensionG = 302,
    /// <summary><c>UBLOCK_DIVES_AKURU</c></summary>
    DivesAkuru = 303,
    /// <summary><c>UBLOCK_KHITAN_SMALL_SCRIPT</c></summary>
    KhitanSmallScript = 304,
    /// <summary><c>UBLOCK_LISU_SUPPLEMENT</c></summary>
    LisuSupplement = 305,
    /// <summary><c>UBLOCK_SYMBOLS_FOR_LEGACY_COMPUTING</c></summary>
    SymbolsForLegacyComputing = 306,
    /// <summary><c>UBLOCK_TANGUT_SUPPLEMENT</c></summary>
    TangutSupplement = 307,
    /// <summary><c>UBLOCK_YEZIDI</c></summary>
    Yezidi = 308,
    /// <summary><c>UBLOCK_ARABIC_EXTENDED_B</c></summary>
    ArabicExtendedB = 309,
    /// <summary><c>UBLOCK_CYPRO_MINOAN</c></summary>
    CyproMinoan = 310,
    /// <summary><c>UBLOCK_ETHIOPIC_EXTENDED_B</c></summary>
    EthiopicExtendedB = 311,
    /// <summary><c>UBLOCK_KANA_EXTENDED_B</c></summary>
    KanaExtendedB = 312,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_F</c></summary>
    LatinExtendedF = 313,
    /// <summary><c>UBLOCK_LATIN_EXTENDED_G</c></summary>
    LatinExtendedG = 314,
    /// <summary><c>UBLOCK_OLD_UYGHUR</c></summary>
    OldUyghur = 315,
    /// <summary><c>UBLOCK_TANGSA</c></summary>
    Tangsa = 316,
    /// <summary><c>UBLOCK_TOTO</c></summary>
    Toto = 317,
    /// <summary><c>UBLOCK_UNIFIED_CANADIAN_ABORIGINAL_SYLLABICS_EXTENDED_A</c></summary>
    UnifiedCanadianAboriginalSyllabicsExtendedA = 318,
    /// <summary><c>UBLOCK_VITHKUQI</c></summary>
    Vithkuqi = 319,
    /// <summary><c>UBLOCK_ZNAMENNY_MUSICAL_NOTATION</c></summary>
    ZnamennyMusicalNotation = 320,
    /// <summary><c>UBLOCK_ARABIC_EXTENDED_C</c></summary>
    ArabicExtendedC = 321,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_H</c></summary>
    CjkUnifiedIdeographsExtensionH = 322,
    /// <summary><c>UBLOCK_CYRILLIC_EXTENDED_D</c></summary>
    CyrillicExtendedD = 323,
    /// <summary><c>UBLOCK_DEVANAGARI_EXTENDED_A</c></summary>
    DevanagariExtendedA = 324,
    /// <summary><c>UBLOCK_KAKTOVIK_NUMERALS</c></summary>
    KaktovikNumerals = 325,
    /// <summary><c>UBLOCK_KAWI</c></summary>
    Kawi = 326,
    /// <summary><c>UBLOCK_NAG_MUNDARI</c></summary>
    NagMundari = 327,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_I</c></summary>
    CjkUnifiedIdeographsExtensionI = 328,
    /// <summary><c>UBLOCK_EGYPTIAN_HIEROGLYPHS_EXTENDED_A</c></summary>
    EgyptianHieroglyphsExtendedA = 329,
    /// <summary><c>UBLOCK_GARAY</c></summary>
    Garay = 330,
    /// <summary><c>UBLOCK_GURUNG_KHEMA</c></summary>
    GurungKhema = 331,
    /// <summary><c>UBLOCK_KIRAT_RAI</c></summary>
    KiratRai = 332,
    /// <summary><c>UBLOCK_MYANMAR_EXTENDED_C</c></summary>
    MyanmarExtendedC = 333,
    /// <summary><c>UBLOCK_OL_ONAL</c></summary>
    OlOnal = 334,
    /// <summary><c>UBLOCK_SUNUWAR</c></summary>
    Sunuwar = 335,
    /// <summary><c>UBLOCK_SYMBOLS_FOR_LEGACY_COMPUTING_SUPPLEMENT</c></summary>
    SymbolsForLegacyComputingSupplement = 336,
    /// <summary><c>UBLOCK_TODHRI</c></summary>
    Todhri = 337,
    /// <summary><c>UBLOCK_TULU_TIGALARI</c></summary>
    TuluTigalari = 338,
    /// <summary><c>UBLOCK_BERIA_ERFE</c></summary>
    BeriaErfe = 339,
    /// <summary><c>UBLOCK_CJK_UNIFIED_IDEOGRAPHS_EXTENSION_J</c></summary>
    CjkUnifiedIdeographsExtensionJ = 340,
    /// <summary><c>UBLOCK_MISCELLANEOUS_SYMBOLS_SUPPLEMENT</c></summary>
    MiscellaneousSymbolsSupplement = 341,
    /// <summary><c>UBLOCK_SHARADA_SUPPLEMENT</c></summary>
    SharadaSupplement = 342,
    /// <summary><c>UBLOCK_SIDETIC</c></summary>
    Sidetic = 343,
    /// <summary><c>UBLOCK_TAI_YO</c></summary>
    TaiYo = 344,
    /// <summary><c>UBLOCK_TANGUT_COMPONENTS_SUPPLEMENT</c></summary>
    TangutComponentsSupplement = 345,
    /// <summary><c>UBLOCK_TOLONG_SIKI</c></summary>
    TolongSiki = 346,
    /// <summary><c>UBLOCK_COUNT</c></summary>
    Count = 347,
    /// <summary><c>UBLOCK_INVALID_CODE</c></summary>
    InvalidCode = -1,
}
