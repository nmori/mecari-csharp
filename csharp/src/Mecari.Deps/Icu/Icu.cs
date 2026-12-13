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

// Managed entry points of the ICU interop layer: library information,
// error handling and ICU constants that are not enums.

namespace Mecari.Deps.Icu;

/// <summary>Information about the loaded system ICU.</summary>
public static unsafe class Icu
{
    private static readonly Lazy<Version> s_version = new(() => ReadVersion(IcuNative.u_getVersion));
    private static readonly Lazy<Version> s_unicodeVersion = new(() => ReadVersion(IcuNative.u_getUnicodeVersion));

    /// <summary>
    /// Loads ICU if not loaded yet. Throws <see cref="DllNotFoundException"/>
    /// (wrapped in a <see cref="TypeInitializationException"/> on later calls)
    /// with an explanatory message if no ICU library is available.
    /// </summary>
    public static void EnsureAvailable()
    {
        try
        {
            IcuNative.EnsureLoaded();
        }
        catch (TypeInitializationException e) when (e.InnerException is not null)
        {
            throw e.InnerException;
        }
    }

    /// <summary>ICU version (u_getVersion), e.g. 72.1.0.4.</summary>
    public static Version Version => s_version.Value;

    /// <summary>Unicode version implemented by the loaded ICU (u_getUnicodeVersion).</summary>
    public static Version UnicodeVersion => s_unicodeVersion.Value;

    /// <summary>File name of the loaded ICU common library.</summary>
    public static string LibraryName => IcuNative.LibraryName;

    /// <summary>u_errorName: symbolic name of an error code, e.g. "U_ILLEGAL_ARGUMENT_ERROR".</summary>
    public static string ErrorName(UErrorCode code) =>
        IcuNative.PtrToString(IcuNative.u_errorName(code)) ?? $"[BOGUS UErrorCode {(int)code}]";

    /// <summary>U_SUCCESS.</summary>
    public static bool Success(UErrorCode code) => code <= UErrorCode.ZeroError;

    /// <summary>U_FAILURE.</summary>
    public static bool Failure(UErrorCode code) => code > UErrorCode.ZeroError;

    /// <summary>Throws <see cref="IcuException"/> if <paramref name="code"/> is a failure.</summary>
    public static void ThrowIfFailure(UErrorCode code, string what)
    {
        if (Failure(code))
        {
            throw new IcuException(code, $"{what}: {ErrorName(code)}");
        }
    }

    private static Version ReadVersion(delegate* unmanaged[Cdecl]<byte*, void> f)
    {
        byte* v = stackalloc byte[4];
        f(v);
        return new Version(v[0], v[1], v[2], v[3]);
    }
}

