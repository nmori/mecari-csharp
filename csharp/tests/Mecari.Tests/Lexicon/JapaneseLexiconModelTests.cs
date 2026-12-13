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


// Not in C++: binary compatibility of the lexicon embedded in the released
// models (schema chain mecari/japanese_model_*.fbs → lattice_populator →
// japanese_lattice_populator.fbs `dictionary` → japanese_lexicon_data.fbs).

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Testing;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using static Mecari.Tests.Lexicon.LexiconMatchers;
using JapaneseAnalyzerBaseData = global::mecari.JapaneseAnalyzerBaseData;
using JapaneseLatticePopulatorData = global::mecari.JapaneseLatticePopulatorData;

namespace Mecari.Tests.Lexicon;

public class HamlexJapaneseLexiconModelTest
{
    // Returns the lexicon of the given released model, or skips the test.
    internal static HamlexJapaneseLexicon LoadModelLexicon(string modelName) => LoadModelLexicon(modelName, out _);

    internal static HamlexJapaneseLexicon LoadModelLexicon(string modelName, out ArraySegment<byte> dictionaryBytes)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] model = path.EndsWith(".xz", StringComparison.Ordinal)
            ? Xz.XzDecompress(File.ReadAllBytes(path))
            : File.ReadAllBytes(path);
        // All model root tables (MJ00, MJL0, MJLL, MJC0) have the lattice
        // populator data as their first field.
        string identifier = Encoding.ASCII.GetString(model, 4, 4);
        Assert.Contains(identifier, new[] { "MJ00", "MJL0", "MJLL", "MJC0" });
        JapaneseAnalyzerBaseData root = JapaneseAnalyzerBaseData.GetRootAsJapaneseAnalyzerBaseData(new ByteBuffer(model));
        ArraySegment<byte> populatorBytes = root.GetLatticePopulatorBytes()!.Value;
        JapaneseLatticePopulatorData populator = JapaneseLatticePopulatorData.GetRootAsJapaneseLatticePopulatorData(
            new ByteBuffer(populatorBytes.Array!, populatorBytes.Offset));
        dictionaryBytes = populator.GetDictionaryBytes()!.Value;
        return HamlexJapaneseLexicon.From(dictionaryBytes);
    }

    // Converts the lexicon back to a text dictionary.
    internal static TextDictionary ToTextDictionary(HamlexJapaneseLexicon lexicon, out bool hasMecabContextInfo)
    {
        hasMecabContextInfo = false;
        var dictionary = new TextDictionary();
        var agent = new HamlexJapaneseLexicon.Agent();
        foreach (HamlexJapaneseLexicon.SpellingEntries spellingEntries in
                 lexicon.PredictiveSearch(ReadOnlyMemory<byte>.Empty, agent))
        {
            string surface = Encoding.UTF8.GetString(spellingEntries.Spelling.Span);
            foreach (HamlexJapaneseLexicon.Entry entry in spellingEntries.Entries)
            {
                var token = new Token { Surface = surface };
                foreach (JapanesePronunciationListData.PronunciationPart part in entry.Pronunciation)
                {
                    var pronPart = new Token.Types.PronPart
                    {
                        Pron = Encoding.UTF8.GetString(part.Pron),
                        Spelling = Encoding.UTF8.GetString(part.Spelling.Span),
                    };
                    foreach (byte accent in part.Accents) pronPart.LexAccentType.Add(accent);
                    token.PronParts.Add(pronPart);
                }
                for (int bit = 1; bit < 256; bit <<= 1)
                {
                    if ((entry.Tags & bit) != 0) token.Tags.Add(JapaneseDictionaryTags.ToProto((JapaneseDictionaryTag)bit));
                }
                if (entry.MecabContextInfo is { } info)
                {
                    hasMecabContextInfo = true;
                    token.Cost = info.Cost;
                    token.Lid = info.Lid;
                    token.Rid = info.Rid;
                }
                dictionary.Entries.Add(token);
            }
        }
        return dictionary;
    }

    // Rebuilding the lexicon from its decoded contents with the C# builder
    // reproduces the embedded (C++-built) lexicon byte for byte.
    [Theory]
    [InlineData("mecari_readings.bin.xz")]
    public void ModelLexiconRebuildIsByteIdentical(string modelName)
    {
        HamlexJapaneseLexicon lexicon = LoadModelLexicon(modelName, out ArraySegment<byte> original);
        TextDictionary dictionary = ToTextDictionary(lexicon, out bool hasMecabContextInfo);
        Assert.True(dictionary.Entries.Count >= lexicon.Size);

        var fbb = new FlatBufferBuilder(1 << 20);
        var offset = JapaneseLexiconBuilder.CompileJapaneseLexicon(
            fbb, dictionary, populateMecabContextInfo: hasMecabContextInfo);
        fbb.Finish(offset.Value);
        byte[] rebuilt = fbb.SizedByteArray();

        Assert.Equal(original.Count, rebuilt.Length);
        Assert.True(rebuilt.AsSpan().SequenceEqual(original.AsSpan()));
    }

    [Fact]
    public void ReadingsModelLookups()
    {
        HamlexJapaneseLexicon lexicon = LoadModelLexicon("mecari_readings.bin.xz");
        Assert.True(lexicon.Size > 100000, "size=" + lexicon.Size);

        Assert.Equal([Entry(0, null, Part("とうきょう", [], ""))], Entries(lexicon["東京"]));
        List<string> iki = Entries(lexicon["行き"]);
        Assert.Contains(Entry(0, null, Part("いき", [], "")), iki);
        Assert.Contains(Entry(0, null, Part("ゆき", [], "")), iki);
        Assert.Equal([Entry(0, null, Part("じゅう", [], "十"), Part("しち", [], "七"))], Entries(lexicon["17"]));
        Assert.Contains(Entry(JapaneseDictionaryTags.Mask(JapaneseDictionaryTag.Verbatim), null,
                              Part("かんたんふ", [], "")),
                        Entries(lexicon["!"]));
        Assert.True(lexicon.Contains("東京", "とうきょう"));
        Assert.True(lexicon.Contains("日本", "にほん"));

        // Common-prefix search, as done by the lattice populator at each
        // position.
        List<string> prefixMatches = Results(lexicon.PrefixSearch("日本語を話す"));
        Assert.Contains(prefixMatches, m => m.StartsWith("日: [", StringComparison.Ordinal));
        Assert.Contains(prefixMatches, m => m.StartsWith("日本: [", StringComparison.Ordinal) &&
                                            m.Contains(Part("にほん", [], ""), StringComparison.Ordinal));
        Assert.Contains("東京: [" + Entry(0, null, Part("とうきょう", [], "")) + "]",
                        Results(lexicon.PrefixSearch("東京都庁")));

        // The allocation-free lookups agree with the copying ones.
        var agent = new HamlexJapaneseLexicon.Agent();
        foreach (string query in new[] { "東京都庁", "日本語を話す", "行きます", "17歳" })
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(query);
            Assert.Equal(lexicon.PrefixSearch(utf8).ToString(), lexicon.PrefixSearch(utf8, agent).ToString());
            Assert.Equal(Results(lexicon.PrefixSearch(utf8)), Results(lexicon.PrefixSearch(utf8, agent)));
        }
        Assert.Equal(Entries(lexicon["行き"]), Entries(lexicon.Lookup(Encoding.UTF8.GetBytes("行き"), agent)));
    }
}
