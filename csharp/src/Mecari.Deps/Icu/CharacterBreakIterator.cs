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

// Extended grapheme cluster boundaries (UAX #29) through ICU's character
// break iterator (ubrk.h, UBRK_CHARACTER), working directly on UTF-8 through
// utext_openUTF8 so that boundaries are UTF-8 byte offsets.

using System.Collections.Concurrent;

namespace Mecari.Deps.Icu;

/// <summary>Grapheme cluster (character) break iteration. Thread-safe.</summary>
public static unsafe class CharacterBreakIterator
{
    private const int UbrkCharacter = 0;
    private const int UbrkDone = -1;

    private static readonly ConcurrentBag<nint> s_pool = new();
    private static readonly Lazy<nint> s_prototype = new(CreatePrototype);

    /// <summary>
    /// Returns all grapheme cluster boundaries of <paramref name="utf8"/> as
    /// ascending byte offsets, including 0 and <c>utf8.Length</c> (just 0 for
    /// empty text). Ill-formed UTF-8 sequences are treated as U+FFFD by ICU.
    /// </summary>
    public static List<int> GetBoundariesUtf8(ReadOnlySpan<byte> utf8)
    {
        var result = new List<int>();
        nint iterator = Rent();
        nint utext = 0;
        try
        {
            fixed (byte* p = utf8)
            {
                byte dummy = 0;
                byte* text = p == null ? &dummy : p;
                UErrorCode error = UErrorCode.ZeroError;
                utext = IcuNative.utext_openUTF8(0, text, utf8.Length, &error);
                Icu.ThrowIfFailure(error, "utext_openUTF8");
                IcuNative.ubrk_setUText(iterator, utext, &error);
                Icu.ThrowIfFailure(error, "ubrk_setUText");
                for (int b = IcuNative.ubrk_first(iterator); b != UbrkDone; b = IcuNative.ubrk_next(iterator))
                {
                    result.Add(b);
                }
                // Detach the text before the pinned buffer goes away.
                char empty = '\0';
                IcuNative.ubrk_setText(iterator, &empty, 0, &error);
            }
        }
        finally
        {
            if (utext != 0)
            {
                IcuNative.utext_close(utext);
            }
            s_pool.Add(iterator);
        }
        return result;
    }

    /// <summary>Boundaries of UTF-16 text as UTF-16 offsets, including 0 and the length.</summary>
    public static List<int> GetBoundaries(ReadOnlySpan<char> text)
    {
        var result = new List<int>();
        nint iterator = Rent();
        try
        {
            fixed (char* p = text)
            {
                char dummy = '\0';
                char* t = p == null ? &dummy : p;
                UErrorCode error = UErrorCode.ZeroError;
                IcuNative.ubrk_setText(iterator, t, text.Length, &error);
                Icu.ThrowIfFailure(error, "ubrk_setText");
                for (int b = IcuNative.ubrk_first(iterator); b != UbrkDone; b = IcuNative.ubrk_next(iterator))
                {
                    result.Add(b);
                }
                IcuNative.ubrk_setText(iterator, &dummy, 0, &error);
            }
        }
        finally
        {
            s_pool.Add(iterator);
        }
        return result;
    }

    private static nint Rent()
    {
        if (s_pool.TryTake(out nint iterator))
        {
            return iterator;
        }
        UErrorCode error = UErrorCode.ZeroError;
        iterator = IcuNative.ubrk_clone(s_prototype.Value, &error);
        Icu.ThrowIfFailure(error, "ubrk_clone");
        return iterator;
    }

    private static nint CreatePrototype()
    {
        UErrorCode error = UErrorCode.ZeroError;
        byte root = 0;
        char empty = '\0';
        nint iterator = IcuNative.ubrk_open(UbrkCharacter, &root, &empty, 0, &error);
        Icu.ThrowIfFailure(error, "ubrk_open(UBRK_CHARACTER)");
        return iterator;
    }
}
