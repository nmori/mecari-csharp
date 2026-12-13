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


// C# port of mecari/mcorpus/cst.h (concrete syntax tree).

using System.Text;

namespace Mecari.Mcorpus;

/// <summary>
/// Concrete syntax tree.
///
/// The string data throughout the CST is owned by the structs themselves.
///
/// This is because this format is intended for human annotation,
/// so the dataset sizes are small enough that we do not have to worry about
/// allocation efficiency.
///
/// C++ <c>std::variant&lt;TokenUnannotated, TokenWithPron, TokenWithPronAndAccent&gt;</c>
/// is the abstract record <see cref="Token"/>. All types have value equality.
/// </summary>
public sealed class Cst : IEquatable<Cst>
{
    public abstract record Token
    {
        public abstract void Print(StringBuilder output);

        public override string ToString()
        {
            var sb = new StringBuilder();
            Print(sb);
            return sb.ToString();
        }
    }

    public sealed record TokenUnannotated(string Text) : Token
    {
        public override void Print(StringBuilder output) => CstPrint.Print(output, this);

        public override string ToString() => base.ToString();
    }

    public sealed record TokenWithPron(string Text, string Pron, bool ExplicitSpan) : Token
    {
        public string Pron { get; set; } = Pron;

        public override void Print(StringBuilder output) => CstPrint.Print(output, this);

        public override string ToString() => base.ToString();
    }

    public sealed record TokenWithPronAndAccent(string Text, string Pron, bool ExplicitSpan) : Token
    {
        public string Pron { get; set; } = Pron;

        public override void Print(StringBuilder output) => CstPrint.Print(output, this);

        public override string ToString() => base.ToString();
    }

    public sealed record Comment(string PrecedingWhitespace, string Text)
    {
        public override string ToString()
        {
            var sb = new StringBuilder();
            CstPrint.Print(sb, this);
            return sb.ToString();
        }
    }

    public sealed class Line : IEquatable<Line>
    {
        public Line()
        {
        }

        public Line(IEnumerable<Token> tokens, Comment? comment = null)
        {
            Tokens.AddRange(tokens);
            Comment = comment;
        }

        public List<Token> Tokens { get; } = [];

        public Comment? Comment { get; set; }

        public void Clear()
        {
            Tokens.Clear();
            Comment = null;
        }

        public bool Equals(Line? b) => b is not null && Tokens.SequenceEqual(b.Tokens) && Comment == b.Comment;

        public override bool Equals(object? obj) => Equals(obj as Line);

        public override int GetHashCode() => HashCode.Combine(Tokens.Count, Comment);

        public override string ToString()
        {
            var sb = new StringBuilder();
            CstPrint.Print(sb, this);
            return sb.ToString();
        }
    }

    public Cst()
    {
    }

    public Cst(IEnumerable<Line> lines)
    {
        Lines.AddRange(lines);
    }

    public List<Line> Lines { get; } = [];

    public void Clear() => Lines.Clear();

    public bool Equals(Cst? b) => b is not null && Lines.SequenceEqual(b.Lines);

    public override bool Equals(object? obj) => Equals(obj as Cst);

    public override int GetHashCode() => Lines.Count;

    public override string ToString()
    {
        var sb = new StringBuilder();
        CstPrint.Print(sb, this);
        return sb.ToString();
    }
}
