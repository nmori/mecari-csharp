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


// C# port of mecari/lexicon/japanese_lexicon_data.h/.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Lexicon.FieldDecoders;
using Mecari.MecabMozc;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Decoders;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;
using LexiconEntryListTrie = Subako.Nlp.Hamlex.EntryListTrie<
    Subako.Nlp.Hamlex.FieldsDecoder<
        Subako.Nlp.Hamlex.DecoderTypeAlias<Subako.Nlp.Hamlex.Decoders.Varint32Decoder, uint,
                                           Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask>,
        Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask,
        Mecari.Lexicon.FieldDecoders.JapaneseMecabContextInfoDecoder,
        Mecari.MecabMozc.DictionaryMecabContextInfo>,
    Subako.Nlp.Hamlex.FieldValue<Mecari.Lexicon.HamlexJapaneseLexiconData.TagsMask,
                                 Mecari.MecabMozc.DictionaryMecabContextInfo>>;

namespace Mecari.Lexicon;

// Hamlex-backed Japanese lexicon data.
public sealed class HamlexJapaneseLexiconData
{
    // FieldId 0 and 1 are reserved for future use.
    public const byte TagMaskId = 2;
    public const byte MecabContextInfoId = 3;

    public readonly record struct TagsMask(uint Value) : IValueWrapper<TagsMask, uint>
    {
        public static TagsMask Wrap(uint value) => new(value);
    }

    // C++ `FieldsDecoder`.
    public static FieldsDecoder<DecoderTypeAlias<Varint32Decoder, uint, TagsMask>, TagsMask,
                                JapaneseMecabContextInfoDecoder, DictionaryMecabContextInfo>
        NewFieldsDecoder() =>
        new(TagMaskId, new DecoderTypeAlias<Varint32Decoder, uint, TagsMask>(new Varint32Decoder()),
            MecabContextInfoId, new JapaneseMecabContextInfoDecoder());

    private readonly LexiconEntryListTrie _entryListTrie;
    private readonly JapanesePronunciationListData? _pronunciations;

    private HamlexJapaneseLexiconData(HamlexJapaneseLexiconDataFb fb, LexiconEntryListTrie entryListTrie,
                                      JapanesePronunciationListData? pronunciations)
    {
        Fb = fb;
        _entryListTrie = entryListTrie;
        _pronunciations = pronunciations;
    }

    // The buffer of `data` must outlive this `HamlexJapaneseLexiconData`.
    public static HamlexJapaneseLexiconData From(HamlexJapaneseLexiconDataFb data)
    {
        JapanesePronunciationListData? pronunciations = null;
        if (data.PronunciationData is { } pronunciationData)
        {
            pronunciations = JapanesePronunciationListData.From(pronunciationData);
        }
        LexiconEntryListTrie entryListTrie = LexiconEntryListTrie.From(data.EntryListTrie!.Value, NewFieldsDecoder());
        return new HamlexJapaneseLexiconData(data, entryListTrie, pronunciations);
    }

    // `data` must contain a `HamlexJapaneseLexiconDataFb` flatbuffer with the
    // correct identifier.
    //
    // `data` must outlive this `HamlexJapaneseLexiconData` (it is not
    // copied).
    public static HamlexJapaneseLexiconData From(ArraySegment<byte> data)
    {
        if (data.Count == 0) throw Status.InvalidArgument("buffer is empty");
        var bb = new ByteBuffer(data.Array!, data.Offset);
        return From(HamlexJapaneseLexiconDataFb.GetRootAsHamlexJapaneseLexiconDataFb(bb));
    }

    // The underlying flatbuffer.
    public HamlexJapaneseLexiconDataFb Fb { get; }

    public LexiconEntryListTrie Entries => _entryListTrie;

    // Requires the lexicon to contain at least one entry.
    public JapanesePronunciationListData Pronunciations =>
        _pronunciations ?? throw new InvalidOperationException("The lexicon has no pronunciation data");

    // Whether the lexicon has pronunciation data (C++ `pronunciations_.has_value()`).
    public bool HasPronunciations => _pronunciations is not null;
}
