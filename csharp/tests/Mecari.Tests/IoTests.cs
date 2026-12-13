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

// C# port of mecari/io_test.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Farmhash;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests;

public class IOTest
{
    private static string GetInlineFilename(string text)
    {
        string filename = Path.Combine(Path.GetTempPath(),
                                       FarmhashNa.Hash64(Encoding.UTF8.GetBytes(text)).ToString());
        using (WritableFile file = Filesystem.NewWritableFile(filename)) file.WriteString(text);
        return filename;
    }

    private static Token GetTestToken()
    {
        var token = new Token { Surface = "京都" };
        var pronPart = new Token.Types.PronPart { Pron = "きょうと" };
        pronPart.LexAccentType.Add(3);
        pronPart.LexAccentType.Add(0);
        pronPart.Accent = new Token.Types.PronPart.Types.Accent { BeginGroup = true, Type = 2 };
        token.PronParts.Add(pronPart);
        token.TokenType = Token.Types.TokenType.Compound;
        token.Lid = 2;
        token.Rid = 3;
        token.Cost = -10;
        token.HasPrecedingSpace = true;
        return token;
    }

    [Fact]
    public void FromLTSVTest()
    {
        Token token = GetTestToken();
        const string kAccentInlineLTSV =
            "surface:京都\tpron:^きょう!と\t" +
            "has_preceding_space:true\ttoken_type:COMPOUND\t" +
            "cost:-10\tlid:2\trid:3";
        var t = new Token();
        Io.ParseTokenFromLtsv(kAccentInlineLTSV, t);
        ProtoAssert.EqualsProto(t, token,
                                ProtoComparison.Default.IgnoringFields("mecari.Token.PronPart.lex_accent_type"));
    }

    [Fact]
    public void TrainingCorpusIOTest()
    {
        var trainingCorpus = new TrainingCorpus();

        Io.LoadTrainingCorpusFromFile(GetInlineFilename("surface:a\tpron:A\n" +
                                                        "surface:b\tpron:B\n\n" +
                                                        "surface:x\tpron:X\n" +
                                                        "surface:y\tpron:Y\n"),
                                      trainingCorpus);

        var expected = ParseTextProtoOrDie<TrainingCorpus>("""
            sentences {
               tokens { surface: "a" pron_parts { pron: "A" } }
               tokens { surface: "b" pron_parts { pron: "B" } }
            }
            sentences {
               tokens { surface: "x" pron_parts { pron: "X" } }
               tokens { surface: "y" pron_parts { pron: "Y" } }
            }
            """);

        ProtoAssert.EqualsProto(expected, trainingCorpus);

        Assert.Throws<StatusException>(() => Io.LoadTrainingCorpusFromFile("", trainingCorpus));
    }

    [Fact]
    public void TrainingCorpusEOSIOTest()
    {
        var trainingCorpus = new TrainingCorpus();

        Io.LoadTrainingCorpusFromFile(
            GetInlineFilename("surface:a\tpron:A\n" +
                              "surface:x\tpron:X\teos:true\n" +
                              "surface:b\tpron:B\teos:true\n" +
                              "surface:c\tpron:C\teos:true\n"),
            trainingCorpus);

        var expected = ParseTextProtoOrDie<TrainingCorpus>("""
            sentences {
               tokens { surface: "a" pron_parts { pron: "A" } }
               tokens { surface: "x" pron_parts { pron: "X" } eos:true }
            }
            sentences {
               tokens { surface: "b" pron_parts { pron: "B" } eos:true }
            }
            sentences {
               tokens { surface: "c" pron_parts { pron: "C" } eos:true }
            }
            """);

        ProtoAssert.EqualsProto(expected, trainingCorpus);
    }

    [Fact]
    public void TextDictionaryProtoIOTest()
    {
        const string kSrc =
            "surface:a\tpron:A\treading:R\n" +
            "surface:b\tpron:B\n" +
            "surface:x\tpron:X\n" +
            "surface:y\tpron:Y\n";

        TextDictionary textDictionary = Io.LoadTextDictionaryFromFile(GetInlineFilename(kSrc), PronType.Prons);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "a"
              pron_parts { pron: "A" }
              reading_parts { pron: "R" }
            }
            entries {
              surface: "b"
              pron_parts { pron: "B" }
            }
            entries {
              surface: "x"
              pron_parts { pron: "X" }
            }
            entries {
              surface: "y"
              pron_parts { pron: "Y" }
            }
            """, textDictionary);

        TextDictionary textDictionaryReadingAsPron =
            Io.LoadTextDictionaryFromFile(GetInlineFilename(kSrc), PronType.Readings);
        ProtoAssert.EqualsProto("""
            entries {
              surface: "a"
              pron_parts { pron: "R" }
            }
            entries {
              surface: "b"
              pron_parts { pron: "B" }
            }
            entries {
              surface: "x"
              pron_parts { pron: "X" }
            }
            entries {
              surface: "y"
              pron_parts { pron: "Y" }
            }
            """, textDictionaryReadingAsPron);
    }
}
