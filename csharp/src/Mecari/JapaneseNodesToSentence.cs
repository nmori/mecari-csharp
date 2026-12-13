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

// C# port of mecari/japanese_nodes_to_sentence.h.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.PitchAccent;

namespace Mecari;

public static class JapaneseNodesToSentence
{
    // Converts a list of nodes to a sentence that would produce the same output.
    // The nodes must be from the same lattice (whose text is `text`).
    //
    // `nodes` may be any list of nodes, e.g. a `List<JapaneseNodeMecari>`.
    public static void PopulateAnalyzerResult<TSubNode>(Text text, IReadOnlyList<BaseJapaneseNode<TSubNode>> nodes,
                                                        AnnotatedSentence sentence, bool useOracleAccent = false)
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        sentence.Tokens.Clear();
        BaseJapaneseNode<TSubNode>? prevNode = null;
        Token? token = null;
        foreach (BaseJapaneseNode<TSubNode> node in nodes)
        {
            if (node.SubNodes.IsEmpty)
            {
                Status.RetCheck(false, "node: [" + node.DebugString() + "] text: [" + text + "]",
                                "!node->subnodes.empty()");
            }

            // A node's surface begins later than its span <=> node begins with leading
            // whitespace.
            //
            // This is an implementation detail. In most cases,
            // `lattice.HasLeadingWhitespace(node)` should be used instead
            // but we do not have access to the lattice here.
            bool hasLeadingSpaces = text.Utf8ToCodePointIndex(node.SurfaceUtf8Offset) != node.Begin;
            string surface = Encoding.UTF8.GetString(node.Surface.Span);
            if (node.HasAttribute(JapaneseNodeAttribute.PassthroughNode))
            {
                token = new Token { Surface = surface, HasPrecedingSpace = hasLeadingSpaces };
                sentence.Tokens.Add(token);
                foreach (ref TSubNode subnode in node.SubNodes)
                {
                    token.PronParts.Add(new Token.Types.PronPart { Pron = Encoding.UTF8.GetString(subnode.Pron.Span) });
                }
                token.TokenType = Token.Types.TokenType.Passthrough;
                continue;
            }
            if (node.HasAttribute(JapaneseNodeAttribute.LiteralNode))
            {
                // Merge literal nodes together as they do not carry boundary information,
                // unless they have special pronunciation starting with < (used for
                // paralinguistic nodes).
                if (prevNode != null && prevNode.HasAttribute(JapaneseNodeAttribute.LiteralNode))
                {
                    if (hasLeadingSpaces) token!.Surface += " ";
                    token!.Surface += surface;
                }
                else
                {
                    token = new Token { Surface = surface, HasPrecedingSpace = hasLeadingSpaces };
                    sentence.Tokens.Add(token);
                    token.PronParts.Add(new Token.Types.PronPart { Pron = "*" });
                    token.TokenType = Token.Types.TokenType.Literal;
                }
                prevNode = node;
                continue;
            }

            token = new Token { Surface = surface, HasPrecedingSpace = hasLeadingSpaces };
            sentence.Tokens.Add(token);
            foreach (ref TSubNode subnode in node.SubNodes)
            {
                var pronPart = new Token.Types.PronPart { Pron = Encoding.UTF8.GetString(subnode.Pron.Span) };
                token.PronParts.Add(pronPart);
                foreach (byte lexAccent in subnode.LexAccentType) pronPart.LexAccentType.Add(lexAccent);
                JapaneseAccentLabel? accent = useOracleAccent ? subnode.Accent : subnode.PredictedAccent;
                if (accent.HasValue)
                {
                    pronPart.Accent = new Token.Types.PronPart.Types.Accent
                    {
                        BeginGroup = accent.Value.PhraseStart,
                        Type = accent.Value.Type,
                    };
                }
            }
            if (node.HasAttribute(JapaneseNodeAttribute.CompoundNode))
            {
                token.TokenType = Token.Types.TokenType.Compound;
            }
            else if (node.HasAttribute(JapaneseNodeAttribute.AnySilNode))
            {
                if (prevNode != null && prevNode.HasAttribute(JapaneseNodeAttribute.AnySilNode))
                {
                    Token prevToken = sentence.Tokens[sentence.Tokens.Count - 2];
                    prevToken.Surface += (token.HasPrecedingSpace ? " " : "") + token.Surface;
                    sentence.Tokens.RemoveAt(sentence.Tokens.Count - 1);
                    token = prevToken;
                }
                token.PronParts.Clear();
                token.PronParts.Add(new Token.Types.PronPart { Pron = "sil" });
                token.TokenType = Token.Types.TokenType.Compound;
            }
            prevNode = node;
        }
    }
}
