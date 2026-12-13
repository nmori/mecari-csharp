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

// C# port of mecari/pitch_accent/japanese_corpus_pitch_accent.h/.cc.

using Google.Protobuf.Collections;

namespace Mecari.PitchAccent;

public static class JapaneseCorpusPitchAccent
{
    // Return true if at least one token is allowed to have accent annotation.
    public static bool IsPronAccentAnnotationAllowed(AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            foreach (Token.Types.PronPart pronPart in token.PronParts)
            {
                if (pronPart.Accent != null && IsPronAccentAnnotationAllowed(pronPart)) return true;
            }
        }
        return false;
    }

    // Return true if `pronPart` must have accent information.
    // if pron is empty or unknown, no accent is required.
    public static bool IsPronAccentAnnotationAllowed(Token.Types.PronPart pronPart) =>
        !pronPart.Pron.StartsWith(SpecialProns.AnySil, StringComparison.Ordinal) &&
        pronPart.Pron != SpecialProns.UnkPron && pronPart.Pron != SpecialProns.EmptyPron;

    // Sets empty `accent` accent field on all pron parts that can have accent
    // but do not have it.
    public static void PopulateFlatAccentsInPronParts(RepeatedField<Token.Types.PronPart> pronParts)
    {
        foreach (Token.Types.PronPart pronPart in pronParts)
        {
            if (!pronPart.Pron.StartsWith(SpecialProns.AnySil, StringComparison.Ordinal) &&
                pronPart.Pron != SpecialProns.UnkPron && pronPart.Pron != SpecialProns.EmptyPron)
            {
                pronPart.Accent ??= new Token.Types.PronPart.Types.Accent();  // Creates the `accent` field.
            }
        }
    }
}
