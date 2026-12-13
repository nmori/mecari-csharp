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


// Not in C++ (import.h: "TODO: Write tests once the spec is finalized."):
// C#-only tests of mecari/importers/import.h/.cc.

using Mecari.Deps.Abseil;
using Mecari.Importers;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Importers;

public sealed class ImportTest : IDisposable
{
    private readonly string _tempDir =
        Path.Combine(Path.GetTempPath(), "mecari-import-test-" + Guid.NewGuid().ToString("N"));

    public ImportTest() => Directory.CreateDirectory(_tempDir);

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private string TempPath(string name) => Path.Combine(_tempDir, name).Replace('\\', '/');

    [Fact]
    public void ConcatPronsAndGetTokenKey()
    {
        Token token = ParseTextProtoOrDie<Token>("""
            surface: "東京"
            pron_parts { pron: "とう_0" }
            pron_parts { pron: "きょう" }
            """);
        Assert.Equal("とう_0きょう", Import.ConcatProns(token));
        Assert.Equal("東京\tとうきょう", Import.GetTokenKey(token));
    }

    [Fact]
    public void NormalizeToken()
    {
        Token kana = ParseTextProtoOrDie<Token>("""surface: "ｱｲ" pron_parts { pron: "" }""");
        Import.NormalizeToken(kana);
        ProtoAssert.EqualsProto("""surface: "アイ" pron_parts { pron: "あい" }""", kana);

        Token kanji = ParseTextProtoOrDie<Token>("""
            surface: "東京"
            pron_parts { pron: "トウ" }
            pron_parts { pron: "きょう" }
            """);
        Import.NormalizeToken(kanji);
        ProtoAssert.EqualsProto("""surface: "東京" pron_parts { pron: "*" }""", kanji);
    }

    [Fact]
    public void ReplaceSayIuWithYuu()
    {
        TextDictionary dictionary = ParseTextProtoOrDie<TextDictionary>("""
            entries { surface: "言う" pron_parts { pron: "いう" } }
            entries { surface: "言うまでもない" pron_parts { pron: "いうまでもない" } }
            entries { surface: "言" pron_parts { pron: "いう" } }
            entries { surface: "言う" }
            """);
        Import.ReplaceSayIuWithYuu(dictionary);
        ProtoAssert.EqualsProto("""
            entries { surface: "言う" pron_parts { pron: "ゆー" } }
            entries { surface: "言うまでもない" pron_parts { pron: "ゆーまでもない" } }
            entries { surface: "言" pron_parts { pron: "いう" } }
            entries { surface: "言う" }
            """, dictionary);
    }

    [Fact]
    public void GetDigitSpelling()
    {
        Assert.Equal("丸", Import.GetDigitSpelling("まる", 0));
        Assert.Equal("零", Import.GetDigitSpelling("ぜろ", 0));
        Assert.Equal("ワン", Import.GetDigitSpelling("わん", 1));
        Assert.Equal("九", Import.GetDigitSpelling("きゅー", 9));
    }

    private static string UnidicLine(string surface, string lid, string rid, string cost, string pos1, string pos2,
                                     string pron, string reading, string atype, string id)
    {
        var w = Enumerable.Repeat("*", 33).ToArray();
        w[0] = surface;
        w[1] = lid;
        w[2] = rid;
        w[3] = cost;
        w[4] = pos1;
        w[5] = pos2;
        w[13] = pron;
        w[24] = reading;
        w[28] = atype;
        w[31] = id;
        w[32] = id + "0";
        return string.Join(",", w);
    }

    [Fact]
    public void LoadUnidicDictionaryReadings()
    {
        string path = TempPath("lex.csv");
        File.WriteAllLines(path, [
            UnidicLine("東京", "10", "20", "300", "名詞", "固有名詞", "トーキョー", "トウキョウ", "0", "1"),
            // Duplicate (removed).
            UnidicLine("東京", "10", "20", "300", "名詞", "固有名詞", "トーキョー", "トウキョウ", "0", "1"),
            // Space (skipped).
            UnidicLine("　", "1", "1", "1", "記号", "空白", "*", "*", "*", "2"),
            // Symbol (skipped).
            UnidicLine("・", "1", "1", "1", "補助記号", "一般", "*", "*", "*", "3"),
            // Single digit: gets a spelling. Accent type above the mora count.
            UnidicLine("1", "5", "6", "-7", "名詞", "数詞", "イチ", "イチ", "\"2,3\"", "4"),
            // Invalid surface (skipped).
            UnidicLine("まだまだ", "1", "1", "1", "副詞", "*", "マダマダ", "マダマダ", "1", "5"),
            // Capitalized ASCII (decapitalized).
            UnidicLine("Energy", "1", "2", "3", "名詞", "普通名詞", "エナジー", "エナジー", "1", "6"),
        ]);
        var dictionary = new TextDictionary();
        Import.LoadUnidicDictionary(path, PronType.Readings, dictionary);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "東京"
              pron_parts { pron: "とうきょう" lex_accent_type: 0 }
              pos: "名詞,固有名詞,*,*,*,*"
              summary: "1,10"
              cost: 300
              lid: 10
              rid: 20
            }
            entries {
              surface: "1"
              pron_parts { pron: "いち" lex_accent_type: 1 lex_accent_type: 2 spelling: "一" }
              pos: "名詞,数詞,*,*,*,*"
              summary: "4,40"
              cost: -7
              lid: 5
              rid: 6
            }
            entries {
              surface: "energy"
              pron_parts { pron: "えなじー" lex_accent_type: 1 }
              pos: "名詞,普通名詞,*,*,*,*"
              summary: "6,60"
              cost: 3
              lid: 1
              rid: 2
            }
            """, dictionary);
    }

    [Fact]
    public void LoadUnidicDictionaryRequiresPronAlignerData()
    {
        var e = Assert.Throws<StatusException>(() =>
            Import.LoadUnidicDictionary(TempPath("missing.csv"), PronType.Prons, new TextDictionary()));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }

    [Fact]
    public void LoadRawCorpus()
    {
        string path = TempPath("raw.txt");
        File.WriteAllText(path, "ｱｲ\n\n東京\n");
        var corpus = new TrainingCorpus();
        Import.LoadRawCorpus(path, corpus);
        ProtoAssert.EqualsProto("""
            sentences { tokens { surface: "アイ" token_type: COMPOUND } }
            sentences { tokens { surface: "東京" token_type: COMPOUND } }
            """, corpus);
    }
}
