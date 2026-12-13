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


// C# port of mecari/mcorpus/cst_parse.h/.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Internal;
using Subako.Nlp.Unicode;

namespace Mecari.Mcorpus;

/// <summary>Structured mcorpus parse error.</summary>
public sealed class ParseError
{
    public const int NoLineNum = 0;

    /// <summary>line number, 1-based (<see cref="NoLineNum"/> indicates null)</summary>
    public int LineNum { get; set; }

    /// <summary>code point index within the line, 1-based.</summary>
    public int LineCodePointPos { get; init; }

    /// <summary>byte index within the line, 1-based.</summary>
    public int LineBytePos { get; init; }

    public string Message { get; init; } = "";

    public override string ToString()
    {
        if (LineNum == NoLineNum)
        {
            return $"Parse error at code point {LineCodePointPos} (byte {LineBytePos}): {Message}";
        }
        return $"Parse error on line {LineNum} at code point {LineCodePointPos} (byte {LineBytePos}): {Message}";
    }

    /// <summary>C++ <c>operator absl::Status()</c>.</summary>
    public StatusException ToStatus() => Status.InvalidArgument(ToString());
}

public static class CstParse
{
    private static string AsStr(byte c) => AbslStrings.CHexEscape([c]);

    private static string AsStr(char c) => AsStr((byte)c);

    private enum State
    {
        InText = 0,
        AfterExplicitTextEnd = 1,
        InBackslashEscape,
        InPron,
        InPronWithAccent,
        AfterPronEnd,
    }

