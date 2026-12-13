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

// C# port of subako_nlp/hamlex/builder/encoders/*_test.cc:
// entry_reference_encoder_test.cc, fixed_size_inline_string_encoder_test.cc,
// single_byte_encoder_test.cc, small_string_set_element_encoder_test.cc,
// trie_string_list_encoder_test.cc and varint32_with_flags_encoder_test.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Builder.Encoders;
using Subako.Nlp.Hamlex.Decoders;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;

namespace Subako.Nlp.Tests.Hamlex.Builder.Encoders;

public class EntryReferenceEncoderTest
{
    [Fact]
    public void BasicTest()
    {
        var dataStr = new List<byte>();
        new EntryReferenceEncoder().Encode(new EntryReference(12, 24), dataStr);

        ReadOnlyMemory<byte> data = dataStr.ToArray();
        Assert.Equal(new EntryReference(12, 24), new EntryReferenceDecoder().Decode(ref data));
        Assert.True(data.IsEmpty);
    }
}

public class FixedSizeInlineStringEncoderTest
{
    [Fact]
    public void BasicTest()
    {
        var encoder = new FixedSizeInlineStringEncoder(2);
        var dataStr = new List<byte>();
        encoder.Encode(U8("ab"), dataStr);

        ReadOnlyMemory<byte> data = dataStr.ToArray();
        Assert.Equal(dataStr, new FixedSizeInlineStringDecoder(2).Decode(ref data).ToArray());
    }

    [Fact]
    public void InvalidSizeTest()
    {
        var encoder = new FixedSizeInlineStringEncoder(2);
        var data = new List<byte>();
        Assert.Throws<StatusException>(() => encoder.Encode(U8("a"), data));
    }
}

public class SingleByteEncoderTest
{
    [Fact]
    public void Basic()
    {
        var encoder = new SingleByteEncoder<byte>();
        var dataStr = new List<byte>();
        encoder.Encode((byte)'x', dataStr);
        encoder.Encode((byte)'y', dataStr);

        ReadOnlyMemory<byte> data = dataStr.ToArray();
        Assert.Equal((byte)'x', new SingleByteDecoder<byte>().Decode(ref data));
        Assert.Equal((byte)'y', new SingleByteDecoder<byte>().Decode(ref data));
    }

    [Fact]
    public void OtherByteTypes()
    {
        // Not in C++: other 1-byte value types round-trip.
        var dataStr = new List<byte>();
        new SingleByteEncoder<sbyte>().Encode(-2, dataStr);
        new SingleByteEncoder<bool>().Encode(true, dataStr);
        Assert.Equal([0xfe, 1], dataStr);
        ReadOnlyMemory<byte> data = dataStr.ToArray();
        Assert.Equal((sbyte)-2, new SingleByteDecoder<sbyte>().Decode(ref data));
        Assert.True(new SingleByteDecoder<bool>().Decode(ref data));
    }
}

public class SmallStringSetElementEncoderTest
{
    [Fact]
    public void Basic()
    {
        var builder = new SmallStringSetBuilder();
        builder.Add(U8("hello"));
        builder.Add(U8("world"));
        SmallStringSetData data = builder.Build();

        var encoder = SmallStringSetElementEncoder.From(data);

        var encodedStr = new List<byte>();
        encoder.Encode(U8("hello"), encodedStr);
        encoder.Encode(U8("world"), encodedStr);

        var fbb = new FlatBufferBuilder(16);
        Offset<subako_nlp.hamlex.SmallStringVectorFb> dataFbOffset = data.ToFlatBuffer(fbb);
        var decoder = new SmallStringVectorUint8ElementDecoder(GetTemporaryPointer(fbb, dataFbOffset));

        ReadOnlyMemory<byte> encoded = encodedStr.ToArray();
        Assert.Equal("hello", Str(decoder.Decode(ref encoded)));
        Assert.Equal("world", Str(decoder.Decode(ref encoded)));
        Assert.True(encoded.IsEmpty);

        Assert.Throws<StatusException>(() => encoder.Encode(U8("unknown"), encodedStr));
    }

