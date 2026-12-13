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

// C# port of subako_nlp/hamlex/uint32_with_flags.h.
//
// C++ `UInt32WithFlags<N>` has a compile-time number of flags stored in a
// `std::bitset<N>`; here the flags are a bit set in a `uint` (flag i is bit i)
// and N (<= 31) is a property of the encoder/decoder.

namespace Subako.Nlp.Hamlex;

public record struct UInt32WithFlags(uint Value, uint Flags)
{
    // Returns flag `i` (C++ `flags[i]`).
    public readonly bool Flag(int i) => ((Flags >> i) & 1) != 0;

    // Sets flag `i` (C++ `flags[i] = value`).
    public void SetFlag(int i, bool value)
    {
        if (value)
        {
            Flags |= 1u << i;
        }
        else
        {
            Flags &= ~(1u << i);
        }
    }
}
