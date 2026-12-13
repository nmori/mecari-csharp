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

// Option, anchor, error code and submatch types of the RE2 facade
// (re2::RE2::Options, RE2::Anchor, RE2::ErrorCode, absl::string_view
// submatches).

namespace Mecari.Deps.Re2;

/// <summary>RE2 error codes (<c>RE2::ErrorCode</c>), same order and values.</summary>
public enum Re2ErrorCode
{
    NoError = 0,
    ErrorInternal,
    ErrorBadEscape,
    ErrorBadCharClass,
    ErrorBadCharRange,
    ErrorMissingBracket,
    ErrorMissingParen,
    ErrorUnexpectedParen,
    ErrorTrailingBackslash,
    ErrorRepeatArgument,
    ErrorRepeatSize,
    ErrorRepeatOp,
    ErrorBadPerlOp,
    ErrorBadUTF8,
    ErrorBadNamedCapture,
    ErrorPatternTooLarge,
}

/// <summary>Match anchoring (<c>RE2::Anchor</c>).</summary>
public enum Re2Anchor
{
    /// <summary>No anchoring.</summary>
    Unanchored,
    /// <summary>Anchor at start only.</summary>
    AnchorStart,
    /// <summary>Anchor at start and end.</summary>
    AnchorBoth,
}

/// <summary>
/// Options for <see cref="Re2Regex"/> (subset of <c>RE2::Options</c>; the
/// encoding is always UTF-8 and Perl-like syntax is always used).
/// </summary>
public sealed record Re2Options
{
    /// <summary>Default options.</summary>
    public static Re2Options Default { get; } = new();

    /// <summary>Options with <see cref="Literal"/> set (<c>RE2::Quiet</c> is irrelevant here).</summary>
    public static Re2Options LiteralPattern { get; } = new() { Literal = true };

    /// <summary>Match is case-sensitive (regexp can override with the (?i) flag).</summary>
    public bool CaseSensitive { get; init; } = true;

    /// <summary>Interpret the pattern string as a literal.</summary>
    public bool Literal { get; init; }

    /// <summary>Let '.' match '\n' (the (?s) flag).</summary>
    public bool DotNl { get; init; }

    /// <summary>Parse all parentheses as non-capturing.</summary>
    public bool NeverCapture { get; init; }

    /// <summary>
    /// Search for longest match, not first match. Not supported by this
    /// facade: a regexp with this option set is not ok().
    /// </summary>
    public bool LongestMatch { get; init; }
}

/// <summary>
/// A submatch: a byte range of the matched text (the C++ submatch
/// <c>absl::string_view</c>). An unmatched group has <see cref="Start"/> = -1
/// (the C++ null string_view).
/// </summary>
public readonly record struct Re2Group(int Start, int Length)
{
    /// <summary>An unmatched group.</summary>
    public static Re2Group Unmatched => new(-1, 0);

    /// <summary>Whether the group participated in the match.</summary>
    public bool Matched => Start >= 0;

    /// <summary>The end byte offset (exclusive).</summary>
    public int End => Start + Length;

    /// <summary>Whether the submatch is empty (unmatched groups are empty).</summary>
    public bool IsEmpty => Length == 0;

    /// <summary>The submatch bytes within <paramref name="text"/> (empty if unmatched).</summary>
    public ReadOnlySpan<byte> Slice(ReadOnlySpan<byte> text) => Matched ? text.Slice(Start, Length) : default;

    /// <summary>The submatch bytes within <paramref name="text"/> (empty if unmatched).</summary>
    public ReadOnlyMemory<byte> Slice(ReadOnlyMemory<byte> text) => Matched ? text.Slice(Start, Length) : default;
}
