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

// C# port of mecari/japanese_lattice_populator_only.h.

using Subako.Nlp.Mallocator;

namespace Mecari;

public sealed class JapaneseLatticePopulatorOnly
    : BaseJapaneseLattice<JapaneseNodePopulatorOnly, JapaneseSubNodePopulatorOnly>
{
    // Parameterless constructor (C++ default construction; enables `new()` constraints).
    public JapaneseLatticePopulatorOnly()
        : base(false)
    {
    }

    public JapaneseLatticePopulatorOnly(bool debug)
        : base(debug)
    {
    }

    // C++ `JapaneseLatticePopulatorOnlyAllocator`.
    public static MAllocator CreateAllocator(MAllocatorMode mode = MAllocatorMode.Reuse) => BaseJapaneseLatticeAllocator.Create<JapaneseNodePopulatorOnly>(mode);
}
