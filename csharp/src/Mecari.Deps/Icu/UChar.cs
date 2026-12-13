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

// Character property functions of ICU's uchar.h, uscript.h and the block
// API, as thin wrappers over the system ICU. Code points are int (UChar32).

namespace Mecari.Deps.Icu;

/// <summary>Code point properties (ICU <c>uchar.h</c>). Thread-safe.</summary>
public static unsafe class UChar
{
    /// <summary>Largest Unicode code point (<c>UCHAR_MAX_VALUE</c>).</summary>
    public const int MaxValue = 0x10FFFF;

    /// <summary>u_charType: general category of <paramref name="c"/>.</summary>
    public static UCharCategory CharType(int c) => (UCharCategory)IcuNative.u_charType(c);

    /// <summary>U_GET_GC_MASK: the general category as a <see cref="UGcMask"/> bit.</summary>
    public static uint GetCategoryMask(int c) => 1u << IcuNative.u_charType(c);

    /// <summary>u_hasBinaryProperty.</summary>
    public static bool HasBinaryProperty(int c, UProperty which) => IcuNative.u_hasBinaryProperty(c, which) != 0;

    /// <summary>u_getIntPropertyValue.</summary>
    public static int GetIntPropertyValue(int c, UProperty which) => IcuNative.u_getIntPropertyValue(c, which);

    /// <summary>u_getIntPropertyMaxValue.</summary>
    public static int GetIntPropertyMaxValue(UProperty which) => IcuNative.u_getIntPropertyMaxValue(which);

    /// <summary>u_isUWhiteSpace: Unicode White_Space property.</summary>
    public static bool IsUWhiteSpace(int c) => IcuNative.u_isUWhiteSpace(c) != 0;

    /// <summary>u_isprint.</summary>
    public static bool IsPrint(int c) => IcuNative.u_isprint(c) != 0;

    /// <summary>u_isdigit (general category Nd).</summary>
    public static bool IsDigit(int c) => IcuNative.u_isdigit(c) != 0;

    /// <summary>u_isalpha (general category L).</summary>
    public static bool IsAlpha(int c) => IcuNative.u_isalpha(c) != 0;

    /// <summary>u_isalnum.</summary>
    public static bool IsAlnum(int c) => IcuNative.u_isalnum(c) != 0;

    /// <summary>u_isspace.</summary>
    public static bool IsSpace(int c) => IcuNative.u_isspace(c) != 0;

    /// <summary>u_isupper.</summary>
    public static bool IsUpper(int c) => IcuNative.u_isupper(c) != 0;

    /// <summary>u_islower.</summary>
    public static bool IsLower(int c) => IcuNative.u_islower(c) != 0;

    /// <summary>u_ispunct.</summary>
    public static bool IsPunct(int c) => IcuNative.u_ispunct(c) != 0;

    /// <summary>u_tolower (simple case mapping).</summary>
    public static int ToLower(int c) => IcuNative.u_tolower(c);

    /// <summary>u_toupper (simple case mapping).</summary>
    public static int ToUpper(int c) => IcuNative.u_toupper(c);

    /// <summary>u_foldCase: simple case folding with <see cref="UStringOptions"/> fold options.</summary>
    public static int FoldCase(int c, uint options = UStringOptions.FoldCaseDefault) => IcuNative.u_foldCase(c, options);

    /// <summary>u_charDigitValue.</summary>
    public static int CharDigitValue(int c) => IcuNative.u_charDigitValue(c);

    /// <summary>ublock_getCode: the Unicode block of <paramref name="c"/>.</summary>
    public static UBlockCode GetBlockCode(int c) => IcuNative.ublock_getCode(c);

    /// <summary>u_getPropertyValueName; null if there is no such name.</summary>
    public static string? GetPropertyValueName(UProperty property, int value, UPropertyNameChoice nameChoice) =>
        IcuNative.PtrToString(IcuNative.u_getPropertyValueName(property, value, (int)nameChoice));

    /// <summary>u_getPropertyValueEnum; <c>UCHAR_INVALID_CODE</c> (-1) if unknown.</summary>
    public static int GetPropertyValueEnum(UProperty property, string alias)
    {
        byte[] bytes = AsciiZ(alias);
        fixed (byte* p = bytes)
        {
            return IcuNative.u_getPropertyValueEnum(property, p);
        }
    }

    /// <summary>u_getPropertyName; null if there is no such name.</summary>
    public static string? GetPropertyName(UProperty property, UPropertyNameChoice nameChoice) =>
        IcuNative.PtrToString(IcuNative.u_getPropertyName(property, (int)nameChoice));

    /// <summary>u_getPropertyEnum; <see cref="UProperty.InvalidCode"/> if unknown.</summary>
    public static UProperty GetPropertyEnum(string alias)
    {
        byte[] bytes = AsciiZ(alias);
        fixed (byte* p = bytes)
        {
            return IcuNative.u_getPropertyEnum(p);
        }
    }

    internal static byte[] AsciiZ(string s)
    {
        var bytes = new byte[System.Text.Encoding.UTF8.GetByteCount(s) + 1];
        System.Text.Encoding.UTF8.GetBytes(s, bytes);
        return bytes;
    }
}

/// <summary>Script property functions (ICU <c>uscript.h</c>). Thread-safe.</summary>
public static unsafe class UScript
{
    /// <summary>uscript_getScript: the Script property value of <paramref name="c"/>.</summary>
    public static UScriptCode GetScript(int c)
    {
        UErrorCode error = UErrorCode.ZeroError;
        UScriptCode result = IcuNative.uscript_getScript(c, &error);
        Icu.ThrowIfFailure(error, "uscript_getScript");
        return result;
    }

    /// <summary>uscript_getScript with the error code returned to the caller.</summary>
    public static UScriptCode GetScript(int c, ref UErrorCode error)
    {
        fixed (UErrorCode* e = &error)
        {
            return IcuNative.uscript_getScript(c, e);
        }
    }

    /// <summary>uscript_hasScript: whether <paramref name="sc"/> is in the Script_Extensions of <paramref name="c"/>.</summary>
    public static bool HasScript(int c, UScriptCode sc) => IcuNative.uscript_hasScript(c, sc) != 0;

    /// <summary>uscript_getScriptExtensions.</summary>
    public static UScriptCode[] GetScriptExtensions(int c)
    {
        Span<UScriptCode> buffer = stackalloc UScriptCode[32];
        UErrorCode error = UErrorCode.ZeroError;
        int length;
        fixed (UScriptCode* p = buffer)
        {
            length = IcuNative.uscript_getScriptExtensions(c, p, buffer.Length, &error);
        }
        if (error == UErrorCode.BufferOverflowError)
        {
            var big = new UScriptCode[length];
            error = UErrorCode.ZeroError;
            fixed (UScriptCode* p = big)
            {
                length = IcuNative.uscript_getScriptExtensions(c, p, big.Length, &error);
            }
            Icu.ThrowIfFailure(error, "uscript_getScriptExtensions");
            return big;
        }
        Icu.ThrowIfFailure(error, "uscript_getScriptExtensions");
        return buffer[..length].ToArray();
    }

    /// <summary>uscript_getName: long (Unicode) script name, e.g. "Hiragana".</summary>
    public static string? GetName(UScriptCode sc) => IcuNative.PtrToString(IcuNative.uscript_getName(sc));

    /// <summary>uscript_getShortName: ISO 15924 code, e.g. "Hira".</summary>
    public static string? GetShortName(UScriptCode sc) => IcuNative.PtrToString(IcuNative.uscript_getShortName(sc));
}
