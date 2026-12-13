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


// C# port of mecari/mecab_mozc/transition_matrix_build_from_mecab.h/.cc.

using System.Buffers.Binary;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Csv;
using TransitionMatrixData = global::mecari.TransitionMatrixData;

namespace Mecari.MecabMozc;

public static class TransitionMatrixBuildFromMecab
{
    private struct Matrix
    {
        public uint Lsize;
        public uint Rsize;
        public VectorOffset MatrixOffset;
    }

    private struct UnkDef
    {
        public float Score;
        public uint Lid;
        public uint Rid;
    }

    private static long GetIndex(long lsize, long lid, long rid) => lid + lsize * rid;

    // absl::SimpleAtoi (base 10, surrounding ASCII whitespace allowed).
    private static bool SimpleAtoi(string text, out long value, long min, long max)
    {
        value = 0;
        ReadOnlySpan<char> s = text.AsSpan().Trim(" \t\n\v\f\r");
        bool negative = false;
        if (!s.IsEmpty && (s[0] == '+' || s[0] == '-'))
        {
            negative = s[0] == '-';
            s = s[1..];
        }
        if (s.IsEmpty) return false;
        long v = 0;
        foreach (char c in s)
        {
            if (c is < '0' or > '9') return false;
            v = v * 10 + (c - '0');
            if (v > max + 1L) return false;
        }
        if (negative) v = -v;
        if (v < min || v > max) return false;
        value = v;
        return true;
    }

    private static bool SimpleAtoi(string text, out int value)
    {
        bool ok = SimpleAtoi(text, out long v, int.MinValue, int.MaxValue);
        value = (int)v;
        return ok;
    }

    private static bool SimpleAtoi(string text, out uint value)
    {
        bool ok = SimpleAtoi(text, out long v, 0, uint.MaxValue);
        value = (uint)v;
        return ok;
    }

    private static Matrix ReadMatrixDefFile(string matrixDefFile, FlatBufferBuilder fbb)
    {
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(matrixDefFile);
        input.CheckOk();

        Status.RetCheck(input.ReadLine(out string line));
        string[] v = line.Split(' ');
        Status.RetCheck(v.Length == 2);

        var result = new Matrix();
        Status.RetCheck(SimpleAtoi(v[0], out result.Lsize));
        Status.RetCheck(SimpleAtoi(v[1], out result.Rsize));

        var matrix = new short[checked(result.Lsize * result.Rsize)];
        while (input.ReadLine(out line))
        {
            string[] w = line.Split(' ');
            Status.RetCheck(SimpleAtoi(w[0], out int lid));
            Status.RetCheck(SimpleAtoi(w[1], out int rid));
            Status.RetCheck(SimpleAtoi(w[2], out int cost));
            Status.RetCheck(lid < result.Lsize && rid < result.Rsize);
            // Original mozc/mecab has a cost, so negate the cost to get the score.
            matrix[GetIndex(result.Lsize, lid, rid)] = unchecked((short)-cost);
        }
        result.MatrixOffset = TransitionMatrixData.CreateMatrixVectorBlock(fbb, matrix);
        return result;
    }

    private static Matrix LoadMatrixBin(byte[] matrixBinData, FlatBufferBuilder fbb)
    {
        var result = new Matrix
        {
            Lsize = unchecked((uint)BinaryPrimitives.ReadInt16LittleEndian(matrixBinData.AsSpan(0, 2))),
            Rsize = unchecked((uint)BinaryPrimitives.ReadInt16LittleEndian(matrixBinData.AsSpan(2, 2))),
        };
        long size = (long)result.Lsize * result.Rsize;
        var matrix = new short[size];
        for (int i = 0; i < size; ++i)
        {
            matrix[i] = unchecked((short)-BinaryPrimitives.ReadInt16LittleEndian(matrixBinData.AsSpan(4 + 2 * i, 2)));
        }
        result.MatrixOffset = TransitionMatrixData.CreateMatrixVectorBlock(fbb, matrix);
        return result;
    }

    private static Matrix LoadMatrixFromConnectionSingleColumnTxt(ReadableFile input, FlatBufferBuilder fbb)
    {
        Status.RetCheck(input.ReadLine(out string line));
        Status.RetCheck(SimpleAtoi(line, out uint size));
        long len = (long)size * size;
        var matrix = new short[len];
        for (long i = 0; i < len; ++i)
        {
            Status.RetCheck(input.ReadLine(out line));
            Status.RetCheck(SimpleAtoi(line, out uint cost));
            matrix[i] = unchecked((short)(0u - cost));
        }
        var result = new Matrix
        {
            Rsize = size,
            Lsize = size,
            MatrixOffset = TransitionMatrixData.CreateMatrixVectorBlock(fbb, matrix),
        };
        return result;
    }

