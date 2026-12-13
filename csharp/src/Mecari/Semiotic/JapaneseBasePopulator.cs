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

// C# port of mecari/semiotic/japanese_base_populator.h.
//
// C++ verbalizers return `absl::StatusOr<...>`; the C# ones throw
// `StatusException`. The C++ `AddOrUpdate(type, span, StatusOr, location)`
// overload therefore takes a verbalization callback: if it throws, a
// `StatusException` with the C++ message suffix (" in span ... (called from
// file:line)") is thrown instead.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.TextMatchers;

namespace Mecari.Semiotic;

public abstract class BasePopulator
{
    protected readonly SemioticPopulator _populator;
    protected readonly PronType _pronType;
    protected readonly Text _text;
    protected readonly int _len;
    protected readonly JapaneseTextAnalysis _textAnalysis;

    protected BasePopulator(SemioticPopulator populator)
    {
        _populator = populator;
        _pronType = populator.PronType;
        _text = populator.Text;
        _len = _text.Size;
        _textAnalysis = populator.TextAnalysis;
    }

    protected Text Text => _text;

    protected PronType PronType => _pronType;

    protected MatchResult FindMatchBefore<TM>(int pos, TM matcher) where TM : ITextMatcher =>
        TextMatcher.MatchBefore(_text, pos, matcher);

    protected bool MatchBefore<TM>(int pos, TM matcher) where TM : ITextMatcher =>
        FindMatchBefore(pos, matcher).Ok;

    protected MatchResult FindMatchFrom<TM>(int pos, TM matcher) where TM : ITextMatcher =>
        TextMatcher.MatchFrom(_text, pos, matcher);

    protected bool MatchFrom<TM>(int pos, TM matcher) where TM : ITextMatcher =>
        TextMatcher.MatchFrom(_text, pos, matcher).Ok;

    protected MatchResult FindMatchAfter<TM>(int pos, TM matcher) where TM : ITextMatcher =>
        TextMatcher.MatchAfter(_text, pos, matcher);

    protected bool MatchAfter<TM>(int pos, TM matcher) where TM : ITextMatcher =>
        TextMatcher.MatchAfter(_text, pos, matcher).Ok;

    protected void AddOrUpdate(JapaneseSemioticType type, Span span, ReadOnlySpan<PronAndLexAccent> parts) =>
        _populator.AddOrUpdate(type, span, parts);

    protected void AddOrUpdate(JapaneseSemioticType type, Span span, List<PronAndLexAccent> parts) =>
        _populator.AddOrUpdate(type, span, CollectionsMarshal.AsSpan(parts));

    /// <summary>
    /// C++ <c>AddOrUpdate(type, span, StatusOr&lt;Verbalization&gt;, location)</c>:
    /// runs <paramref name="verbalize"/>; if it throws, throws a
    /// <see cref="StatusException"/> with the span and caller location appended.
    /// </summary>
    protected void AddOrUpdate(JapaneseSemioticType type, Span span, Func<List<PronAndLexAccent>> verbalize,
                               [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        List<PronAndLexAccent> verbalization;
        try
        {
            verbalization = verbalize();
        }
        catch (StatusException e)
        {
            throw WithSpanContext(e, span, file, line);
        }
        AddOrUpdate(type, span, verbalization);
    }

    /// <summary>The error the C++ <c>AddOrUpdate</c> returns for a failed verbalization.</summary>
    protected StatusException WithSpanContext(StatusException e, Span span, [CallerFilePath] string file = "",
                                              [CallerLineNumber] int line = 0) =>
        new(e.Code,
            $"{e.Message} in span{Encoding.UTF8.GetString(_text.Utf8Slice((int)span.Begin, (int)span.End).Span)}" +
            $" (called from {file}:{line})",
            e);

    // Whether the character at index is Unicode whitespace.
    protected bool IsWhitespace(int index) => _textAnalysis.CharCategories.IsWhitespace(index);

    // Returns the character category at `index`.
    protected byte CharacterCategory(int index) => _textAnalysis.CharCategories[index];

    // Returns the index of the last preceding space,
    // or pos if there are none.
    protected int FindLastPrecedingSpace(int pos) => _textAnalysis.CharCategories.FindLastPrecedingSpace(pos);

    // C++ LOG(WARNING) / LOG(ERROR).
    internal static void LogWarning(string message) => Console.Error.WriteLine($"WARNING: {message}");

    internal static void LogError(string message) => Console.Error.WriteLine($"ERROR: {message}");
}

public abstract class BaseLatticePopulator<TNode, TSubNode> : BasePopulator
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    protected readonly BaseJapaneseLattice<TNode, TSubNode> _lattice;

    protected BaseLatticePopulator(SemioticLatticePopulator<TNode, TSubNode> semioticLatticePopulator)
        : base(semioticLatticePopulator)
    {
        _lattice = semioticLatticePopulator.MutableLattice;
    }

    protected SemioticLatticePopulator<TNode, TSubNode> Populator =>
        (SemioticLatticePopulator<TNode, TSubNode>)_populator;

    protected void MarkForDeletion(TNode node) => Populator.MarkForDeletion(node);
}
