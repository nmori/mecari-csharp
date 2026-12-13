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


// C# port of mecari/lexicon/japanese_lexicon_test.cc.

using Google.FlatBuffers;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.MecabMozc;
using Mecari.Tests.Testing;
using static Mecari.Tests.Lexicon.LexiconMatchers;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;

namespace Mecari.Tests.Lexicon;

public class HamlexJapaneseLexiconTest
{
    internal static TextDictionary GetBasicDictionary() =>
        Filesystem.GetTextProto<TextDictionary>(RunfilesDir.GetDataDependencyFilepath(
            "mecari/mecari/lexicon/testdata/basic_dictionary.textproto"));

    private static byte Tags(params JapaneseDictionaryTag[] tags) => JapaneseDictionaryTags.Mask(tags);

    [Fact]
    public void Basic()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(GetBasicDictionary());
        Assert.True(lexicon["not-in-the-lexicon"].IsEmpty);
        // `ElementsAre` to test iteration over an empty result:
        Assert.Empty(Entries(lexicon["not-in-the-lexicon"]));

        Assert.Equal([Entry(Tags(), null, Part("ゆーりん", [3], ""))], Entries(lexicon["有鱗"]));
        Assert.Equal(
            [Entry(Tags(JapaneseDictionaryTag.Verbatim, JapaneseDictionaryTag.EmojiConcise), null,
                   Part("かんたんふ", [], ""))],
            Entries(lexicon["!"]));

        Assert.Equal([Entry(Tags(), null, Part("えぬえちけー", [5], ""))], Entries(lexicon["NHK"]));

        Assert.Equal([Entry(Tags(), null, Part("れある", [0], ""), Part("まどりーど", [3], ""))],
                     Entries(lexicon["R・マドリード"]));

        Assert.Equal(
            [Entry(Tags(), null, Part("sil-s", [], ""), Part("∅", [], ""), Part("sil-m", [], ""),
                   Part("sil-l", [], ""))],
            Entries(lexicon["special"]));

        Assert.True(lexicon.Contains("有鱗", "ゆーりん"));
        Assert.False(lexicon.Contains("unknown", "ゆーりん"));
        Assert.False(lexicon.Contains("有鱗", "ゆ"));

        // This entry has 2 pron parts. The `Contains` method should
        // return false when only the first pron part matches.
        Assert.False(lexicon.Contains("R・マドリード", "れある"));

        List<string> expectedHi =
        [
            Spelling("日", Entry(Tags(), null, Part("ひ", [0, 1], "")), Entry(Tags(), null, Part("にち", [1], ""))),
            Spelling("日曜日", Entry(Tags(), null, Part("にちよーび", [3], ""))),
        ];
        Assert.Equal(expectedHi, Results(lexicon.PredictiveSearch("日")));
        Assert.Equal(expectedHi, Results(lexicon.PrefixSearch("日曜日a")));

        Assert.Equal([Entry(Tags(), null, Part("じゅー", [1], "十"), Part("しち", [2], "七"))],
                     Entries(lexicon["17"]));

