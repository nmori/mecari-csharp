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

// C# port of subako_nlp/hamlex/decoders/varint32_with_flags_decoder.h.
//
// The number of flags N is a template parameter in C++ and a constructor
// argument here.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Hamlex.Decoders;

// Decodes a varint32 shifted by N bits as well as the N LSB bits as booleans.
public readonly struct Varint32WithFlagsDecoder : IValueDecoder<UInt32WithFlags>
{
    private readonly int _n;

    public Varint32WithFlagsDecoder(int n)
    {
        Status.Check(n >= 0 && n <= 31, "No more than 31 flags allowed.");
        _n = n;
    }

    public int NumFlags => _n;

    public UInt32WithFlags Decode(ref ReadOnlyMemory<byte> data)
    {
        var value = new UInt32WithFlags(new Varint32Decoder().Decode(ref data), 0);
        for (int i = 0; i < _n; ++i)
        {
            value.SetFlag(i, (value.Value & 1) == 1);
            value.Value >>= 1;
        }
        return value;
    }
}
