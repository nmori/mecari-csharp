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


// C# port of mecari/corpus/merge_consecutive_literal_tokens.h/.cc.

namespace Mecari.Corpus;

public static class MergeConsecutiveLiteralTokensUtil
{
    private static bool HasParalingusticPron(Token token) =>
        token.PronParts.Count == 1 && token.PronParts[0].Pron.StartsWith('<');

    /// <summary>Merges all consecutive LITERAL tokens into a single LITERAL token.</summary>
    public static void MergeConsecutiveLiteralTokens(AnnotatedSentence sentence)
    {
        int first = -1;
        var rangesToDelete = new List<(int Begin, int End)>();
        for (int i = 0; i < sentence.Tokens.Count; ++i)
        {
            if (sentence.Tokens[i].TokenType == Token.Types.TokenType.Literal &&
                !HasParalingusticPron(sentence.Tokens[i]))
            {
                if (first == -1) first = i;
            }
            else if (first != -1)
            {
                if (first + 1 != i) rangesToDelete.Add((first + 1, i));
                first = -1;
            }
        }
        if (first != -1 && first + 1 != sentence.Tokens.Count)
        {
            rangesToDelete.Add((first + 1, sentence.Tokens.Count));
        }
        foreach (var (begin, end) in rangesToDelete)
        {
            Token firstToken = sentence.Tokens[begin - 1];
            firstToken.PronParts.Clear();
            firstToken.PronParts.Add(new Token.Types.PronPart { Pron = "*" });
            for (int i = begin; i < end; ++i)
            {
                Token token = sentence.Tokens[i];
                if (token.HasPrecedingSpace) firstToken.Surface += " ";
                firstToken.Surface += token.Surface;
            }
        }
        ProtoUtil.RemoveSubranges(sentence.Tokens, rangesToDelete);
    }
}
