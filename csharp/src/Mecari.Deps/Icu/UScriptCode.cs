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

// ICU enum UScriptCode from ICU 78 unicode/uscript.h; numeric values are identical to ICU's.
// Member names are the ICU constant names without the "USCRIPT_" prefix, in PascalCase.

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UScriptCode</c>.</summary>
public enum UScriptCode : int
{
    /// <summary><c>USCRIPT_INVALID_CODE</c></summary>
    InvalidCode = -1,
    /// <summary><c>USCRIPT_COMMON</c></summary>
    Common = 0,
    /// <summary><c>USCRIPT_INHERITED</c></summary>
    Inherited = 1,
    /// <summary><c>USCRIPT_ARABIC</c></summary>
    Arabic = 2,
    /// <summary><c>USCRIPT_ARMENIAN</c></summary>
    Armenian = 3,
    /// <summary><c>USCRIPT_BENGALI</c></summary>
    Bengali = 4,
    /// <summary><c>USCRIPT_BOPOMOFO</c></summary>
    Bopomofo = 5,
    /// <summary><c>USCRIPT_CHEROKEE</c></summary>
    Cherokee = 6,
    /// <summary><c>USCRIPT_COPTIC</c></summary>
    Coptic = 7,
    /// <summary><c>USCRIPT_CYRILLIC</c></summary>
    Cyrillic = 8,
    /// <summary><c>USCRIPT_DESERET</c></summary>
    Deseret = 9,
    /// <summary><c>USCRIPT_DEVANAGARI</c></summary>
    Devanagari = 10,
    /// <summary><c>USCRIPT_ETHIOPIC</c></summary>
    Ethiopic = 11,
    /// <summary><c>USCRIPT_GEORGIAN</c></summary>
    Georgian = 12,
    /// <summary><c>USCRIPT_GOTHIC</c></summary>
    Gothic = 13,
    /// <summary><c>USCRIPT_GREEK</c></summary>
    Greek = 14,
    /// <summary><c>USCRIPT_GUJARATI</c></summary>
    Gujarati = 15,
    /// <summary><c>USCRIPT_GURMUKHI</c></summary>
    Gurmukhi = 16,
    /// <summary><c>USCRIPT_HAN</c></summary>
    Han = 17,
    /// <summary><c>USCRIPT_HANGUL</c></summary>
    Hangul = 18,
    /// <summary><c>USCRIPT_HEBREW</c></summary>
    Hebrew = 19,
    /// <summary><c>USCRIPT_HIRAGANA</c></summary>
    Hiragana = 20,
    /// <summary><c>USCRIPT_KANNADA</c></summary>
    Kannada = 21,
    /// <summary><c>USCRIPT_KATAKANA</c></summary>
    Katakana = 22,
    /// <summary><c>USCRIPT_KHMER</c></summary>
    Khmer = 23,
    /// <summary><c>USCRIPT_LAO</c></summary>
    Lao = 24,
    /// <summary><c>USCRIPT_LATIN</c></summary>
    Latin = 25,
    /// <summary><c>USCRIPT_MALAYALAM</c></summary>
    Malayalam = 26,
    /// <summary><c>USCRIPT_MONGOLIAN</c></summary>
    Mongolian = 27,
    /// <summary><c>USCRIPT_MYANMAR</c></summary>
    Myanmar = 28,
    /// <summary><c>USCRIPT_OGHAM</c></summary>
    Ogham = 29,
    /// <summary><c>USCRIPT_OLD_ITALIC</c></summary>
    OldItalic = 30,
    /// <summary><c>USCRIPT_ORIYA</c></summary>
    Oriya = 31,
    /// <summary><c>USCRIPT_RUNIC</c></summary>
    Runic = 32,
    /// <summary><c>USCRIPT_SINHALA</c></summary>
    Sinhala = 33,
    /// <summary><c>USCRIPT_SYRIAC</c></summary>
    Syriac = 34,
    /// <summary><c>USCRIPT_TAMIL</c></summary>
    Tamil = 35,
    /// <summary><c>USCRIPT_TELUGU</c></summary>
    Telugu = 36,
    /// <summary><c>USCRIPT_THAANA</c></summary>
    Thaana = 37,
    /// <summary><c>USCRIPT_THAI</c></summary>
    Thai = 38,
    /// <summary><c>USCRIPT_TIBETAN</c></summary>
    Tibetan = 39,
    /// <summary><c>USCRIPT_CANADIAN_ABORIGINAL</c></summary>
    CanadianAboriginal = 40,
    /// <summary><c>USCRIPT_UCAS</c></summary>
    Ucas = 40,
    /// <summary><c>USCRIPT_YI</c></summary>
    Yi = 41,
    /// <summary><c>USCRIPT_TAGALOG</c></summary>
    Tagalog = 42,
    /// <summary><c>USCRIPT_HANUNOO</c></summary>
    Hanunoo = 43,
    /// <summary><c>USCRIPT_BUHID</c></summary>
    Buhid = 44,
    /// <summary><c>USCRIPT_TAGBANWA</c></summary>
    Tagbanwa = 45,
    /// <summary><c>USCRIPT_BRAILLE</c></summary>
    Braille = 46,
    /// <summary><c>USCRIPT_CYPRIOT</c></summary>
    Cypriot = 47,
    /// <summary><c>USCRIPT_LIMBU</c></summary>
    Limbu = 48,
    /// <summary><c>USCRIPT_LINEAR_B</c></summary>
    LinearB = 49,
    /// <summary><c>USCRIPT_OSMANYA</c></summary>
    Osmanya = 50,
    /// <summary><c>USCRIPT_SHAVIAN</c></summary>
    Shavian = 51,
    /// <summary><c>USCRIPT_TAI_LE</c></summary>
    TaiLe = 52,
    /// <summary><c>USCRIPT_UGARITIC</c></summary>
    Ugaritic = 53,
    /// <summary><c>USCRIPT_KATAKANA_OR_HIRAGANA</c></summary>
    KatakanaOrHiragana = 54,
    /// <summary><c>USCRIPT_BUGINESE</c></summary>
    Buginese = 55,
    /// <summary><c>USCRIPT_GLAGOLITIC</c></summary>
    Glagolitic = 56,
    /// <summary><c>USCRIPT_KHAROSHTHI</c></summary>
    Kharoshthi = 57,
    /// <summary><c>USCRIPT_SYLOTI_NAGRI</c></summary>
    SylotiNagri = 58,
    /// <summary><c>USCRIPT_NEW_TAI_LUE</c></summary>
    NewTaiLue = 59,
    /// <summary><c>USCRIPT_TIFINAGH</c></summary>
    Tifinagh = 60,
    /// <summary><c>USCRIPT_OLD_PERSIAN</c></summary>
    OldPersian = 61,
    /// <summary><c>USCRIPT_BALINESE</c></summary>
    Balinese = 62,
    /// <summary><c>USCRIPT_BATAK</c></summary>
    Batak = 63,
    /// <summary><c>USCRIPT_BLISSYMBOLS</c></summary>
    Blissymbols = 64,
    /// <summary><c>USCRIPT_BRAHMI</c></summary>
    Brahmi = 65,
    /// <summary><c>USCRIPT_CHAM</c></summary>
    Cham = 66,
    /// <summary><c>USCRIPT_CIRTH</c></summary>
    Cirth = 67,
    /// <summary><c>USCRIPT_OLD_CHURCH_SLAVONIC_CYRILLIC</c></summary>
    OldChurchSlavonicCyrillic = 68,
    /// <summary><c>USCRIPT_DEMOTIC_EGYPTIAN</c></summary>
    DemoticEgyptian = 69,
    /// <summary><c>USCRIPT_HIERATIC_EGYPTIAN</c></summary>
    HieraticEgyptian = 70,
    /// <summary><c>USCRIPT_EGYPTIAN_HIEROGLYPHS</c></summary>
    EgyptianHieroglyphs = 71,
    /// <summary><c>USCRIPT_KHUTSURI</c></summary>
    Khutsuri = 72,
    /// <summary><c>USCRIPT_SIMPLIFIED_HAN</c></summary>
    SimplifiedHan = 73,
    /// <summary><c>USCRIPT_TRADITIONAL_HAN</c></summary>
    TraditionalHan = 74,
    /// <summary><c>USCRIPT_PAHAWH_HMONG</c></summary>
    PahawhHmong = 75,
    /// <summary><c>USCRIPT_OLD_HUNGARIAN</c></summary>
    OldHungarian = 76,
    /// <summary><c>USCRIPT_HARAPPAN_INDUS</c></summary>
    HarappanIndus = 77,
    /// <summary><c>USCRIPT_JAVANESE</c></summary>
    Javanese = 78,
    /// <summary><c>USCRIPT_KAYAH_LI</c></summary>
    KayahLi = 79,
    /// <summary><c>USCRIPT_LATIN_FRAKTUR</c></summary>
    LatinFraktur = 80,
    /// <summary><c>USCRIPT_LATIN_GAELIC</c></summary>
    LatinGaelic = 81,
    /// <summary><c>USCRIPT_LEPCHA</c></summary>
    Lepcha = 82,
    /// <summary><c>USCRIPT_LINEAR_A</c></summary>
    LinearA = 83,
    /// <summary><c>USCRIPT_MANDAIC</c></summary>
    Mandaic = 84,
    /// <summary><c>USCRIPT_MANDAEAN</c></summary>
    Mandaean = 84,
    /// <summary><c>USCRIPT_MAYAN_HIEROGLYPHS</c></summary>
    MayanHieroglyphs = 85,
    /// <summary><c>USCRIPT_MEROITIC_HIEROGLYPHS</c></summary>
    MeroiticHieroglyphs = 86,
    /// <summary><c>USCRIPT_MEROITIC</c></summary>
    Meroitic = 86,
    /// <summary><c>USCRIPT_NKO</c></summary>
    Nko = 87,
    /// <summary><c>USCRIPT_ORKHON</c></summary>
    Orkhon = 88,
    /// <summary><c>USCRIPT_OLD_PERMIC</c></summary>
    OldPermic = 89,
    /// <summary><c>USCRIPT_PHAGS_PA</c></summary>
    PhagsPa = 90,
    /// <summary><c>USCRIPT_PHOENICIAN</c></summary>
    Phoenician = 91,
    /// <summary><c>USCRIPT_MIAO</c></summary>
    Miao = 92,
    /// <summary><c>USCRIPT_PHONETIC_POLLARD</c></summary>
    PhoneticPollard = 92,
    /// <summary><c>USCRIPT_RONGORONGO</c></summary>
    Rongorongo = 93,
    /// <summary><c>USCRIPT_SARATI</c></summary>
    Sarati = 94,
    /// <summary><c>USCRIPT_ESTRANGELO_SYRIAC</c></summary>
    EstrangeloSyriac = 95,
    /// <summary><c>USCRIPT_WESTERN_SYRIAC</c></summary>
    WesternSyriac = 96,
    /// <summary><c>USCRIPT_EASTERN_SYRIAC</c></summary>
    EasternSyriac = 97,
    /// <summary><c>USCRIPT_TENGWAR</c></summary>
    Tengwar = 98,
    /// <summary><c>USCRIPT_VAI</c></summary>
    Vai = 99,
    /// <summary><c>USCRIPT_VISIBLE_SPEECH</c></summary>
    VisibleSpeech = 100,
    /// <summary><c>USCRIPT_CUNEIFORM</c></summary>
    Cuneiform = 101,
    /// <summary><c>USCRIPT_UNWRITTEN_LANGUAGES</c></summary>
    UnwrittenLanguages = 102,
    /// <summary><c>USCRIPT_UNKNOWN</c></summary>
    Unknown = 103,
    /// <summary><c>USCRIPT_CARIAN</c></summary>
    Carian = 104,
    /// <summary><c>USCRIPT_JAPANESE</c></summary>
    Japanese = 105,
    /// <summary><c>USCRIPT_LANNA</c></summary>
    Lanna = 106,
    /// <summary><c>USCRIPT_LYCIAN</c></summary>
    Lycian = 107,
    /// <summary><c>USCRIPT_LYDIAN</c></summary>
    Lydian = 108,
    /// <summary><c>USCRIPT_OL_CHIKI</c></summary>
    OlChiki = 109,
    /// <summary><c>USCRIPT_REJANG</c></summary>
    Rejang = 110,
    /// <summary><c>USCRIPT_SAURASHTRA</c></summary>
    Saurashtra = 111,
    /// <summary><c>USCRIPT_SIGN_WRITING</c></summary>
    SignWriting = 112,
    /// <summary><c>USCRIPT_SUNDANESE</c></summary>
    Sundanese = 113,
    /// <summary><c>USCRIPT_MOON</c></summary>
    Moon = 114,
    /// <summary><c>USCRIPT_MEITEI_MAYEK</c></summary>
    MeiteiMayek = 115,
    /// <summary><c>USCRIPT_IMPERIAL_ARAMAIC</c></summary>
    ImperialAramaic = 116,
    /// <summary><c>USCRIPT_AVESTAN</c></summary>
    Avestan = 117,
    /// <summary><c>USCRIPT_CHAKMA</c></summary>
    Chakma = 118,
    /// <summary><c>USCRIPT_KOREAN</c></summary>
    Korean = 119,
    /// <summary><c>USCRIPT_KAITHI</c></summary>
    Kaithi = 120,
    /// <summary><c>USCRIPT_MANICHAEAN</c></summary>
    Manichaean = 121,
    /// <summary><c>USCRIPT_INSCRIPTIONAL_PAHLAVI</c></summary>
    InscriptionalPahlavi = 122,
    /// <summary><c>USCRIPT_PSALTER_PAHLAVI</c></summary>
    PsalterPahlavi = 123,
    /// <summary><c>USCRIPT_BOOK_PAHLAVI</c></summary>
    BookPahlavi = 124,
    /// <summary><c>USCRIPT_INSCRIPTIONAL_PARTHIAN</c></summary>
    InscriptionalParthian = 125,
    /// <summary><c>USCRIPT_SAMARITAN</c></summary>
    Samaritan = 126,
    /// <summary><c>USCRIPT_TAI_VIET</c></summary>
    TaiViet = 127,
    /// <summary><c>USCRIPT_MATHEMATICAL_NOTATION</c></summary>
    MathematicalNotation = 128,
    /// <summary><c>USCRIPT_SYMBOLS</c></summary>
    Symbols = 129,
    /// <summary><c>USCRIPT_BAMUM</c></summary>
    Bamum = 130,
    /// <summary><c>USCRIPT_LISU</c></summary>
    Lisu = 131,
    /// <summary><c>USCRIPT_NAKHI_GEBA</c></summary>
    NakhiGeba = 132,
    /// <summary><c>USCRIPT_OLD_SOUTH_ARABIAN</c></summary>
    OldSouthArabian = 133,
    /// <summary><c>USCRIPT_BASSA_VAH</c></summary>
    BassaVah = 134,
    /// <summary><c>USCRIPT_DUPLOYAN</c></summary>
    Duployan = 135,
    /// <summary><c>USCRIPT_DUPLOYAN_SHORTAND</c></summary>
    DuployanShortand = 135,
    /// <summary><c>USCRIPT_ELBASAN</c></summary>
    Elbasan = 136,
    /// <summary><c>USCRIPT_GRANTHA</c></summary>
    Grantha = 137,
    /// <summary><c>USCRIPT_KPELLE</c></summary>
    Kpelle = 138,
    /// <summary><c>USCRIPT_LOMA</c></summary>
    Loma = 139,
    /// <summary><c>USCRIPT_MENDE</c></summary>
    Mende = 140,
    /// <summary><c>USCRIPT_MEROITIC_CURSIVE</c></summary>
    MeroiticCursive = 141,
    /// <summary><c>USCRIPT_OLD_NORTH_ARABIAN</c></summary>
    OldNorthArabian = 142,
    /// <summary><c>USCRIPT_NABATAEAN</c></summary>
    Nabataean = 143,
    /// <summary><c>USCRIPT_PALMYRENE</c></summary>
    Palmyrene = 144,
    /// <summary><c>USCRIPT_KHUDAWADI</c></summary>
    Khudawadi = 145,
    /// <summary><c>USCRIPT_SINDHI</c></summary>
    Sindhi = 145,
    /// <summary><c>USCRIPT_WARANG_CITI</c></summary>
    WarangCiti = 146,
    /// <summary><c>USCRIPT_AFAKA</c></summary>
    Afaka = 147,
    /// <summary><c>USCRIPT_JURCHEN</c></summary>
    Jurchen = 148,
    /// <summary><c>USCRIPT_MRO</c></summary>
    Mro = 149,
    /// <summary><c>USCRIPT_NUSHU</c></summary>
    Nushu = 150,
    /// <summary><c>USCRIPT_SHARADA</c></summary>
    Sharada = 151,
    /// <summary><c>USCRIPT_SORA_SOMPENG</c></summary>
    SoraSompeng = 152,
    /// <summary><c>USCRIPT_TAKRI</c></summary>
    Takri = 153,
    /// <summary><c>USCRIPT_TANGUT</c></summary>
    Tangut = 154,
    /// <summary><c>USCRIPT_WOLEAI</c></summary>
    Woleai = 155,
    /// <summary><c>USCRIPT_ANATOLIAN_HIEROGLYPHS</c></summary>
    AnatolianHieroglyphs = 156,
    /// <summary><c>USCRIPT_KHOJKI</c></summary>
    Khojki = 157,
    /// <summary><c>USCRIPT_TIRHUTA</c></summary>
    Tirhuta = 158,
    /// <summary><c>USCRIPT_CAUCASIAN_ALBANIAN</c></summary>
    CaucasianAlbanian = 159,
    /// <summary><c>USCRIPT_MAHAJANI</c></summary>
    Mahajani = 160,
    /// <summary><c>USCRIPT_AHOM</c></summary>
    Ahom = 161,
    /// <summary><c>USCRIPT_HATRAN</c></summary>
    Hatran = 162,
    /// <summary><c>USCRIPT_MODI</c></summary>
    Modi = 163,
    /// <summary><c>USCRIPT_MULTANI</c></summary>
    Multani = 164,
    /// <summary><c>USCRIPT_PAU_CIN_HAU</c></summary>
    PauCinHau = 165,
    /// <summary><c>USCRIPT_SIDDHAM</c></summary>
    Siddham = 166,
    /// <summary><c>USCRIPT_ADLAM</c></summary>
    Adlam = 167,
    /// <summary><c>USCRIPT_BHAIKSUKI</c></summary>
    Bhaiksuki = 168,
    /// <summary><c>USCRIPT_MARCHEN</c></summary>
    Marchen = 169,
    /// <summary><c>USCRIPT_NEWA</c></summary>
    Newa = 170,
    /// <summary><c>USCRIPT_OSAGE</c></summary>
    Osage = 171,
    /// <summary><c>USCRIPT_HAN_WITH_BOPOMOFO</c></summary>
    HanWithBopomofo = 172,
    /// <summary><c>USCRIPT_JAMO</c></summary>
    Jamo = 173,
    /// <summary><c>USCRIPT_SYMBOLS_EMOJI</c></summary>
    SymbolsEmoji = 174,
    /// <summary><c>USCRIPT_MASARAM_GONDI</c></summary>
    MasaramGondi = 175,
    /// <summary><c>USCRIPT_SOYOMBO</c></summary>
    Soyombo = 176,
    /// <summary><c>USCRIPT_ZANABAZAR_SQUARE</c></summary>
    ZanabazarSquare = 177,
    /// <summary><c>USCRIPT_DOGRA</c></summary>
    Dogra = 178,
    /// <summary><c>USCRIPT_GUNJALA_GONDI</c></summary>
    GunjalaGondi = 179,
    /// <summary><c>USCRIPT_MAKASAR</c></summary>
    Makasar = 180,
    /// <summary><c>USCRIPT_MEDEFAIDRIN</c></summary>
    Medefaidrin = 181,
    /// <summary><c>USCRIPT_HANIFI_ROHINGYA</c></summary>
    HanifiRohingya = 182,
    /// <summary><c>USCRIPT_SOGDIAN</c></summary>
    Sogdian = 183,
    /// <summary><c>USCRIPT_OLD_SOGDIAN</c></summary>
    OldSogdian = 184,
    /// <summary><c>USCRIPT_ELYMAIC</c></summary>
    Elymaic = 185,
    /// <summary><c>USCRIPT_NYIAKENG_PUACHUE_HMONG</c></summary>
    NyiakengPuachueHmong = 186,
    /// <summary><c>USCRIPT_NANDINAGARI</c></summary>
    Nandinagari = 187,
    /// <summary><c>USCRIPT_WANCHO</c></summary>
    Wancho = 188,
    /// <summary><c>USCRIPT_CHORASMIAN</c></summary>
    Chorasmian = 189,
    /// <summary><c>USCRIPT_DIVES_AKURU</c></summary>
    DivesAkuru = 190,
    /// <summary><c>USCRIPT_KHITAN_SMALL_SCRIPT</c></summary>
    KhitanSmallScript = 191,
    /// <summary><c>USCRIPT_YEZIDI</c></summary>
    Yezidi = 192,
    /// <summary><c>USCRIPT_CYPRO_MINOAN</c></summary>
    CyproMinoan = 193,
    /// <summary><c>USCRIPT_OLD_UYGHUR</c></summary>
    OldUyghur = 194,
    /// <summary><c>USCRIPT_TANGSA</c></summary>
    Tangsa = 195,
    /// <summary><c>USCRIPT_TOTO</c></summary>
    Toto = 196,
    /// <summary><c>USCRIPT_VITHKUQI</c></summary>
    Vithkuqi = 197,
    /// <summary><c>USCRIPT_KAWI</c></summary>
    Kawi = 198,
    /// <summary><c>USCRIPT_NAG_MUNDARI</c></summary>
    NagMundari = 199,
    /// <summary><c>USCRIPT_ARABIC_NASTALIQ</c></summary>
    ArabicNastaliq = 200,
    /// <summary><c>USCRIPT_GARAY</c></summary>
    Garay = 201,
    /// <summary><c>USCRIPT_GURUNG_KHEMA</c></summary>
    GurungKhema = 202,
    /// <summary><c>USCRIPT_KIRAT_RAI</c></summary>
    KiratRai = 203,
    /// <summary><c>USCRIPT_OL_ONAL</c></summary>
    OlOnal = 204,
    /// <summary><c>USCRIPT_SUNUWAR</c></summary>
    Sunuwar = 205,
    /// <summary><c>USCRIPT_TODHRI</c></summary>
    Todhri = 206,
    /// <summary><c>USCRIPT_TULU_TIGALARI</c></summary>
    TuluTigalari = 207,
    /// <summary><c>USCRIPT_BERIA_ERFE</c></summary>
    BeriaErfe = 208,
    /// <summary><c>USCRIPT_SIDETIC</c></summary>
    Sidetic = 209,
    /// <summary><c>USCRIPT_TAI_YO</c></summary>
    TaiYo = 210,
    /// <summary><c>USCRIPT_TOLONG_SIKI</c></summary>
    TolongSiki = 211,
    /// <summary><c>USCRIPT_TRADITIONAL_HAN_WITH_LATIN</c></summary>
    TraditionalHanWithLatin = 212,
    /// <summary><c>USCRIPT_CODE_LIMIT</c></summary>
    CodeLimit = 213,
}
