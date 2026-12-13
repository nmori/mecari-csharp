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

// Not in C++: binary compatibility with the hamlex data written by the C++
// builders in the released Mecari models.
//
// The Mecari lexicon (mecari/lexicon/japanese_lexicon_data.fbs) is located by
// reading the flatbuffer tables by hand (this test project cannot reference
// the Mecari project):
//
//   JapaneseAnalyzer*Data.lattice_populator (field 0, nested flatbuffer)
//   -> JapaneseLatticePopulatorData.dictionary (field 5, nested flatbuffer)
//   -> HamlexJapaneseLexiconDataFb
//        .entry_list_trie (field 0): subako_nlp.hamlex.EntryListTrieFb
//        .pronunciation_data (field 1): JapanesePronunciationListDataFb
//             .trie (field 0): [ubyte] marisa trie
//             .spelling_to_trie_index (field 1): ShrunkArrayFb
//
// All entries are decoded with their raw fields (ID 2: tags mask varint32,
// ID 3: MeCab context as 3 varint32s) and everything is rebuilt the way
// mecari/lexicon/builder/japanese_lexicon_builder.cc and
// japanese_pronunciation_list_data_builder.cc do; the rebuilt data must be
// byte-identical to the model data.

using Google.FlatBuffers;
using Agent = Mecari.Deps.Marisa.Agent;
using CacheLevel = Mecari.Deps.Marisa.CacheLevel;
using NodeOrder = Mecari.Deps.Marisa.NodeOrder;
using TailMode = Mecari.Deps.Marisa.TailMode;
using Mecari.Deps.Testing;
using SharpCompress.Compressors.Xz;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Builder.Encoders;
using Subako.Nlp.Hamlex.Decoders;
using subako_nlp.hamlex;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;
using LexiconFieldsDecoder = Subako.Nlp.Hamlex.FieldsDecoder<
    Subako.Nlp.Hamlex.Decoders.Varint32Decoder, uint,
    Subako.Nlp.Tests.Hamlex.RawMecabContextDecoder, Subako.Nlp.Tests.Hamlex.RawMecabContext>;
using LexiconFieldsEncoder = Subako.Nlp.Hamlex.Builder.FieldsEncoder<
    Subako.Nlp.Hamlex.Builder.Encoders.Varint32Encoder, uint,
    Subako.Nlp.Tests.Hamlex.RawMecabContextEncoder, Subako.Nlp.Tests.Hamlex.RawMecabContext>;
using LexiconValue = Subako.Nlp.Hamlex.FieldValue<uint, Subako.Nlp.Tests.Hamlex.RawMecabContext>;

namespace Subako.Nlp.Tests.Hamlex;

// The undecoded MeCab context info field (cost is an int16 stored as uint32).
public readonly record struct RawMecabContext(uint Cost, uint Lid, uint Rid);

public readonly struct RawMecabContextDecoder : IValueDecoder<RawMecabContext>
{
    public RawMecabContext Decode(ref ReadOnlyMemory<byte> data)
    {
        var decoder = new Varint32Decoder();
        uint cost = decoder.Decode(ref data);
        uint lid = decoder.Decode(ref data);
        uint rid = decoder.Decode(ref data);
        return new RawMecabContext(cost, lid, rid);
    }
}

public readonly struct RawMecabContextEncoder : IValueEncoder<RawMecabContext>
{
    public void Encode(RawMecabContext value, List<byte> output)
    {
        var encoder = new Varint32Encoder();
        encoder.Encode(value.Cost, output);
        encoder.Encode(value.Lid, output);
        encoder.Encode(value.Rid, output);
    }
}

public class ModelCompatibilityTest
{
    private const int LabelTiny = (int)NodeOrder.Label | (int)CacheLevel.Tiny;

    private static byte[] ReadModel(string path)
    {
        using var file = File.OpenRead(path);
        using var xz = new XZStream(file);
        using var buffer = new MemoryStream();
        xz.CopyTo(buffer);
        return buffer.ToArray();
    }

