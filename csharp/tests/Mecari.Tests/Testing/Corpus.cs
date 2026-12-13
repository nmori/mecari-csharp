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


// C# port of mecari/testing/corpus.h/.cc.

using Subako.Nlp.Textproto;

namespace Mecari.Tests.Testing;

public static class CorpusTesting
{
    public static Token AddEntry(string surface, string prons, IReadOnlyList<uint> lexAccentTypes,
                                 TextDictionary dictionary)
    {
        var entry = new Token { Surface = surface };
        dictionary.Entries.Add(entry);
        foreach (string pron in prons.Split(' '))
        {
            entry.PronParts.Add(new Token.Types.PronPart { Pron = pron });
        }
        Mecari.Deps.Abseil.Status.Check(lexAccentTypes.Count == 0 || entry.PronParts.Count == 1);
        foreach (uint accent in lexAccentTypes) entry.PronParts[0].LexAccentType.Add(accent);
        return entry;
    }

    public static Token AddEntry(string surface, string prons, IReadOnlyList<uint> lexAccentTypes,
                                 IReadOnlyList<Token.Types.DictionaryTag> tags, TextDictionary dictionary)
    {
        Token token = AddEntry(surface, prons, lexAccentTypes, dictionary);
        foreach (Token.Types.DictionaryTag tag in tags) token.Tags.Add(tag);
        return token;
    }

    public static Token AddEntry(string surface, string prons, TextDictionary dictionary) =>
        AddEntry(surface, prons, [], dictionary);

    public static Token AddToken(string surface, string prons, AnnotatedSentence sentence)
    {
        var token = new Token { Surface = surface };
        sentence.Tokens.Add(token);
        foreach (string pron in prons.Split(' '))
        {
            token.PronParts.Add(new Token.Types.PronPart { Pron = pron });
        }
        return token;
    }

    /// <summary>C++ <c>operator&lt;&lt;(ostream&amp;, const TextDictionary&amp;)</c>: one entry per line.</summary>
    public static string ToDebugString(TextDictionary dict)
    {
        var printer = new TextFormatPrinter { UseUtf8StringEscaping = true };
        Mecari.Deps.Abseil.Status.Check(TextprotoPrint.RegisterSingleLineFieldValuePrinter(
            TextDictionary.Descriptor.FindFieldByNumber(TextDictionary.EntriesFieldNumber), printer));
        return "\n" + printer.PrintToString(dict);
    }

    /// <summary>C++ <c>operator&lt;&lt;(ostream&amp;, const TrainingCorpus&amp;)</c>: one token per line.</summary>
    public static string ToDebugString(TrainingCorpus corpus)
    {
        var printer = new TextFormatPrinter { UseUtf8StringEscaping = true };
        Mecari.Deps.Abseil.Status.Check(TextprotoPrint.RegisterSingleLineFieldValuePrinter(
            AnnotatedSentence.Descriptor.FindFieldByNumber(AnnotatedSentence.TokensFieldNumber), printer));
        return "\n" + printer.PrintToString(corpus);
    }
}
