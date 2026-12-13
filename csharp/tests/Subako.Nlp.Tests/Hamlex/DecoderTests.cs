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

// C# port of subako_nlp/hamlex/fields_mask_test.cc,
// subako_nlp/hamlex/field_decoder_test.cc,
// subako_nlp/hamlex/entry_decoder_test.cc and
// subako_nlp/hamlex/entry_list_decoder_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Decoders;
using Subako.Nlp.IntEncoding;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;
using OtherStringDecoder = Subako.Nlp.Hamlex.DecoderTypeAlias<
    Subako.Nlp.Hamlex.Decoders.FixedSizeInlineStringDecoder, System.ReadOnlyMemory<byte>,
    Subako.Nlp.Tests.Hamlex.OtherString>;
using TestEntryDecoder = Subako.Nlp.Hamlex.EntryDecoder<
    Subako.Nlp.Hamlex.FieldsDecoder<
        Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte,
        Subako.Nlp.Hamlex.Decoders.FixedSizeInlineStringDecoder, System.ReadOnlyMemory<byte>>,
    Subako.Nlp.Hamlex.FieldValue<byte, System.ReadOnlyMemory<byte>>>;
using TestFieldsDecoder = Subako.Nlp.Hamlex.FieldsDecoder<
    Subako.Nlp.Hamlex.Decoders.SingleByteDecoder<byte>, byte,
    Subako.Nlp.Hamlex.Decoders.FixedSizeInlineStringDecoder, System.ReadOnlyMemory<byte>>;

namespace Subako.Nlp.Tests.Hamlex;

public class FieldsMaskTest
{
    [Fact]
    public void BasicTest()
    {
        var mask = new FieldsMask(0b1100101);
        Assert.True(mask.HasId(0));
        Assert.False(mask.HasId(1));
        Assert.True(mask.HasId(2));
        Assert.False(mask.HasId(3));
        Assert.False(mask.HasId(4));
        Assert.True(mask.HasId(5));
        Assert.True(mask.HasId(6));
        Assert.False(mask.HasId(7));

        Assert.Equal(0, mask.CurrentId);
        Assert.Equal(2, mask.NextId());
        Assert.Equal(5, mask.NextId());
        Assert.Equal(6, mask.NextId());
        Assert.Equal(FieldId.Invalid, mask.NextId());
    }

    [Fact]
    public void EmptyTrueTest()
    {
        Assert.True(FieldsMask.Empty().IsEmpty);
    }

    [Fact]
    public void EmptyFalseTest()
    {
        Assert.False(new FieldsMask(1).IsEmpty);
    }
}

public class FieldsDecoderTest
{
    [Fact]
    public void BasicTest()
    {
        var decoder = new FieldsDecoder<SingleByteDecoder<byte>, byte, FixedSizeInlineStringDecoder,
            ReadOnlyMemory<byte>, OtherStringDecoder, OtherString>(
            1, new SingleByteDecoder<byte>(),
            3, new FixedSizeInlineStringDecoder(len: 2),
            5, new OtherStringDecoder(new FixedSizeInlineStringDecoder(len: 1)));
        ReadOnlyMemory<byte> data = U8("abcd");

        var v1 = decoder.Decode(1, ref data);
        Assert.Equal((byte)'a', v1.Get0());
        var v3 = decoder.Decode(3, ref data);
        Assert.Equal("bc", Str(v3.Get1()));
        var v5 = decoder.Decode(5, ref data);
        Assert.Equal(FieldValue<byte, ReadOnlyMemory<byte>, OtherString>.From2(new OtherString("d")), v5);
        Assert.Throws<StatusException>(() =>
        {
            ReadOnlyMemory<byte> d = data;
            decoder.Decode(7, ref d);
        });
        Assert.False(decoder.TryDecode(7, ref data, out _));
    }
}

public class EntryDecoderTest
{
    private static TestFieldsDecoder MakeFieldsDecoder() =>
        new(0, new SingleByteDecoder<byte>(), 2, new FixedSizeInlineStringDecoder(2));

