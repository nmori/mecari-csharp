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

// C# port of subako_nlp/hamlex/entry_list_trie_test.cc.

using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Decoders;
using Subako.Nlp.Hamlex.Testing;
using Subako.Nlp.IntEncoding;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;
using TestFieldsDecoder = Subako.Nlp.Hamlex.FieldsDecoder<Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte>;

namespace Subako.Nlp.Tests.Hamlex;

public class EntryListTrieTest
{
    [Fact]
    public void BasicTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "b", "c");

        var encodedEntries = new List<byte>[3];
        for (int i = 0; i < encodedEntries.Length; i++) encodedEntries[i] = [];
        {
            var entryData = encodedEntries[trieData.Id("a")];
            IntEncode.EncodeVarint32(entryData, 0b1);
            entryData.Add((byte)'A');
        }
        {
            var entryData = encodedEntries[trieData.Id("b")];
            IntEncode.EncodeVarint32(entryData, 0b1);
            entryData.Add((byte)'B');
        }
        {
            // Encode a reference to A.
            var entryData = encodedEntries[trieData.Id("c")];
            IntEncode.EncodeVarint32(entryData, trieData.Id("a"));
        }

        byte[] entriesData = encodedEntries.SelectMany(e => e).ToArray();
        ListOffsetsBuilderResult listOffsetsData =
            ListOffsetsBuilder.BuildListOffsetsFromStrings(encodedEntries.Select(e => e.Count));

        var entryListTrie = EntryListTrie<TestFieldsDecoder, FieldValue<byte>>.From(
            trieData.Data, new TestFieldsDecoder(0, new SingleByteDecoder<byte>()), entriesData,
            listOffsetsData.Data);

        static byte FirstField(EntryListDecoder<TestFieldsDecoder, FieldValue<byte>> entryList)
        {
            var entries = entryList.GetEnumerator();
            Assert.True(entries.MoveNext());
            var fields = entries.Current.GetEnumerator();
            Assert.True(fields.MoveNext());
            return fields.Current.Get0();
        }

        var it = entryListTrie.GetEnumerator();
        Assert.True(it.MoveNext());
        Assert.Equal("a", Str(it.Current.Key));
        Assert.Equal((byte)'A', FirstField(it.Current.MappedValue));

        Assert.True(it.MoveNext());
        Assert.Equal("b", Str(it.Current.Key));
        Assert.Equal((byte)'B', FirstField(it.Current.MappedValue));

        Assert.True(it.MoveNext());
        Assert.Equal("c", Str(it.Current.Key));
        Assert.Equal((byte)'A', FirstField(it.Current.MappedValue));

        Assert.False(it.MoveNext());
        Assert.True(it.AtEnd);
    }
}
