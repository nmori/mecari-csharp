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

// C# port of mecari/japanese_mcorpus_format.h/.cc.
//
// std::ostream outputs are StringBuilders. Errors are thrown as
// StatusException.

using System.Globalization;
using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Mcorpus;
using Mecari.PitchAccent;

namespace Mecari;

// Parses/Serializes training corpus in the mcorpus format.
public static class JapaneseMcorpusFormat
{
    private static readonly char[] AsciiWhitespace = [' ', '\t', '\n', '\v', '\f', '\r'];

    private static bool IsAsciiSpace(char c) => Array.IndexOf(AsciiWhitespace, c) >= 0;

    private sealed class LoadCstTokenVisitor(AnnotatedSentence sentence)
    {
        private readonly AnnotatedSentence _sentence = sentence;
        private Token? _prev;

        public void Visit(Cst.Token cstToken)
        {
            switch (cstToken)
            {
                case Cst.TokenUnannotated t:
                    Visit(t);
                    break;
                case Cst.TokenWithPron t:
                    Visit(t);
                    break;
                case Cst.TokenWithPronAndAccent t:
                    Visit(t);
                    break;
                default:
                    throw new InvalidOperationException("unknown mcorpus::Cst::Token");
            }
        }

        private void Visit(Cst.TokenUnannotated t)
        {
            if (t.Text.Length == 0)
            {
                throw Status.InvalidArgument("empty mcorpus::Cst::TokenUnannotated");
            }
            Token token = AddToken(t.Text);
            token.PronParts.Add(new Token.Types.PronPart { Pron = SpecialProns.UnkPron });
            token.TokenType = Token.Types.TokenType.Literal;
        }

        private void Visit(Cst.TokenWithPron t)
        {
            Token token = AddToken(t.Text);
            foreach (string pron in t.Pron.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                token.PronParts.Add(new Token.Types.PronPart { Pron = pron });
            }
            FinishPronParts(token);
        }

        private void Visit(Cst.TokenWithPronAndAccent t)
        {
            Token token = AddToken(t.Text);
            if (t.Pron.Length != 0)
            {
                JapanesePitchAccentAnnotationParser.ParsePronWithInlineAccents(t.Pron, token.PronParts);
                JapaneseCorpusPitchAccent.PopulateFlatAccentsInPronParts(token.PronParts);
            }
            FinishPronParts(token);
        }

        private static void FinishPronParts(Token token)
        {
            if (token.PronParts.Count == 0)
            {
                token.PronParts.Add(new Token.Types.PronPart { Pron = SpecialProns.EmptyPron });
            }
            else if (token.PronParts.Count == 1 && token.PronParts[0].Pron == SpecialProns.AnySil)
            {
                token.TokenType = Token.Types.TokenType.Compound;
            }
        }

        private bool RemovePrevTrailingSpace()
        {
            if (_prev == null) return false;
            string prevText = _prev.Surface;
            if (!prevText.EndsWith(' ')) return false;
            prevText = prevText.TrimEnd(AsciiWhitespace);
            _prev.Surface = prevText;
            if (prevText.Length == 0 && _prev.TokenType == Token.Types.TokenType.Literal)
            {
                // C++ RepeatedPtrField::RemoveLast().
                _sentence.Tokens.RemoveAt(_sentence.Tokens.Count - 1);
                _prev = null;
            }
            return true;
        }

        private Token AddToken(string text)
        {
            Token token;
            if (_prev != null && _prev.Surface.Length == 0 && _prev.TokenType == Token.Types.TokenType.Literal)
            {
                // If the previous token is unannotated and has an empty surface (e.g. a
                // whitespace token), merge it with this token.
                token = _prev;
                token.PronParts.Clear();
                token.TokenType = Token.Types.TokenType.Token;
                _prev = null;
            }
            else
            {
                token = new Token();
                _sentence.Tokens.Add(token);
            }
            if (RemovePrevTrailingSpace() || (text.Length != 0 && IsAsciiSpace(text[0])))
            {
                token.HasPrecedingSpace = true;
                token.Surface = text.TrimStart(AsciiWhitespace);
            }
            else
            {
                token.Surface = text;
            }

            _prev = token;
            return token;
        }
    }

    private static bool TokenHasAccent(Token token) =>
        token.PronParts.Count != 0 && token.PronParts.Any(part => part.Accent != null);

    private static string GetSentenceComment(AnnotatedSentence sentence)
    {
        var comment = new StringBuilder();
        foreach (Token token in sentence.Tokens)
        {
            if (token.Summary.Length == 0) continue;
            if (comment.Length != 0) comment.Append("; ");
            comment.Append(token.Summary);
        }
        if (comment.Length != 0) comment.Insert(0, " ");
        return comment.ToString();
    }