    /// <summary>
    /// Parses a line into a <see cref="Cst.Line"/>.
    /// If there are errors, the contents of <paramref name="result"/> are undefined.
    /// </summary>
    public static ParseError? ParseLineToCstOrError(ReadOnlySpan<byte> input, Cst.Line result)
    {
        if (!Utf8Decode.IsStructurallyValidUtf8(input))
        {
            return new ParseError { LineNum = ParseError.NoLineNum, Message = "Invalid UTF-8" };
        }

        int curPos = 0;
        ParseError MakeError(ReadOnlySpan<byte> input, string message)
        {
            // Input should be to be valid UTF-8 at this point.
            //
            // Parse errors can only occur at special symbols which are all ASCII or at
            // the end of the input so `input[..curPos]` is also valid UTF-8.
            int codePointPos;
            try
            {
                codePointPos = Utf8Decode.Utf8StrLen(input[..curPos]);
            }
            catch (StatusException e)
            {
                Console.Error.WriteLine(
                    $"Failed to get code point count for [0, {curPos}): {e}\n  input: [" +
                    $"{AbslStrings.Utf8SafeCHexEscape(input)}]\n  error: {message}");
                codePointPos = 0;
            }
            return new ParseError
            {
                LineNum = ParseError.NoLineNum,
                LineCodePointPos = codePointPos,
                LineBytePos = curPos,
                Message = message,
            };
        }

        State state = State.InText;
        State prevState = State.InText;
        bool inExplicitText = false;  // text span indicated explicitly by []
        var buf = new List<byte>();
        string Buf() => Encoding.UTF8.GetString([.. buf]);

        foreach (byte c in input)
        {
            ++curPos;
            if (state != State.InBackslashEscape)
            {
                if (c == '\\')
                {
                    // A backslash escape after a closing bracket starts the text state.
                    if (state == State.AfterExplicitTextEnd || state == State.AfterPronEnd)
                    {
                        state = State.InText;
                        inExplicitText = false;
                    }
                    prevState = state;
                    state = State.InBackslashEscape;
                    continue;
                }
                else if (c == '#')
                {
                    int precedingWhitespaceEnd = buf.FindLastIndex(b => b != ' ' && b != '\t') + 1;
                    string precedingWhitespace =
                        Encoding.UTF8.GetString([.. buf.GetRange(precedingWhitespaceEnd, buf.Count - precedingWhitespaceEnd)]);
                    buf.RemoveRange(precedingWhitespaceEnd, buf.Count - precedingWhitespaceEnd);
                    result.Comment = new Cst.Comment(precedingWhitespace, Encoding.UTF8.GetString(input[curPos..]));
                    break;
                }
            }
            switch (state)
            {
                case State.InText:
                    if (c == Defs.TextBrackets[0])
                    {
                        inExplicitText = true;
                        if (buf.Count != 0)
                        {
                            result.Tokens.Add(new Cst.TokenUnannotated(Buf()));
                            buf.Clear();
                        }
                    }
                    else if (inExplicitText && c == Defs.TextBrackets[1])
                    {
                        state = State.AfterExplicitTextEnd;
                    }
                    else if (!inExplicitText && c == Defs.PronBrackets[0])
                    {
                        if (buf.Count == 0)
                        {
                            return MakeError(input, $"unexpected [{AsStr(c)}] (not preceded by text)");
                        }
                        result.Tokens.Add(new Cst.TokenWithPron(Buf(), "", ExplicitSpan: false));
                        buf.Clear();
                        state = State.InPron;
                    }
                    else if (!inExplicitText && c == Defs.PronAndAccentBrackets[0])
                    {
                        if (buf.Count == 0)
                        {
                            return MakeError(input, $"unexpected [{AsStr(c)}] (not preceded by text)");
                        }
                        result.Tokens.Add(new Cst.TokenWithPronAndAccent(Buf(), "", ExplicitSpan: false));
                        buf.Clear();
                        state = State.InPronWithAccent;
                    }
                    else if (Defs.ShouldEscapeChar(c))
                    {
                        return MakeError(input, $"unexpected [{AsStr(c)}] (must be escaped in input text)");
                    }
                    else
                    {
                        buf.Add(c);
                    }
                    break;
                case State.AfterExplicitTextEnd:
                    if (c == Defs.PronBrackets[0])
                    {
                        result.Tokens.Add(new Cst.TokenWithPron(Buf(), "", ExplicitSpan: true));
                        state = State.InPron;
                    }
                    else if (c == Defs.PronAndAccentBrackets[0])
                    {
                        result.Tokens.Add(new Cst.TokenWithPronAndAccent(Buf(), "", ExplicitSpan: true));
                        state = State.InPronWithAccent;
                    }
                    else
                    {
                        // Back up to avoid slicing the input at a non-trailing code unit.
                        --curPos;
                        return MakeError(input,
                            $"Explicit text span [...] must be followed by {AsStr(Defs.PronBrackets[0])} or " +
                            $"{AsStr(Defs.PronAndAccentBrackets[0])}, got [{AsStr(c)}]");
                    }
                    buf.Clear();
                    break;
                case State.InPron:
                    if (c == Defs.PronBrackets[1])
                    {
                        var token = (Cst.TokenWithPron)result.Tokens[^1];
                        token.Pron = Buf();
                        buf.Clear();
                        if (token.Pron.Length == 0 && token.Text.Length == 0)
                        {
                            return MakeError(input, "Both text and pron and pron are empty");
                        }
                        state = State.AfterPronEnd;
                    }
                    else if (Defs.ShouldEscapeChar(c))
                    {
                        return MakeError(input, $"unexpected [{AsStr(c)}] (must be escaped in pronunciations)");
                    }
                    else
                    {
                        buf.Add(c);
                    }
                    break;
                case State.InPronWithAccent:
                    if (c == Defs.PronAndAccentBrackets[1])
                    {
                        var token = (Cst.TokenWithPronAndAccent)result.Tokens[^1];
                        token.Pron = Buf();
                        buf.Clear();
                        if (token.Pron.Length == 0 && token.Text.Length == 0)
                        {
                            return MakeError(input, "Both text and pron and pron are empty");
                        }
                        state = State.AfterPronEnd;
                    }
                    else if (Defs.ShouldEscapeChar(c))
                    {
                        return MakeError(input, $"unexpected [{AsStr(c)}] (must be escaped in pronunciations)");
                    }
                    else
                    {
                        buf.Add(c);
                    }
                    break;
                case State.AfterPronEnd:
                    if (c == Defs.TextBrackets[0])
                    {
                        inExplicitText = true;
                        state = State.InText;
                    }
                    else if (Defs.ShouldEscapeChar(c))
                    {
                        return MakeError(input, $"unexpected [{AsStr(c)}] (must be escaped in pronunciations)");
                    }
                    else
                    {
                        buf.Add(c);
                        inExplicitText = false;
                        state = State.InText;
                    }
                    break;
                case State.InBackslashEscape:
                    buf.Add(c);
                    state = prevState;
                    break;
            }
        }

        switch (state)
        {
            case State.InText:
                if (inExplicitText) return MakeError(input, $"unclosed {AsStr(Defs.TextBrackets[0])}");
                if (buf.Count != 0) result.Tokens.Add(new Cst.TokenUnannotated(Buf()));
                break;
            case State.InPron:
                return MakeError(input, $"unclosed {AsStr(Defs.PronBrackets[0])}");
            case State.InPronWithAccent:
                return MakeError(input, $"unclosed {AsStr(Defs.PronAndAccentBrackets[0])}");
            case State.InBackslashEscape:
                return MakeError(input, "trailing \\");
            case State.AfterExplicitTextEnd:
                return MakeError(input,
                    $"Explicit text span [...] must be followed by {AsStr(Defs.PronBrackets[0])} or " +
                    $"{AsStr(Defs.PronAndAccentBrackets[0])}, got end-of-input");
            case State.AfterPronEnd:
                break;
        }

        return null;
    }

