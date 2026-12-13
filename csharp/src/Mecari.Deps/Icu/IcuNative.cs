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

// Native entry points of the system ICU, resolved at startup.
//
// Mecari (C++) links ICU 78. The C# port calls the ICU that ships with the
// operating system instead, through the stable ICU C API:
//   * Windows 10 1903+ / 11: icu.dll (combined common + i18n library,
//     unversioned symbols such as "uscript_getScript").
//   * Linux: libicuuc.so.NN + libicui18n.so.NN, whose symbols carry the major
//     version suffix ("uscript_getScript_74").
//   * macOS: libicucore.dylib (unversioned symbols).
//   * Application-local ICU (icuucNN.dll / icuinNN.dll, e.g. from the
//     Microsoft.ICU.ICU4C.Runtime package) is probed as a fallback.
// The probing order mirrors what .NET's own globalization layer does.

using System.Runtime.InteropServices;

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UParseError</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct UParseError
{
    public int Line;
    public int Offset;
    public fixed char PreContext[16];
    public fixed char PostContext[16];
}

/// <summary>Raw function pointers into the ICU C API.</summary>
internal static unsafe class IcuNative
{
    // ---- uchar.h / putil.h / utypes.h ----
    public static readonly delegate* unmanaged[Cdecl]<byte*, void> u_getVersion;
    public static readonly delegate* unmanaged[Cdecl]<byte*, void> u_getUnicodeVersion;
    public static readonly delegate* unmanaged[Cdecl]<UErrorCode, byte*> u_errorName;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_charType;
    public static readonly delegate* unmanaged[Cdecl]<int, UProperty, sbyte> u_hasBinaryProperty;
    public static readonly delegate* unmanaged[Cdecl]<int, UProperty, int> u_getIntPropertyValue;
    public static readonly delegate* unmanaged[Cdecl]<UProperty, int> u_getIntPropertyMaxValue;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isUWhiteSpace;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isprint;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isdigit;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isalpha;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isalnum;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isspace;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_isupper;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_islower;
    public static readonly delegate* unmanaged[Cdecl]<int, sbyte> u_ispunct;
    public static readonly delegate* unmanaged[Cdecl]<int, int> u_tolower;
    public static readonly delegate* unmanaged[Cdecl]<int, int> u_toupper;
    public static readonly delegate* unmanaged[Cdecl]<int, uint, int> u_foldCase;
    public static readonly delegate* unmanaged[Cdecl]<int, int> u_charDigitValue;
    public static readonly delegate* unmanaged[Cdecl]<UProperty, int, int, byte*> u_getPropertyValueName;
    public static readonly delegate* unmanaged[Cdecl]<UProperty, byte*, int> u_getPropertyValueEnum;
    public static readonly delegate* unmanaged[Cdecl]<UProperty, int, byte*> u_getPropertyName;
    public static readonly delegate* unmanaged[Cdecl]<byte*, UProperty> u_getPropertyEnum;

    // ---- ustring.h ----
    public static readonly delegate* unmanaged[Cdecl]<char*, int, char*, int, uint, UErrorCode*, int> u_strFoldCase;
    public static readonly delegate* unmanaged[Cdecl]<char*, int, char*, int, byte*, UErrorCode*, int> u_strToUpper;
    public static readonly delegate* unmanaged[Cdecl]<char*, int, char*, int, byte*, UErrorCode*, int> u_strToLower;

    // ---- uscript.h ----
    public static readonly delegate* unmanaged[Cdecl]<int, UErrorCode*, UScriptCode> uscript_getScript;
    public static readonly delegate* unmanaged[Cdecl]<int, UScriptCode, sbyte> uscript_hasScript;
    public static readonly delegate* unmanaged[Cdecl]<int, UScriptCode*, int, UErrorCode*, int> uscript_getScriptExtensions;
    public static readonly delegate* unmanaged[Cdecl]<UScriptCode, byte*> uscript_getName;
    public static readonly delegate* unmanaged[Cdecl]<UScriptCode, byte*> uscript_getShortName;

    // ---- uchar.h (blocks) ----
    public static readonly delegate* unmanaged[Cdecl]<int, UBlockCode> ublock_getCode;

