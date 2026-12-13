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


// C# port of mecari/lexicon/field_decoders/japanese_mecab_context_info_decoder.h.

using Mecari.MecabMozc;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Decoders;

namespace Mecari.Lexicon.FieldDecoders;

// Decodes a MecabContextInfo encoded as 3 varints
public readonly struct JapaneseMecabContextInfoDecoder : IValueDecoder<DictionaryMecabContextInfo>
{
    public DictionaryMecabContextInfo Decode(ref ReadOnlyMemory<byte> data)
    {
        ReadOnlySpan<byte> span = data.Span;
        int length = span.Length;
        DictionaryMecabContextInfo result = Decode(ref span);
        data = data[(length - span.Length)..];
        return result;
    }

    // Span variant of `Decode`.
    public DictionaryMecabContextInfo Decode(ref ReadOnlySpan<byte> data)
    {
        var cost = unchecked((short)new Varint32Decoder().Decode(ref data));
        uint lid = new Varint32Decoder().Decode(ref data);
        uint rid = new Varint32Decoder().Decode(ref data);
        return new DictionaryMecabContextInfo(cost, lid, rid);
    }
}
