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


// C# port of mecari/lexicon/builder/japanese_dictionary_builder_test.cc.

using Google.FlatBuffers;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.MecabMozc;
using static Mecari.Tests.Lexicon.LexiconMatchers;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;

namespace Mecari.Tests.Lexicon.Builder;

public class JapaneseDictionaryTest
{
    private static byte Tags(params JapaneseDictionaryTag[] tags) => JapaneseDictionaryTags.Mask(tags);

    [Fact]
    public void Basic()
    {
        var textDictionary = new TextDictionary();

        var entry1 = new Token { Surface = "a" };
        {
            var pronPart = new Token.Types.PronPart { Pron = "あー" };
            pronPart.LexAccentType.Add(1);
            pronPart.LexAccentType.Add(2);
            pronPart.LexAccentType.Add(3);
            entry1.PronParts.Add(pronPart);
        }
        entry1.Cost = -100;
        entry1.Lid = 10;
        entry1.Rid = 20;
        textDictionary.Entries.Add(entry1);

        var entry2 = new Token { Surface = "b" };
        {
            var pronPart = new Token.Types.PronPart { Pron = "びー", Spelling = "B" };
            pronPart.LexAccentType.Add(0);
            entry2.PronParts.Add(pronPart);
        }
        entry2.Cost = 1024;
        textDictionary.Entries.Add(entry2);

        var entry3 = new Token { Surface = "c" };
        entry3.PronParts.Add(new Token.Types.PronPart { Pron = "しー" });
        entry3.Cost = -1024;
        entry3.Lid = 100000;
        entry3.Rid = 200000;
        textDictionary.Entries.Add(entry3);

        var fbb = new FlatBufferBuilder(1024);
        Offset<HamlexJapaneseLexiconDataFb> dataOffset = JapaneseDictionaryBuilder.Build(textDictionary, fbb, true);
        fbb.Finish(dataOffset.Value);
        HamlexJapaneseLexiconDataFb data = HamlexJapaneseLexiconDataFb.GetRootAsHamlexJapaneseLexiconDataFb(fbb.DataBuffer);

        HamlexJapaneseLexicon dic = HamlexJapaneseLexicon.From(data);

        // C++ matches the int16_t cost with `65436`, which gMock converts to
        // int16_t (-100).
        Assert.Equal(
            [Spelling("a", Entry(Tags(), new DictionaryMecabContextInfo(unchecked((short)65436), 10, 20),
                                 Part("あー", [1, 2, 3], "")))],
            Results(dic.PrefixSearch("a")));

        Assert.Equal(
            [Spelling("b", Entry(Tags(), new DictionaryMecabContextInfo(1024, 0, 0), Part("びー", [0], "B")))],
            Results(dic.PrefixSearch("b")));
    }
}
