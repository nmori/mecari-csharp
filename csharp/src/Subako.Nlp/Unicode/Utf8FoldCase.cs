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

// C# port of subako_nlp/unicode/utf8_fold_case.h/.cc.
//
// The C++ code calls icu::CaseMap::utf8Fold. The ICU C API has no UTF-8 fold
// function that records edits, so this port reproduces utf8Fold code point by
// code point: each well-formed code point is full-case-folded with ICU
// (u_strFoldCase); unchanged code points and ill-formed bytes are copied and
// recorded as unchanged, changed code points are recorded as one replacement
// each, exactly as ICU's toLower/fold loop does.

using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;

namespace Subako.Nlp.Unicode;

/// <summary>UTF-8 case folding (port of <c>utf8_fold_case.h</c>).</summary>
public static class Utf8CaseFolding
{
    /// <summary>
    /// Case-folds a UTF-8 string (U_FOLD_CASE_DEFAULT) and returns the result.
    /// Optionally records edits in <paramref name="edits"/>.
    /// Case folding is locale-independent and not context-sensitive.
    /// </summary>
    public static byte[] Utf8FoldCase(ReadOnlySpan<byte> input, IcuEdits? edits = null) =>
        Utf8FoldCase(UStringOptions.FoldCaseDefault, input, edits);

    /// <summary>
    /// Case-folds a UTF-8 string using the specified ICU fold options (e.g.
    /// U_FOLD_CASE_DEFAULT or U_FOLD_CASE_EXCLUDE_SPECIAL_I) and returns the
    /// result. Optionally records edits in <paramref name="edits"/>; the edits
    /// are reset first unless <paramref name="options"/> has U_EDITS_NO_RESET.
    /// </summary>
    public static byte[] Utf8FoldCase(uint options, ReadOnlySpan<byte> input, IcuEdits? edits = null)
    {
        var output = new List<byte>(input.Length);
        if (edits != null && (options & UStringOptions.EditsNoReset) == 0)
        {
            edits.Reset();
        }
        uint foldOptions = options & UStringOptions.FoldCaseExcludeSpecialI;
        bool omitUnchanged = (options & UStringOptions.OmitUnchangedText) != 0;

        int unchanged = 0;
        int i = 0;
        Span<byte> buffer = stackalloc byte[4];
        while (i < input.Length)
        {
            ReadOnlySpan<byte> rest = input[i..];
            if (!Utf8Decode.DecodeUtf8(rest, out int c, out int len))
            {
                // Ill-formed byte: passed through unchanged.
                if (!omitUnchanged) output.Add(rest[0]);
                ++unchanged;
                ++i;
                continue;
            }
            string? folded = UCaseMap.FullFoldCodePoint(c, foldOptions);
            if (folded is null)
            {
                if (!omitUnchanged)
                {
                    for (int k = 0; k < len; ++k) output.Add(rest[k]);
                }
                unchanged += len;
                i += len;
                continue;
            }
            if (unchanged > 0)
            {
                edits?.AddUnchanged(unchanged);
                unchanged = 0;
            }
            int newLength = 0;
            for (int k = 0; k < folded.Length; ++k)
            {
                int cp = folded[k];
                if (char.IsHighSurrogate(folded[k]) && k + 1 < folded.Length && char.IsLowSurrogate(folded[k + 1]))
                {
                    cp = char.ConvertToUtf32(folded[k], folded[k + 1]);
                    ++k;
                }
                int n = Utf8Encode.UnsafeEncodeUtf8(cp, buffer);
                for (int b = 0; b < n; ++b) output.Add(buffer[b]);
                newLength += n;
            }
            edits?.AddReplace(len, newLength);
            i += len;
        }
        if (unchanged > 0)
        {
            edits?.AddUnchanged(unchanged);
        }

        if (edits != null)
        {
            UErrorCode errorCode = UErrorCode.ZeroError;
            edits.CopyErrorTo(ref errorCode);
            if (Icu.Failure(errorCode))
            {
                throw Status.InvalidArgument("ICU edits error: " + Icu.ErrorName(errorCode));
            }
        }
        return output.ToArray();
    }

    /// <summary>Case-folds a UTF-8 string in-place. Optionally records edits.</summary>
    public static void Utf8FoldCase(ref byte[] text, IcuEdits? edits = null) =>
        text = Utf8FoldCase(UStringOptions.FoldCaseDefault, text, edits);

    /// <summary>Case-folds a UTF-8 string in-place using the specified ICU fold options.</summary>
    public static void Utf8FoldCase(uint options, ref byte[] text, IcuEdits? edits = null) =>
        text = Utf8FoldCase(options, text, edits);
}
