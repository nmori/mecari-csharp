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

// C# port of mecari/japanese_lattice_mecari_pron_only.h.

using Subako.Nlp.Mallocator;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari;

// A lattice for a linear Mecari path prediction model without a pitch accent
// prediction model.
public sealed class JapaneseLatticeMecariPronOnly
    : BaseJapaneseLatticeMecari<JapaneseNodeMecariPronOnly, JapaneseSubNodeMecariPronOnly>
{
    // Parameterless constructor (C++ default construction; enables `new()` constraints).
    public JapaneseLatticeMecariPronOnly()
        : base(false)
    {
    }

    public JapaneseLatticeMecariPronOnly(bool debug)
        : base(debug)
    {
    }

    // C++ `JapaneseLatticeMecariPronOnlyAllocator`.
    public static MAllocator CreateAllocator(MAllocatorMode mode = MAllocatorMode.Reuse) =>
        BaseJapaneseLatticeAllocator.Create<JapaneseNodeMecariPronOnly>(mode, 
            MAllocator.AllocT<IndexedFloatFeature>(8192));

    protected override MAllocator CreateDefaultAllocator() => CreateAllocator();
}
