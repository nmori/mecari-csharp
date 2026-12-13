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


// C# port of mecari/lexicon/builder/field_encoders/japanese_mecab_context_info_encoder.h.

using Mecari.MecabMozc;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Hamlex.Builder.Encoders;

namespace Mecari.Lexicon.Builder.FieldEncoders;

public readonly struct JapaneseMecabContextInfoEncoder : IValueEncoder<DictionaryMecabContextInfo>
{
    public void Encode(DictionaryMecabContextInfo value, List<byte> output)
    {
        var encoder = new Varint32Encoder();
        // C++ converts the int16_t cost to uint32_t (sign extension).
        encoder.Encode(unchecked((uint)(int)value.Cost), output);
        encoder.Encode(value.Lid, output);
        encoder.Encode(value.Rid, output);
    }
}
