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

// C# port of subako_nlp/unicode/re2_tracked_rewrite.h/.cc.
//
// absl::string_view submatches become Re2Group byte ranges of the text being
// rewritten, so the replacer and AppendWithBackrefs receive the text
// together with the groups. A replacer error (C++ non-OK StatusOr) is a
// thrown StatusException; the text and edits are left unmodified.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Re2;

namespace Subako.Nlp.Unicode;

/// <summary>
/// Replacer callback for <see cref="Re2TrackedRewrite.RewriteInContext"/>.
/// <paramref name="matches"/>[0] is the target match and subsequent elements
/// correspond to capturing groups inside the target match; all are byte
/// ranges of <paramref name="text"/>. Appends the replacement to
/// <paramref name="output"/> and returns true, or returns false if no
/// replacement is made. When <paramref name="edits"/> is non-null, it must
/// record the edits corresponding to replacing <c>matches[0]</c>.
/// </summary>
public delegate bool RewriteReplacer(ReadOnlySpan<byte> text, ReadOnlySpan<Re2Group> matches, List<byte> output,
                                     IcuEdits? edits);

/// <summary>Regexp rewriting with edit tracking (port of <c>re2_tracked_rewrite.h</c>).</summary>
public static class Re2TrackedRewrite
{
    /// <summary>The maximum number of capturing groups allowed in a rewrite rule's regexp.</summary>
    public const int MaxRewriteInContextCapturingGroups = 15;

    private const int MaxMatchedGroups = 2 + MaxRewriteInContextCapturingGroups;

    // Advances by one Unicode code point.
    private static bool NextCodePoint(byte[] text, ref int currentPos, List<byte> output, IcuEdits? edits)
    {
        if (currentPos >= text.Length)
        {
            return false;
        }
        int cpLen = Math.Min(Utf8Decode.FirstUtf8CodePointLen(text[currentPos]), text.Length - currentPos);
        for (int k = 0; k < cpLen; ++k) output.Add(text[currentPos + k]);
        edits?.AddUnchanged(cpLen);
        currentPos += cpLen;
        return true;
    }

    private static void CheckContextRegexp(string contextName, string pattern)
    {
        if (pattern.Length == 0) return;
        var test = new Re2Regex(pattern);
        if (!test.Ok)
        {
            throw Status.InvalidArgument("Invalid " + contextName + " regexp: " + test.Error);
        }
        if (test.NumberOfCapturingGroups > 0)
        {
            throw Status.InvalidArgument("Capturing groups are not allowed in " + contextName + " regexp");
        }
    }

    /// <summary>
    /// Compiles a regular expression pattern with surrounding non-capturing
    /// context: <c>(?:left_context)(match)(?:right_context)</c>.
    ///
    /// Validates that neither context contains capturing groups. Capturing
    /// group 1 is guaranteed to be <paramref name="match"/>; any capturing
    /// groups inside <paramref name="match"/> become groups 2, 3, etc.
    /// Throws StatusException (InvalidArgument) on error.
    /// </summary>
    public static Re2Regex CompileContextRegexp(string leftContext, string match, string rightContext)
    {
        if (leftContext.Length == 0 && match.Length == 0 && rightContext.Length == 0)
        {
            throw Status.InvalidArgument("At least one of left_context, match, right_context must be nonempty");
        }

        CheckContextRegexp("left_context", leftContext);
        CheckContextRegexp("right_context", rightContext);
        if (match.StartsWith('?'))
        {
            throw Status.InvalidArgument("match pattern cannot start with '?'");
        }
        {
            var test = new Re2Regex(match);
            if (!test.Ok)
            {
                throw Status.InvalidArgument("Invalid match regexp: " + test.Error);
            }
        }

        var combinedPattern = new StringBuilder();
        if (leftContext.Length > 0)
        {
            combinedPattern.Append("(?:").Append(leftContext).Append(')');
        }
        combinedPattern.Append('(').Append(match).Append(')');
        if (rightContext.Length > 0)
        {
            combinedPattern.Append("(?:").Append(rightContext).Append(')');
        }

        var matcher = new Re2Regex(combinedPattern.ToString());
        if (!matcher.Ok)
        {
            throw Status.InvalidArgument("Failed to compile combined regexp '" + combinedPattern + "': " +
                                         matcher.Error);
        }
        if (matcher.NumberOfCapturingGroups < 1)
        {
            throw Status.InvalidArgument("Compiled regexp has no capturing groups: '" + combinedPattern + "'");
        }
        return matcher;
    }

