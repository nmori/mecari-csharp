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


// C# port of mecari/japanese_analyzer_linear_pron_only.h.
//
// C++ `JapaneseAnalyzerLinearPronOnly<LatticeT>` is only instantiated with
// `JapaneseLatticeMecariPronOnly`; the C# class fixes that lattice type.

namespace Mecari;

public class JapaneseAnalyzerLinearPronOnly
    : JapaneseAnalyzerWithLinearNodeScorer<JapaneseLatticeMecariPronOnly, JapaneseNodeMecariPronOnly,
                                           JapaneseSubNodeMecariPronOnly>
{
    private readonly OwnedJapaneseAnalyzerLinearPronOnlyResources _ownedResources;

    public JapaneseAnalyzerLinearPronOnly(OwnedJapaneseAnalyzerLinearPronOnlyResources ownedResources)
        : base(ownedResources.LatticePopulatorResources, ownedResources.FeatureExtractor)
    {
        _ownedResources = ownedResources;
    }

    /// <summary>Optional backing buffer (public to simplify demo code).</summary>
    public byte[]? OwnedBuffer => _ownedResources.DataBuf;
}
