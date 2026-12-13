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


// C# port of mecari/pitch_accent/japanese_accent_state_test.cc.

using System.Runtime.CompilerServices;
using Mecari.PitchAccent;

namespace Mecari.Tests.PitchAccent;

public class JapaneseAccentStateTest
{
    [Fact]
    public void ConstructionAndAccessors()
    {
        Assert.Equal(1, Unsafe.SizeOf<JapaneseAccentState>());

        JapaneseAccentState defaultNull = default;
        Assert.True(defaultNull.IsNull);
        Assert.False(defaultNull.IsAfterDownPitch);
        Assert.False(defaultNull.IsRegular);
        Assert.Equal(JapaneseAccentState.Null(), defaultNull);
        Assert.Equal(JapaneseAccentState.Null(), new JapaneseAccentState());

        var cont0Before = new JapaneseAccentState(phraseStart: false, type: 0, isAfterDownPitch: false);
        Assert.Equal(0, cont0Before.Id);
        Assert.True(cont0Before.IsRegular);
        Assert.False(cont0Before.PhraseStart);
        Assert.Equal(0, cont0Before.Type);
        Assert.False(cont0Before.IsAfterDownPitch);
        Assert.False(cont0Before.HasDownPitchInPhrase);

        var cont0After = new JapaneseAccentState(phraseStart: false, type: 0, isAfterDownPitch: true);
        Assert.Equal(JapaneseAccentState.AfterDownPitch(), cont0After);
        Assert.False(cont0After.IsRegular);
        Assert.False(cont0After.PhraseStart);
        Assert.Equal(0, cont0After.Type);
        Assert.True(cont0After.IsAfterDownPitch);
        Assert.True(cont0After.HasDownPitchInPhrase);

        var start0 = new JapaneseAccentState(phraseStart: true, type: 0, isAfterDownPitch: false);
        Assert.Equal(1, start0.Id);
        Assert.Equal(new JapaneseAccentState(phraseStart: true, type: 0, isAfterDownPitch: true), start0);
        Assert.True(start0.PhraseStart);
        Assert.Equal(0, start0.Type);
        Assert.False(start0.HasDownPitchInPhrase);

        var cont1 = new JapaneseAccentState(phraseStart: false, type: 1);
        Assert.Equal(2, cont1.Id);
        Assert.False(cont1.PhraseStart);
        Assert.Equal(1, cont1.Type);
        Assert.True(cont1.HasDownPitchInPhrase);

        var start1 = new JapaneseAccentState(new JapaneseAccentLabel(true, 1));
        Assert.Equal(3, start1.Id);
        Assert.True(start1.PhraseStart);
        Assert.Equal(1, start1.Type);
        Assert.True(start1.HasDownPitchInPhrase);

        Assert.Equal(4, new JapaneseAccentState(phraseStart: false, type: 2).Id);
        Assert.Equal(5, new JapaneseAccentState(phraseStart: true, type: 2).Id);
    }

    [Fact]
    public void CanTransitionTo()
    {
        var start0 = new JapaneseAccentState(true, 0, false);
        var start1 = new JapaneseAccentState(true, 1, false);
        var cont0Before = new JapaneseAccentState(false, 0, false);
        var cont0After = new JapaneseAccentState(false, 0, true);
        var cont1 = new JapaneseAccentState(false, 1, false);

        // Starting a new phrase is always valid from any state.
        foreach (JapaneseAccentState prev in new[] { start0, start1, cont0Before, cont0After, cont1 })
        {
            Assert.True(prev.CanTransitionTo(start0));
            Assert.True(prev.CanTransitionTo(start1));
        }

        // Before down-pitch (^0 or >0 before down-pitch): can continue with >0
        // (before) or >1, but not >0 (after).
        foreach (JapaneseAccentState prev in new[] { start0, cont0Before })
        {
            Assert.True(prev.CanTransitionTo(cont0Before));
            Assert.True(prev.CanTransitionTo(cont1));
            Assert.False(prev.CanTransitionTo(cont0After));
        }

        // After down-pitch (^1, >1, or >0 after down-pitch): can only continue the
        // phrase with >0 (after), not >0 (before) or >1.
        foreach (JapaneseAccentState prev in new[] { start1, cont1, cont0After })
        {
            Assert.True(prev.CanTransitionTo(cont0After));
            Assert.False(prev.CanTransitionTo(cont0Before));
            Assert.False(prev.CanTransitionTo(cont1));
        }
    }

    [Fact]
    public void FormatDescription()
    {
        Assert.Equal("null", JapaneseAccentState.Null().FormatDescription());
        Assert.Equal("after", JapaneseAccentState.AfterDownPitch().FormatDescription());

        Assert.Equal("0", new JapaneseAccentState(false, 0).FormatDescription());
        Assert.Equal("1", new JapaneseAccentState(false, 1).FormatDescription());
        Assert.Equal("2", new JapaneseAccentState(false, 2).FormatDescription());

        Assert.Equal("^0", new JapaneseAccentState(true, 0).FormatDescription());
        Assert.Equal("^1", new JapaneseAccentState(true, 1).FormatDescription());
        Assert.Equal("^2", new JapaneseAccentState(true, 2).FormatDescription());
    }
}
