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


// Not in C++: C#-only tests of the library logic of mecari/tools/*_main.cc.

using Mecari.Tools;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Tools;

public sealed class ToolsTest : IDisposable
{
    private readonly string _tempDir =
        Path.Combine(Path.GetTempPath(), "mecari-tools-test-" + Guid.NewGuid().ToString("N"));

    public ToolsTest() => Directory.CreateDirectory(_tempDir);

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private string TempPath(string name) => Path.Combine(_tempDir, name).Replace('\\', '/');

    [Fact]
    public void MakeDiffCorpus()
    {
        TrainingCorpus corpusA = ParseTextProtoOrDie<TrainingCorpus>("""
            sentences {
              tokens { surface: "東京" pron_parts { pron: "とうきょう" } }
              tokens { surface: "に" pron_parts { pron: "に" } }
            }
            sentences {
              tokens { surface: "同じ" pron_parts { pron: "おなじ" } }
            }
            """);
        TrainingCorpus corpusB = ParseTextProtoOrDie<TrainingCorpus>("""
            sentences {
              tokens { surface: "東" pron_parts { pron: "ひがし" } }
              tokens { surface: "京" pron_parts { pron: "きょう" } }
              tokens { surface: "に" pron_parts { pron: "に" } }
            }
            sentences {
              tokens { surface: "同" pron_parts { pron: "おな" } }
              tokens { surface: "じ" pron_parts { pron: "じ" } }
            }
            """);
        TrainingCorpus diff = MakeDiffCorpusMain.MakeDiffCorpus(corpusA, corpusB, maxDiffs: 1);
        ProtoAssert.EqualsProto("""
            sentences {
              tokens { surface: "東" pron_parts { pron: "ひがし" } }
              tokens { surface: "京" pron_parts { pron: "きょう" } }
              tokens { surface: "に" }
            }
            """, diff);
    }

    [Fact]
    public void MakeDiffCorpusSurfaceMismatch()
    {
        TrainingCorpus corpusA = ParseTextProtoOrDie<TrainingCorpus>("""sentences { tokens { surface: "a" } }""");
        TrainingCorpus corpusB = ParseTextProtoOrDie<TrainingCorpus>("""sentences { tokens { surface: "b" } }""");
        var e = Assert.Throws<Mecari.Deps.Abseil.StatusException>(() =>
            MakeDiffCorpusMain.MakeDiffCorpus(corpusA, corpusB, maxDiffs: 1));
        Assert.Equal("Surfaces do not match.\nSurface A: [a]\nSurface B: [b]; \nwhere i=0", e.Message);
    }

    [Fact]
    public void SplitLtsvCorpusTrainTest()
    {
        var corpus = new TrainingCorpus();
        for (int i = 0; i < 10; ++i)
        {
            var sentence = new AnnotatedSentence();
            sentence.Tokens.Add(new Token { Surface = "s" + i });
            corpus.Sentences.Add(sentence);
        }
        TrainingCorpus test = SplitLtsvCorpusTrainTestMain.Split(corpus, testRatio: 0.3f, randomSeed: 1337);
        Assert.Equal(3, test.Sentences.Count);
        Assert.Equal(7, corpus.Sentences.Count);
        var all = test.Sentences.Concat(corpus.Sentences).Select(s => s.Tokens[0].Surface).Order().ToList();
        Assert.Equal(Enumerable.Range(0, 10).Select(i => "s" + i), all);
        // Training sentences keep their relative order.
        var train = corpus.Sentences.Select(s => int.Parse(s.Tokens[0].Surface[1..])).ToList();
        Assert.Equal(train.Order(), train);
    }

    [Fact]
    public void FixupCorpusProns()
    {
        string input = TempPath("in.ltsv");
        string output = TempPath("out.ltsv");
        File.WriteAllText(input,
                          "surface:ちゅ\tpron:ちゅ\n" +
                          "surface:うに\tpron:ーに\teos:true\n" +
                          "surface:ベスト\tpron:ベすと\teos:true\n");
        // As in C++, the merged token keeps the attributes of the first token
        // (the eos of the removed second token is dropped).
        FixupCorpusPronsMain.Run(new FixupCorpusPronsMain.Options { Input = input, Output = output });
        TrainingCorpus result = Io.LoadTrainingCorpusFromFile(output);
        ProtoAssert.EqualsProto("""
            sentences { tokens { surface: "ちゅうに" pron_parts { pron: "ちゅーに" } } }
            sentences { tokens { surface: "ベスト" pron_parts { pron: "べすと" } eos: true } }
            """, result, ProtoComparison.Default.IgnoringFields("mecari.Token.summary"));
    }

    [Fact]
    public void FindAnnotationInsertedWithReleasedModel()
    {
        string model = Path.Combine(Mecari.Deps.Testing.RepoPaths.ModelsDir, "mecari_prons_pitch.bin.xz");
        Assert.SkipUnless(File.Exists(model), "model not downloaded");
        string input = TempPath("in.ltsv");
        string output = TempPath("out.ltsv");
        File.WriteAllText(input,
                          "surface:東京\tpron:ぴよぴよ\n" +
                          "surface:に\tpron:に\teos:true\n" +
                          "surface:東京\tpron:ぴよぴよ\teos:true\n");
        FindAnnotationInsertedMain.Run(new FindAnnotationInsertedMain.Options
        {
            Model = model,
            Input = input,
            Output = output,
            ResegmentInput = false,
        });
        TextDictionary result = Io.LoadTextDictionaryFromFile(output, PronType.Readings);
        ProtoAssert.EqualsProto("""
            entries { surface: "東京" pron_parts { pron: "ぴよぴよ" } summary: "count=2" }
            """, result);
    }
}
