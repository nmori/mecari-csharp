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

// C# port of mecari/japanese_lattice_populator_resources_loader.h/.cc.
//
// C++ `absl::Span<const uint8_t>` (unowned) is an `ArraySegment<byte>` that
// must stay alive; C++ `std::unique_ptr<std::string>` (owned) is the `byte[]`
// overload, which keeps the buffer in the result.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Internal;
using Fbs = global::mecari;

namespace Mecari;

public static class JapaneseLatticePopulatorResourcesLoader
{
    private static Fbs.JapaneseLatticePopulatorData LoadJapaneseLatticePopulatorDataFromModelData(
        ArraySegment<byte> data)
    {
        if (data.Count < 4) throw Status.InvalidArgument("Data buffer too small");
        const int kFileIdentifierLength = 4;
        ReadOnlySpan<byte> id = data.AsSpan(4, Math.Min(kFileIdentifierLength, data.Count - 4));
        var bb = new ByteBuffer(data.Array!, data.Offset);
        ArraySegment<byte>? populator;
        if (id.SequenceEqual("MJC0"u8))
        {
            populator = Fbs.JapaneseAnalyzerMecabData.GetRootAsJapaneseAnalyzerMecabData(bb).GetLatticePopulatorBytes();
        }
        else if (id.SequenceEqual("MJLL"u8))
        {
            populator = Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(bb).GetLatticePopulatorBytes();
        }
        else if (id.SequenceEqual("MJL0"u8))
        {
            populator = Fbs.JapaneseAnalyzerWithLinearNodeScorerData
                .GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(bb).GetLatticePopulatorBytes();
        }
        else if (id.SequenceEqual("MJ00"u8))
        {
            populator = Fbs.JapaneseAnalyzerBaseData.GetRootAsJapaneseAnalyzerBaseData(bb).GetLatticePopulatorBytes();
        }
        else
        {
            throw Status.InvalidArgument("Unknown model identifier: " + AbslStrings.CHexEscape(id));
        }
        if (populator is not { Count: > 0 } bytes)
        {
            throw Status.InvalidArgument("Missing lattice_populator");
        }
        return Fbs.JapaneseLatticePopulatorData.GetRootAsJapaneseLatticePopulatorData(
            new ByteBuffer(bytes.Array!, bytes.Offset));
    }

    // `data` must outlive the result.
    public static OwnedJapaneseLatticePopulatorResources LoadJapaneseLatticePopulatorResourcesFromModelData(
        ArraySegment<byte> data) =>
        OwnedJapaneseLatticePopulatorResources.Build(LoadJapaneseLatticePopulatorDataFromModelData(data));

    // The result keeps `data` alive.
    public static OwnedJapaneseLatticePopulatorResources LoadJapaneseLatticePopulatorResourcesFromModelData(
        byte[] data) =>
        OwnedJapaneseLatticePopulatorResources.Build(
            LoadJapaneseLatticePopulatorDataFromModelData(new ArraySegment<byte>(data)), data);
}
