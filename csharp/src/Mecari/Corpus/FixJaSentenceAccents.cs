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

// C# port of mecari/corpus/fix_ja_sentence_accents.h/.cc.

using System.Text;

namespace Mecari.Corpus;

public static class FixJaSentenceAccents
{
    // Detects and fixes out-of-bounds accents types.
    public static void FixOutOfBoundsAccents(AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            foreach (Token.Types.PronPart part in token.PronParts)
            {
                // Fix out-of-bounds accent.
                if (part.Accent == null || part.Accent.Type == 0) continue;
                int numMoras = JapaneseMoras.LengthInMora(part.Pron);
                if (part.Accent.Type <= numMoras) continue;
                Console.Error.WriteLine(
                    $"Invalid accent type {part.Accent.Type} for a pron with {numMoras} moras [{part.Pron}] " +
                    $"in sentence:\n{Detokenizer.Detokenize(sentence)}");
                part.Accent.Type = (uint)numMoras;
            }
        }
    }

    private static bool ShiftAccentLeft(Token.Types.PronPart? prevPart, Token.Types.PronPart part)
    {
        if (part.Accent!.Type != 0)
        {
            // If the accent type is 1, we may be able to shift it to the previous
            // pron part.
            if (part.Accent.Type == 1 && !part.Accent.BeginGroup && prevPart != null && prevPart.Accent != null &&
                prevPart.Accent.Type == 0)
            {
                prevPart.Accent.Type = (uint)JapaneseMoras.LengthInMora(prevPart.Pron);
            }
            part.Accent.Type = part.Accent.Type - 1;
            return true;
        }
        else if (!part.Accent.BeginGroup && prevPart != null && prevPart.Accent != null)
        {
            prevPart.Accent.Type = prevPart.Accent.Type;
            return true;
        }
        return false;
    }

    private static string DebugAccentsString(Token.Types.PronPart? prevPart, Token.Types.PronPart part)
    {
        var result = new StringBuilder();
        if (prevPart != null && prevPart.Accent != null)
        {
            CorpusToLtsv.ToString(prevPart, result, CorpusToLtsv.MCorpusSentenceFlags);  // CHECK_OK
            result.Append(' ');
        }
        CorpusToLtsv.ToString(part, result, CorpusToLtsv.MCorpusSentenceFlags);  // CHECK_OK
        return result.ToString();
    }

    // Shifts accents on ん, ー, and っ to the left.
    public static void FixAccentsOnInvalidMora(AnnotatedSentence sentence)
    {
        bool MaybeFixPart(Token.Types.PronPart? prevPart, Token.Types.PronPart part)
        {
            if (part.Accent == null || part.Accent.Type == 0) return false;
            List<string> moras = JapaneseMoras.SplitIntoMoras(part.Pron);
            string mora = moras[(int)part.Accent.Type - 1];
            if (mora != "ん" && mora != "ー" && mora != "っ") return false;
            string before = DebugAccentsString(prevPart, part);
            if (ShiftAccentLeft(prevPart, part))
            {
                string after = DebugAccentsString(prevPart, part);
                Console.Error.WriteLine(
                    $"Adjusted invalid down-pitch on {mora} [{before} -> {after}] in sentence:\n" +
                    Detokenizer.Detokenize(sentence));
                return true;
            }
            return false;
        }

        Token.Types.PronPart? prevNonEmptyPart = null;
        bool modified;
        do
        {
            modified = false;
            foreach (Token token in sentence.Tokens)
            {
                foreach (Token.Types.PronPart part in token.PronParts)
                {
                    if (MaybeFixPart(prevNonEmptyPart, part)) modified = true;
                    if (part.Pron != SpecialProns.EmptyPron) prevNonEmptyPart = part;
                }
            }
        } while (modified);
    }

    // Ensures begin_group after silences and no accent on special prons.
    // Also detects and fixes out-of-bounds accents types.
    public static void FixupAccents(AnnotatedSentence sentence)
    {
        Token.Types.PronPart? prevNonEmptyPart = null;
        foreach (Token token in sentence.Tokens)
        {
            foreach (Token.Types.PronPart part in token.PronParts)
            {
                // Ensure sils and unks have no accent.
                // Ensure begin group after sil.
                if (part.Pron.StartsWith(SpecialProns.AnySil, StringComparison.Ordinal) ||
                    part.Pron == SpecialProns.UnkPron)
                {
                    part.Accent = null;
                }
                else if (part.Accent != null &&
                         (prevNonEmptyPart == null ||
                          prevNonEmptyPart.Pron.StartsWith(SpecialProns.AnySil, StringComparison.Ordinal)))
                {
                    part.Accent.BeginGroup = true;
                }
                if (part.Pron != SpecialProns.EmptyPron) prevNonEmptyPart = part;
            }
        }
        FixOutOfBoundsAccents(sentence);
    }
}
