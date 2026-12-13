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


// C# port of mecari/semiotic/japanese_ratio_verbalization_test.cc.

using static Mecari.Semiotic.JapaneseRatioVerbalization;
using static Mecari.Tests.Semiotic.Testing.ReadingsMatcher;

namespace Mecari.Tests.Semiotic;

public sealed class VerbalizeRatioTest
{
    [Fact]
    public void Basic()
    {
        Assert.Equal(new[] { "じゅー", "ろく", "たい", "きゅー" }, Readings(VerbalizeRatio("16"u8, "9"u8, PronType.Prons)));
        Assert.Equal(new[] { "じゅう", "ろく", "たい", "きゅう" }, Readings(VerbalizeRatio("16"u8, "9"u8, PronType.Readings)));
    }

    [Fact]
    public void Sandhi()
    {
        Assert.Equal(new[] { "れー", "たい", "れー" }, Readings(VerbalizeRatio("0"u8, "0"u8, PronType.Prons)));
        Assert.Equal(new[] { "いっ", "たい", "いち" }, Readings(VerbalizeRatio("1"u8, "1"u8, PronType.Prons)));
        Assert.Equal(new[] { "じゅー", "いっ", "たい", "いち" }, Readings(VerbalizeRatio("11"u8, "1"u8, PronType.Prons)));
        Assert.Equal(new[] { "はち", "たい", "はち" }, Readings(VerbalizeRatio("8"u8, "8"u8, PronType.Prons)));
        Assert.Equal(new[] { "じゅっ", "たい", "じゅー" }, Readings(VerbalizeRatio("10"u8, "10"u8, PronType.Prons)));
    }
}
