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

// C# port of mecari/pitch_accent/japanese_accent_state.h/.cc.

using System.Diagnostics;

namespace Mecari.PitchAccent;

/// <summary>
/// One-byte pitch accent state used in the accent trellis.
/// </summary>
/// <remarks>
/// C# note: <see cref="Id"/> has exactly the C++ encoding. The byte is stored
/// XOR-ed with 0xFF so that <c>default(JapaneseAccentState)</c> is the null
/// sentinel, like the C++ default constructor.
/// </remarks>
public readonly struct JapaneseAccentState : IEquatable<JapaneseAccentState>, IComparable<JapaneseAccentState>
{
    // Maximum mora count of a subnode whose pitch accent state can be
    // represented (aligned with `LexicalAccentTypes::kMaxValue`).
    public const int MaxRepresentableMoraCount = 31;

    // Regular states encode `(down_pitch << 1) | phrase_start` in
    // `[0, AfterDownPitchId - 1]`. Two special states exist outside the regular
    // range:
    // - `AfterDownPitchId`: a subnode with `(phrase_start=false, type=0)`
    //   that follows a down-pitch (`type > 0`) earlier in the same accent phrase.
    // - `NullId` (0xFF): sentinel state used for subnodes without an accent
    //   label (pauses, unknowns, empty prons).
    private const byte AfterDownPitchId = 2 * (MaxRepresentableMoraCount + 1);
    private const byte NullId = 0xFF;

    // `id ^ NullId`, so that the default value is the null state.
    private readonly byte _invertedId;

    public JapaneseAccentState(byte id)
    {
        _invertedId = (byte)(id ^ NullId);
    }

    public JapaneseAccentState(bool phraseStart, byte type, bool isAfterDownPitch = false)
        : this((!phraseStart && type == 0 && isAfterDownPitch)
                   ? AfterDownPitchId
                   : JapaneseAccentLabels.EncodeAccentLabel(phraseStart, type))
    {
        Debug.Assert(type <= MaxRepresentableMoraCount);
    }

    public JapaneseAccentState(JapaneseAccentLabel label, bool isAfterDownPitch = false)
        : this(label.PhraseStart, label.Type, isAfterDownPitch)
    {
    }

    public static JapaneseAccentState AfterDownPitch() => new(AfterDownPitchId);

    // Default-constructed value (C++ `JapaneseAccentState()`).
    public static JapaneseAccentState Null() => new(NullId);

    // For a subnode with `moraCount` moras, regular state IDs are encoded as
    // `(down_pitch << 1) | phrase_start` for `down_pitch` in [0, moraCount],
    // yielding `2 * (moraCount + 1)` regular states in [0, 2 * moraCount + 1].
    public static int NumRegularStatesForMoraCount(int moraCount) => 2 * (moraCount + 1);

    public byte Id => (byte)(_invertedId ^ NullId);

    public bool IsNull => Id == NullId;

    public bool IsAfterDownPitch => Id == AfterDownPitchId;

    public bool IsRegular => !IsNull && !IsAfterDownPitch;

    public bool PhraseStart => IsRegular && JapaneseAccentLabels.DecodeAccentPhraseStart(Id);

    public byte Type => IsRegular ? JapaneseAccentLabels.DecodeAccentDownPitch(Id) : (byte)0;

    // Returns true if a down-pitch has occurred in the current accent phrase at
    // or before this state (either this state itself has `Type > 0`, or this
    // state is `AfterDownPitch()`).
    public bool HasDownPitchInPhrase => Type > 0 || IsAfterDownPitch;

    // Returns true if transitioning from `this` to `next` is a valid pitch
    // accent state transition.
    public bool CanTransitionTo(JapaneseAccentState next)
    {
        if (next.PhraseStart) return true;
        return HasDownPitchInPhrase ? next.IsAfterDownPitch : !next.IsAfterDownPitch;
    }

    // Formats a human-readable debug description ("null", "after", "^0", "1",
    // etc.).
    public string FormatDescription()
    {
        if (IsNull) return "null";
        if (IsAfterDownPitch) return "after";
        return (PhraseStart ? "^" : "") + ((int)Type).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public bool Equals(JapaneseAccentState other) => _invertedId == other._invertedId;

    public override bool Equals(object? obj) => obj is JapaneseAccentState other && Equals(other);

    public override int GetHashCode() => Id;

    public int CompareTo(JapaneseAccentState other) => Id.CompareTo(other.Id);

    public override string ToString() => FormatDescription();

    public static bool operator ==(JapaneseAccentState a, JapaneseAccentState b) => a.Id == b.Id;

    public static bool operator !=(JapaneseAccentState a, JapaneseAccentState b) => a.Id != b.Id;

    public static bool operator <(JapaneseAccentState a, JapaneseAccentState b) => a.Id < b.Id;

    public static bool operator >(JapaneseAccentState a, JapaneseAccentState b) => a.Id > b.Id;

    public static bool operator <=(JapaneseAccentState a, JapaneseAccentState b) => a.Id <= b.Id;

    public static bool operator >=(JapaneseAccentState a, JapaneseAccentState b) => a.Id >= b.Id;
}
