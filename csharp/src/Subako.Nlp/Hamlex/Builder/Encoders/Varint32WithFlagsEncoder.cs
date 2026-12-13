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

// C# port of subako_nlp/hamlex/builder/encoders/varint32_with_flags_encoder.h.
//
// The number of flags N is a template parameter in C++ and a constructor
// argument here.

using Mecari.Deps.Abseil;
using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Hamlex.Builder.Encoders;

// Encodes a single `uint` as a varint32 shifted by n-bits and a number of n
// following booleans as the n LSB in the varint. i-th boolean is encoded on
// the i-th bit.
public readonly struct Varint32WithFlagsEncoder : IValueEncoder<UInt32WithFlags>
{
    private readonly int _n;

    public Varint32WithFlagsEncoder(int n)
    {
        Status.Check(n >= 0 && n <= 31, "No more than 31 flags allowed.");
        _n = n;
    }

    public int NumFlags => _n;

    public void Encode(UInt32WithFlags value, List<byte> output)
    {
        uint shiftedValue = value.Value;
        for (int i = _n; i-- > 0;)
        {
            shiftedValue <<= 1;
            shiftedValue |= value.Flag(i) ? 1u : 0u;
        }
        IntEncode.EncodeVarint32(output, shiftedValue);
    }
}
