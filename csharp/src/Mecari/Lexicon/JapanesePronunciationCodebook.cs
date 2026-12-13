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

// C# port of mecari/lexicon/japanese_pronunciation_codebook.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.Lexicon;

// Japanese pronunciations are inherently moraic, so we use a moraic
// representation internally instead of a SAMPA-based syllabic representation.
//
// A Japanese pronunciation is encoded as a sequence of parts, each one
// corresponding to a potential pitch accent phrase.
//
// Each part is one of:
//
// 1. Empty pron: "∅".
// 2. A pause: "sil-s", "sil-m", or "sil-l".
// 3. A sequence of Hiragana up to U+3096 and Chōonpu ("ー", representing vowel
//    elongation).
public static class JapanesePronunciationCodebook
{
    // These codes are used directly, they do not correspond to any symbols.
    public const byte EntrySeparator = 1;
    public const byte PartSeparator = 2;
    public const byte SpellingSeparator = 3;

    // These codes are part of the API to allow the client to use them directly
    // without decoding.
    public const byte EmptyPronCode = 4;
    public const byte SilShortCode = 5;
    public const byte SilMediumCode = 6;
    public const byte SilLongCode = 7;

    // The total number of symbols that may be decoded directly.
    // 0 is unused (so that MARISA_TEXT_TAIL option can be used in the trie).
    // 1 is the entry separator.
    // 2 is the pron part separator.
    // 3 is the spelling separator.
    // 4 is the empty pronunciation.
    // 5..7 are silences of different length.
    public const byte NumSpecialCodes = 8;

    // The maximum code value.
    // In a stream of bytes, any bytes larger than this value can be used
    // for other purposes (e.g. for encoding a set of lexical pitch accent
    // positions).
    public const byte MaxCode = 94;

    private const byte kChoonpuCode = NumSpecialCodes;

    // All kana have 0xE3 as the first code unit.
    private const byte kKanaCodeUnit = 0xE3;

    // Hiragana that have \x81 as the second code unit.
    private const byte kHiraganaGroup1CodeUnit2 = 0x81;
    private const byte kHiraganaGroup1CodeUnit3Min = 0x81;
    private const byte kHiraganaGroup1CodeUnit3Max = 0xBF;
    private const byte kHiraganaGroup1Size = kHiraganaGroup1CodeUnit3Max - kHiraganaGroup1CodeUnit3Min + 1;  // 63

    // Hiragana that have \x82 as the second code unit.
    private const byte kHiraganaGroup2CodeUnit2 = 0x82;
    private const byte kHiraganaGroup2CodeUnit3Min = 0x80;
    private const byte kHiraganaGroup2CodeUnit3Max = 0x96;
    private const byte kHiraganaGroup2Size = kHiraganaGroup2CodeUnit3Max - kHiraganaGroup2CodeUnit3Min + 1;  // 23

    // Chōonpu code units
    private const byte kChoonpuCodeUnit2 = 0x83;
    private const byte kChoonpuCodeUnit3 = 0xBC;

    // `+ 1` is for the Choonpu
    private const byte kFirstHiraganaCode = NumSpecialCodes + 1;

    // UTF-8 symbols by code (null for codes without a symbol).
    private static readonly byte[]?[] s_symbols = BuildSymbols();

    private static byte[]?[] BuildSymbols()
    {
        var symbols = new byte[]?[256];
        symbols[EmptyPronCode] = SpecialProns.EmptyPronUtf8.ToArray();
        symbols[SilShortCode] = "sil-s"u8.ToArray();
        symbols[SilMediumCode] = "sil-m"u8.ToArray();
        symbols[SilLongCode] = "sil-l"u8.ToArray();
        symbols[kChoonpuCode] = "ー"u8.ToArray();
        for (int code = kFirstHiraganaCode; code < kFirstHiraganaCode + kHiraganaGroup1Size; ++code)
        {
            symbols[code] =
            [
                kKanaCodeUnit, kHiraganaGroup1CodeUnit2,
                (byte)(kHiraganaGroup1CodeUnit3Min + (code - kFirstHiraganaCode)),
            ];
        }
        for (int code = kFirstHiraganaCode + kHiraganaGroup1Size;
             code < kFirstHiraganaCode + kHiraganaGroup1Size + kHiraganaGroup2Size; ++code)
        {
            symbols[code] =
            [
                kKanaCodeUnit, kHiraganaGroup2CodeUnit2,
                (byte)(kHiraganaGroup2CodeUnit3Min + (code - kFirstHiraganaCode - kHiraganaGroup1Size)),
            ];
        }
        return symbols;
    }

