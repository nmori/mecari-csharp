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

// C# port of mecari/pitch_accent/japanese_accent_label.h.

using System.Text;

namespace Mecari.PitchAccent;

/// <summary>Pitch accent phrase start + mora index.</summary>
public readonly record struct JapaneseAccentLabel(bool PhraseStart, byte Type);

/// <summary>Encoding helpers for <see cref="JapaneseAccentLabel"/>.</summary>
public static class JapaneseAccentLabels
{
    private const char AccentBeginGroup = '^';
    private const char AccentContinueGroup = '>';

    public static void PrintAccentDebugString(StringBuilder output, JapaneseAccentLabel accent)
    {
        output.Append(accent.PhraseStart ? AccentBeginGroup : AccentContinueGroup);
        output.Append((int)accent.Type);
    }

    /// <summary>Encodes accent information in a byte.</summary>
    public static byte EncodeAccentLabel(bool phraseStart, byte downPitchMora) =>
        unchecked((byte)((downPitchMora << 1) | (phraseStart ? 1 : 0)));

    /// <summary>Requires non-null accent, index == encoded_accent - 1.</summary>
    public static bool DecodeAccentPhraseStart(byte index) => (index & 1) != 0;

    /// <summary>Requires non-null accent, index == encoded_accent - 1.</summary>
    public static byte DecodeAccentDownPitch(byte index) => (byte)(index >> 1);

    /// <summary>Decodes accent information from a byte.</summary>
    public static JapaneseAccentLabel DecodeAccentLabel(byte index) =>
        new(DecodeAccentPhraseStart(index), DecodeAccentDownPitch(index));

    /// <summary>Decodes optional accent information from a byte.</summary>
    public static JapaneseAccentLabel? DecodeOptionalAccentLabel(byte encoded)
    {
        if (encoded == 0) return null;
        return DecodeAccentLabel((byte)(encoded - 1));
    }
}
