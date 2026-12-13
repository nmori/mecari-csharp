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


// C# port of mecari/mcorpus/cst_print.h/.cc (C++ operator<< overloads).

using System.Text;

namespace Mecari.Mcorpus;

public static class CstPrint
{
    private static void PrintText(StringBuilder output, string text)
    {
        foreach (char c in text)
        {
            if (Defs.ShouldEscapeChar(c)) output.Append('\\');
            output.Append(c);
        }
    }

    public static void Print(StringBuilder output, Cst cst)
    {
        foreach (Cst.Line line in cst.Lines) Print(output, line);
        if (cst.Lines.Count == 0) output.Append('\n');
    }

    public static void Print(StringBuilder output, Cst.Line line)
    {
        foreach (Cst.Token token in line.Tokens) token.Print(output);
        if (line.Comment is not null) Print(output, line.Comment);
        output.Append('\n');
    }

    public static void Print(StringBuilder output, Cst.TokenUnannotated token) => PrintText(output, token.Text);

    public static void Print(StringBuilder output, Cst.TokenWithPron token)
    {
        if (token.ExplicitSpan) output.Append(Defs.TextBrackets[0]);
        PrintText(output, token.Text);
        if (token.ExplicitSpan) output.Append(Defs.TextBrackets[1]);
        output.Append(Defs.PronBrackets[0]);
        PrintText(output, token.Pron);
        output.Append(Defs.PronBrackets[1]);
    }

    public static void Print(StringBuilder output, Cst.TokenWithPronAndAccent token)
    {
        if (token.ExplicitSpan) output.Append(Defs.TextBrackets[0]);
        PrintText(output, token.Text);
        if (token.ExplicitSpan) output.Append(Defs.TextBrackets[1]);
        output.Append(Defs.PronAndAccentBrackets[0]);
        PrintText(output, token.Pron);
        output.Append(Defs.PronAndAccentBrackets[1]);
    }

    public static void Print(StringBuilder output, Cst.Comment comment) =>
        output.Append(comment.PrecedingWhitespace).Append(Defs.LineComment).Append(comment.Text);
}
