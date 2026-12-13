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

// C# port of mecari/japanese_analyzer_linear_resources.h.
//
// C++ `std::unique_ptr<std::string> data_buf` (owned) is the `byte[]`
// overload; C++ `const void* buffer` (unowned) is the `ArraySegment<byte>`
// overload, whose array must outlive the resources. Errors throw
// `StatusException`. Absent nested flatbuffers (a null dereference in C++)
// throw InvalidArgument.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Internal;
using Mecari.PitchAccent;
using Fbs = global::mecari;

namespace Mecari;

public sealed class OwnedJapaneseAnalyzerLinearResources : IDisposable
{
    public const string Identifier = "MJLL";

    private OwnedJapaneseAnalyzerLinearResources(byte[]? dataBuf,
                                                 OwnedJapaneseLatticePopulatorResources latticePopulatorResources,
                                                 JapaneseFeatureExtractor featureExtractor,
                                                 JapaneseAccentFeatureExtractor accentFeatureExtractor)
    {
        DataBuf = dataBuf;
        LatticePopulatorResources = latticePopulatorResources;
        FeatureExtractor = featureExtractor;
        AccentFeatureExtractor = accentFeatureExtractor;
    }

    public static OwnedJapaneseAnalyzerLinearResources BuildFromRoot(byte[] dataBuf)
    {
        if (dataBuf.Length < 4) throw Status.InvalidArgument("buffer too small");
        CheckIdentifier(dataBuf);
        return Build(Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                         .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(new ByteBuffer(dataBuf)),
                     dataBuf);
    }

    // `buffer` must outlive the result.
    public static OwnedJapaneseAnalyzerLinearResources BuildFromRoot(ArraySegment<byte> buffer)
    {
        CheckIdentifier(buffer);
        return Build(Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                         .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(
                             new ByteBuffer(buffer.Array!, buffer.Offset)));
    }

    public static OwnedJapaneseAnalyzerLinearResources Build(Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData data,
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
            var accentFeatureExtractor = new JapaneseAccentFeatureExtractor(
                data.GetAccentScorerAsJapaneseAccentFeatureExtractorData() ??
                throw Status.InvalidArgument("Missing accent_scorer"),
                latticePopulatorResources.AsResources().SuffixWordVerbalizer);
            accentFeatureExtractor.CheckStatus();
            return new OwnedJapaneseAnalyzerLinearResources(dataBuf, latticePopulatorResources, featureExtractor,
                                                            accentFeatureExtractor);
        }
        catch
        {
            latticePopulatorResources.Dispose();
            throw;
        }
    }

    public static void CheckIdentifier(ReadOnlySpan<byte> buffer) =>
        ModelIdentifiers.CheckIdentifier(buffer, Identifier, "JapaneseAnalyzerWithLinearNodeAndAccentScorerData");

    /// <summary>Optional backing buffer.</summary>
    public byte[]? DataBuf { get; }

    public OwnedJapaneseLatticePopulatorResources LatticePopulatorResources { get; }

    public JapaneseFeatureExtractor FeatureExtractor { get; }

    public JapaneseAccentFeatureExtractor AccentFeatureExtractor { get; }

    public void Dispose() => LatticePopulatorResources.Dispose();
}

/// <summary>Flatbuffer file identifier helpers shared by the analyzer resources.</summary>
internal static class ModelIdentifiers
{
    private const int FileIdentifierLength = 4;

    // C++ `absl::string_view(flatbuffers::GetBufferIdentifier(buffer), 4)`
    // (bounded by the buffer size: C++ reads past a short buffer).
    public static ReadOnlySpan<byte> GetBufferIdentifier(ReadOnlySpan<byte> buffer) =>
        buffer.Length <= 4 ? [] : buffer.Slice(4, Math.Min(FileIdentifierLength, buffer.Length - 4));

    public static void CheckIdentifier(ReadOnlySpan<byte> buffer, string expected, string typeName)
    {
        ReadOnlySpan<byte> actual = GetBufferIdentifier(buffer);
        if (!actual.SequenceEqual(System.Text.Encoding.ASCII.GetBytes(expected)))
        {
            throw Status.InvalidArgument("Invalid identifier for " + typeName + ": expected " + expected + ", got " +
                                         AbslStrings.CHexEscape(actual));
        }
    }
}
