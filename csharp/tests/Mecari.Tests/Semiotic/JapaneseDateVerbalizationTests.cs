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


// C# port of mecari/semiotic/japanese_date_verbalization_test.cc.

using Mecari.Deps.Abseil;
using static Mecari.Semiotic.JapaneseDateVerbalization;
using static Mecari.Tests.Semiotic.Testing.ReadingsMatcher;

namespace Mecari.Tests.Semiotic;

public sealed class JapaneseDateVerbalizationTest
{
    [Fact]
    public void VerbalizeDateTest()
    {
        Assert.Equal(new[] { "にせん", "じゅー", "さん", "ねん", "いち", "がつ", "じゅー", "さん", "にち" }, Readings(VerbalizeDate(2013, 1, 13, PronType.Prons)));
        Assert.Equal(new[] { "にせん", "じゅー", "さん", "ねん", "いち", "がつ", "じゅー", "さん", "にち" }, Readings(VerbalizeDate(2013, 1, 13, PronType.Prons)));
        Assert.Equal(new[] { "じゅー", "さん", "ねん", "いち", "がつ", "じゅー", "さん", "にち" }, Readings(VerbalizeDate(13, 1, 13, PronType.Prons)));
        Assert.Equal(new[] { "せん", "きゅーひゃく", "きゅー", "じゅー", "きゅー", "ねん", "じゅー", "に", "がつ", "さん", "じゅー", "いち", "にち" }, Readings(VerbalizeDate(1999, 12, 31, PronType.Prons)));
        Assert.Equal(new[] { "にせん", "じゅー", "よ", "ねん", "いち", "がつ", "とー", "か" }, Readings(VerbalizeDate(2014, 1, 10, PronType.Prons)));
        Assert.Equal(new[] { "せん", "はっぴゃく", "に", "ねん", "いち", "がつ", "ついたち" }, Readings(VerbalizeDate(1802, 1, 1, PronType.Prons)));
        Assert.Equal(new[] { "じゅー", "よ", "ねん", "し", "がつ", "よっ", "か" }, Readings(VerbalizeDate(14, 4, 4, PronType.Prons)));
        Assert.Equal(new[] { "よ", "ねん", "しち", "がつ", "なの", "か" }, Readings(VerbalizeDate(4, 7, 7, PronType.Prons)));
    }

    [Fact]
    public void VerbalizeDateReadingsTest()
    {
        Assert.Equal(new[] { "にせん", "じゅう", "さん", "ねん", "いち", "がつ", "じゅう", "さん", "にち" }, Readings(VerbalizeDate(2013, 1, 13, PronType.Readings)));
        Assert.Equal(new[] { "せん", "きゅうひゃく", "きゅう", "じゅう", "きゅう", "ねん", "じゅう", "に", "がつ", "さん", "じゅう", "いち", "にち" }, Readings(VerbalizeDate(1999, 12, 31, PronType.Readings)));
    }

    [Fact]
    public void VerbalizeDateInvalidTest()
    {
        Assert.ThrowsAny<StatusException>(() => { VerbalizeDate(1900, 0, 1, PronType.Prons); });
        Assert.ThrowsAny<StatusException>(() => { VerbalizeDate(1900, 13, 1, PronType.Prons); });
        Assert.ThrowsAny<StatusException>(() => { VerbalizeDate(1900, 1, 0, PronType.Prons); });
        Assert.ThrowsAny<StatusException>(() => { VerbalizeDate(1900, 1, 32, PronType.Prons); });
    }

}