    // ---- unorm2.h ----
    public static readonly delegate* unmanaged[Cdecl]<UErrorCode*, nint> unorm2_getNFCInstance;
    public static readonly delegate* unmanaged[Cdecl]<UErrorCode*, nint> unorm2_getNFDInstance;
    public static readonly delegate* unmanaged[Cdecl]<UErrorCode*, nint> unorm2_getNFKCInstance;
    public static readonly delegate* unmanaged[Cdecl]<UErrorCode*, nint> unorm2_getNFKDInstance;
    public static readonly delegate* unmanaged[Cdecl]<UErrorCode*, nint> unorm2_getNFKCCasefoldInstance;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, char*, int, UErrorCode*, int> unorm2_normalize;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, sbyte> unorm2_isNormalized;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, int> unorm2_quickCheck;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, int> unorm2_spanQuickCheckYes;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, sbyte> unorm2_hasBoundaryBefore;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, sbyte> unorm2_hasBoundaryAfter;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, sbyte> unorm2_isInert;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, char*, int, UErrorCode*, int> unorm2_getDecomposition;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, char*, int, UErrorCode*, int> unorm2_getRawDecomposition;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, int, int> unorm2_composePair;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, byte> unorm2_getCombiningClass;

    // ---- uset.h ----
    public static readonly delegate* unmanaged[Cdecl]<char*, int, UErrorCode*, nint> uset_openPattern;
    public static readonly delegate* unmanaged[Cdecl]<int, int, nint> uset_open;
    public static readonly delegate* unmanaged[Cdecl]<nint, void> uset_close;
    public static readonly delegate* unmanaged[Cdecl]<nint, nint> uset_cloneAsThawed;
    public static readonly delegate* unmanaged[Cdecl]<nint, void> uset_freeze;
    public static readonly delegate* unmanaged[Cdecl]<nint, sbyte> uset_isFrozen;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, sbyte> uset_contains;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, sbyte> uset_containsAllCodePoints;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, sbyte> uset_containsString;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, void> uset_add;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, int, void> uset_addRange;
    public static readonly delegate* unmanaged[Cdecl]<nint, int> uset_size;
    public static readonly delegate* unmanaged[Cdecl]<nint, int> uset_getItemCount;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, int*, int*, char*, int, UErrorCode*, int> uset_getItem;
    public static readonly delegate* unmanaged[Cdecl]<nint, int, void> uset_closeOver;

    // ---- utrans.h (i18n) ----
    public static readonly delegate* unmanaged[Cdecl]<char*, int, int, char*, int, UParseError*, UErrorCode*, nint> utrans_openU;
    public static readonly delegate* unmanaged[Cdecl]<nint, UErrorCode*, nint> utrans_clone;
    public static readonly delegate* unmanaged[Cdecl]<nint, void> utrans_close;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int*, int, int, int*, UErrorCode*, void> utrans_transUChars;

    // ---- ubrk.h / utext.h ----
    public static readonly delegate* unmanaged[Cdecl]<int, byte*, char*, int, UErrorCode*, nint> ubrk_open;
    public static readonly delegate* unmanaged[Cdecl]<nint, UErrorCode*, nint> ubrk_clone;
    public static readonly delegate* unmanaged[Cdecl]<nint, void> ubrk_close;
    public static readonly delegate* unmanaged[Cdecl]<nint, nint, UErrorCode*, void> ubrk_setUText;
    public static readonly delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, void> ubrk_setText;
    public static readonly delegate* unmanaged[Cdecl]<nint, int> ubrk_first;
    public static readonly delegate* unmanaged[Cdecl]<nint, int> ubrk_next;
    public static readonly delegate* unmanaged[Cdecl]<nint, byte*, long, UErrorCode*, nint> utext_openUTF8;
    public static readonly delegate* unmanaged[Cdecl]<nint, nint> utext_close;

    /// <summary>File name of the common (uc) library that was loaded.</summary>
    public static readonly string LibraryName;

    /// <summary>Symbol suffix in use ("" or "_NN").</summary>
    public static readonly string SymbolSuffix;

    private static readonly nint s_uc;
    private static readonly nint s_i18n;