    // Consumes the first pronunciation symbol and returns its code. Returns
    // false (without consuming) if `input` does not begin with a symbol.
    public static bool TryToJapanesePronunciationSymbolCode(ref ReadOnlySpan<byte> input, out byte code)
    {
        if (input.Length >= 3)
        {
            if (input.StartsWith(SpecialProns.EmptyPronUtf8))
            {
                input = input[SpecialProns.EmptyPronUtf8.Length..];
                code = EmptyPronCode;
                return true;
            }
            if (input.StartsWith("sil-"u8))
            {
                if (input.Length >= 5)
                {
                    switch (input[4])
                    {
                        case (byte)'s':
                            input = input[5..];
                            code = SilShortCode;
                            return true;
                        case (byte)'m':
                            input = input[5..];
                            code = SilMediumCode;
                            return true;
                        case (byte)'l':
                            input = input[5..];
                            code = SilLongCode;
                            return true;
                    }
                }
            }
            else if (input[0] == kKanaCodeUnit)
            {
                // Allowed symbols are from E3 81 81 (U+3041) to E3 82 96 (U+3096) plus
                // E3 83 BC (U+30FC)
                // https://en.wikipedia.org/wiki/Hiragana_(Unicode_block)
                switch (input[1])
                {
                    case kHiraganaGroup1CodeUnit2:
                        if (input[2] >= kHiraganaGroup1CodeUnit3Min && input[2] <= kHiraganaGroup1CodeUnit3Max)
                        {
                            code = (byte)(input[2] - (kHiraganaGroup1CodeUnit3Min - kFirstHiraganaCode));
                            input = input[3..];
                            return true;
                        }
                        break;
                    case kHiraganaGroup2CodeUnit2:
                        if (input[2] >= kHiraganaGroup2CodeUnit3Min && input[2] <= kHiraganaGroup2CodeUnit3Max)
                        {
                            code = (byte)(input[2] - (kHiraganaGroup2CodeUnit3Min - kFirstHiraganaCode) +
                                          kHiraganaGroup1Size);
                            input = input[3..];
                            return true;
                        }
                        break;
                    case kChoonpuCodeUnit2:
                        if (input[2] == kChoonpuCodeUnit3)
                        {
                            code = NumSpecialCodes;
                            input = input[3..];
                            return true;
                        }
                        break;
                }
            }
        }
        code = 0;
        return false;
    }

    // Consumes the first pronunciation symbol and return its code.
    // Throws an InvalidArgument `StatusException` on invalid input.
    public static byte ToJapanesePronunciationSymbolCode(ref ReadOnlySpan<byte> input)
    {
        if (TryToJapanesePronunciationSymbolCode(ref input, out byte code)) return code;
        throw Status.InvalidArgument(
            "Input does not begin with a Hiragana, sil-s, sil-m, sil-l, or ∅: [" + Encoding.UTF8.GetString(input) +
            "]");
    }

    // Returns the UTF-8 symbol corresponding to the given code. Returns false
    // if the code has no symbol.
    public static bool TryFromJapanesePronunciationSymbolCode(byte code, out ReadOnlySpan<byte> symbol)
    {
        byte[]? s = s_symbols[code];
        symbol = s;
        return s is not null;
    }

    // Returns the UTF-8 symbol corresponding to the given code.
    // Throws an InvalidArgument `StatusException` for an unknown code.
    public static byte[] FromJapanesePronunciationSymbolCode(byte code) =>
        s_symbols[code] is { } s ? (byte[])s.Clone() : throw Status.InvalidArgument("unknown code " + code);
}