    private static UnkDef ReadUnkDefFile(string unkDefFile)
    {
        using ReadableFile input = Filesystem.NewReadableFile(unkDefFile);
        input.CheckOk();

        var result = new UnkDef();
        while (input.ReadLine(out string line))
        {
            if (!line.Contains("名詞,普通名詞,サ変可能", StringComparison.Ordinal)) continue;
            string[] w = CsvParser.ParseLine(line).FieldStrings();
            Status.RetCheck(w.Length >= 4);
            if (w[0] != "KATAKANA") continue;
            Status.RetCheck(SimpleAtoi(w[1], out int lid));
            Status.RetCheck(SimpleAtoi(w[2], out int rid));
            Status.RetCheck(SimpleAtoi(w[3], out int cost));
            result.Lid = unchecked((uint)lid);
            result.Rid = unchecked((uint)rid);
            result.Score = -cost;
            break;
        }
        return result;
    }

    private static void TweakScores(FlatBufferBuilder fbb, Matrix matrix)
    {
        ByteBuffer bb = fbb.DataBuffer;
        int vectorPos = bb.Length - matrix.MatrixOffset.Value;
        int scoresSize = bb.GetInt(vectorPos);

        // Adjust scores for 日本{にっぽん} → 橋{ばし} transition so that it has
        // a lower score than 日本橋{にっぽんばし}, for consistency with
        // 日本橋{にほんばし}.
        //
        // This is only intended for UniDic CWJ version 3.1.
        //
        // The scores are as follows in UniDic CWJ 3.1 (score = -cost):
        //
        // (1) B→にっぽん→ばし→E　-7902   2903   -3501   -2646   -5302   =  -16448
        // (2) B→にっぽんばし→E　　-7252  -5117   -8218                   =  -20587
        // (3) B→にほんばし→E　　　-6610   2062   -8337                   =  -12885
        //
        // はし has the same lid as ばし and a slightly higher bias score of -2453 (vs
        // -2646). We adjust the にっぽん→ばし (1) transition from -3501 to -7832:
        // (1) B→にっぽん→ばし→E　-7902   2903   -7832   -2646   -5302   =  -20779
        //
        // This is lower than (2) by 192 and lower than the →はし variant by 1.
        const long kNipponR = 458;  // 日本{にっぽん}
        const long kBashiL = 5342;  // 橋{ばし} or 橋{はし}
        long idx = GetIndex(matrix.Lsize, kNipponR, kBashiL);
        if (idx < scoresSize)
        {
            int pos = vectorPos + sizeof(int) + 2 * (int)idx;
            if (bb.GetShort(pos) == -3501) bb.PutShort(pos, -7832);
        }
    }

    // C++ `BuildTransitionMatrixFromMeCabFiles`.
    public static Offset<TransitionMatrixData> BuildTransitionMatrixFromMeCabFiles(string matrixDefFile,
                                                                                  string unkDefFile,
                                                                                  FlatBufferBuilder fbb)
    {
        Status.RetCheck(fbb is not null);
        Matrix matrix;
        if (matrixDefFile.EndsWith(".bin.xz", StringComparison.Ordinal))
        {
            byte[] compressed = Filesystem.GetBinaryContents(matrixDefFile);
            byte[] matrixBinData = Xz.XzDecompress(compressed);
            matrix = LoadMatrixBin(matrixBinData, fbb);
        }
        else if (matrixDefFile.EndsWith(".bin", StringComparison.Ordinal))
        {
            matrix = LoadMatrixBin(Filesystem.GetBinaryContents(matrixDefFile), fbb);
        }
        else if (matrixDefFile.EndsWith(".def", StringComparison.Ordinal))
        {
            matrix = ReadMatrixDefFile(matrixDefFile, fbb);
        }
        else
        {
            throw Status.Unknown("Unsupported format: " + matrixDefFile);
        }
        TweakScores(fbb, matrix);

        UnkDef unkDef = ReadUnkDefFile(unkDefFile);

        return TransitionMatrixData.CreateTransitionMatrixData(fbb, matrix.Lsize, matrix.Rsize, matrix.MatrixOffset,
                                                               unkDef.Score, unkDef.Lid, unkDef.Rid);
    }

    // C++ `BuildTransitionMatrixFromMozcConnectionSingleColumnTxt`.
    public static Offset<TransitionMatrixData> BuildTransitionMatrixFromMozcConnectionSingleColumnTxt(
        string connectionSingleColumnTxtPath, FlatBufferBuilder fbb)
    {
        using ReadableFile file = Filesystem.NewReadableFileAsStatusOr(connectionSingleColumnTxtPath, isBinary: true);
        Matrix matrix = LoadMatrixFromConnectionSingleColumnTxt(file, fbb);
        var unkDef = new UnkDef { Score = -100000.0f, Lid = matrix.Lsize, Rid = matrix.Rsize };
        return TransitionMatrixData.CreateTransitionMatrixData(fbb, matrix.Lsize, matrix.Rsize, matrix.MatrixOffset,
                                                               unkDef.Score, unkDef.Lid, unkDef.Rid);
    }
}
