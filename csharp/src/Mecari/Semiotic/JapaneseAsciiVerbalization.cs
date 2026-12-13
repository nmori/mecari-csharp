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

// C# port of mecari/semiotic/japanese_ascii_verbalization.h/.cc.

using static Mecari.Semiotic.SemioticInternal;

namespace Mecari.Semiotic;

public static class JapaneseAsciiVerbalization
{
    public static readonly PronAndLexAccent PlusPron = P("ぷらす", 0, "プラス");
    public static readonly PronAndLexAccent MinusPron = P("まいなす", 0, "マイナス");

    private static readonly PronAndLexAccent[] AsciiLetters =
    [
        P("えー", 1, "A"), P("びー", 1, "B"), P("しー", 1, "C"),
        P("でぃー", 1, "D"), P("いー", 1, "E"), P("えふ", 1, "F"),
        P("じー", 1, "G"), P("えいち", 1, "H"), P("あい", 1, "I"),
        P("じぇー", 1, "J"), P("けー", 1, "K"), P("える", 1, "L"),
        P("えむ", 1, "M"), P("えぬ", 1, "N"), P("おー", 1, "O"),
        P("ぴー", 1, "P"), P("きゅー", 1, "Q"), P("あーる", 1, "R"),
        P("えす", 1, "S"), P("てぃー", 1, "T"), P("ゆー", 1, "U"),
        P("ぶい", 1, "V"), P("だぶりゅー", 1, "W"), P("えっくす", 1, "X"),
        P("わい", 1, "Y"), P("ぜっと", 1, "Z"),
    ];

    public static PronAndLexAccent? VerbalizeAsciiLetter(byte c)
    {
        if (c >= 'a' && c <= 'z') c = (byte)(c - 'a' + 'A');
        if (c < 'A' || c > 'Z') return null;
        return AsciiLetters[c - 'A'];
    }

    public static List<PronAndLexAccent> VerbalizeAsciiLetters(ReadOnlySpan<byte> str)
    {
        var result = new List<PronAndLexAccent>(6);
        foreach (byte c in str)
        {
            PronAndLexAccent? pron = VerbalizeAsciiLetter(c);
            if (pron.HasValue) result.Add(pron.Value);
        }
        if (result.Count == 1) result[0] = result[0] with { Spelling = default };
        return result;
    }
}
