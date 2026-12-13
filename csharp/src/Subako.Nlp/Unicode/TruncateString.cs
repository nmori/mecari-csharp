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

// C# port of subako_nlp/unicode/truncate_string.h/.cc.

namespace Subako.Nlp.Unicode;

/// <summary>String truncation helpers (port of <c>truncate_string.h</c>).</summary>
public static class TruncateString
{
    private static ReadOnlySpan<byte> Ellipsis => "…"u8;

    /// <summary>
    /// Truncates a UTF-8 string to a maximum number of Unicode code points,
    /// appending "…" if truncation occurs. The total number of code points in
    /// the returned string will not exceed <paramref name="maxCodePoints"/>.
    /// </summary>
    public static byte[] TruncateStringWithEllipsis(ReadOnlySpan<byte> input, int maxCodePoints)
    {
        if (maxCodePoints <= 0)
        {
            return [];
        }

        int ellipsisLen = Utf8Decode.Utf8StrLen(Ellipsis);
        bool hasSpaceForEllipsis = maxCodePoints >= ellipsisLen;
        int targetCodePoints = hasSpaceForEllipsis ? maxCodePoints - ellipsisLen : maxCodePoints;

        int totalCodePoints = 0;
        int truncateIndex = 0;
        ReadOnlySpan<byte> remaining = input;
        while (!remaining.IsEmpty)
        {
            if (totalCodePoints == targetCodePoints)
            {
                truncateIndex = input.Length - remaining.Length;
            }
            Utf8Decode.DecodeUtf8(remaining, out int mblen);
            remaining = remaining[mblen..];
            ++totalCodePoints;
        }

        if (totalCodePoints <= maxCodePoints)
        {
            return input.ToArray();
        }

        if (hasSpaceForEllipsis)
        {
            var result = new byte[truncateIndex + Ellipsis.Length];
            input[..truncateIndex].CopyTo(result);
            Ellipsis.CopyTo(result.AsSpan(truncateIndex));
            return result;
        }
        return input[..truncateIndex].ToArray();
    }
}