    [Fact]
    public void BasicTest()
    {
        var data = new List<byte>();
        IntEncode.EncodeVarint32(data, 0b101);
        data.Add((byte)'x');
        data.AddRange(U8("ab"));

        var entryDecoder = new TestEntryDecoder(MakeFieldsDecoder(), data.ToArray());

        Assert.True(entryDecoder.HasField(0));
        Assert.False(entryDecoder.HasField(1));
        Assert.True(entryDecoder.HasField(2));

        var fields = Fields(entryDecoder);
        Assert.Equal(2, fields.Count);
        Assert.Equal((byte)'x', fields[0].Get0());
        Assert.Equal("ab", Str(fields[1].Get1()));
    }

    [Fact]
    public void PostfixIncrementTest()
    {
        var data = new List<byte>();
        IntEncode.EncodeVarint32(data, 0b101);
        data.Add((byte)'x');
        data.AddRange(U8("ab"));

        var entryDecoder = new TestEntryDecoder(MakeFieldsDecoder(), data.ToArray());

        var it = entryDecoder.GetEnumerator();
        Assert.True(it.MoveNext());
        var itCopy = it;  // it_copy = it++
        Assert.True(it.MoveNext());
        Assert.True(itCopy.Current.Is0);
        Assert.Equal((byte)'x', itCopy.Current.Get0());
        Assert.True(itCopy.CurrentOk);
        Assert.True(it.Current.Is1);
        Assert.Equal("ab", Str(it.Current.Get1()));
    }

    [Fact]
    public void EmptyTest()
    {
        var data = new List<byte>();
        IntEncode.EncodeVarint32(data, 0);

        var entryDecoder = new TestEntryDecoder(MakeFieldsDecoder(), data.ToArray());

        Assert.Empty(Fields(entryDecoder));
    }
}

public class EntryListDecoderTest
{
    private static TestFieldsDecoder MakeFieldsDecoder() =>
        new(0, new SingleByteDecoder<byte>(), 2, new FixedSizeInlineStringDecoder(2));

    private static byte[] MakeData()
    {
        var data = new List<byte>();
        IntEncode.EncodeVarint32(data, 0b101);
        data.Add((byte)'x');
        data.AddRange(U8("ab"));
        IntEncode.EncodeVarint32(data, 0b100);
        data.AddRange(U8("cd"));
        return data.ToArray();
    }

    [Fact]
    public void BasicTest()
    {
        var entryListDecoder = new EntryListDecoder<TestFieldsDecoder, FieldValue<byte, ReadOnlyMemory<byte>>>(
            id: 10, MakeFieldsDecoder(), MakeData());

        Assert.Equal(10u, entryListDecoder.Id);

        var entries = Entries(entryListDecoder);
        Assert.Equal(2, entries.Count);
        var entry0 = Fields(entries[0]);
        Assert.Equal(2, entry0.Count);
        Assert.Equal((byte)'x', entry0[0].Get0());
        Assert.Equal("ab", Str(entry0[1].Get1()));
        var entry1 = Fields(entries[1]);
        Assert.Single(entry1);
        Assert.Equal("cd", Str(entry1[0].Get1()));
    }

    [Fact]
    public void PostfixIncrementTest()
    {
        var entryListDecoder = new EntryListDecoder<TestFieldsDecoder, FieldValue<byte, ReadOnlyMemory<byte>>>(
            id: 0, MakeFieldsDecoder(), MakeData());

        var it = entryListDecoder.GetEnumerator();
        Assert.True(it.MoveNext());
        var itCopy = it;  // it_copy = it++
        Assert.True(it.MoveNext());
        var copyFields = itCopy.Current.GetEnumerator();
        Assert.True(copyFields.MoveNext());
        Assert.True(copyFields.CurrentOk);
        Assert.Equal((byte)'x', copyFields.Current.Get0());
        var fields = it.Current.GetEnumerator();
        Assert.True(fields.MoveNext());
        Assert.Equal("cd", Str(fields.Current.Get1()));
    }
}
