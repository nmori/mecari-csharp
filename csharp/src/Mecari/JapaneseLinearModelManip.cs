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

// C# port of mecari/japanese_linear_model_manip.h/.cc.
//
// A uniform interface for loading and storing
// JapaneseAnalyzerWithLinearNode(AndAccent)ScorerData.
//
// C++ `const flatbuffers::Vector<uint8_t>*` fields are `ArraySegment<byte>?`
// views into the loaded buffer (null = absent); the nested roots are the
// generated nullable table structs.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Fbs = global::mecari;

namespace Mecari;

public sealed class MecariModelData
{
    public ArraySegment<byte>? LatticePopulator { get; init; }

    public ArraySegment<byte>? NodeScorer { get; init; }

    public Fbs.JapaneseFeatureExtractorData? NodeScorerRoot { get; init; }

    public ArraySegment<byte>? AccentScorer { get; init; }

    public Fbs.JapaneseAccentFeatureExtractorData? AccentScorerRoot { get; init; }
}

public struct MecariModelOffsets
{
    public VectorOffset LatticePopulator;
    public VectorOffset NodeScorer;

    // `default` (C++ `IsNull()`) for a pron-only model.
    public VectorOffset AccentScorer;
}

public static class JapaneseLinearModelManip
{
    // `buffer` must outlive the result.
    public static MecariModelData LoadMecariModelData(byte[] buffer)
    {
        if (buffer.Length < 4) throw Status.InvalidArgument("Data buffer too small");
        var bb = new ByteBuffer(buffer);
        if (Fbs.JapaneseAnalyzerWithLinearNodeScorerData.JapaneseAnalyzerWithLinearNodeScorerDataBufferHasIdentifier(bb))
        {
            var fb = Fbs.JapaneseAnalyzerWithLinearNodeScorerData.GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(bb);
            return new MecariModelData
            {
                LatticePopulator = fb.GetLatticePopulatorBytes(),
                NodeScorer = fb.GetNodeScorerBytes(),
                NodeScorerRoot = fb.GetNodeScorerAsJapaneseFeatureExtractorData(),
            };
        }
        else if (Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                     .JapaneseAnalyzerWithLinearNodeAndAccentScorerDataBufferHasIdentifier(bb))
        {
            var fb = Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(bb);
            return new MecariModelData
            {
                LatticePopulator = fb.GetLatticePopulatorBytes(),
                NodeScorer = fb.GetNodeScorerBytes(),
                NodeScorerRoot = fb.GetNodeScorerAsJapaneseFeatureExtractorData(),
                AccentScorer = fb.GetAccentScorerBytes(),
                AccentScorerRoot = fb.GetAccentScorerAsJapaneseAccentFeatureExtractorData(),
            };
        }
        else
        {
            // C++ streams the raw 4-byte identifier.
            throw Status.InvalidArgument("Not a linear model identifier: " +
                                         Encoding.Latin1.GetString(buffer, 4, 4));
        }
    }

    public static void CreateAndFinishMecariModelData(FlatBufferBuilder fbb, MecariModelOffsets offsets)
    {
        if (offsets.AccentScorer.Value == 0)
        {
            Fbs.JapaneseAnalyzerWithLinearNodeScorerData.FinishJapaneseAnalyzerWithLinearNodeScorerDataBuffer(
                fbb, Fbs.JapaneseAnalyzerWithLinearNodeScorerData.CreateJapaneseAnalyzerWithLinearNodeScorerData(
                         fbb, offsets.LatticePopulator, offsets.NodeScorer));
        }
        else
        {
            Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .FinishJapaneseAnalyzerWithLinearNodeAndAccentScorerDataBuffer(
                    fbb, Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                             .CreateJapaneseAnalyzerWithLinearNodeAndAccentScorerData(
                                 fbb, offsets.LatticePopulator, offsets.NodeScorer, offsets.AccentScorer));
        }
    }
}
