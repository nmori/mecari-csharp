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

// C# port of subako_nlp/hamlex/builder/field_encoder_test.cc,
// fields_mask_encoder_test.cc, list_offsets_builder_test.cc,
// shrunk_array_builder_test.cc, small_string_vector_builder_test.cc,
// sparse_int_to_int_map_builder_test.cc and trie_builder_test.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Builder.Encoders;
using Subako.Nlp.Hamlex.Decoders;
using Subako.Nlp.IntEncoding;
using subako_nlp.hamlex;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;
using OtherCharEncoder = Subako.Nlp.Hamlex.Builder.EncoderTypeAlias<
    Subako.Nlp.Hamlex.Builder.Encoders.SingleByteEncoder<byte>, byte, Subako.Nlp.Tests.Hamlex.OtherChar>;

namespace Subako.Nlp.Tests.Hamlex.Builder;

public class EntryEncoderTest
{
    private static FieldsEncoder<SingleByteEncoder<byte>, byte, FixedSizeInlineStringEncoder, ReadOnlyMemory<byte>,
        OtherCharEncoder, OtherChar> MakeFieldsEncoder() =>
        new(0, new SingleByteEncoder<byte>(), 2, new FixedSizeInlineStringEncoder(2), 3,
            new OtherCharEncoder(new SingleByteEncoder<byte>()));

    [Fact]
    public void Basic()
    {
        var fieldsEncoder = MakeFieldsEncoder();

        var output = new List<byte>();
        using (var entryEncoder = fieldsEncoder.CreateEntryEncoder(output))
        {
            // Encode out-of-order to check that `EntryDecoder` handles the order.
            entryEncoder.Encode(U8("ab").AsMemory());
            entryEncoder.Encode(new OtherChar((byte)'y'));
            entryEncoder.Encode((byte)'x');
        }

        ReadOnlySpan<byte> data = output.ToArray();
        Assert.True(IntDecode.DecodeVarint32(ref data, out uint mask));
        Assert.Equal(0b1101u, mask);
        Assert.Equal("xaby", Str(data.ToArray()));
    }

    [Fact]
    public void WithUnsetFields()
    {
        var fieldsEncoder = MakeFieldsEncoder();
        var output = new List<byte>();
        using (var entryEncoder = fieldsEncoder.CreateEntryEncoder(output))
        {
            entryEncoder.Encode(U8("ab").AsMemory());
        }
        ReadOnlySpan<byte> data = output.ToArray();
        Assert.True(IntDecode.DecodeVarint32(ref data, out uint mask));
        Assert.Equal(0b100u, mask);
        Assert.Equal("ab", Str(data.ToArray()));
    }
}

public class FieldMaskEncoderTest
{
    [Fact]
    public void BasicTest()
    {
        var encoder = new FieldsMaskEncoder();
        Assert.False(encoder.IsSet(1));
        encoder.Set(1);
        Assert.True(encoder.IsSet(1));
        encoder.Set(3);
        var dataStr = new List<byte>();
        encoder.Encode(dataStr);

        ReadOnlySpan<byte> data = dataStr.ToArray();
        Assert.True(IntDecode.DecodeVarint32(ref data, out uint decodedValue));

        var decoded = new FieldsMask(decodedValue);
        Assert.Equal(1, decoded.CurrentId);
        Assert.Equal(3, decoded.NextId());
        Assert.Equal(FieldId.Invalid, decoded.NextId());
    }
}

public class ListOffsetsBuilderTest
{
    [Fact]
    public void Basic()
    {
        var listOffsetsData = ListOffsetsBuilder.BuildListOffsets([0, 10, 25, 29]);

        var fbb = new FlatBufferBuilder(16);
        var offsets = ListOffsets.From(GetTemporaryVector(fbb, listOffsetsData.ToFlatBuffer(fbb)));
        Assert.Equal(new ListOffsets.Span(0, 10), offsets.Get(0));
        Assert.Equal(new ListOffsets.Span(10, 15), offsets.Get(1));
        Assert.Equal(new ListOffsets.Span(25, 4), offsets.Get(2));
    }

    [Fact]
    public void FromStrings()
    {
        var listOffsetsData = ListOffsetsBuilder.BuildListOffsetsFromStrings(new[] { "a", "bc", "de" });

        var fbb = new FlatBufferBuilder(16);
        var offsets = ListOffsets.From(GetTemporaryVector(fbb, listOffsetsData.ToFlatBuffer(fbb)));
        Assert.Equal(new ListOffsets.Span(0, 1), offsets.Get(0));
        Assert.Equal(new ListOffsets.Span(1, 2), offsets.Get(1));
        Assert.Equal(new ListOffsets.Span(3, 2), offsets.Get(2));
    }
}

public class ShrunkArrayBuilderTest
{
    public static TheoryData<ShrunkArrayComplexity> Complexity =>
    [
        ShrunkArrayComplexity.ZerosMsb, ShrunkArrayComplexity.ZeroSkewedWithRepeats,
        ShrunkArrayComplexity.RepeatsFrequency, ShrunkArrayComplexity.TryAll,
    ];

