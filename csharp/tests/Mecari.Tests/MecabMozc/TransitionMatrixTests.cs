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


// C# port of mecari/mecab_mozc/transition_matrix_test.cc.
//
// C++ uses `JapaneseNodeMecab` (not ported yet); this test uses a minimal
// node implementing `IMecabContextNode` with the same fields.

using System.Text;
using Google.FlatBuffers;
using Mecari.MecabMozc;
using TransitionMatrixData = global::mecari.TransitionMatrixData;

namespace Mecari.Tests.MecabMozc;

public sealed class TransitionMatrixTest : IDisposable
{
    // C++ `JapaneseNodeMecab` (the fields used by `TransitionMatrix`).
    private struct Node : IMecabContextNode
    {
        public const int UNK_NODE = 1;

        public int Attribute;
        public short ScoreField;
        public ushort LidField;
        public ushort RidField;

        public readonly bool IsUnkNode => (Attribute & UNK_NODE) != 0;

        public readonly short Score => ScoreField;

        public readonly ushort Lid => LidField;

        public readonly ushort Rid => RidField;
    }

    private readonly string _tempDir =
        Path.Combine(Path.GetTempPath(), "mecari-transition-matrix-test-" + Guid.NewGuid().ToString("N"));

    public TransitionMatrixTest()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void BasicTest()
    {
        string matrixFilename = _tempDir + "/matrix.def";
        string unkFilename = _tempDir + "/unk.def";

        static int GetCost(int l, int r) => l * r - 2000;

        {
            var content = new StringBuilder();
            content.Append("100 50\n");
            for (int l = 0; l < 100; ++l)
            {
                for (int r = 0; r < 50; ++r)
                {
                    content.Append(l).Append(' ').Append(r).Append(' ').Append(GetCost(l, r)).Append('\n');
                }
            }

            Filesystem.SetContents(matrixFilename, content.ToString());
            Filesystem.SetContents(unkFilename, "KATAKANA,10,20,30,名詞,普通名詞,サ変可能\n");
        }

        var fbb = new FlatBufferBuilder(1024);
        Offset<TransitionMatrixData> matrixOffset =
            TransitionMatrixBuildFromMecab.BuildTransitionMatrixFromMeCabFiles(matrixFilename, unkFilename, fbb);
        fbb.Finish(matrixOffset.Value);
        TransitionMatrixData data = TransitionMatrixData.GetRootAsTransitionMatrixData(fbb.DataBuffer);
        Assert.Equal(100u, data.LeftSize);
        Assert.Equal(50u, data.RightSize);
        Assert.Equal(100 * 50, data.MatrixLength);
        Assert.Equal(10u, data.UnkLid);
        Assert.Equal(20u, data.UnkRid);
        Assert.Equal(-30, data.UnkScore);

        Assert.True(TransitionMatrix.IsValidData(data));

        var matrix = new TransitionMatrix(data);
        Assert.Null(matrix.Error);

        {
            Node lnode = default, rnode = default;
            for (int l = 0; l < 100; ++l)
            {
                for (int r = 0; r < 50; ++r)
                {
                    lnode.RidField = (ushort)l;
                    rnode.LidField = (ushort)r;
                    rnode.ScoreField = (short)(l + r);
                    Assert.Equal(-GetCost(l, r) + l + r, matrix.GetScore(lnode, rnode));
                }
            }

            lnode.Attribute = Node.UNK_NODE;
            lnode.RidField = 1;  // UNK
            rnode.LidField = 1;
            rnode.ScoreField = 100;
            Assert.Equal(-GetCost(20, 1) + 100, matrix.GetScore(lnode, rnode));

            lnode.Attribute = 0;
            rnode.Attribute = Node.UNK_NODE;
            lnode.RidField = 1;
            rnode.LidField = 1;
            rnode.ScoreField = 100;
            Assert.Equal(-GetCost(1, 10) - 30, matrix.GetScore(lnode, rnode));

            lnode.Attribute = Node.UNK_NODE;
            rnode.Attribute = Node.UNK_NODE;
            lnode.RidField = 1;
            rnode.LidField = 1;
            rnode.ScoreField = 100;
            Assert.Equal(-GetCost(20, 10) - 30, matrix.GetScore(lnode, rnode));
        }
    }

    [Fact]
    public void ErrorTest()
    {
        var fbb = new FlatBufferBuilder(1024);
        fbb.Finish(TransitionMatrixData.CreateTransitionMatrixData(fbb).Value);
        TransitionMatrixData data = TransitionMatrixData.GetRootAsTransitionMatrixData(fbb.DataBuffer);
        Assert.False(TransitionMatrix.IsValidData(data));
        var matrix = new TransitionMatrix(data);
        Assert.NotNull(matrix.Error);
    }
}