/// <summary>An ICU call failed with a <see cref="UErrorCode"/>.</summary>
public sealed class IcuException : Exception
{
    public IcuException(UErrorCode errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public IcuException(UErrorCode errorCode, string message, int parseErrorOffset)
        : base(message)
    {
        ErrorCode = errorCode;
        ParseErrorOffset = parseErrorOffset;
    }

    public UErrorCode ErrorCode { get; }

    /// <summary>UParseError.offset when the failing call reports one, else -1.</summary>
    public int ParseErrorOffset { get; } = -1;
}

/// <summary>ICU <c>UPropertyNameChoice</c>.</summary>
public enum UPropertyNameChoice
{
    /// <summary><c>U_SHORT_PROPERTY_NAME</c></summary>
    ShortPropertyName = 0,
    /// <summary><c>U_LONG_PROPERTY_NAME</c></summary>
    LongPropertyName = 1,
}

/// <summary>ICU <c>UNormalizationCheckResult</c>.</summary>
public enum UNormalizationCheckResult
{
    /// <summary><c>UNORM_NO</c></summary>
    No = 0,
    /// <summary><c>UNORM_YES</c></summary>
    Yes = 1,
    /// <summary><c>UNORM_MAYBE</c></summary>
    Maybe = 2,
}

/// <summary>ICU <c>UTransDirection</c>.</summary>
public enum UTransDirection
{
    /// <summary><c>UTRANS_FORWARD</c></summary>
    Forward = 0,
    /// <summary><c>UTRANS_REVERSE</c></summary>
    Reverse = 1,
}

/// <summary>
/// General category mask constants (<c>U_GC_*_MASK</c>), for use with
/// <see cref="UChar.GetCategoryMask"/> (<c>U_GET_GC_MASK</c>).
/// </summary>
public static class UGcMask
{
    public const uint Cn = 1u << (int)UCharCategory.GeneralOtherTypes;
    public const uint Lu = 1u << (int)UCharCategory.UppercaseLetter;
    public const uint Ll = 1u << (int)UCharCategory.LowercaseLetter;
    public const uint Lt = 1u << (int)UCharCategory.TitlecaseLetter;
    public const uint Lm = 1u << (int)UCharCategory.ModifierLetter;
    public const uint Lo = 1u << (int)UCharCategory.OtherLetter;
    public const uint Mn = 1u << (int)UCharCategory.NonSpacingMark;
    public const uint Me = 1u << (int)UCharCategory.EnclosingMark;
    public const uint Mc = 1u << (int)UCharCategory.CombiningSpacingMark;
    public const uint Nd = 1u << (int)UCharCategory.DecimalDigitNumber;
    public const uint Nl = 1u << (int)UCharCategory.LetterNumber;
    public const uint No = 1u << (int)UCharCategory.OtherNumber;
    public const uint Zs = 1u << (int)UCharCategory.SpaceSeparator;
    public const uint Zl = 1u << (int)UCharCategory.LineSeparator;
    public const uint Zp = 1u << (int)UCharCategory.ParagraphSeparator;
    public const uint Cc = 1u << (int)UCharCategory.ControlChar;
    public const uint Cf = 1u << (int)UCharCategory.FormatChar;
    public const uint Co = 1u << (int)UCharCategory.PrivateUseChar;
    public const uint Cs = 1u << (int)UCharCategory.Surrogate;
    public const uint Pd = 1u << (int)UCharCategory.DashPunctuation;
    public const uint Ps = 1u << (int)UCharCategory.StartPunctuation;
    public const uint Pe = 1u << (int)UCharCategory.EndPunctuation;
    public const uint Pc = 1u << (int)UCharCategory.ConnectorPunctuation;
    public const uint Po = 1u << (int)UCharCategory.OtherPunctuation;
    public const uint Sm = 1u << (int)UCharCategory.MathSymbol;
    public const uint Sc = 1u << (int)UCharCategory.CurrencySymbol;
    public const uint Sk = 1u << (int)UCharCategory.ModifierSymbol;
    public const uint So = 1u << (int)UCharCategory.OtherSymbol;
    public const uint Pi = 1u << (int)UCharCategory.InitialPunctuation;
    public const uint Pf = 1u << (int)UCharCategory.FinalPunctuation;
    public const uint L = Lu | Ll | Lt | Lm | Lo;
    public const uint LC = Lu | Ll | Lt;
    public const uint M = Mn | Me | Mc;
    public const uint N = Nd | Nl | No;
    public const uint Z = Zs | Zl | Zp;
    public const uint C = Cn | Cc | Cf | Co | Cs;
    public const uint P = Pd | Ps | Pe | Pc | Po | Pi | Pf;
    public const uint S = Sm | Sc | Sk | So;
}

/// <summary>String option bits from <c>unicode/stringoptions.h</c>.</summary>
public static class UStringOptions
{
    /// <summary><c>U_FOLD_CASE_DEFAULT</c></summary>
    public const uint FoldCaseDefault = 0;
    /// <summary><c>U_FOLD_CASE_EXCLUDE_SPECIAL_I</c></summary>
    public const uint FoldCaseExcludeSpecialI = 1;
    /// <summary><c>U_TITLECASE_WHOLE_STRING</c></summary>
    public const uint TitlecaseWholeString = 0x20;
    /// <summary><c>U_TITLECASE_SENTENCES</c></summary>
    public const uint TitlecaseSentences = 0x40;
    /// <summary><c>U_TITLECASE_NO_LOWERCASE</c></summary>
    public const uint TitlecaseNoLowercase = 0x100;
    /// <summary><c>U_TITLECASE_NO_BREAK_ADJUSTMENT</c></summary>
    public const uint TitlecaseNoBreakAdjustment = 0x200;
    /// <summary><c>U_TITLECASE_ADJUST_TO_CASED</c></summary>
    public const uint TitlecaseAdjustToCased = 0x400;
    /// <summary><c>U_EDITS_NO_RESET</c></summary>
    public const uint EditsNoReset = 0x2000;
    /// <summary><c>U_OMIT_UNCHANGED_TEXT</c></summary>
    public const uint OmitUnchangedText = 0x4000;
    /// <summary><c>U_COMPARE_CODE_POINT_ORDER</c></summary>
    public const uint CompareCodePointOrder = 0x8000;
    /// <summary><c>U_COMPARE_IGNORE_CASE</c></summary>
    public const uint CompareIgnoreCase = 0x10000;
}