    /// <summary>
    /// Rewrites <paramref name="text"/> in place by searching for occurrences
    /// of <paramref name="regexp"/> (compiled via <see cref="CompileContextRegexp"/>)
    /// and replacing the matched target (group 1) with the bytes produced by
    /// <paramref name="replacer"/>. Left context is preserved; right context is
    /// not consumed, allowing overlapping context matches.
    ///
    /// If <paramref name="edits"/> is non-null it MUST be pre-initialized (e.g.
    /// <c>edits.AddUnchanged(text.Length)</c>); when replacements occur, this
    /// step's edits are composed onto it via ComposeEdits.
    /// </summary>
    public static void RewriteInContext(Re2Regex regexp, RewriteReplacer replacer, ref byte[] text,
                                        IcuEdits? edits = null)
    {
        if (!regexp.Ok)
        {
            throw Status.InvalidArgument("Invalid regexp passed to RewriteInContext");
        }

        int numCapturingGroups = regexp.NumberOfCapturingGroups;
        if (numCapturingGroups < 1)
        {
            throw Status.InvalidArgument(
                "Regexp passed to RewriteInContext must have at least one capturing group representing the " +
                "match target");
        }
        int numMatchRefs = Math.Min(numCapturingGroups + 1, MaxMatchedGroups);

        IcuEdits? stepEdits = edits != null ? new IcuEdits() : null;
        byte[] data = text;
        var output = new List<byte>(data.Length);

        int p = 0;
        int dataEnd = data.Length;
        int lastMatchEnd = -1;
        int replacementCount = 0;
        var matchedGroups = new Re2Group[numMatchRefs];

        while (p <= dataEnd)
        {
            if (!regexp.Match(data, p, data.Length, Re2Anchor.Unanchored, matchedGroups))
            {
                break;
            }

            if (p < matchedGroups[0].Start)
            {
                int nbytesBeforeMatch = matchedGroups[0].Start - p;
                for (int k = p; k < matchedGroups[0].Start; ++k) output.Add(data[k]);
                stepEdits?.AddUnchanged(nbytesBeforeMatch);
                p = matchedGroups[0].Start;
            }

            if (matchedGroups[0].Start == lastMatchEnd && matchedGroups[0].IsEmpty)
            {
                if (!NextCodePoint(data, ref p, output, stepEdits))
                {
                    break;
                }
                continue;
            }

            if (!matchedGroups[1].Matched)
            {
                matchedGroups[1] = new Re2Group(matchedGroups[0].Start, 0);
            }
            Re2Group toReplace = matchedGroups[1];
            int leftContextSize = toReplace.Start - matchedGroups[0].Start;

            int sizeBeforeMatch = output.Count;
            if (leftContextSize > 0)
            {
                for (int k = 0; k < leftContextSize; ++k) output.Add(data[matchedGroups[0].Start + k]);
            }

            int sizeBeforeReplacement = output.Count;
            ReadOnlySpan<Re2Group> userMatches = matchedGroups.AsSpan(1, numMatchRefs - 1);

            IcuEdits? matchEdits = stepEdits != null ? new IcuEdits() : null;

            bool replaced = replacer(data, userMatches, output, matchEdits);
            if (!replaced)
            {
                // Roll back the appended left context.
                output.RemoveRange(sizeBeforeMatch, output.Count - sizeBeforeMatch);
                p = matchedGroups[0].Start;
                if (!NextCodePoint(data, ref p, output, stepEdits))
                {
                    break;
                }
                continue;
            }

            if (leftContextSize > 0)
            {
                stepEdits?.AddUnchanged(leftContextSize);
            }

            if (matchEdits != null)
            {
                if (matchEdits.HasChanges)
                {
                    ++replacementCount;
                }
                IcuEdits.AppendEdits(matchEdits, stepEdits!);
            }
            else
            {
                int replacedLength = output.Count - sizeBeforeReplacement;
                bool same = replacedLength == toReplace.Length;
                for (int k = 0; same && k < replacedLength; ++k)
                {
                    same = output[sizeBeforeReplacement + k] == data[toReplace.Start + k];
                }
                if (!same) ++replacementCount;
            }

            int matchBytesConsumed = leftContextSize + toReplace.Length;
            if (matchBytesConsumed > 0)
            {
                p = matchedGroups[0].Start + matchBytesConsumed;
                lastMatchEnd = p;
            }
            else
            {
                p = matchedGroups[0].Start;
                if (!NextCodePoint(data, ref p, output, stepEdits))
                {
                    break;
                }
            }
        }

        if (replacementCount == 0) return;

        if (p < dataEnd)
        {
            int trailingBytes = dataEnd - p;
            for (int k = p; k < dataEnd; ++k) output.Add(data[k]);
            if (edits != null) stepEdits!.AddUnchanged(trailingBytes);
        }

        if (edits != null)
        {
            edits.CopyFrom(IcuEdits.ComposeEdits(edits, stepEdits!));
        }
        text = output.ToArray();
    }