        Assert.Equal(8, lexicon.Size);
    }

    [Fact]
    public void UseReading()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(
            GetBasicDictionary(), useReadingInsteadOfPron: true);
        Assert.Equal([Entry(Tags(), null, Part("ゆうりん", [3], ""))], Entries(lexicon["有鱗"]));
        Assert.Equal(
            [Entry(Tags(JapaneseDictionaryTag.Verbatim, JapaneseDictionaryTag.EmojiConcise), null,
                   Part("かんたんふ", [], ""))],
            Entries(lexicon["!"]));
    }

    [Fact]
    public void FromString()
    {
        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> data = JapaneseLexiconBuilder.CompileJapaneseLexicon(fbb, GetBasicDictionary());
        fbb.Finish(data.Value);
        byte[] dataStr = fbb.SizedByteArray();
        {
            HamlexJapaneseLexicon lexicon = HamlexJapaneseLexicon.From((byte[])dataStr.Clone());
            Assert.True(lexicon.Contains("日", "にち"));
        }
        {
            var withPrefix = new byte[dataStr.Length + 8];
            dataStr.CopyTo(withPrefix, 8);
            HamlexJapaneseLexicon lexicon =
                HamlexJapaneseLexicon.From(new ArraySegment<byte>(withPrefix, 8, dataStr.Length));
            Assert.True(lexicon.Contains("日", "にち"));
        }
    }

    [Fact]
    public void QueryResults()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(GetBasicDictionary());
        HamlexJapaneseLexicon.QueryResults results = lexicon.PredictiveSearch("日");

        Assert.False(results.IsEmpty);
        Assert.Equal(2, results.Count());

        HamlexJapaneseLexicon.QueryResults.Enumerator it = results.GetEnumerator();
        Assert.True(it.MoveNext());
        Assert.Equal("日", System.Text.Encoding.UTF8.GetString(it.Current.Spelling.Span));
        Assert.True(it.MoveNext());
        Assert.Equal("日曜日", System.Text.Encoding.UTF8.GetString(it.Current.Spelling.Span));
        HamlexJapaneseLexicon.EntriesRange.Enumerator entries = it.Current.Entries.GetEnumerator();
        Assert.True(entries.MoveNext());
        Assert.Equal(1, entries.Current.Pronunciation.Count);

        Assert.Equal(
            "spelling: \"日\" entries: [ { pron_parts { pron: \"ひ\" lex_accent_type: [0, 1] } }, " +
            "{ pron_parts { pron: \"にち\" lex_accent_type: 1 } }]\n" +
            "spelling: \"日曜日\" entries: [ { pron_parts { pron: \"にちよーび\" lex_accent_type: 3 } }]",
            results.ToString());
    }

    [Fact]
    public void WithMecabContextInfo()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(
            GetBasicDictionary(), useReadingInsteadOfPron: false, populateMecabContextInfo: true);
        Assert.Equal([Entry(Tags(), null, Part("ゆーりん", [3], ""))], Entries(lexicon["有鱗"]));
        Assert.Equal(
            [Entry(Tags(JapaneseDictionaryTag.Verbatim, JapaneseDictionaryTag.EmojiConcise), null,
                   Part("かんたんふ", [], ""))],
            Entries(lexicon["!"]));
        Assert.Equal([Entry(Tags(), new DictionaryMecabContextInfo(-3056, 14808, 7378), Part("えぬえちけー", [5], ""))],
                     Entries(lexicon["NHK"]));
    }

    [Fact]
    public void Empty()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(new TextDictionary());
        Assert.True(lexicon["a"].IsEmpty);
    }

    // Not in C++: the allocation-free (agent) lookups return the same results
    // as the copying ones.
    [Fact]
    public void AgentLookups()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(GetBasicDictionary());
        var agent = new HamlexJapaneseLexicon.Agent();
        foreach (string query in new[] { "日曜日a", "17", "R・マドリード", "special", "x" })
        {
            byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(query);
            Assert.Equal(Results(lexicon.PrefixSearch(utf8)), Results(lexicon.PrefixSearch(utf8, agent)));
            Assert.Equal(lexicon.PrefixSearch(query).ToString(), lexicon.PrefixSearch(utf8, agent).ToString());
            Assert.Equal(Entries(lexicon[utf8]), Entries(lexicon.Lookup(utf8, agent)));
        }
        Assert.Equal(lexicon.PredictiveSearch("").ToString(),
                     lexicon.PredictiveSearch(ReadOnlyMemory<byte>.Empty, agent).ToString());
        Assert.Equal(8, lexicon.PredictiveSearch(ReadOnlyMemory<byte>.Empty, agent).Count());
    }

    // Not in C++: lookups with an agent do not allocate (the lattice
    // populator's hot path).
    [Fact]
    public void AgentLookupsDoNotAllocate()
    {
        HamlexJapaneseLexicon lexicon = JapaneseLexiconBuilder.BuildHamlexJapaneseLexicon(
            GetBasicDictionary(), populateMecabContextInfo: true);
        var agent = new HamlexJapaneseLexicon.Agent();
        ReadOnlyMemory<byte> query = System.Text.Encoding.UTF8.GetBytes("日曜日a");
        int Run()
        {
            int total = 0;
            Span<byte> pron = stackalloc byte[64];
            foreach (HamlexJapaneseLexicon.SpellingEntries match in lexicon.PrefixSearch(query, agent))
            {
                foreach (HamlexJapaneseLexicon.Entry entry in match.Entries)
                {
                    foreach (JapanesePronunciationListData.PronunciationPart part in entry.Pronunciation)
                    {
                        total += part.CopyPronTo(pron) + part.AccentCount + part.Spelling.Length;
                        for (int i = 0; i < part.AccentCount; ++i) total += part.GetAccent(i);
                    }
                    total += entry.Tags + (entry.MecabContextInfo?.Cost ?? 0);
                }
            }
            return total;
        }
        int expected = Run();  // Warm up (agent buffers).
        Assert.NotEqual(0, expected);
        int mismatches = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; ++i)
        {
            if (Run() != expected) ++mismatches;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, mismatches);
        Assert.Equal(0, allocated);
    }
}
