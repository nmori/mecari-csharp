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

// C# port of subako_nlp/hamlex/builder/entry_list_trie_builder_test.cc.

using Google.FlatBuffers;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Builder.Encoders;
using Subako.Nlp.Hamlex.Decoders;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;
using OtherCharDecoder = Subako.Nlp.Hamlex.DecoderTypeAlias<
    Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte, Subako.Nlp.Tests.Hamlex.OtherChar>;
using OtherCharEncoder = Subako.Nlp.Hamlex.Builder.EncoderTypeAlias<
    Subako.Nlp.Hamlex.Builder.Encoders.SingleByteEncoder<byte>, byte, Subako.Nlp.Tests.Hamlex.OtherChar>;
using SingleFieldDecoder = Subako.Nlp.Hamlex.FieldsDecoder<Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte>;
using SingleFieldEncoder = Subako.Nlp.Hamlex.Builder.FieldsEncoder<
    Subako.Nlp.Hamlex.Builder.Encoders.SingleByteEncoder<byte>, byte>;
using TestFieldsDecoder = Subako.Nlp.Hamlex.FieldsDecoder<
    Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte,
    Subako.Nlp.Hamlex.Decoders.FixedSizeInlineStringDecoder, System.ReadOnlyMemory<byte>,
    Subako.Nlp.Hamlex.DecoderTypeAlias<
        Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte, Subako.Nlp.Tests.Hamlex.OtherChar>,
    Subako.Nlp.Tests.Hamlex.OtherChar>;
using TestFieldsEncoder = Subako.Nlp.Hamlex.Builder.FieldsEncoder<
    Subako.Nlp.Hamlex.Builder.Encoders.SingleByteEncoder<byte>, byte,
    Subako.Nlp.Hamlex.Builder.Encoders.FixedSizeInlineStringEncoder, System.ReadOnlyMemory<byte>,
    Subako.Nlp.Hamlex.Builder.EncoderTypeAlias<
        Subako.Nlp.Hamlex.Builder.Encoders.SingleByteEncoder<byte>, byte, Subako.Nlp.Tests.Hamlex.OtherChar>,
    Subako.Nlp.Tests.Hamlex.OtherChar>;
using TestValue = Subako.Nlp.Hamlex.FieldValue<byte, System.ReadOnlyMemory<byte>, Subako.Nlp.Tests.Hamlex.OtherChar>;

namespace Subako.Nlp.Tests.Hamlex.Builder;

public class EntryListTrieBuilderTest
{
    // Checks that the entries of `entryList` contain exactly the single-byte
    // field values `expected`, one entry each.
    private static void ExpectSingleByteEntries<TF, TV>(
        EntryListDecoder<TF, TV> entryList, Func<TV, byte> get, params char[] expected)
        where TF : IFieldsDecoder<TV>
    {
        var entryIt = entryList.GetEnumerator();
        foreach (char c in expected)
        {
            Assert.True(entryIt.MoveNext());
            var fieldsIt = entryIt.Current.GetEnumerator();
            Assert.True(fieldsIt.MoveNext());
            Assert.Equal((byte)c, get(fieldsIt.Current));
            Assert.False(fieldsIt.MoveNext());
        }
        Assert.False(entryIt.MoveNext());
    }

