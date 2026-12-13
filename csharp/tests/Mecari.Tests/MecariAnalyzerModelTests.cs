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


// Not in C++: end-to-end analysis with the released models
// (csharp/.models/mecari_*.bin.xz, skipped when absent), through the file
// loader that picks the analyzer type from the model identifier.

using System.Text;
using Mecari.Deps.Testing;

namespace Mecari.Tests;

public class MecariAnalyzerModelTest
{
    internal const string Sentence1 = "東京都に行きました。";
    internal const string Sentence2 = "2026年12月13日の午後3時15分に1,234円を払った。";
    internal const string Sentence3 = "GoogleのMecariは日本語の読みを予測します。";

    internal static string ModelPath(string name)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, name);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        return path;
    }

    // "surface/pron(^type|type)+pron... surface/..." (accent only when present).
    internal static string Format(AnnotatedSentence sentence)
    {
        var sb = new StringBuilder();
        foreach (Token token in sentence.Tokens)
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(token.Surface).Append('/');
            for (int i = 0; i < token.PronParts.Count; ++i)
            {
                Token.Types.PronPart part = token.PronParts[i];
                if (i > 0) sb.Append('+');
                sb.Append(part.Pron);
                if (part.Accent != null)
                {
                    sb.Append(part.Accent.BeginGroup ? "^" : "").Append(part.Accent.Type);
                }
            }
        }
        return sb.ToString();
    }

    // Outputs of this port, checked by hand against the expected readings
    // (and against the C++ web demo for 東京 -> とーきょー ^3).
    private static readonly Dictionary<string, string[]> Golden = new()
    {
        ["mecari_readings.bin.xz"] =
        [
            "東京/とうきょう 都/と に/に 行き/いき まし/まし た/た 。/sil-m",
            "2026/にせん+に+じゅう+ろく 年/ねん 12/じゅう+に 月/がつ 13/じゅう+さん 日/にち の/の 午後/ごご 3/さん 時/じ 15/じゅう+ご 分/ふん に/に 1,234/せん+にひゃく+さん+じゅう+よ 円/えん を/を 払っ/はらっ た/た 。/sil-m",
            "Google/ぐーぐる の/の Mecari/めかり は/は 日本/にほん 語/ご の/の 読み/よみ を/を 予測/よそく し/し ます/ます 。/sil-m",
        ],
        ["mecari_readings_pitch.bin.xz"] =
        [
            "東京/とうきょう^3 都/と0 に/に0 行き/いき^0 まし/まし1 た/た0 。/sil-m",
            "2026/にせん^2+に^1+じゅう0+ろく^2 年/ねん0 12/じゅう^0+に0 月/がつ2 13/じゅう^0+さん1 日/にち0 の/の0 午後/ごご^1 3/さん^1 時/じ0 15/じゅう^1+ご0 分/ふん0 に/に0 1,234/せん^0+にひゃく0+さん^1+じゅう0+よ^1 円/えん0 を/を0 払っ/はらっ^2 た/た0 。/sil-m",
            "Google/ぐーぐる^0 の/の0 Mecari/めかり^1 は/は0 日本/にほん^0 語/ご0 の/の0 読み/よみ^2 を/を0 予測/よそく^0 し/し0 ます/ます1 。/sil-m",
        ],
        ["mecari_prons.bin.xz"] =
        [
            "東京/とーきょー 都/と に/に 行き/いき まし/まし た/た 。/sil-m",
            "2026/にせん+に+じゅー+ろく 年/ねん 12/じゅー+に 月/がつ 13/じゅー+さん 日/にち の/の 午後/ごご 3/さん 時/じ 15/じゅー+ご 分/ふん に/に 1,234/せん+にひゃく+さん+じゅー+よ 円/えん を/お 払っ/はらっ た/た 。/sil-m",
            "Google/ぐーぐる の/の Mecari/めかり は/わ 日本/にほん 語/ご の/の 読み/よみ を/お 予測/よそく し/し ます/ます 。/sil-m",
        ],
        ["mecari_prons_pitch.bin.xz"] =
        [
            "東京/とーきょー^3 都/と0 に/に0 行き/いき^0 まし/まし1 た/た0 。/sil-m",
            "2026/にせん^2+に^1+じゅー0+ろく^2 年/ねん0 12/じゅー^0+に0 月/がつ2 13/じゅー^0+さん1 日/にち0 の/の0 午後/ごご^1 3/さん^1 時/じ0 15/じゅー^0+ご1 分/ふん0 に/に0 1,234/せん^1+にひゃく0+さん^1+じゅー0+よ^1 円/えん0 を/お0 払っ/はらっ^2 た/た0 。/sil-m",
            "Google/ぐーぐる^0 の/の0 Mecari/めかり^1 は/わ0 日本/にほん^0 語/ご0 の/の0 読み/よみ^2 を/お0 予測/よそく^0 し/し0 ます/ます1 。/sil-m",
        ],
        ["mecari_tenji.bin.xz"] =
        [
            "東京/とーきょー 都/と に/に 行き/いき まし/まし た/た 。/sil-m",
            "2026/にせん+に+じゅー+ろく 年/ねん 12/じゅー+に 月/がつ 13/じゅー+さん 日/にち の/の 午後/ごご 3/さん 時/じ 15/じゅー+ご 分/ふん に/に 1,234/せん+にひゃく+さん+じゅー+よ 円/えん を/を 払っ/はらっ た/た 。/sil-m",
            "Google/* の/の Mecari/めかり は/わ 日本/にほん 語/ご の/の 読み/よみ を/を 予測/よそく し/し ます/ます 。/sil-m",
        ],
    };

    // Models are loaded once per test run (xz decompression takes a while).
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<MecariAnalyzer>> Cache = new();

    internal static MecariAnalyzer Load(string model)
    {
        string path = ModelPath(model);
        return Cache.GetOrAdd(model, _ => new Lazy<MecariAnalyzer>(() => MecariAnalyzer.LoadFromFile(path))).Value;
    }

    public static TheoryData<string> Models => new(Golden.Keys);

    [Theory]
    [MemberData(nameof(Models))]
    public void MatchesGoldenOutput(string model)
    {
        MecariAnalyzer mecari = Load(model);
        string[] sentences = [Sentence1, Sentence2, Sentence3];
        for (int i = 0; i < sentences.Length; ++i)
        {
            Assert.Equal(Golden[model][i], Format(mecari.Analyze(sentences[i])));
        }
    }

    private static string Pron(Token token) => string.Concat(token.PronParts.Select(p => p.Pron));

    private static Token Find(AnnotatedSentence sentence, string surface) =>
        sentence.Tokens.FirstOrDefault(t => t.Surface == surface) ??
        throw new Xunit.Sdk.XunitException($"no token {surface} in {Format(sentence)}");

    [Theory]
    [MemberData(nameof(Models))]
    public void KeyReadings(string model)
    {
        MecariAnalyzer mecari = Load(model);
        bool readings = model.StartsWith("mecari_readings", StringComparison.Ordinal);

        AnnotatedSentence s1 = mecari.Analyze(Sentence1);
        Assert.Equal(readings ? "とうきょう" : "とーきょー", Pron(Find(s1, "東京")));
        Assert.Equal("いき", Pron(Find(s1, "行き")));

        AnnotatedSentence s2 = mecari.Analyze(Sentence2);
        Assert.Equal("さんじ", Pron(Find(s2, "3")) + Pron(Find(s2, "時")));
        Assert.Equal(readings ? "じゅうごふん" : "じゅーごふん", Pron(Find(s2, "15")) + Pron(Find(s2, "分")));
        Assert.Equal(readings ? "せんにひゃくさんじゅうよえん" : "せんにひゃくさんじゅーよえん",
                     Pron(Find(s2, "1,234")) + Pron(Find(s2, "円")));

        AnnotatedSentence s3 = mecari.Analyze(Sentence3);
        Assert.Equal("にほんご", Pron(Find(s3, "日本")) + Pron(Find(s3, "語")));

        if (mecari.HasPitchAccent)
        {
            Token.Types.PronPart tokyo = Find(s1, "東京").PronParts[0];
            Assert.NotNull(tokyo.Accent);
            Assert.True(tokyo.Accent.BeginGroup);
            Assert.Equal(3u, tokyo.Accent.Type);
        }
    }

    [Fact]
    public void ConcurrentAnalyzeMatchesSequential()
    {
        MecariAnalyzer mecari = Load("mecari_prons_pitch.bin.xz");
        string[] sentences = [Sentence1, Sentence2, Sentence3];
        string[] expected = sentences.Select(s => Format(mecari.Analyze(s))).ToArray();
        var results = new string[64];
        Parallel.For(0, results.Length, i => results[i] = Format(mecari.Analyze(sentences[i % sentences.Length])));
        for (int i = 0; i < results.Length; ++i)
        {
            Assert.Equal(expected[i % sentences.Length], results[i]);
        }
    }
}
