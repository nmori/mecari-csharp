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


// C# port of mecari/lexicon/builder/japanese_pronunciation_list_data_builder_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Subako.Nlp.Hamlex.Builder;
using JapanesePronunciationListDataFb = global::mecari.JapanesePronunciationListDataFb;

namespace Mecari.Tests.Lexicon.Builder;

public class JapanesePronunciationListDataBuilderTest
{
    [Fact]
    public void Basic()
    {
        var trieBuilder = new TrieBuilder();
        trieBuilder.Add("日");
        trieBuilder.Add("R・マドリード");
        TrieBuilderResult trieBuilderResult = trieBuilder.Build();

        var builder = new JapanesePronunciationListDataBuilder(trieBuilderResult);
        var entries = new List<Token>();

        {
            var hi = new Token { Surface = "日" };
            hi.PronParts.Add(new Token.Types.PronPart { Pron = "ひ" });
            entries.Add(hi);
        }
        {
            var nichi = new Token { Surface = "日" };
            nichi.PronParts.Add(new Token.Types.PronPart { Pron = "にち" });
            entries.Add(nichi);
        }
        {
            var realMadrid = new Token { Surface = "R・マドリード" };
            realMadrid.PronParts.Add(new Token.Types.PronPart { Pron = "れある" });
            realMadrid.PronParts.Add(new Token.Types.PronPart { Pron = "まどりーど" });
            entries.Add(realMadrid);
        }

        builder.Add([entries[0], entries[1]]);
        builder.Add([entries[2]]);

        JapanesePronunciationListDataBuilderResult result = builder.Build();
        Assert.Equal(2, result.UniqueSize());

        var fbb = new FlatBufferBuilder(1024);
        Offset<JapanesePronunciationListDataFb> fbOffset = result.ToFlatBuffer(fbb);

        // C++ `flatbuffers::GetTemporaryPointer(fbb, fb_offset)`.
        JapanesePronunciationListData pronunciations = JapanesePronunciationListData.From(
            new JapanesePronunciationListDataFb().__assign(fbb.DataBuffer.Length - fbOffset.Value, fbb.DataBuffer));

        {
            JapanesePronunciationListData.Pronunciations results = pronunciations[trieBuilderResult.Id(0)];
            Assert.False(results.IsEmpty);
            Assert.Equal(2, results.Count);
            JapanesePronunciationListData.Pronunciations.Enumerator pronsIterator = results.GetEnumerator();
            Assert.True(pronsIterator.MoveNext());
            {
                JapanesePronunciationListData.PronunciationParts parts = pronsIterator.Current;
                Assert.False(parts.IsEmpty);
                Assert.Equal(1, parts.Count);
                JapanesePronunciationListData.PronunciationParts.Enumerator partsIterator = parts.GetEnumerator();
                Assert.True(partsIterator.MoveNext());
                Assert.Equal("ひ", Encoding.UTF8.GetString(partsIterator.Current.Pron));
                Assert.False(partsIterator.MoveNext());
            }
            Assert.True(pronsIterator.MoveNext());
            {
                JapanesePronunciationListData.PronunciationParts parts = pronsIterator.Current;
                Assert.False(parts.IsEmpty);
                Assert.Equal(1, parts.Count);
                JapanesePronunciationListData.PronunciationParts.Enumerator partsIterator = parts.GetEnumerator();
                Assert.True(partsIterator.MoveNext());
                Assert.Equal("にち", Encoding.UTF8.GetString(partsIterator.Current.Pron));
                Assert.False(partsIterator.MoveNext());
            }
            Assert.False(pronsIterator.MoveNext());
        }

        {
            JapanesePronunciationListData.Pronunciations results = pronunciations[trieBuilderResult.Id(1)];
            Assert.False(results.IsEmpty);
            Assert.Equal(1, results.Count);
            JapanesePronunciationListData.Pronunciations.Enumerator pronsIterator = results.GetEnumerator();
            Assert.True(pronsIterator.MoveNext());
            {
                JapanesePronunciationListData.PronunciationParts parts = pronsIterator.Current;
                Assert.False(parts.IsEmpty);
                Assert.Equal(2, parts.Count);
                JapanesePronunciationListData.PronunciationParts.Enumerator partsIterator = parts.GetEnumerator();
                Assert.True(partsIterator.MoveNext());
                Assert.Equal("れある", Encoding.UTF8.GetString(partsIterator.Current.Pron));
                Assert.True(partsIterator.MoveNext());
                Assert.Equal("まどりーど", Encoding.UTF8.GetString(partsIterator.Current.Pron));
                Assert.False(partsIterator.MoveNext());
            }
            Assert.False(pronsIterator.MoveNext());
        }
    }
}