    private static bool IsUnannotated(Token token) =>
        token.PronParts.Count == 0 || token.TokenType == Token.Types.TokenType.Literal ||
        SpecialProns.IsUnkToken(token);

    private static void ParseMcorpusSentence(Cst.Line line, AnnotatedSentence sentence)
    {
        var visitor = new LoadCstTokenVisitor(sentence);
        foreach (Cst.Token cstToken in line.Tokens) visitor.Visit(cstToken);
    }

    public static void ParseMcorpusSentence(string contents, AnnotatedSentence sentence)
    {
        Cst.Line line = CstParse.ParseLineToCst(contents);
        ParseMcorpusSentence(line, sentence);
    }

    public static void ParseMcorpus(string contents, bool addLineSummary, string summaryPrefix, TrainingCorpus corpus) =>
        ParseMcorpus(Encoding.UTF8.GetBytes(contents), addLineSummary, summaryPrefix, corpus);

    public static void ParseMcorpus(ReadOnlySpan<byte> contents, bool addLineSummary, string summaryPrefix,
                                    TrainingCorpus corpus)
    {
        var cst = new Cst();
        CstParse.ParseCorpusToCst(contents, cst);

        int lineNum = 0;
        foreach (Cst.Line line in cst.Lines)
        {
            ++lineNum;
            if (line.Tokens.Count == 0) continue;
            var sentence = new AnnotatedSentence();
            corpus.Sentences.Add(sentence);
            ParseMcorpusSentence(line, sentence);
            if (addLineSummary)
            {
                sentence.Tokens[0].Summary = summaryPrefix + ":" + lineNum.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    public static void SerializeMcorpusLine(AnnotatedSentence sentence, StringBuilder output)
    {
        var line = new Cst.Line();
        bool hasUnannotated = sentence.Tokens.Any(IsUnannotated);

        int prev = -1;  // Index into line.Tokens (C++ pointer `prev`).
        foreach (Token token in sentence.Tokens)
        {
            string tokenText;
            if (token.HasPrecedingSpace)
            {
                // If the span is explicit, attach the space to the previous unannotated
                // token, or insert one.
                if (!IsUnannotated(token) && hasUnannotated)
                {
                    tokenText = token.Surface;
                    if (prev >= 0 && line.Tokens[prev] is Cst.TokenUnannotated prevUnannotated)
                    {
                        line.Tokens[prev] = prevUnannotated with { Text = prevUnannotated.Text + " " };
                    }
                    else
                    {
                        line.Tokens.Add(new Cst.TokenUnannotated(" "));
                    }
                }
                else
                {
                    tokenText = " " + token.Surface;
                }
            }
            else
            {
                tokenText = token.Surface;
            }
            string tokenPron = CorpusToLtsv.ToString(token.PronParts, CorpusToLtsv.MCorpusSentenceFlags);
            tokenPron = tokenPron.Replace(SpecialProns.EmptyPron, "", StringComparison.Ordinal);
            Cst.Token mcorpusToken;
            if (IsUnannotated(token))
            {
                mcorpusToken = new Cst.TokenUnannotated(tokenText);
            }
            else if (TokenHasAccent(token))
            {
                mcorpusToken = new Cst.TokenWithPronAndAccent(tokenText, tokenPron, ExplicitSpan: hasUnannotated);
            }
            else
            {
                mcorpusToken = new Cst.TokenWithPron(tokenText, tokenPron, ExplicitSpan: hasUnannotated);
            }
            line.Tokens.Add(mcorpusToken);
            prev = line.Tokens.Count - 1;
        }
        CstPrint.Print(output, line);
    }

    public static string SerializeMcorpusLine(AnnotatedSentence sentence)
    {
        var output = new StringBuilder();
        SerializeMcorpusLine(sentence, output);
        return output.ToString();
    }

    public static void SerializeMcorpus(TrainingCorpus corpus, StringBuilder output)
    {
        bool prevComment = false;
        for (int i = 0; i < corpus.Sentences.Count; ++i)
        {
            AnnotatedSentence sentence = corpus.Sentences[i];
            string comment = GetSentenceComment(sentence);
            bool hasComment = comment.Length != 0;
            if (hasComment)
            {
                if (!prevComment && i != 0) output.Append('\n');  // blank line
                var commentLine = new Cst.Line { Comment = new Cst.Comment("", comment) };
                CstPrint.Print(output, commentLine);
            }

            SerializeMcorpusLine(sentence, output);

            if (hasComment && i != corpus.Sentences.Count - 1) output.Append('\n');
            prevComment = hasComment;
        }
    }

    public static string SerializeMcorpus(TrainingCorpus corpus)
    {
        var output = new StringBuilder();
        SerializeMcorpus(corpus, output);
        return output.ToString();
    }
}