    static IcuNative()
    {
        if (!TryLoad(out s_uc, out s_i18n, out SymbolSuffix, out LibraryName, out string tried))
        {
            throw new DllNotFoundException(
                "Mecari requires the ICU library (International Components for Unicode), " +
                "but no usable ICU was found. On Windows, icu.dll ships with Windows 10 " +
                "version 1903 and later; on Linux install the libicu package (e.g. " +
                "'apt install libicu-dev' or 'dnf install libicu'). Tried: " + tried);
        }

        u_getVersion = (delegate* unmanaged[Cdecl]<byte*, void>)Uc("u_getVersion");
        u_getUnicodeVersion = (delegate* unmanaged[Cdecl]<byte*, void>)Uc("u_getUnicodeVersion");
        u_errorName = (delegate* unmanaged[Cdecl]<UErrorCode, byte*>)Uc("u_errorName");
        u_charType = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_charType");
        u_hasBinaryProperty = (delegate* unmanaged[Cdecl]<int, UProperty, sbyte>)Uc("u_hasBinaryProperty");
        u_getIntPropertyValue = (delegate* unmanaged[Cdecl]<int, UProperty, int>)Uc("u_getIntPropertyValue");
        u_getIntPropertyMaxValue = (delegate* unmanaged[Cdecl]<UProperty, int>)Uc("u_getIntPropertyMaxValue");
        u_isUWhiteSpace = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isUWhiteSpace");
        u_isprint = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isprint");
        u_isdigit = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isdigit");
        u_isalpha = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isalpha");
        u_isalnum = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isalnum");
        u_isspace = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isspace");
        u_isupper = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_isupper");
        u_islower = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_islower");
        u_ispunct = (delegate* unmanaged[Cdecl]<int, sbyte>)Uc("u_ispunct");
        u_tolower = (delegate* unmanaged[Cdecl]<int, int>)Uc("u_tolower");
        u_toupper = (delegate* unmanaged[Cdecl]<int, int>)Uc("u_toupper");
        u_foldCase = (delegate* unmanaged[Cdecl]<int, uint, int>)Uc("u_foldCase");
        u_charDigitValue = (delegate* unmanaged[Cdecl]<int, int>)Uc("u_charDigitValue");
        u_getPropertyValueName = (delegate* unmanaged[Cdecl]<UProperty, int, int, byte*>)Uc("u_getPropertyValueName");
        u_getPropertyValueEnum = (delegate* unmanaged[Cdecl]<UProperty, byte*, int>)Uc("u_getPropertyValueEnum");
        u_getPropertyName = (delegate* unmanaged[Cdecl]<UProperty, int, byte*>)Uc("u_getPropertyName");
        u_getPropertyEnum = (delegate* unmanaged[Cdecl]<byte*, UProperty>)Uc("u_getPropertyEnum");

        u_strFoldCase = (delegate* unmanaged[Cdecl]<char*, int, char*, int, uint, UErrorCode*, int>)Uc("u_strFoldCase");
        u_strToUpper = (delegate* unmanaged[Cdecl]<char*, int, char*, int, byte*, UErrorCode*, int>)Uc("u_strToUpper");
        u_strToLower = (delegate* unmanaged[Cdecl]<char*, int, char*, int, byte*, UErrorCode*, int>)Uc("u_strToLower");

        uscript_getScript = (delegate* unmanaged[Cdecl]<int, UErrorCode*, UScriptCode>)Uc("uscript_getScript");
        uscript_hasScript = (delegate* unmanaged[Cdecl]<int, UScriptCode, sbyte>)Uc("uscript_hasScript");
        uscript_getScriptExtensions = (delegate* unmanaged[Cdecl]<int, UScriptCode*, int, UErrorCode*, int>)Uc("uscript_getScriptExtensions");
        uscript_getName = (delegate* unmanaged[Cdecl]<UScriptCode, byte*>)Uc("uscript_getName");
        uscript_getShortName = (delegate* unmanaged[Cdecl]<UScriptCode, byte*>)Uc("uscript_getShortName");
        ublock_getCode = (delegate* unmanaged[Cdecl]<int, UBlockCode>)Uc("ublock_getCode");

        unorm2_getNFCInstance = (delegate* unmanaged[Cdecl]<UErrorCode*, nint>)Uc("unorm2_getNFCInstance");
        unorm2_getNFDInstance = (delegate* unmanaged[Cdecl]<UErrorCode*, nint>)Uc("unorm2_getNFDInstance");
        unorm2_getNFKCInstance = (delegate* unmanaged[Cdecl]<UErrorCode*, nint>)Uc("unorm2_getNFKCInstance");
        unorm2_getNFKDInstance = (delegate* unmanaged[Cdecl]<UErrorCode*, nint>)Uc("unorm2_getNFKDInstance");
        unorm2_getNFKCCasefoldInstance = (delegate* unmanaged[Cdecl]<UErrorCode*, nint>)Uc("unorm2_getNFKCCasefoldInstance");
        unorm2_normalize = (delegate* unmanaged[Cdecl]<nint, char*, int, char*, int, UErrorCode*, int>)Uc("unorm2_normalize");
        unorm2_isNormalized = (delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, sbyte>)Uc("unorm2_isNormalized");
        unorm2_quickCheck = (delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, int>)Uc("unorm2_quickCheck");
        unorm2_spanQuickCheckYes = (delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, int>)Uc("unorm2_spanQuickCheckYes");
        unorm2_hasBoundaryBefore = (delegate* unmanaged[Cdecl]<nint, int, sbyte>)Uc("unorm2_hasBoundaryBefore");
        unorm2_hasBoundaryAfter = (delegate* unmanaged[Cdecl]<nint, int, sbyte>)Uc("unorm2_hasBoundaryAfter");
        unorm2_isInert = (delegate* unmanaged[Cdecl]<nint, int, sbyte>)Uc("unorm2_isInert");
        unorm2_getDecomposition = (delegate* unmanaged[Cdecl]<nint, int, char*, int, UErrorCode*, int>)Uc("unorm2_getDecomposition");
        unorm2_getRawDecomposition = (delegate* unmanaged[Cdecl]<nint, int, char*, int, UErrorCode*, int>)Uc("unorm2_getRawDecomposition");
        unorm2_composePair = (delegate* unmanaged[Cdecl]<nint, int, int, int>)Uc("unorm2_composePair");
        unorm2_getCombiningClass = (delegate* unmanaged[Cdecl]<nint, int, byte>)Uc("unorm2_getCombiningClass");

        uset_openPattern = (delegate* unmanaged[Cdecl]<char*, int, UErrorCode*, nint>)Uc("uset_openPattern");
        uset_open = (delegate* unmanaged[Cdecl]<int, int, nint>)Uc("uset_open");
        uset_close = (delegate* unmanaged[Cdecl]<nint, void>)Uc("uset_close");
        uset_cloneAsThawed = (delegate* unmanaged[Cdecl]<nint, nint>)Uc("uset_cloneAsThawed");
        uset_freeze = (delegate* unmanaged[Cdecl]<nint, void>)Uc("uset_freeze");
        uset_isFrozen = (delegate* unmanaged[Cdecl]<nint, sbyte>)Uc("uset_isFrozen");
        uset_contains = (delegate* unmanaged[Cdecl]<nint, int, sbyte>)Uc("uset_contains");
        uset_containsAllCodePoints = (delegate* unmanaged[Cdecl]<nint, char*, int, sbyte>)Uc("uset_containsAllCodePoints");
        uset_containsString = (delegate* unmanaged[Cdecl]<nint, char*, int, sbyte>)Uc("uset_containsString");
        uset_add = (delegate* unmanaged[Cdecl]<nint, int, void>)Uc("uset_add");
        uset_addRange = (delegate* unmanaged[Cdecl]<nint, int, int, void>)Uc("uset_addRange");
        uset_size = (delegate* unmanaged[Cdecl]<nint, int>)Uc("uset_size");
        uset_getItemCount = (delegate* unmanaged[Cdecl]<nint, int>)Uc("uset_getItemCount");
        uset_getItem = (delegate* unmanaged[Cdecl]<nint, int, int*, int*, char*, int, UErrorCode*, int>)Uc("uset_getItem");
        uset_closeOver = (delegate* unmanaged[Cdecl]<nint, int, void>)Uc("uset_closeOver");

        utrans_openU = (delegate* unmanaged[Cdecl]<char*, int, int, char*, int, UParseError*, UErrorCode*, nint>)I18n("utrans_openU");
        utrans_clone = (delegate* unmanaged[Cdecl]<nint, UErrorCode*, nint>)I18n("utrans_clone");
        utrans_close = (delegate* unmanaged[Cdecl]<nint, void>)I18n("utrans_close");
        utrans_transUChars = (delegate* unmanaged[Cdecl]<nint, char*, int*, int, int, int*, UErrorCode*, void>)I18n("utrans_transUChars");

        ubrk_open = (delegate* unmanaged[Cdecl]<int, byte*, char*, int, UErrorCode*, nint>)Uc("ubrk_open");
        ubrk_clone = (delegate* unmanaged[Cdecl]<nint, UErrorCode*, nint>)Uc("ubrk_clone");
        ubrk_close = (delegate* unmanaged[Cdecl]<nint, void>)Uc("ubrk_close");
        ubrk_setUText = (delegate* unmanaged[Cdecl]<nint, nint, UErrorCode*, void>)Uc("ubrk_setUText");
        ubrk_setText = (delegate* unmanaged[Cdecl]<nint, char*, int, UErrorCode*, void>)Uc("ubrk_setText");
        ubrk_first = (delegate* unmanaged[Cdecl]<nint, int>)Uc("ubrk_first");
        ubrk_next = (delegate* unmanaged[Cdecl]<nint, int>)Uc("ubrk_next");
        utext_openUTF8 = (delegate* unmanaged[Cdecl]<nint, byte*, long, UErrorCode*, nint>)Uc("utext_openUTF8");
        utext_close = (delegate* unmanaged[Cdecl]<nint, nint>)Uc("utext_close");
    }