    [Theory]
    [MemberData(nameof(Complexity))]
    public void Basic(ShrunkArrayComplexity complexity)
    {
        var builder = new ShrunkArrayBuilder();
        builder.Add(10);
        builder.Add(20);
        builder.Add(30);
        ShrunkArrayBuilderResult result = builder.Build();

        var fbb = new FlatBufferBuilder(16);
        ShrunkArrayFb fb = GetTemporaryPointer(fbb, result.ToFlatBuffer(fbb, complexity));

        var decoder = new ShrunkArrayElementDecoder(fb);
        Assert.Equal(10ul, decoder[0]);
        Assert.Equal(20ul, decoder[1]);
        Assert.Equal(30ul, decoder[2]);

        var encodedStr = new List<byte>();
        new Varint32Encoder().Encode(1, encodedStr);

        ReadOnlyMemory<byte> encoded = encodedStr.ToArray();
        Assert.Equal(20ul, decoder.Decode(ref encoded));
        Assert.True(encoded.IsEmpty);
    }

    [Theory]
    [MemberData(nameof(Complexity))]
    public void SingleZero(ShrunkArrayComplexity complexity)
    {
        // The single 0 case is special because it is encoded such a way that the
        // data array is empty.
        var fbb = new FlatBufferBuilder(16);
        ShrunkArrayFb fb = GetTemporaryPointer(fbb, ShrunkArrayBuilder.BuildShrunkArrayFlatBuffer(fbb, [0], complexity));

        var decoder = new ShrunkArrayElementDecoder(fb);
        Assert.Equal(0ul, decoder[0]);
    }
}

public class SmallStringVectorBuilderTest
{
    [Fact]
    public void Basic()
    {
        var builder = new SmallStringVectorBuilder(new[] { "hello" });
        builder.Add(U8("world"));
        builder.Add("!");
        SmallStringVectorData data = builder.Build();

        Assert.Equal(3, data.Size);

        var fbb = new FlatBufferBuilder(16);
        Offset<SmallStringVectorFb> dataFbOffset = data.ToFlatBuffer(fbb);

        var decoder = new SmallStringVectorUint8ElementDecoder(GetTemporaryPointer(fbb, dataFbOffset));

        ReadOnlyMemory<byte> encoded = new byte[] { 0, 1, 2 };
        Assert.Equal("hello", Str(decoder.Decode(ref encoded)));
        Assert.Equal("world", Str(decoder.Decode(ref encoded)));
        Assert.Equal("!", Str(decoder.Decode(ref encoded)));
    }

    [Fact]
    public void MaximumSize()
    {
        var builder = new SmallStringVectorBuilder();
        string str = new('x', 100);
        for (int i = 0; i < 1000; ++i) builder.Add(str);
        Assert.Throws<StatusException>(() => builder.Build());
    }
}

public class SmallStringSetBuilderTest
{
    [Fact]
    public void Basic()
    {
        var builder = new SmallStringSetBuilder();
        builder.Add(U8("hello"));
        builder.Add(U8("hello"));
        builder.Add(U8("world"));
        builder.Add("!");
        SmallStringSetData data = builder.Build();

        Assert.Equal(3, data.Size);
        Assert.Throws<StatusException>(() => data.Get("unknown"));

        var fbb = new FlatBufferBuilder(16);
        Offset<SmallStringVectorFb> dataFbOffset = data.ToFlatBuffer(fbb);

        var decoder = new SmallStringVectorUint8ElementDecoder(GetTemporaryPointer(fbb, dataFbOffset));

        ReadOnlyMemory<byte> encoded = new[] { (byte)data.Get("hello"), (byte)data.Get("world"), (byte)data.Get("!") };
        Assert.Equal("hello", Str(decoder.Decode(ref encoded)));
        Assert.Equal("world", Str(decoder.Decode(ref encoded)));
        Assert.Equal("!", Str(decoder.Decode(ref encoded)));
    }
}

public class SparseIntToIntMapTest
{
    [Fact]
    public void Basic()
    {
        SparseIntToIntMapBuilderResult result =
            SparseIntToIntMapBuilder.BuildSparseIntToIntMap([(3ul, 30ul), (5ul, 50ul), (1ul, 10ul)]);

        var fbb = new FlatBufferBuilder(16);
        var map = SparseIntToIntMap.From(GetTemporaryPointer(fbb, result.ToFlatBuffer(fbb)));
        Assert.Null(map[0]);
        Assert.Equal(10ul, map[1]);
        Assert.Null(map[2]);
        Assert.Equal(30ul, map[3]);
        Assert.Null(map[4]);
        Assert.Equal(50ul, map[5]);
        Assert.Null(map[6]);
        Assert.Equal(3, map.Size);
    }

    [Fact]
    public void Empty()
    {
        SparseIntToIntMapBuilderResult result = SparseIntToIntMapBuilder.BuildSparseIntToIntMapFromSorted([]);

        var fbb = new FlatBufferBuilder(16);
        var map = SparseIntToIntMap.From(GetTemporaryPointer(fbb, result.ToFlatBuffer(fbb)));
        Assert.Null(map[0]);
        Assert.Null(map[1]);
        Assert.Equal(0, map.Size);
    }
}

public class TrieBuilderTest
{
    [Fact]
    public void Basic()
    {
        var builder = new TrieBuilder();
        builder.Add("a");
        builder.Add("ab");
        builder.Add("c");
        builder.Add("c");
        TrieBuilderResult result = builder.Build();

        Assert.Equal("a", Str(result.Key(0)));
        Assert.Equal("ab", Str(result.Key(1)));
        Assert.Equal("c", Str(result.Key(2)));

        Assert.Equal(4, result.Size);
        Assert.Equal(3, result.UniqueSize());

        var trie = new Trie(result.Data);
        Assert.True(trie.Contains("a"));
        Assert.True(trie.Contains("ab"));
        Assert.True(trie.Contains("c"));
        Assert.False(trie.Contains("b"));
    }
}
