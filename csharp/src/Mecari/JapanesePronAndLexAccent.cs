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


// C# port of mecari/japanese_pron_and_lex_accent.h/.cc.

using System.Text;
using Mecari.Internal;

namespace Mecari;

/// <summary>A pronunciation with a single lexical accent.</summary>
public readonly record struct PronAndLexAccent
{
    public const byte NoAccent = 0xff;

    /// <summary>Hiragana pronunciation (UTF-8).</summary>
    public ReadOnlyMemory<byte> Pron { get; init; }

    /// <summary>
    /// Lexical accent, as the index after the down-pitch mora.
    /// See <c>SplitIntoMoras</c>.
    /// </summary>
    public byte Accent { get; init; }

    /// <summary>
    /// An optional spelling using (kanji and/or kana) for this pronunciation.
    /// For example, for the word is "10" the spelling may be "十".
    /// </summary>
    public ReadOnlyMemory<byte> Spelling { get; init; }

    public bool HasAccent => Accent != NoAccent;

    public override string ToString()
    {
        var sb = new StringBuilder(AbslStrings.Utf8SafeCHexEscape(Pron.Span));
        if (HasAccent) sb.Append('_').Append((int)Accent);
        return sb.ToString();
    }
}

public sealed class PronAndLexAccents
{
    /// <summary>Hiragana pronunciation (UTF-8).</summary>
    public ReadOnlyMemory<byte> Pron { get; set; }

    /// <summary>
    /// Lexical accents. An accent is specified by the index after the down-pitch
    /// mora. See <c>SplitIntoMoras</c>.
    /// </summary>
    public List<byte> Accents { get; } = new(4);

    /// <summary>
    /// An optional spelling using (kanji and/or kana) for this pronunciation.
    /// For example, for the word is "10" the spelling may be "十".
    /// </summary>
    public ReadOnlyMemory<byte> Spelling { get; set; }

    public override string ToString()
    {
        var sb = new StringBuilder(AbslStrings.Utf8SafeCHexEscape(Pron.Span));
        for (int i = 0; i < Accents.Count; ++i)
        {
            sb.Append(i == 0 ? '_' : ',').Append((int)Accents[i]);
        }
        return sb.ToString();
    }
}
