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

// C# port of mecari/pitch_accent/accent_label.h/.cc.
//
// C++ -> C# mapping:
//   absl::Span<IndexedFloatFeature> -> ArraySegment<IndexedFloatFeature>
//     (a default segment, whose Array is null, is the C++ null span that marks
//     a disallowed label; see AllowedSentinelSpan for an allowed empty one).
//   subako_nlp::DebugFeatureVector  -> List<DebugFeature>.
//   AccentLabel copy constructor    -> new AccentLabel(other) / CopyFrom.

using System.Runtime.InteropServices;
using Subako.Nlp.Mallocator;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari.PitchAccent;

public static class AccentLabelSentinels
{
    // Non-null sentinel used for allowed candidate labels that have zero active
    // features, distinguishing them from disallowed labels (which have null data).
    private static readonly IndexedFloatFeature[] AllowedSentinel = [new IndexedFloatFeature(0, 0.0f)];

    public static ArraySegment<IndexedFloatFeature> AllowedSentinelSpan() => new(AllowedSentinel, 0, 0);
}

// Debug information for `AccentLabel`.
public sealed class SubNodeLinearAccentLabelDebug
{
    public SubNodeLinearAccentLabelDebug()
    {
    }

    // Deep copy.
    public SubNodeLinearAccentLabelDebug(SubNodeLinearAccentLabelDebug other)
    {
        DebugFeatureVectors = new List<List<DebugFeature>>(other.DebugFeatureVectors.Count);
        foreach (List<DebugFeature> v in other.DebugFeatureVectors) DebugFeatureVectors.Add([.. v]);
    }

    public void Clear() => DebugFeatureVectors.Clear();

    public void PopulateDebugFeatureScores(BaseFeatureIndexer fi)
    {
        foreach (List<DebugFeature> dfvec in DebugFeatureVectors)
        {
            foreach (ref DebugFeature df in CollectionsMarshal.AsSpan(dfvec))
            {
                df.Score = fi.Score(df.Index, df.Value);
            }
        }
    }

    public List<List<DebugFeature>> DebugFeatureVectors { get; } = [];
}

// TODO: Rename to SubNodeLinearAccentLabel.
public sealed class AccentLabel : IClearable
{
    private static readonly List<List<DebugFeature>> EmptyVectors = [];

    private readonly List<ArraySegment<IndexedFloatFeature>> _featureVectors = [];
    private SubNodeLinearAccentLabelDebug? _debug;
    private float _score;
    // Encodes `begin_group` and `type` in a single uint8.
    // `zero` value is reserved for undefined.
    private byte _predictedIndex;
    private byte _oracleIndex;

    public AccentLabel()
    {
    }

    // C++ copy constructor: feature vectors are shared (shallow), debug data is
    // deep-copied.
    public AccentLabel(AccentLabel other) => CopyFrom(other);

    // C++ copy assignment.
    public void CopyFrom(AccentLabel other)
    {
        if (ReferenceEquals(this, other)) return;
        _featureVectors.Clear();
        _featureVectors.AddRange(other._featureVectors);
        _debug = other._debug != null ? new SubNodeLinearAccentLabelDebug(other._debug) : null;
        _score = other._score;
        _predictedIndex = other._predictedIndex;
        _oracleIndex = other._oracleIndex;
    }

    public void Clear()
    {
        _oracleIndex = 0;
        _predictedIndex = 0;
        _score = 0.0f;
        _featureVectors.Clear();
        _debug = null;
    }

    // Setter visible for testing.
    public float Score
    {
        get => _score;
        set => _score = value;
    }

    public int FeatureVectorsSize => _featureVectors.Count;

    public int NumMoras
    {
        get
        {
            if (_featureVectors.Count == 0) return 0;
            return _featureVectors.Count / 2 - 1;
        }
    }

    public List<ArraySegment<IndexedFloatFeature>> MutableFeatureVectors => _featureVectors;

    public IReadOnlyList<ArraySegment<IndexedFloatFeature>> FeatureVectors => _featureVectors;

    public bool IsAllowed(int index) =>
        index >= 0 && index < _featureVectors.Count && _featureVectors[index].Array != null;

    public bool HasDebug => _debug != null;

    public SubNodeLinearAccentLabelDebug? Debug => _debug;

    public SubNodeLinearAccentLabelDebug? MutableDebug => _debug;

    public SubNodeLinearAccentLabelDebug AllocateDebug()
    {
        _debug ??= new SubNodeLinearAccentLabelDebug();
        return _debug;
    }

    public List<List<DebugFeature>>? MutableDebugFeatureVectors => _debug?.DebugFeatureVectors;

    public IReadOnlyList<List<DebugFeature>> DebugFeatureVectors => _debug?.DebugFeatureVectors ?? EmptyVectors;

    public ArraySegment<IndexedFloatFeature> MutableFeatureVector(int index) =>
        IsAllowed(index) ? _featureVectors[index] : default;

    public ArraySegment<IndexedFloatFeature> FeatureVector(int index) =>
        IsAllowed(index) ? _featureVectors[index] : default;

    public void SetFeatureVector(int index, ArraySegment<IndexedFloatFeature> fv) => _featureVectors[index] = fv;

    public bool HasNonnullFeatureVectors()
    {
        foreach (ArraySegment<IndexedFloatFeature> fv in _featureVectors)
        {
            if (fv.Array != null) return true;
        }
        return false;
    }

