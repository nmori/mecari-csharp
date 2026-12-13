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


// C# port of mecari/special_prons.h.

using System.Text;

namespace Mecari;

public static class SpecialProns
{
    /// <summary>
    /// A special Token pron indicating any silence (requires token_type: COMPOUND).
    /// This is also a prefix for specific silences: "sil-s", "sil-m", "sil-l".
    /// </summary>
    public const string AnySil = "sil";

    public static ReadOnlySpan<byte> AnySilUtf8 => "sil"u8;

    /// <summary>Empty pronunciation (nothing should be produced, not even a pause).</summary>
    public const string EmptyPron = "∅";

    public static ReadOnlySpan<byte> EmptyPronUtf8 => "∅"u8;

    /// <summary>
    /// This indicates any pronunciation when given as a constraint,
    /// and an unknown pronunciation when produced as a result.
    /// </summary>
    public const string UnkPron = "*";

    public static ReadOnlySpan<byte> UnkPronUtf8 => "*"u8;

    /// <summary>Whether this is a special prons: ∅, sil-*, or *.</summary>
    public static bool IsSpecialPron(ReadOnlySpan<byte> pron) =>
        pron.SequenceEqual(EmptyPronUtf8) || pron.SequenceEqual(UnkPronUtf8) || pron.StartsWith(AnySilUtf8);

    /// <inheritdoc cref="IsSpecialPron(ReadOnlySpan{byte})"/>
    public static bool IsSpecialPron(string pron) =>
        pron == EmptyPron || pron == UnkPron || pron.StartsWith(AnySil, StringComparison.Ordinal);

    public static bool IsUnkToken(Token token) =>
        token.PronParts.Count == 1 && token.PronParts[0].Pron == UnkPron;

    public static bool IsEmptyPronToken(Token token) =>
        token.PronParts.Count == 1 && token.PronParts[0].Pron == EmptyPron;

    public static bool IsSilToken(Token token) =>
        token.PronParts.Count == 1 && token.PronParts[0].Pron.StartsWith(AnySil, StringComparison.Ordinal);

    /// <summary>
    /// Returns true if <paramref name="str"/> is a generic any-sil marker ("sil" or "sil" followed
    /// by a non-'-' character). This distinguishes generic sil from specific
    /// silences like "sil-m" or "sil-l".
    /// </summary>
    public static bool IsAnySilPrefix(ReadOnlySpan<byte> str) =>
        str.StartsWith(AnySilUtf8) && (str.Length == AnySilUtf8.Length || str[AnySilUtf8.Length] != '-');

    /// <inheritdoc cref="IsAnySilPrefix(ReadOnlySpan{byte})"/>
    public static bool IsAnySilPrefix(string str) => IsAnySilPrefix(Encoding.UTF8.GetBytes(str));

    // C++ `IsSilNode<NodeT>(const NodeT*)` on the sub-node count and the first
    // sub-node pron.
    public static bool IsSilNodePron(int subnodeCount, ReadOnlySpan<byte> firstSubnodePron) =>
        subnodeCount == 1 && firstSubnodePron.StartsWith(AnySilUtf8);

    // C++ `IsSilNode<NodeT>(const NodeT*)`.
    public static bool IsSilNode<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode =>
        node.SubNodes.Count == 1 && node.SubNodes[0].Pron.Span.StartsWith(AnySilUtf8);
}