    [Fact]
    public void TooManyElements()
    {
        var builder = new SmallStringSetBuilder();
        for (int i = 0; i < 256; ++i)
        {
            builder.Add([(byte)i]);
        }
        builder.Add(U8("extra"));
        SmallStringSetData data = builder.Build();
        Assert.Throws<StatusException>(() => SmallStringSetElementEncoder.From(data));
    }
}

public class TrieStringListEncoderTest
{
    [Fact]
    public void Basic()
    {
        var trieBuilder = new TrieBuilder();
        trieBuilder.Add("hello");
        trieBuilder.Add("world");
        trieBuilder.Add("");
        TrieBuilderResult trieBuilderResult = trieBuilder.Build();

        var encoder = new TrieStringListEncoder(new Trie(trieBuilderResult.Data));
        var encodedStr = new List<byte>();
        encoder.Encode([U8("hello"), U8("world")], encodedStr);
        encoder.Encode([U8("world")], encodedStr);
        encoder.Encode([U8("")], encodedStr);

        ReadOnlyMemory<byte> encoded = encodedStr.ToArray();
        var decoder = new TrieStringListDecoder(new Trie(trieBuilderResult.Data));
        {
            TrieStringListDecoder.DecoderIteratorRange items = decoder.Decode(ref encoded);
            Assert.Equal(2, items.Size);
            Assert.Equal(["hello", "world"], items.ToList().Select(Str));

            var begin = items.GetEnumerator();
            Assert.True(begin.MoveNext());
            var begin2 = items.GetEnumerator();
            Assert.True(begin2.MoveNext());
            Assert.Equal(begin.Current, begin2.Current);
            Assert.Equal("hello", Str(begin.Current));
        }
        {
            TrieStringListDecoder.DecoderIteratorRange items = decoder.Decode(ref encoded);
            Assert.Equal(1, items.Size);
            Assert.Equal(["world"], items.ToList().Select(Str));
        }
        {
            TrieStringListDecoder.DecoderIteratorRange items = decoder.Decode(ref encoded);
            Assert.Equal(1, items.Size);
            Assert.Equal([""], items.ToList().Select(Str));
        }
        Assert.True(encoded.IsEmpty);
    }
}

public class Varint32WithFlagsEncoderTest
{
    [Fact]
    public void OneFlagTrue()
    {
        var dataStr = new List<byte>();
        new Varint32WithFlagsEncoder(1).Encode(new UInt32WithFlags(12, 0b1), dataStr);

        ReadOnlyMemory<byte> data = dataStr.ToArray();
        uint shiftedValue = new Varint32Decoder().Decode(ref data);
        Assert.Equal(12u << 1 | 1, shiftedValue);

        data = dataStr.ToArray();
        Assert.Equal(new UInt32WithFlags(12, 0b1), new Varint32WithFlagsDecoder(1).Decode(ref data));
    }

    [Fact]
    public void OneFlagFalse()
    {
        var dataStr = new List<byte>();
        new Varint32WithFlagsEncoder(1).Encode(new UInt32WithFlags(12521, 0b0), dataStr);

        ReadOnlyMemory<byte> data = dataStr.ToArray();
        uint shiftedValue = new Varint32Decoder().Decode(ref data);
        Assert.Equal(12521u << 1, shiftedValue);

        data = dataStr.ToArray();
        Assert.Equal(new UInt32WithFlags(12521, 0b0), new Varint32WithFlagsDecoder(1).Decode(ref data));
    }

    [Fact]
    public void FourFlags()
    {
        var dataStr = new List<byte>();
        new Varint32WithFlagsEncoder(4).Encode(new UInt32WithFlags(1300, 0b0111), dataStr);

        ReadOnlyMemory<byte> data = dataStr.ToArray();
        uint shiftedValue = new Varint32Decoder().Decode(ref data);
        Assert.Equal(1300u << 4 | 0b0111, shiftedValue);

        data = dataStr.ToArray();
        Assert.Equal(new UInt32WithFlags(1300, 0b0111), new Varint32WithFlagsDecoder(4).Decode(ref data));
    }
}