    public void PopulatePredictedAccent(BaseFeatureIndexer fi)
    {
        _score = 0.0f;
        _predictedIndex = 0;
        for (int i = 0; i < _featureVectors.Count; ++i)
        {
            if (!IsAllowed(i)) continue;  // Not an allowed label
            float s = fi.Dot(_featureVectors[i].AsSpan());
            if (_predictedIndex == 0 || s > _score)
            {
                _predictedIndex = (byte)(i + 1);
                _score = s;
            }

            // Record individual feature scores when in debug mode.
            if (_debug != null && _debug.DebugFeatureVectors.Count != 0 &&
                i < _debug.DebugFeatureVectors.Count)
            {
                foreach (ref DebugFeature df in CollectionsMarshal.AsSpan(_debug.DebugFeatureVectors[i]))
                {
                    df.Score = fi.Score(df.Index, df.Value);
                }
            }
        }
    }

    public void PopulatePredictedAccentWithMarginBonus(BaseFeatureIndexer fi, float marginBonus)
    {
        _score = 0.0f;
        _predictedIndex = 0;
        for (int i = 0; i < _featureVectors.Count; ++i)
        {
            if (!IsAllowed(i)) continue;  // Not an allowed label
            float s = fi.Dot(_featureVectors[i].AsSpan());
            if (HasOracleAccent && (i != _oracleIndex - 1)) s += marginBonus;
            if (_predictedIndex == 0 || s > _score)
            {
                _predictedIndex = (byte)(i + 1);
                _score = s;
            }
        }
    }

    public void PopulateDebugFeatureScores(BaseFeatureIndexer fi) => _debug?.PopulateDebugFeatureScores(fi);

    public bool HasPredictedAccent => _predictedIndex > 0;

    public bool HasOracleAccent => _oracleIndex > 0;

    public byte PredictedType
    {
        get
        {
            System.Diagnostics.Debug.Assert(HasPredictedAccent);
            return JapaneseAccentLabels.DecodeAccentDownPitch((byte)(_predictedIndex - 1));
        }
    }

    public byte OracleType
    {
        get
        {
            System.Diagnostics.Debug.Assert(HasOracleAccent);
            return JapaneseAccentLabels.DecodeAccentDownPitch((byte)(_oracleIndex - 1));
        }
    }

    public bool PredictedBeginGroup
    {
        get
        {
            System.Diagnostics.Debug.Assert(HasPredictedAccent);
            return JapaneseAccentLabels.DecodeAccentPhraseStart((byte)(_predictedIndex - 1));
        }
    }

    public bool OracleBeginGroup
    {
        get
        {
            System.Diagnostics.Debug.Assert(HasOracleAccent);
            return JapaneseAccentLabels.DecodeAccentPhraseStart((byte)(_oracleIndex - 1));
        }
    }

    public void SetPredictedAccent(bool beginGroup, int type) =>
        _predictedIndex = unchecked((byte)(JapaneseAccentLabels.EncodeAccentLabel(beginGroup, (byte)type) + 1));

    public void SetOracleAccent(bool beginGroup, int type) =>
        _oracleIndex = unchecked((byte)(JapaneseAccentLabels.EncodeAccentLabel(beginGroup, (byte)type) + 1));

    public void ClearPredictedType() => _predictedIndex = 0;

    public void ClearOracleType() => _oracleIndex = 0;

    public byte PredictedIndex => _predictedIndex;

    public byte OracleIndex => _oracleIndex;

    public ArraySegment<IndexedFloatFeature> PredictedFeatureVector() =>
        HasPredictedAccent && IsAllowed(_predictedIndex - 1) ? _featureVectors[_predictedIndex - 1] : default;

    public ArraySegment<IndexedFloatFeature> OracleFeatureVector() =>
        HasOracleAccent && IsAllowed(_oracleIndex - 1) ? _featureVectors[_oracleIndex - 1] : PredictedFeatureVector();

    public JapaneseAccentLabel? GetOracleAccent()
    {
        if (!HasOracleAccent) return null;
        return new JapaneseAccentLabel(OracleBeginGroup, OracleType);
    }

    public JapaneseAccentLabel? GetPredictedAccent()
    {
        if (!HasPredictedAccent) return null;
        return new JapaneseAccentLabel(PredictedBeginGroup, PredictedType);
    }

    public JapaneseAccentLabel? GetAccent()
    {
        JapaneseAccentLabel? result = GetPredictedAccent();
        if (!result.HasValue) result = GetOracleAccent();
        return result;
    }

    public static byte DecodeType(byte index) => JapaneseAccentLabels.DecodeAccentDownPitch(index);

    public static bool DecodeBeginGroup(byte index) => JapaneseAccentLabels.DecodeAccentPhraseStart(index);
}

// Stores oracle and predicted accent in a separate `AccentLabel` object.
// The caller is responsible for allocating `AccentLabel`.
public struct JapaneseSubNodeAccentLabelData
{
    // Linear accent scorer data:
    public AccentLabel? AccentLabel;

    public readonly SubNodeLinearAccentLabelDebug? Debug => AccentLabel?.Debug;

    public readonly SubNodeLinearAccentLabelDebug? MutableDebug => AccentLabel?.MutableDebug;

    public readonly SubNodeLinearAccentLabelDebug? AllocateDebug() => AccentLabel?.AllocateDebug();

    public readonly JapaneseAccentLabel? OracleAccent => AccentLabel?.GetOracleAccent();

    public readonly JapaneseAccentLabel? PredictedAccent => AccentLabel?.GetPredictedAccent();

    public readonly JapaneseAccentLabel? Accent => AccentLabel?.GetAccent();

    // `AccentLabel` must not be null.
    public readonly void SetOracleAccent(bool beginGroup, byte type) => AccentLabel!.SetOracleAccent(beginGroup, type);

    public void AllocateAccentLabel(MAllocatorOf<AccentLabel> allocator)
    {
        if (AccentLabel != null) return;
        AccentLabel = allocator.New();
    }
}
