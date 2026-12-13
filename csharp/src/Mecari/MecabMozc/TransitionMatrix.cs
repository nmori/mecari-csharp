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


// C# port of mecari/mecab_mozc/transition_matrix.h/.cc.
//
// The C++ `GetScore`/`GetTransitionScore` templates take any node type with
// `has_attribute(UNK_NODE)`, `score`, `lid` and `rid` (`JapaneseNodeMecab`);
// in C# the node type implements `IMecabContextNode`.

using System.Buffers.Binary;
using Mecari.Deps.Abseil;
using TransitionMatrixData = global::mecari.TransitionMatrixData;

namespace Mecari.MecabMozc;

// The MeCab context attributes of a lattice node (C++ `JapaneseNodeMecab`).
public interface IMecabContextNode
{
    // C++ `has_attribute(NodeT::UNK_NODE)`.
    bool IsUnkNode { get; }

    // Bias score.
    short Score { get; }

    // Left context id.
    ushort Lid { get; }

    // Right context id.
    ushort Rid { get; }
}

public class TransitionMatrix
{
    private readonly TransitionMatrixData _data;
    private readonly bool _hasData;
    private readonly int _lsize;
    private readonly int _rsize;
    private readonly byte[] _matrixArray = [];
    private readonly int _matrixOffset;
    private readonly StatusException? _status;

    // The buffer of `data` must stay unmodified while this matrix is used.
    public TransitionMatrix(TransitionMatrixData data)
    {
        _data = data;
        _hasData = true;
        _lsize = checked((int)data.LeftSize);
        _rsize = checked((int)data.RightSize);
        if (data.GetMatrixBytes() is { Array: { } array } segment)
        {
            _matrixArray = array;
            _matrixOffset = segment.Offset;
        }
        if (!IsValidData(data)) _status = Status.InvalidArgument("matrix data is empty.");
    }

    public TransitionMatrix()
    {
    }

    // C++ `status()`.
    public virtual StatusException? Error => _status;

    // Throws the error status, if any.
    public void CheckStatus()
    {
        if (Error is { } e) throw e;
    }

    public static bool IsValidData(TransitionMatrixData data) =>
        data.GetMatrixBytes() is not null && data.MatrixLength > 16;

    public int GetScore<TNode>(in TNode lnode, in TNode rnode)
        where TNode : IMecabContextNode
    {
        // C++ converts the float `unk_score` to `std::int_fast16_t`.
        long score = rnode.IsUnkNode ? (long)_data.UnkScore : rnode.Score;
        return (int)(GetTransitionScore(lnode, rnode) + score);
    }

    public int GetTransitionScore<TNode>(in TNode lnode, in TNode rnode)
        where TNode : IMecabContextNode
    {
        uint rid = lnode.IsUnkNode ? _data.UnkRid : lnode.Rid;
        uint lid = rnode.IsUnkNode ? _data.UnkLid : rnode.Lid;
        return GetTransitionScore(lid, rid);
    }

    public int GetTransitionScore(uint lid, uint rid)
    {
        if (!(lid < (uint)_rsize)) Status.Check(false, "lsize=" + _lsize, "lid < rsize_");
        if (!(rid < (uint)_lsize)) Status.Check(false, "rsize=" + _rsize, "rid < lsize_");
        return BinaryPrimitives.ReadInt16LittleEndian(
            _matrixArray.AsSpan(_matrixOffset + 2 * (int)(rid + (uint)_lsize * lid), 2));
    }

    public int GetTransitionCost(uint lid, uint rid) => -GetTransitionScore(lid, rid);

    // Returns the cost of a dictionary entry when it is the entire input.
    public int GetStandaloneEntryCost(Token entry) =>
        // NB: 0 is the lid/rid of BOS and EOS.
        GetTransitionCost(0, entry.Rid) + entry.Cost + GetTransitionCost(entry.Lid, 0);

    // Whether this matrix was constructed from data.
    public bool HasData => _hasData;
}
