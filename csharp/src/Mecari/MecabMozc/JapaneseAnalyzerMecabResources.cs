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


// C# port of mecari/mecab_mozc/japanese_analyzer_mecab_resources.h.
// See ../JapaneseAnalyzerLinearResources.cs for the buffer ownership mapping.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Internal;
using Fbs = global::mecari;

namespace Mecari.MecabMozc;

// Owns the JapaneseAnalyzerMecab resources, and, optionally, the backing
// buffer.
public sealed class OwnedJapaneseAnalyzerMecabResources : IDisposable
{
    public const string Identifier = "MJC0";

    private OwnedJapaneseAnalyzerMecabResources(byte[]? dataBuf,
                                                OwnedJapaneseLatticePopulatorResources latticePopulatorResources,
                                                TransitionMatrix transitionMatrix)
    {
        DataBuf = dataBuf;
        LatticePopulatorResources = latticePopulatorResources;
        TransitionMatrix = transitionMatrix;
    }

    public static OwnedJapaneseAnalyzerMecabResources Build(byte[] dataBuf)
    {
        if (dataBuf.Length < 4) throw Status.InvalidArgument("buffer too small");
        var bb = new ByteBuffer(dataBuf);
        if (!Fbs.JapaneseAnalyzerMecabData.JapaneseAnalyzerMecabDataBufferHasIdentifier(bb))
        {
            throw Status.InvalidArgument("Invalid identifier for JapaneseAnalyzerMecabData: " +
                                         AbslStrings.CHexEscape(ModelIdentifiers.GetBufferIdentifier(dataBuf)));
        }
        return Build(Fbs.JapaneseAnalyzerMecabData.GetRootAsJapaneseAnalyzerMecabData(bb), dataBuf);
    }

    public static OwnedJapaneseAnalyzerMecabResources Build(Fbs.JapaneseAnalyzerMecabData data, byte[]? dataBuf = null)
    {
        OwnedJapaneseLatticePopulatorResources latticePopulatorResources = OwnedJapaneseLatticePopulatorResources.Build(
            data.GetLatticePopulatorAsJapaneseLatticePopulatorData() ??
            throw Status.InvalidArgument("Missing lattice_populator"));
        try
        {
            var transitionMatrix = new TransitionMatrix(
                data.GetTransitionMatrixAsTransitionMatrixData() ??
                throw Status.InvalidArgument("Missing transition_matrix"));
            transitionMatrix.CheckStatus();
            return new OwnedJapaneseAnalyzerMecabResources(dataBuf, latticePopulatorResources, transitionMatrix);
        }
        catch
        {
            latticePopulatorResources.Dispose();
            throw;
        }
    }

    /// <summary>Optional backing buffer.</summary>
    public byte[]? DataBuf { get; }

    public OwnedJapaneseLatticePopulatorResources LatticePopulatorResources { get; }

    public TransitionMatrix TransitionMatrix { get; }

    public void Dispose() => LatticePopulatorResources.Dispose();
}