    [Fact]
    public void Basic()
    {
        var trieBuilder = new TrieBuilder();
        trieBuilder.Add("first");
        trieBuilder.Add("second");
        trieBuilder.Add("third");
        TrieBuilderResult trieBuilderResult = trieBuilder.Build();

        var builder = EntryListTrieBuilder.Create(
            trieBuilderResult,
            new TestFieldsEncoder(0, new SingleByteEncoder<byte>(), 2, new FixedSizeInlineStringEncoder(2), 3,
                                  new OtherCharEncoder(new SingleByteEncoder<byte>())));
        using (var entries = builder.Add())
        {
            using (var entry = entries.AddEntry())
            {
                entry.Encode(U8("a0").AsMemory());
                entry.Encode(new OtherChar((byte)'A'));
                entry.Encode((byte)'a');
            }
            using (var entry = entries.AddEntry())
            {
                entry.Encode((byte)'b');
            }
        }
        using (var entries = builder.Add())
        {
            using (var entry = entries.AddEntry())
            {
                entry.Encode((byte)'x');
            }
            using (var entry = entries.AddEntry())
            {
                entry.Encode((byte)'y');
            }
        }
        using (var entries = builder.Add())
        {
            using (var entry = entries.AddEntry())
            {
                entry.Encode((byte)'x');
            }
            using (var entry = entries.AddEntry())
            {
                entry.Encode((byte)'y');
            }
        }

        EntryListTrieBuilderResult result = builder.Build();

        var trie = EntryListTrie<TestFieldsDecoder, TestValue>.From(
            result.Trie.Data,
            new TestFieldsDecoder(0, new SingleByteDecoder<byte>(), 2, new FixedSizeInlineStringDecoder(2), 3,
                                  new OtherCharDecoder(new SingleByteDecoder<byte>())),
            result.EntryListData, result.EntryListOffsets);

        var trieIt = trie.GetEnumerator();
        Assert.True(trieIt.MoveNext());
        Assert.Equal("first", Str(trieIt.Current.Key));
        {
            var entryIt = trieIt.Current.MappedValue.GetEnumerator();
            Assert.True(entryIt.MoveNext());
            {
                var fieldsIt = entryIt.Current.GetEnumerator();
                Assert.True(fieldsIt.MoveNext());
                Assert.Equal((byte)'a', fieldsIt.Current.Get0());
                Assert.True(fieldsIt.MoveNext());
                Assert.Equal("a0", Str(fieldsIt.Current.Get1()));
                Assert.True(fieldsIt.MoveNext());
                Assert.Equal(new OtherChar((byte)'A'), fieldsIt.Current.Get2());
                Assert.False(fieldsIt.MoveNext());
            }
            Assert.True(entryIt.MoveNext());
            {
                var fieldsIt = entryIt.Current.GetEnumerator();
                Assert.True(fieldsIt.MoveNext());
                Assert.Equal((byte)'b', fieldsIt.Current.Get0());
                Assert.False(fieldsIt.MoveNext());
            }
            Assert.False(entryIt.MoveNext());
        }

        Assert.True(trieIt.MoveNext());
        Assert.Equal("second", Str(trieIt.Current.Key));
        ExpectSingleByteEntries(trieIt.Current.MappedValue, v => v.Get0(), 'x', 'y');

        Assert.True(trieIt.MoveNext());
        Assert.Equal("third", Str(trieIt.Current.Key));
        // The entry list of "third" is the same as that of "second".
        // We expect this to be encoded as a reference.
        ExpectSingleByteEntries(trieIt.Current.MappedValue, v => v.Get0(), 'x', 'y');

        Assert.False(trieIt.MoveNext());
    }

    [Fact]
    public void ToFlatBuffer()
    {
        var trieBuilder = new TrieBuilder();
        trieBuilder.Add("first");
        TrieBuilderResult trieBuilderResult = trieBuilder.Build();

        var builder = EntryListTrieBuilder.Create(
            trieBuilderResult, new SingleFieldEncoder(0, new SingleByteEncoder<byte>()));
        using (var entries = builder.Add())
        {
            using (var entry = entries.AddEntry())
            {
                entry.Encode((byte)'a');
            }
        }

        EntryListTrieBuilderResult result = builder.Build();
        var fbb = new FlatBufferBuilder(16);

        var trie = EntryListTrie<SingleFieldDecoder, FieldValue<byte>>.From(
            GetTemporaryPointer(fbb, result.ToFlatBuffer(fbb)),
            new SingleFieldDecoder(0, new SingleByteDecoder<byte>()));

        var trieIt = trie.GetEnumerator();
        Assert.True(trieIt.MoveNext());
        Assert.Equal("first", Str(trieIt.Current.Key));
        ExpectSingleByteEntries(trieIt.Current.MappedValue, v => v.Get0(), 'a');
        Assert.False(trieIt.MoveNext());
    }

    [Fact]
    public void EmptyEntryList()
    {
        var trieBuilder = new TrieBuilder();
        trieBuilder.Add("first");
        trieBuilder.Add("second");
        TrieBuilderResult trieBuilderResult = trieBuilder.Build();

        var builder = EntryListTrieBuilder.Create(
            trieBuilderResult, new SingleFieldEncoder(0, new SingleByteEncoder<byte>()));
        using (var entries = builder.Add())
        {
            using (entries.AddEntry())
            {
            }
        }
        using (var entries = builder.Add())
        {
            using (entries.AddEntry())
            {
            }
            using (entries.AddEntry())
            {
            }
        }
        EntryListTrieBuilderResult result = builder.Build();
        var fbb = new FlatBufferBuilder(16);

        var trie = EntryListTrie<SingleFieldDecoder, FieldValue<byte>>.From(
            GetTemporaryPointer(fbb, result.ToFlatBuffer(fbb)),
            new SingleFieldDecoder(0, new SingleByteDecoder<byte>()));
        var trieIt = trie.GetEnumerator();
        Assert.True(trieIt.MoveNext());
        Assert.Equal("first", Str(trieIt.Current.Key));
        {
            var entryIt = trieIt.Current.MappedValue.GetEnumerator();
            Assert.True(entryIt.MoveNext());
            Assert.True(entryIt.Current.IsEmpty);
            Assert.False(entryIt.MoveNext());
        }

        Assert.True(trieIt.MoveNext());
        Assert.Equal("second", Str(trieIt.Current.Key));
        {
            var entryIt = trieIt.Current.MappedValue.GetEnumerator();
            Assert.True(entryIt.MoveNext());
            Assert.True(entryIt.MoveNext());
            Assert.False(entryIt.MoveNext());
        }
        Assert.False(trieIt.MoveNext());
    }
}