    // Returns the root table of the nested flatbuffer in the [ubyte] field
    // `fieldId` of `table`.
    private static Table NestedRoot(Table table, int fieldId)
    {
        int o = table.__offset(4 + 2 * fieldId);
        Assert.NotEqual(0, o);
        int vector = table.__vector(o);
        Assert.True(table.__vector_len(o) > 0);
        return new Table(table.bb.GetInt(vector) + vector, table.bb);
    }

    // Returns the position of the sub-table in field `fieldId` of `table`.
    private static int SubTable(Table table, int fieldId)
    {
        int o = table.__offset(4 + 2 * fieldId);
        Assert.NotEqual(0, o);
        return table.__indirect(table.bb_pos + o);
    }

    private static ReadOnlyMemory<byte> ByteVector(Table table, int fieldId)
    {
        int o = table.__offset(4 + 2 * fieldId);
        Assert.NotEqual(0, o);
        return table.bb.ToArraySegment(table.__vector(o), table.__vector_len(o));
    }

    private static byte[] KeyBytes(ShrunkArrayFb fb)
    {
        ShrunkArrayFbKey key = fb.Key!.Value;
        var result = new byte[16];
        for (int i = 0; i < 16; i++) result[i] = key.Data(i);
        return result;
    }

    [Theory]
    [InlineData("mecari_readings.bin.xz")]
    [InlineData("mecari_prons_pitch.bin.xz")]
    public void LexiconIsRebuiltIdentically(string modelName)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] model = ReadModel(path);
        var bb = new ByteBuffer(model);
        var root = new Table(bb.GetInt(0), bb);
        Table latticePopulator = NestedRoot(root, 0);
        Table lexicon = NestedRoot(latticePopulator, 5);

        var entryListTrieFb = new EntryListTrieFb().__assign(SubTable(lexicon, 0), bb);
        var pronData = new Table(SubTable(lexicon, 1), bb);
        ReadOnlyMemory<byte> pronTrieData = ByteVector(pronData, 0);
        var spellingToTrieIndexFb = new ShrunkArrayFb().__assign(SubTable(pronData, 1), bb);

        // Decode all entry lists with their raw fields.
        var fieldsDecoder = new LexiconFieldsDecoder(2, new Varint32Decoder(), 3, new RawMecabContextDecoder());
        var lexiconTrie = EntryListTrie<LexiconFieldsDecoder, LexiconValue>.From(entryListTrieFb, fieldsDecoder);
        Trie spellingTrie = lexiconTrie.Keys;
        int numSpellings = spellingTrie.Size;
        Assert.True(numSpellings > 100_000, $"{numSpellings} spellings");

        var spellings = new List<byte[]>(numSpellings);
        var entryLists = new Dictionary<uint, List<List<LexiconValue>>>(numSpellings);
        int numEntries = 0;
        int numTagged = 0;
        int numWithContext = 0;
        var agent = new Agent();
        foreach (var element in lexiconTrie)
        {
            byte[] spelling = element.Key.ToArray();
            spellings.Add(spelling);
            uint id = spellingTrie.Lookup(spelling, agent);
            Assert.Equal(element.MappedValue.Id, id);
            var entries = new List<List<LexiconValue>>();
            foreach (ref var entry in element.MappedValue)
            {
                var fields = new List<LexiconValue>();
                while (entry.MoveNext())
                {
                    Assert.True(entry.CurrentOk);
                    fields.Add(entry.Current);
                    if (entry.Current.Is0) numTagged++;
                    else numWithContext++;
                }
                entries.Add(fields);
            }
            Assert.NotEmpty(entries);
            numEntries += entries.Count;
            entryLists.Add(id, entries);
        }
        Assert.Equal(numSpellings, spellings.Count);
        Assert.True(numEntries >= numSpellings);
        Assert.True(numTagged + numWithContext > 0);

        // The spellings trie: sorted unique spellings.
        spellings.Sort(ByteArrayComparerOrdinal);
        TrieBuilderResult spellingsTrie = TrieBuilder.BuildWithSmallestsOptions(
            spellings,
            [LabelTiny | (int)TailMode.Binary | 3, LabelTiny | (int)TailMode.Binary | 4]);
        Assert.True(spellingsTrie.Data.Span.SequenceEqual(FbBytes(entryListTrieFb.GetTrieDataBytes())),
                    "spellings trie differs");

        // The entry lists, added in spelling order.
        var builder = EntryListTrieBuilder.Create(
            spellingsTrie, new LexiconFieldsEncoder(2, new Varint32Encoder(), 3, new RawMecabContextEncoder()));
        foreach (byte[] spelling in spellings)
        {
            using var entryListEncoder = builder.Add();
            foreach (List<LexiconValue> fields in entryLists[spellingTrie.Lookup(spelling, agent)])
            {
                using var entryEncoder = entryListEncoder.AddEntry();
                foreach (LexiconValue field in fields)
                {
                    if (field.TryGet0(out uint tags)) entryEncoder.Encode(tags);
                    else entryEncoder.Encode(field.Get1());
                }
            }
        }
        EntryListTrieBuilderResult rebuilt = builder.Build(out int numDuplicates);
        Assert.True(numDuplicates > 0);
        Assert.True(rebuilt.EntryListData.Span.SequenceEqual(FbBytes(entryListTrieFb.GetEntryListDataBytes())),
                    "entry list data differs");
        Assert.True(
            rebuilt.EntryListOffsets.Span.SequenceEqual(FbBytes(entryListTrieFb.GetEntryListOffsetsBytes())),
            "entry list offsets differ");

        // The pronunciation list data: spelling ID -> pronunciation trie ID
        // (or the number of pronunciations if there are none).
        var pronTrie = new Trie(pronTrieData);
        int numProns = pronTrie.Size;
        var spellingToTrieIndex = new ShrunkArrayElementDecoder(spellingToTrieIndexFb);
        var values = new ulong[numSpellings];
        for (int i = 0; i < numSpellings; i++)
        {
            values[i] = spellingToTrieIndex[i];
            Assert.True(values[i] <= (ulong)numProns);
        }

        var fbb = new FlatBufferBuilder(1024);
        ShrunkArrayFb rebuiltIndex = GetTemporaryPointer(fbb, ShrunkArrayBuilder.BuildShrunkArrayFlatBuffer(fbb, values));
        Assert.Equal(KeyBytes(spellingToTrieIndexFb), KeyBytes(rebuiltIndex));
        Assert.True(FbBytes(rebuiltIndex.GetArrayBytes()).SequenceEqual(FbBytes(spellingToTrieIndexFb.GetArrayBytes())),
                    "spelling_to_trie_index differs");

        // The pronunciation trie: one key per spelling (in spelling order)
        // that has pronunciations, with duplicates.
        var pronKeys = new List<byte[]>(numSpellings);
        for (int i = 0; i < numSpellings; i++)
        {
            ulong pronId = values[spellingsTrie.Id(i)];
            if (pronId != (ulong)numProns) pronKeys.Add(pronTrie.Key((uint)pronId, agent));
        }
        TrieBuilderResult rebuiltPronTrie =
            TrieBuilder.BuildWithSmallestsOptions(pronKeys, [LabelTiny | 4, LabelTiny | 5]);
        Assert.True(rebuiltPronTrie.Data.Span.SequenceEqual(pronTrieData.Span), "pronunciation trie differs");
    }

    private static readonly Comparison<byte[]> ByteArrayComparerOrdinal =
        (a, b) => a.AsSpan().SequenceCompareTo(b);

    private static ReadOnlySpan<byte> FbBytes(ArraySegment<byte>? segment) =>
        segment is { } s ? s.AsSpan() : ReadOnlySpan<byte>.Empty;
}
