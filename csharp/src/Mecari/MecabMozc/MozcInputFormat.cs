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

// C# port of mecari/mecab_mozc/mozc_input_format.h/.cc.

using Mecari.Deps.Abseil;
using Mecari.Deps.Re2;
using Mecari.PitchAccent;

namespace Mecari.MecabMozc;

public static class MozcInputFormat
{
    private static readonly Re2Regex KForcePronRe = new("^([^{]*){([^:}]+):([^}]*)}(.*)$");

    // absl ASCII whitespace: " \t\n\v\f\r".
    private static bool IsAsciiSpace(char c) => c is ' ' or '\t' or '\n' or '\v' or '\f' or '\r';

    private static string StripAsciiWhitespace(string s) => StripTrailingAsciiWhitespace(StripLeadingAsciiWhitespace(s));

    private static string StripLeadingAsciiWhitespace(string s)
    {
        int i = 0;
        while (i < s.Length && IsAsciiSpace(s[i])) ++i;
        return s[i..];
    }

    private static string StripTrailingAsciiWhitespace(string s)
    {
        int i = s.Length;
        while (i > 0 && IsAsciiSpace(s[i - 1])) --i;
        return s[..i];
    }

    // Parses an annotated sentence in a Mozc-like constraints format:
    // `|` forces a boundary.
    // `_` forces a non-boundary.
    // `{token:reading}` to specify the reading (any sub-segmentation).
    // `{*token:reading}` to specify the reading and segmentation.
    //
    // Throws `StatusException` on errors.
    public static void ParseMozcInputFormat(string text, AnnotatedSentence corpus)
    {
        Status.RetCheck(corpus != null);
        // C++ `corpus->Clear()`.
        foreach (Google.Protobuf.Reflection.FieldDescriptor field in AnnotatedSentence.Descriptor.Fields.InFieldNumberOrder())
        {
            field.Accessor.Clear(corpus!);
        }

        string[] fields = text.Split('|');

        bool nextHasPrecedingSpace = false;
        void AddToken(string surface, string pron)
        {
            string normalized = StripAsciiWhitespace(surface);
            if (normalized.Length != 0)
            {
                var token = new Token();
                corpus!.Tokens.Add(token);
                if (surface.StartsWith('*'))
                {
                    surface = surface[1..];
                    token.TokenType = Token.Types.TokenType.Token;
                }
                else if (surface.StartsWith('@'))
                {
                    surface = surface[1..];
                    token.TokenType = Token.Types.TokenType.Literal;
                }
                else
                {
                    token.TokenType = Token.Types.TokenType.Compound;
                }
                token.Surface = surface;
                if (pron.Contains('_'))
                {
                    JapanesePitchAccentAnnotationParser.ParsePronWithLexicalAccents(pron, token.PronParts);
                }
                else
                {
                    JapanesePitchAccentAnnotationParser.ParsePronWithInlineAccents(pron, token.PronParts);
                }
                token.HasPrecedingSpace = nextHasPrecedingSpace;
            }
            nextHasPrecedingSpace = surface.Length != 0 && normalized.Length == 0;
        }

        var pre = new Re2Arg<string>();
        var surfaceArg = new Re2Arg<string>();
        var pronArg = new Re2Arg<string>();
        var tail = new Re2Arg<string>();
        foreach (string f in fields)
        {
            string field = f;
            while (Re2Regex.PartialMatch(field, KForcePronRe, pre, surfaceArg, pronArg, tail))
            {
                AddToken(pre.Value, "");
                AddToken(surfaceArg.Value, pronArg.Value);
                field = tail.Value;
            }
            AddToken(field, "");
        }

        for (int i = 0; i < corpus.Tokens.Count; ++i)
        {
            Token token = corpus.Tokens[i];
            if (token.Surface.StartsWith(' '))
            {
                token.Surface = StripLeadingAsciiWhitespace(token.Surface);
                if (i > 0) token.HasPrecedingSpace = true;
            }
            if (token.Surface.EndsWith(' '))
            {
                token.Surface = StripTrailingAsciiWhitespace(token.Surface);
                if (i + 1 < corpus.Tokens.Count) corpus.Tokens[i + 1].HasPrecedingSpace = true;
            }

            Status.RetCheck(token.Surface.Length != 0);
        }
    }

    public static AnnotatedSentence ParseMozcInputFormat(string text)
    {
        var sentence = new AnnotatedSentence();
        ParseMozcInputFormat(text, sentence);
        return sentence;
    }
}
