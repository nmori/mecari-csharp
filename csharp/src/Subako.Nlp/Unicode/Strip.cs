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

// C# port of subako_nlp/unicode/strip.h/.cc.

namespace Subako.Nlp.Unicode;

/// <summary>Code point trimming helpers (port of <c>strip.h</c>).</summary>
public static class Strip
{
    /// <summary>Left-trims from <paramref name="text"/> code points matching <paramref name="predicate"/>.</summary>
    public static ReadOnlySpan<byte> StripLeading(ReadOnlySpan<byte> text, Func<int, bool> predicate)
    {
        var codePoints = new UnsafeUtf8CodePoints(text);
        UnsafeUtf8CodePointIterator it = codePoints.Begin();
        UnsafeUtf8CodePointIterator end = codePoints.End();
        while (it != end && predicate(it.Current))
        {
            it.Increment();
        }
        return text[it.Offset..];
    }

    /// <summary>Right-trims from <paramref name="text"/> code points matching <paramref name="predicate"/>.</summary>
    public static ReadOnlySpan<byte> StripTrailing(ReadOnlySpan<byte> text, Func<int, bool> predicate)
    {
        var codePoints = new UnsafeUtf8CodePoints(text);
        UnsafeUtf8CodePointIterator it = codePoints.End();
        UnsafeUtf8CodePointIterator begin = codePoints.Begin();
        while (it != begin)
        {
            UnsafeUtf8CodePointIterator prev = it;
            prev.Decrement();
            if (!predicate(prev.Current)) break;
            it = prev;
        }
        return text[..it.Offset];
    }

    /// <summary>Trims from <paramref name="text"/> code points matching <paramref name="predicate"/>.</summary>
    public static ReadOnlySpan<byte> StripLeadingAndTrailing(ReadOnlySpan<byte> text, Func<int, bool> predicate) =>
        StripTrailing(StripLeading(text, predicate), predicate);
}