    /// <summary>
    /// Parses the corpus and collects errors.
    /// If there are errors, the contents of <paramref name="result"/> are undefined.
    /// </summary>
    public static List<ParseError> ParseCorpusToCstOrErrors(ReadOnlySpan<byte> input, Cst result)
    {
        var errors = new List<ParseError>();
        int lineNum = 0;
        int start = 0;
        while (true)
        {
            // Skip the empty string after the last \n or when the input is empty.
            if (start == input.Length) break;
            int nl = input[start..].IndexOf((byte)'\n');
            int end = nl < 0 ? input.Length : start + nl;
            ReadOnlySpan<byte> line = input[start..end];
            ++lineNum;
            var cstLine = new Cst.Line();
            ParseError? error = ParseLineToCstOrError(line, cstLine);
            if (error is not null)
            {
                error.LineNum = lineNum;
                errors.Add(error);
            }
            else
            {
                result.Lines.Add(cstLine);
            }
            if (nl < 0) break;
            start = end + 1;
        }
        return errors;
    }

    /// <summary>Parses a corpus into <paramref name="result"/>. Throws InvalidArgument on errors.</summary>
    public static void ParseCorpusToCst(ReadOnlySpan<byte> input, Cst result)
    {
        List<ParseError> errors = ParseCorpusToCstOrErrors(input, result);
        if (errors.Count != 0)
        {
            throw Status.InvalidArgument(string.Join("\n", errors.Select(e => e.ToString())));
        }
    }

    /// <summary>Parses a corpus into a <see cref="Cst"/>. Throws InvalidArgument on errors.</summary>
    public static Cst ParseCorpusToCst(ReadOnlySpan<byte> input)
    {
        var cst = new Cst();
        ParseCorpusToCst(input, cst);
        return cst;
    }

    public static Cst ParseCorpusToCst(string input) => ParseCorpusToCst(Encoding.UTF8.GetBytes(input));

    /// <summary>Parses a line into <paramref name="result"/>. Throws InvalidArgument on errors.</summary>
    public static void ParseLineToCst(ReadOnlySpan<byte> input, Cst.Line result)
    {
        ParseError? error = ParseLineToCstOrError(input, result);
        if (error is not null) throw error.ToStatus();
    }

    /// <summary>Parses a line into a <see cref="Cst.Line"/>. Throws InvalidArgument on errors.</summary>
    public static Cst.Line ParseLineToCst(ReadOnlySpan<byte> input)
    {
        var result = new Cst.Line();
        ParseLineToCst(input, result);
        return result;
    }

    public static Cst.Line ParseLineToCst(string input) => ParseLineToCst(Encoding.UTF8.GetBytes(input));
}
