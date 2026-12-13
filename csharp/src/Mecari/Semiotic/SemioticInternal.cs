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

// Helpers shared by the C# port of mecari/semiotic (no C++ counterpart).

using System.Runtime.InteropServices;
using System.Text;

namespace Mecari.Semiotic;

/// <summary>
/// Helpers for the C++ <c>Digits</c> type (<c>absl::InlinedVector&lt;uint8_t&gt;</c>),
/// which is a <see cref="List{T}"/> of <see cref="byte"/> in C#; <c>DigitsSpan</c>
/// is <see cref="ReadOnlySpan{T}"/> of <see cref="byte"/>.
/// </summary>
public static class DigitsExtensions
{
    public static ReadOnlySpan<byte> AsDigitsSpan(this List<byte>? digits) =>
        digits is null ? default : CollectionsMarshal.AsSpan(digits);

    /// <summary>Digits as a string of ASCII digits, e.g. {1, 0} => "10".</summary>
    public static string DigitsToString(ReadOnlySpan<byte> digits)
    {
        var sb = new StringBuilder(digits.Length);
        foreach (byte d in digits) sb.Append((char)('0' + d));
        return sb.ToString();
    }
}

internal static class SemioticInternal
{
    /// <summary>Builds a constant <see cref="PronAndLexAccent"/> (C++ aggregate initializer).</summary>
    public static PronAndLexAccent P(string pron, byte accent, string spelling = "") => new()
    {
        Pron = Encoding.UTF8.GetBytes(pron),
        Accent = accent,
        Spelling = spelling.Length == 0 ? ReadOnlyMemory<byte>.Empty : Encoding.UTF8.GetBytes(spelling),
    };

    public static ReadOnlyMemory<byte> U8(string s) => Encoding.UTF8.GetBytes(s);

    public static bool PronIs(in PronAndLexAccent p, ReadOnlySpan<byte> pron) => p.Pron.Span.SequenceEqual(pron);

    public static string Str(ReadOnlySpan<byte> utf8) => Encoding.UTF8.GetString(utf8);
}
