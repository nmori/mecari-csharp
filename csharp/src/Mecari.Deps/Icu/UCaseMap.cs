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

// Full (string) case mapping of ICU's ustring.h: u_strFoldCase,
// u_strToUpper, u_strToLower, plus a cached per-code-point full case folding
// used to replicate icu::CaseMap::utf8Fold with edits in managed code.

using System.Collections.Concurrent;

namespace Mecari.Deps.Icu;

/// <summary>Full case mapping of strings (ICU <c>ustring.h</c>). Thread-safe.</summary>
public static unsafe class UCaseMap
{
    private static readonly object s_tableLock = new();
    private static readonly string?[]?[] s_bmpFoldTables = new string?[]?[2];
    private static readonly ConcurrentDictionary<long, string?> s_supplementaryFolds = new();

    /// <summary>u_strFoldCase: full case folding (locale-independent, not context-sensitive).</summary>
    public static string FoldCase(ReadOnlySpan<char> text, uint options = UStringOptions.FoldCaseDefault)
    {
        return Transform(text, (dest, cap, src, len, err) => IcuNative.u_strFoldCase(dest, cap, src, len, options, err),
            "u_strFoldCase");
    }

    /// <summary>u_strToUpper with an ICU locale ID (e.g. "ja"; "" or null for root).</summary>
    public static string ToUpper(ReadOnlySpan<char> text, string? locale)
    {
        byte[] loc = UChar.AsciiZ(locale ?? "");
        fixed (byte* l = loc)
        {
            byte* lp = l;
            return Transform(text, (dest, cap, src, len, err) => IcuNative.u_strToUpper(dest, cap, src, len, lp, err),
                "u_strToUpper");
        }
    }

    /// <summary>u_strToLower with an ICU locale ID (e.g. "ja"; "" or null for root).</summary>
    public static string ToLower(ReadOnlySpan<char> text, string? locale)
    {
        byte[] loc = UChar.AsciiZ(locale ?? "");
        fixed (byte* l = loc)
        {
            byte* lp = l;
            return Transform(text, (dest, cap, src, len, err) => IcuNative.u_strToLower(dest, cap, src, len, lp, err),
                "u_strToLower");
        }
    }

    /// <summary>
    /// Full case folding of a single code point (ICU <c>ucase_toFullFolding</c>
    /// as used by <c>CaseMap::utf8Fold</c>). Returns null if the code point
    /// folds to itself (ICU then records it as unchanged text), otherwise the
    /// folded string. Results are cached; thread-safe.
    /// </summary>
    public static string? FullFoldCodePoint(int c, uint options = UStringOptions.FoldCaseDefault)
    {
        int optionIndex = (options & UStringOptions.FoldCaseExcludeSpecialI) != 0 ? 1 : 0;
        if (c < 0x10000)
        {
            string?[] table = s_bmpFoldTables[optionIndex] ?? BuildBmpTable(optionIndex);
            return table[c];
        }
        long key = ((long)optionIndex << 32) | (uint)c;
        return s_supplementaryFolds.GetOrAdd(key, static k => FoldOne((int)(k & 0xFFFFFFFF), (uint)(k >> 32)));
    }

    private static string?[] BuildBmpTable(int optionIndex)
    {
        lock (s_tableLock)
        {
            if (s_bmpFoldTables[optionIndex] is { } existing)
            {
                return existing;
            }
            var table = new string?[0x10000];
            uint options = (uint)optionIndex;
            for (int c = 0; c < 0x10000; c++)
            {
                if (c is >= 0xD800 and <= 0xDFFF)
                {
                    continue;
                }
                table[c] = FoldOne(c, options);
            }
            s_bmpFoldTables[optionIndex] = table;
            return table;
        }
    }

    private static string? FoldOne(int c, uint options)
    {
        Span<char> src = stackalloc char[2];
        int srcLength = new System.Text.Rune(c).EncodeToUtf16(src);
        Span<char> dest = stackalloc char[8];
        UErrorCode error = UErrorCode.ZeroError;
        int length;
        fixed (char* s = src)
        fixed (char* d = dest)
        {
            length = IcuNative.u_strFoldCase(d, dest.Length, s, srcLength, options, &error);
        }
        Icu.ThrowIfFailure(error, "u_strFoldCase");
        if (length > dest.Length)
        {
            throw new IcuException(UErrorCode.BufferOverflowError, "u_strFoldCase: unexpected long folding");
        }
        ReadOnlySpan<char> result = dest[..length];
        return result.SequenceEqual(src[..srcLength]) ? null : new string(result);
    }

    private delegate int StringFunction(char* dest, int capacity, char* src, int length, UErrorCode* error);

    private static string Transform(ReadOnlySpan<char> text, StringFunction function, string name)
    {
        int capacity = text.Length + 16;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            char[] buffer = new char[capacity];
            UErrorCode error = UErrorCode.ZeroError;
            int length;
            fixed (char* src = text)
            fixed (char* dest = buffer)
            {
                length = function(dest, buffer.Length, src, text.Length, &error);
            }
            if (error == UErrorCode.BufferOverflowError)
            {
                capacity = length;
                continue;
            }
            Icu.ThrowIfFailure(error, name);
            return new string(buffer, 0, length);
        }
        throw new IcuException(UErrorCode.BufferOverflowError, name + ": buffer overflow");
    }
}
