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


// C# port of mecari/corpus/sentence_has_accents.h/.cc.

namespace Mecari.Corpus;

public static class SentenceHasAccentsUtil
{
    public static bool SentenceHasAccents(AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            if (SpecialProns.IsSilToken(token) || SpecialProns.IsUnkToken(token)) continue;
            foreach (Token.Types.PronPart pronPart in token.PronParts)
            {
                if (pronPart.Accent != null) return true;
            }
        }
        return false;
    }
}