    /// <summary>Forces the library to load (throws DllNotFoundException if ICU is missing).</summary>
    public static void EnsureLoaded()
    {
        _ = LibraryName;
    }

    private static nint Uc(string name) => Resolve(s_uc, name);

    private static nint I18n(string name) => Resolve(s_i18n, name);

    private static nint Resolve(nint library, string name)
    {
        if (NativeLibrary.TryGetExport(library, name + SymbolSuffix, out nint address))
        {
            return address;
        }
        throw new EntryPointNotFoundException(
            $"ICU function '{name}{SymbolSuffix}' was not found in {LibraryName}. " +
            "The installed ICU is too old for Mecari.");
    }

    private static bool TryLoad(out nint uc, out nint i18n, out string suffix, out string name,
        out string tried)
    {
        var attempts = new List<string>();
        uc = i18n = 0;
        suffix = "";
        name = "";
        tried = "";

        if (OperatingSystem.IsWindows())
        {
            // Windows 10 1903+ ships a combined icu.dll with unversioned symbols.
            attempts.Add("icu.dll");
            if (NativeLibrary.TryLoad("icu.dll", typeof(IcuNative).Assembly,
                    DllImportSearchPath.System32, out nint handle) &&
                NativeLibrary.TryGetExport(handle, "u_getVersion", out _))
            {
                uc = i18n = handle;
                name = "icu.dll";
                return true;
            }
            // Application-local ICU (icuucNN.dll / icuinNN.dll).
            for (int version = 100; version >= 50; version--)
            {
                string ucName = $"icuuc{version}.dll";
                string inName = $"icuin{version}.dll";
                if (NativeLibrary.TryLoad(ucName, typeof(IcuNative).Assembly, null, out nint ucHandle) &&
                    NativeLibrary.TryLoad(inName, typeof(IcuNative).Assembly, null, out nint inHandle))
                {
                    if (TrySuffix(ucHandle, version, out suffix))
                    {
                        uc = ucHandle;
                        i18n = inHandle;
                        name = ucName;
                        return true;
                    }
                }
            }
            attempts.Add("icuucNN.dll/icuinNN.dll (NN=50..100)");
        }
        else if (OperatingSystem.IsMacOS() || OperatingSystem.IsIOS())
        {
            foreach (string candidate in new[] { "/usr/lib/libicucore.dylib", "libicucore.dylib" })
            {
                attempts.Add(candidate);
                if (NativeLibrary.TryLoad(candidate, out nint handle) &&
                    NativeLibrary.TryGetExport(handle, "u_getVersion", out _))
                {
                    uc = i18n = handle;
                    name = candidate;
                    return true;
                }
            }
        }
        else
        {
            // Linux and other Unix systems: libicuuc.so.NN / libicui18n.so.NN.
            for (int version = 100; version >= 50; version--)
            {
                string ucName = $"libicuuc.so.{version}";
                if (!NativeLibrary.TryLoad(ucName, out nint ucHandle))
                {
                    continue;
                }
                if (!NativeLibrary.TryLoad($"libicui18n.so.{version}", out nint inHandle))
                {
                    attempts.Add($"libicui18n.so.{version}");
                    continue;
                }
                if (TrySuffix(ucHandle, version, out suffix))
                {
                    uc = ucHandle;
                    i18n = inHandle;
                    name = ucName;
                    return true;
                }
            }
            attempts.Add("libicuuc.so.NN/libicui18n.so.NN (NN=50..100)");
            if (NativeLibrary.TryLoad("libicuuc.so", out nint plainUc) &&
                NativeLibrary.TryLoad("libicui18n.so", out nint plainIn))
            {
                for (int version = 100; version >= 50; version--)
                {
                    if (TrySuffix(plainUc, version, out suffix))
                    {
                        uc = plainUc;
                        i18n = plainIn;
                        name = "libicuuc.so";
                        return true;
                    }
                }
            }
            attempts.Add("libicuuc.so/libicui18n.so");
        }

        tried = string.Join(", ", attempts);
        return false;
    }

    private static bool TrySuffix(nint handle, int version, out string suffix)
    {
        foreach (string candidate in new[] { $"_{version}", $"_{version / 10}_{version % 10}", "" })
        {
            if (NativeLibrary.TryGetExport(handle, "u_getVersion" + candidate, out _))
            {
                suffix = candidate;
                return true;
            }
        }
        suffix = "";
        return false;
    }

    /// <summary>Converts a NUL-terminated ASCII string returned by ICU.</summary>
    public static string? PtrToString(byte* p) => p == null ? null : Marshal.PtrToStringUTF8((nint)p);
}