    /// <summary>
    /// Appends <paramref name="rewrite"/> to <paramref name="output"/>, replacing
    /// backslash substitutions with elements of <paramref name="matches"/>
    /// (byte ranges of <paramref name="text"/>): \\ is a literal backslash and
    /// \0 through \9 are the corresponding matches.
    ///
    /// If an escape sequence is invalid or references a group index &gt;=
    /// matches.Length, throws StatusException (InvalidArgument) and leaves
    /// <paramref name="output"/> unchanged.
    ///
    /// If <paramref name="edits"/> is non-null and <paramref name="rewrite"/> is
    /// "\1" (a subspan of matches[0]) or "\0", fine-grained edits are recorded.
    /// </summary>
    public static void AppendWithBackrefs(ReadOnlySpan<byte> rewrite, ReadOnlySpan<byte> text,
                                          ReadOnlySpan<Re2Group> matches, List<byte> output, IcuEdits? edits = null)
    {
        if (edits != null && rewrite.SequenceEqual("\\1"u8) && matches.Length >= 2 && matches[1].Matched)
        {
            // A limited form of fine-grained edit tracking is supported for
            // the backreference "\1" when it is a subspan of "\0".
            int prefixLen = matches[1].Start - matches[0].Start;
            int suffixLen = matches[0].Length - prefixLen - matches[1].Length;
            AppendBytes(output, matches[1].Slice(text));
            edits.AddReplace(prefixLen, 0);
            edits.AddUnchanged(matches[1].Length);
            edits.AddReplace(suffixLen, 0);
            return;
        }

        if (edits != null && rewrite.SequenceEqual("\\0"u8) && !matches.IsEmpty)
        {
            AppendBytes(output, matches[0].Slice(text));
            edits.AddUnchanged(matches[0].Length);
            return;
        }

        int initialOutSize = output.Count;
        for (int s = 0; s < rewrite.Length; ++s)
        {
            if (rewrite[s] != '\\')
            {
                output.Add(rewrite[s]);
                continue;
            }
            ++s;
            if (s == rewrite.Length)
            {
                output.RemoveRange(initialOutSize, output.Count - initialOutSize);
                throw Status.InvalidArgument("Rewrite pattern error: '\\' not allowed at end of '" +
                                             Encoding.UTF8.GetString(rewrite) + "'.");
            }
            byte c = rewrite[s];
            if (c == '\\')
            {
                output.Add((byte)'\\');
            }
            else if (c >= '0' && c <= '9')
            {
                int n = c - '0';
                if (n >= matches.Length)
                {
                    output.RemoveRange(initialOutSize, output.Count - initialOutSize);
                    throw Status.InvalidArgument("Rewrite pattern '" + Encoding.UTF8.GetString(rewrite) +
                                                 "' requests group \\" + n + ", but matches span only contains " +
                                                 matches.Length + " elements.");
                }
                AppendBytes(output, matches[n].Slice(text));
            }
            else
            {
                output.RemoveRange(initialOutSize, output.Count - initialOutSize);
                throw Status.InvalidArgument("Rewrite pattern error in '" + Encoding.UTF8.GetString(rewrite) +
                                             "': '\\' must be followed by a digit or '\\'.");
            }
        }
        if (edits != null && !matches.IsEmpty)
        {
            int replacedLength = output.Count - initialOutSize;
            ReadOnlySpan<byte> m0 = matches[0].Slice(text);
            bool same = replacedLength == m0.Length;
            for (int k = 0; same && k < replacedLength; ++k)
            {
                same = output[initialOutSize + k] == m0[k];
            }
            if (same)
            {
                edits.AddUnchanged(matches[0].Length);
            }
            else
            {
                edits.AddReplace(matches[0].Length, replacedLength);
            }
        }
    }

    private static void AppendBytes(List<byte> output, ReadOnlySpan<byte> bytes)
    {
        for (int k = 0; k < bytes.Length; ++k) output.Add(bytes[k]);
    }
}
