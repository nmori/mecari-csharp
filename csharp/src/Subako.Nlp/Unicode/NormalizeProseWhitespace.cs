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

// C# port of subako_nlp/unicode/normalize_prose_whitespace.h/.cc.

using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;

namespace Subako.Nlp.Unicode;

/// <summary>Options for <see cref="ProseWhitespace.NormalizeProseWhitespace(NormalizeProseWhitespaceOptions, ref byte[], IcuEdits?)"/>.</summary>
public sealed class NormalizeProseWhitespaceOptions
{
    /// <summary>If true, removes leading whitespace instead of collapsing it.</summary>
    public bool RemoveLeading { get; set; }

    /// <summary>If true, removes trailing whitespace instead of collapsing it.</summary>
    public bool RemoveTrailing { get; set; }

    /// <summary>Returns true if the given code point is considered whitespace.</summary>
    public Func<int, bool> IsWhitespace { get; set; } = ProseWhitespace.CodePointHasWhiteSpaceProperty;
}

/// <summary>Prose whitespace normalization (port of <c>normalize_prose_whitespace.h</c>).</summary>
public static class ProseWhitespace
{
    /// <summary>
    /// Returns true if the given code point has the Unicode White_Space
    /// property (identical to u_isUWhiteSpace).
    /// </summary>
    public static bool CodePointHasWhiteSpaceProperty(int cp) => UChar.IsUWhiteSpace(cp);

    private static ReadOnlySpan<byte> GetReplacement(int newlineCount)
    {
        if (newlineCount >= 2) return "\n\n"u8;
        if (newlineCount == 1) return "\n"u8;
        return " "u8;
    }

    /// <summary>
    /// Normalizes and collapses all consecutive whitespace in a UTF-8 string to
    /// one of: a single space, a single newline, or a double newline.
    ///
    /// A sequence containing two or more newlines collapses to "\n\n", a
    /// sequence containing a single newline collapses to "\n", and any other
    /// whitespace sequence collapses to " ".
    ///
    /// If <paramref name="edits"/> is non-null it MUST be pre-initialized (e.g.
    /// <c>edits.AddUnchanged(text.Length)</c>); when changes occur, this step's
    /// edits are composed onto it via ComposeEdits.
    ///
    /// Throws StatusException (InvalidArgument) if <paramref name="text"/> is
    /// not valid UTF-8, or if composing edits fails.
    /// </summary>
    public static void NormalizeProseWhitespace(NormalizeProseWhitespaceOptions options, ref byte[] text,
                                                IcuEdits? edits = null)
    {
        IcuEdits? stepEdits = edits != null ? new IcuEdits() : null;
        byte[] input = text;
        var result = new List<byte>(input.Length);
        bool hasChanges = false;

        void AppendWhitespace(ReadOnlySpan<byte> origWs, ReadOnlySpan<byte> replacement)
        {
            for (int k = 0; k < replacement.Length; ++k) result.Add(replacement[k]);
            if (!origWs.SequenceEqual(replacement))
            {
                hasChanges = true;
                stepEdits?.AddReplace(origWs.Length, replacement.Length);
            }
            else
            {
                stepEdits?.AddUnchanged(origWs.Length);
            }
        }

        int whitespaceOffset = -1;
        int newlineCount = 0;
        int offset = 0;
        while (offset < input.Length)
        {
            if (!Utf8Decode.DecodeUtf8(input.AsSpan(offset), out int cp, out int cpLen))
            {
                throw Status.InvalidArgument("Invalid UTF-8 at byte " + offset);
            }
            int cpStart = offset;
            offset += cpLen;
            if (options.IsWhitespace(cp))
            {
                if (whitespaceOffset < 0) whitespaceOffset = cpStart;
                if (cp == '\n') ++newlineCount;
            }
            else
            {
                if (whitespaceOffset >= 0)
                {
                    bool isLeading = whitespaceOffset == 0 && result.Count == 0;
                    ReadOnlySpan<byte> replacement =
                        (isLeading && options.RemoveLeading) ? [] : GetReplacement(newlineCount);
                    AppendWhitespace(input.AsSpan(whitespaceOffset, cpStart - whitespaceOffset), replacement);
                    whitespaceOffset = -1;
                    newlineCount = 0;
                }
                for (int k = cpStart; k < offset; ++k) result.Add(input[k]);
                stepEdits?.AddUnchanged(cpLen);
            }
        }

        if (whitespaceOffset >= 0)
        {
            bool isLeading = whitespaceOffset == 0 && result.Count == 0;
            ReadOnlySpan<byte> replacement =
                (options.RemoveTrailing || (isLeading && options.RemoveLeading)) ? [] : GetReplacement(newlineCount);
            AppendWhitespace(input.AsSpan(whitespaceOffset), replacement);
        }

        if (hasChanges)
        {
            if (edits != null)
            {
                edits.CopyFrom(IcuEdits.ComposeEdits(edits, stepEdits!));
            }
            text = result.ToArray();
        }
    }

    /// <summary>Normalizes prose whitespace with default options.</summary>
    public static void NormalizeProseWhitespace(ref byte[] text, IcuEdits? edits = null) =>
        NormalizeProseWhitespace(new NormalizeProseWhitespaceOptions(), ref text, edits);
}
