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


// C# port of mecari/corpus_to_ltsv_test.cc.

namespace Mecari.Tests;

public class ToStringTest
{
    [Fact]
    public void PronParts()
    {
        var token = new Token();
        var parts = token.PronParts;
        parts.Add(new Token.Types.PronPart { Pron = "あ" });
        parts.Add(new Token.Types.PronPart { Pron = "か" });
        Assert.Equal("あ か", CorpusToLtsv.ToString(parts));
    }

    [Fact]
    public void PronPartsWithLexAccent()
    {
        var token = new Token();
        var parts = token.PronParts;
        {
            var part = new Token.Types.PronPart { Pron = "あ" };
            part.LexAccentType.Add(1);
            parts.Add(part);
        }
        {
            var part = new Token.Types.PronPart { Pron = "か" };
            part.LexAccentType.Add(0);
            part.LexAccentType.Add(1);
            parts.Add(part);
        }
        Assert.Equal("あ_1 か_0,1", CorpusToLtsv.ToString(parts));
    }

    [Fact]
    public void PronPartsWithAccent()
    {
        var token = new Token();
        var parts = token.PronParts;
        parts.Add(new Token.Types.PronPart
        {
            Pron = "ぐれぶ",
            Accent = new Token.Types.PronPart.Types.Accent { BeginGroup = true, Type = 2 },
        });
        parts.Add(new Token.Types.PronPart
        {
            Pron = "さん",
            Accent = new Token.Types.PronPart.Types.Accent { BeginGroup = false, Type = 0 },
        });
        Assert.Equal("^ぐれ!ぶ >さん", CorpusToLtsv.ToString(parts));
    }

    [Fact]
    public void PronPartsWithLexAccentAndAccent()
    {
        var token = new Token();
        var parts = token.PronParts;
        {
            var part = new Token.Types.PronPart
            {
                Pron = "ぐれぶ",
                Accent = new Token.Types.PronPart.Types.Accent { BeginGroup = true, Type = 2 },
            };
            part.LexAccentType.Add(2);
            parts.Add(part);
        }
        {
            var part = new Token.Types.PronPart
            {
                Pron = "さん",
                Accent = new Token.Types.PronPart.Types.Accent { BeginGroup = false, Type = 0 },
            };
            part.LexAccentType.Add(1);
            parts.Add(part);
        }
        Assert.Equal("^ぐれ!ぶ_2 >さん_1", CorpusToLtsv.ToString(parts));
    }
}

public class ToLTSVTest
{
    [Fact]
    public void BasicTest()
    {
        var token = new Token { Surface = "✅" };
        var pronPart = new Token.Types.PronPart { Pron = "ちぇっく" };
        pronPart.LexAccentType.Add(1);
        token.PronParts.Add(pronPart);
        token.SemioticTypes.Add(Token.Types.SemioticType.Integer);
        token.Tags.Add(Token.Types.DictionaryTag.TagVerbatim);
        Assert.Equal("surface:✅\tpron:ちぇっく_1" +
                     "\tsemiotic_types:INTEGER\ttags:VERBATIM",
                     CorpusToLtsv.ToLtsv(token));
    }

    [Fact]
    public void ReadingTest()
    {
        var token = new Token { Surface = "十" };
        {
            var pronPart = new Token.Types.PronPart { Pron = "じゅー" };
            pronPart.LexAccentType.Add(0);
            token.PronParts.Add(pronPart);
        }
        {
            var readingPart = new Token.Types.PronPart { Pron = "じゅう" };
            readingPart.LexAccentType.Add(0);
            token.ReadingParts.Add(readingPart);
        }

        Assert.Equal("surface:十\tpron:じゅー_0\treading:じゅう_0", CorpusToLtsv.ToLtsv(token));
    }
}
