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

// C# port of mecari/japanese_analyzer_linear_pron_only_resources.h.
// See JapaneseAnalyzerLinearResources.cs for the buffer ownership mapping.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Fbs = global::mecari;

namespace Mecari;

public sealed class OwnedJapaneseAnalyzerLinearPronOnlyResources : IDisposable
{
    public const string Identifier = "MJL0";

    private OwnedJapaneseAnalyzerLinearPronOnlyResources(byte[]? dataBuf,
                                                         OwnedJapaneseLatticePopulatorResources latticePopulatorResources,
                                                         JapaneseFeatureExtractor featureExtractor)
    {
        DataBuf = dataBuf;
        LatticePopulatorResources = latticePopulatorResources;
        FeatureExtractor = featureExtractor;
    }

    public static OwnedJapaneseAnalyzerLinearPronOnlyResources BuildFromRoot(byte[] dataBuf)
    {
        if (dataBuf.Length < 4) throw Status.InvalidArgument("buffer too small");
        CheckIdentifier(dataBuf);
        return Build(Fbs.JapaneseAnalyzerWithLinearNodeScorerData.GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(
                         new ByteBuffer(dataBuf)),
                     dataBuf);
    }

    // `buffer` must outlive the result.
    public static OwnedJapaneseAnalyzerLinearPronOnlyResources BuildFromRoot(ArraySegment<byte> buffer)
    {
        CheckIdentifier(buffer);
        return Build(Fbs.JapaneseAnalyzerWithLinearNodeScorerData.GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(
            new ByteBuffer(buffer.Array!, buffer.Offset)));
    }

    public static OwnedJapaneseAnalyzerLinearPronOnlyResources Build(Fbs.JapaneseAnalyzerWithLinearNodeScorerData data,
                                                                     byte[]? dataBuf = null)
    {
        OwnedJapaneseLatticePopulatorResources latticePopulatorResources = OwnedJapaneseLatticePopulatorResources.Build(
            data.GetLatticePopulatorAsJapaneseLatticePopulatorData() ??
            throw Status.InvalidArgument("Missing lattice_populator"));
        try
        {
            var featureExtractor = new JapaneseFeatureExtractor(
                data.GetNodeScorerAsJapaneseFeatureExtractorData() ??
                throw Status.InvalidArgument("Missing node_scorer"));
            featureExtractor.CheckStatus();
            return new OwnedJapaneseAnalyzerLinearPronOnlyResources(dataBuf, latticePopulatorResources,
                                                                    featureExtractor);
        }
        catch
        {
            latticePopulatorResources.Dispose();
            throw;
        }
    }

    public static void CheckIdentifier(ReadOnlySpan<byte> buffer) =>
        ModelIdentifiers.CheckIdentifier(buffer, Identifier, "JapaneseAnalyzerWithLinearNodeScorerData");

    /// <summary>Optional backing buffer.</summary>
    public byte[]? DataBuf { get; }

    public OwnedJapaneseLatticePopulatorResources LatticePopulatorResources { get; }

    public JapaneseFeatureExtractor FeatureExtractor { get; }

    public void Dispose() => LatticePopulatorResources.Dispose();
}
