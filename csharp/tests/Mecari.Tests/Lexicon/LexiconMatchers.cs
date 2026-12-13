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


// Test helpers to compare lexicon entries (C++ gMock `ElementsAre(FieldsAre(...))`).

using System.Text;
using Mecari.Lexicon;
using Mecari.MecabMozc;

namespace Mecari.Tests.Lexicon;

internal static class LexiconMatchers
{
    // C++ `FieldsAre(pron, ElementsAre(accents...), spelling)`.
    public static string Part(string pron, byte[] accents, string spelling) =>
        pron + "/" + string.Join(",", accents) + "/" + spelling;

    public static string Part(JapanesePronunciationListData.PronunciationPart part) =>
        Part(Encoding.UTF8.GetString(part.Pron), part.Accents, Encoding.UTF8.GetString(part.Spelling.Span));

    // C++ `FieldsAre(ElementsAre(parts...), tags, mecab_context_info)`.
    public static string Entry(byte tags, DictionaryMecabContextInfo? info, params string[] parts) =>
        "{" + string.Join(" ", parts) + "} tags=" + tags + " info=" + (info?.ToString() ?? "none");

    public static string Entry(HamlexJapaneseLexicon.Entry entry)
    {
        var parts = new List<string>();
        foreach (JapanesePronunciationListData.PronunciationPart part in entry.Pronunciation) parts.Add(Part(part));
        return Entry(entry.Tags, entry.MecabContextInfo, [.. parts]);
    }

    public static List<string> Entries(HamlexJapaneseLexicon.EntriesRange entries)
    {
        var result = new List<string>();
        foreach (HamlexJapaneseLexicon.Entry entry in entries) result.Add(Entry(entry));
        return result;
    }

    // C++ `FieldsAre(spelling, ElementsAre(entries...))`.
    public static string Spelling(string spelling, params string[] entries) =>
        spelling + ": [" + string.Join(", ", entries) + "]";

    public static List<string> Results(HamlexJapaneseLexicon.QueryResults results)
    {
        var list = new List<string>();
        foreach (HamlexJapaneseLexicon.SpellingEntries entries in results)
        {
            list.Add(Spelling(Encoding.UTF8.GetString(entries.Spelling.Span), [.. Entries(entries.Entries)]));
        }
        return list;
    }
}
