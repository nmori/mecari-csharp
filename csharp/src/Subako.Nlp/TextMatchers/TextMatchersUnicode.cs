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


// C# port of subako_nlp/text_matchers/text_matchers_unicode.h.

// Unicode property / range matchers.

using Mecari.Deps.Icu;

namespace Subako.Nlp.TextMatchers;

/// <summary>Predicate: <c>ublock_getCode(c) == blockCode</c>.</summary>
public readonly struct BlockPredicate(UBlockCode blockCode) : ICodePointPredicate
{
    public bool Test(int c) => UChar.GetBlockCode(c) == blockCode;
}

/// <summary>Predicate: <c>uscript_hasScript(c, scriptCode)</c>.</summary>
public readonly struct ScriptPredicate(UScriptCode scriptCode) : ICodePointPredicate
{
    public bool Test(int c) => UScript.HasScript(c, scriptCode);
}

/// <summary>Predicate: <c>u_hasBinaryProperty(c, binaryProperty)</c>.</summary>
public readonly struct BinaryPropertyPredicate(UProperty binaryProperty) : ICodePointPredicate
{
    public bool Test(int c) => UChar.HasBinaryProperty(c, binaryProperty);
}

/// <summary>Predicate: <c>(U_GET_GC_MASK(c) &amp; mask) != 0</c>.</summary>
public readonly struct GeneralCategoryMaskPredicate(uint mask) : ICodePointPredicate
{
    public bool Test(int c) => (UChar.GetCategoryMask(c) & mask) != 0;
}

/// <summary>Predicate: <c>c</c> in <c>[from, to]</c> (compared as char32_t).</summary>
public readonly struct InclusiveRangePredicate(int from, int to) : ICodePointPredicate
{
    public bool Test(int c) => (uint)c >= (uint)from && (uint)c <= (uint)to;
}

/// <summary>Predicate: always true.</summary>
public readonly struct AnyCodePointPredicate : ICodePointPredicate
{
    public bool Test(int c) => true;
}

/// <summary>Predicate: ASCII decimal digit.</summary>
public readonly struct AsciiDigitPredicate : ICodePointPredicate
{
    public bool Test(int c) => (uint)c <= 0x7F && c >= '0' && c <= '9';
}

/// <summary>Predicate: ASCII hexadecimal digit.</summary>
public readonly struct AsciiXDigitPredicate : ICodePointPredicate
{
    public bool Test(int c) =>
        (uint)c <= 0x7F && ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'));
}

public static partial class TextMatcher
{
    /// <summary>Check whether a code point belongs to the given Unicode block.</summary>
    public static CodePointIsChar32T<BlockPredicate> IsInBlock(UBlockCode blockCode) => new(new(blockCode));

    /// <summary>Do the <c>Script_Extensions</c> of a code point contain the given <paramref name="scriptCode"/>?</summary>
    public static CodePointIsChar32T<ScriptPredicate> HasScript(UScriptCode scriptCode) => new(new(scriptCode));

    /// <summary>
    /// Check a binary Unicode property for a code point.
    ///
    /// The given property must be a binary property, i.e. it must be in the
    /// [UCHAR_BINARY_START, UCHAR_BINARY_LIMIT) range.
    /// </summary>
    public static CodePointIsChar32T<BinaryPropertyPredicate> HasBinaryProperty(UProperty binaryProperty) =>
        new(new(binaryProperty));

    /// <summary>
    /// Whether a code point is in any of the Unicode general categories specified
    /// by the given mask.
    ///
    /// NOTE: ICU provides several pre-defined masks, such as <c>U_GC_N_MASK</c>
    /// (<see cref="UGcMask.N"/>).
    /// </summary>
    public static CodePointIsChar32T<GeneralCategoryMaskPredicate> HasGeneralCategoryMask(uint mask) =>
        new(new(mask));

    /// <summary>Whether a code point is in the [from, to] range.</summary>
    public static CodePointIsChar32T<InclusiveRangePredicate> InclusiveRange(int from, int to) =>
        new(new(from, to));

    /// <summary>Matches any single code point.</summary>
    public static CodePointIsChar32T<AnyCodePointPredicate> AnyCodePoint => default;

    public static CodePointIsChar32T<AsciiDigitPredicate> IsAsciiDigit => default;

    public static CodePointIsChar32T<AsciiXDigitPredicate> IsAsciiXDigit => default;
}
