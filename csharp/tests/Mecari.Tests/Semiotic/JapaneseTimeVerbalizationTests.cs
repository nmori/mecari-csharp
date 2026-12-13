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


// C# port of mecari/semiotic/japanese_time_verbalization_test.cc.

using Mecari.Semiotic;
using static Mecari.Semiotic.JapaneseTimeVerbalization;
using static Mecari.Tests.Semiotic.Testing.ReadingsMatcher;

namespace Mecari.Tests.Semiotic;

public sealed class JapaneseTimeVerbalizationTest
{
    [Fact]
    public void JapaneseVerbalizeHoursTest()
    {
        Assert.Equal(new[] { "よ", "じ" }, Readings(VerbalizeHours(4, PronType.Prons)));
        Assert.Equal(new[] { "じゅー", "よ", "じ" }, Readings(VerbalizeHours(14, PronType.Prons)));
        Assert.Equal(new[] { "に", "じゅー", "よ", "じ" }, Readings(VerbalizeHours(24, PronType.Prons)));
        Assert.Equal(new[] { "に", "じゅう", "よ", "じ" }, Readings(VerbalizeHours(24, PronType.Readings)));
        Assert.Equal(new[] { "に", "じゅー", "はち", "じ" }, Readings(VerbalizeHours(28, PronType.Prons)));
        Assert.Equal(new[] { "さん", "じゅー", "じ" }, Readings(VerbalizeHours(30, PronType.Prons)));
    }

    [Fact]
    public void JapaneseVerbalizeMinutesTest()
    {
        Assert.Equal(new[] { "さん", "ぷん" }, Readings(VerbalizeMinutes0To60(3, PronType.Prons)));
        Assert.Equal(new[] { "よん", "ぷん" }, Readings(VerbalizeMinutes0To60(4, PronType.Prons)));
        Assert.Equal(new[] { "じゅっ", "ぷん" }, Readings(VerbalizeMinutes0To60(10, PronType.Prons)));
        Assert.Equal(new[] { "に", "じゅっ", "ぷん" }, Readings(VerbalizeMinutes0To60(20, PronType.Prons)));
        Assert.Equal(new[] { "じゅー", "よん", "ぷん" }, Readings(VerbalizeMinutes0To60(14, PronType.Prons)));
        Assert.Equal(new[] { "じゅう", "よん", "ぷん" }, Readings(VerbalizeMinutes0To60(14, PronType.Readings)));
    }

    private static List<string> VerbalizeTimeReadings(int hours, int minutes, TimeVerbalizationStyle style) =>
        Readings(VerbalizeTime(hours, minutes, null, style));

    private static List<string> Verbalize24(int hours, int minutes) =>
        VerbalizeTimeReadings(hours, minutes, TimeVerbalizationStyle.TWENTY_FOUR);

    [Fact]
    public void VerbalizeTime24hTest()
    {
        Assert.Equal(new[] { "に", "じゅー", "じ", "さん", "じゅっ", "ぷん" }, Verbalize24(20, 30));
        Assert.Equal(new[] { "いち", "じ" }, Verbalize24(1, 0));
        Assert.Equal(new[] { "に", "じ", "じゅー", "ご", "ふん" }, Verbalize24(2, 15));
        Assert.Equal(new[] { "じゅー", "に", "じ", "さん", "じゅっ", "ぷん" }, Verbalize24(12, 30));
        Assert.Equal(new[] { "じゅー", "さん", "じ", "よん", "じゅー", "ご", "ふん" }, Verbalize24(13, 45));
        Assert.Equal(new[] { "じゅー", "さん", "じ", "じゅー", "はっ", "ぷん" }, Verbalize24(13, 18));
    }

    private static List<string> Verbalize12(int hours, int minutes) =>
        VerbalizeTimeReadings(hours, minutes, TimeVerbalizationStyle.TWELVE);

    [Fact]
    public void VerbalizeTime12hTest()
    {
        Assert.Equal(new[] { "ごご", "さん", "じ", "ご", "じゅっ", "ぷん" }, Verbalize12(15, 50));
        Assert.Equal(new[] { "ごご", "じゅー", "いち", "じ", "ご", "じゅっ", "ぷん" }, Verbalize12(23, 50));
        Assert.Equal(new[] { "ごご", "はち", "じ", "さん", "じゅっ", "ぷん" }, Verbalize12(20, 30));
        Assert.Equal(new[] { "ごぜん", "いち", "じ" }, Verbalize12(1, 0));
        Assert.Equal(new[] { "ごぜん", "に", "じ", "じゅー", "ご", "ふん" }, Verbalize12(2, 15));
        Assert.Equal(new[] { "ごぜん", "じゅー", "に", "じ", "さん", "じゅっ", "ぷん" }, Verbalize12(12, 30));
        Assert.Equal(new[] { "ごご", "いち", "じ", "よん", "じゅー", "ご", "ふん" }, Verbalize12(13, 45));
        Assert.Equal(new[] { "ごご", "さん", "じ", "ご", "じゅっ", "ぷん" }, Verbalize12(15, 50));
        Assert.Equal(new[] { "ごご", "じゅー", "いち", "じ", "ご", "じゅっ", "ぷん" }, Verbalize12(23, 50));
    }
}

public sealed class VerbalizeUtcOffsetTest
{
    private static TimeZoneData.UtcOffset Offset(bool positive, uint utcHour, uint? utcMinute) =>
        new() { Surface = ReadOnlyMemory<byte>.Empty, Positive = positive, UtcHour = utcHour, UtcMinute = utcMinute };

    [Fact]
    public void Basic()
    {
        Assert.Equal(new[] { "ぷらす", "いち" },
                     Readings(VerbalizeUtcOffset(Offset(positive: true, utcHour: 1, utcMinute: null), PronType.Prons)));
    }

    [Fact]
    public void WithMinutes30()
    {
        Assert.Equal(new[] { "ぷらす", "よ", "じ", "はん" },
                     Readings(VerbalizeUtcOffset(Offset(positive: true, utcHour: 4, utcMinute: 30), PronType.Prons)));
    }

    [Fact]
    public void WithMinutes45()
    {
        Assert.Equal(new[] { "ぷらす", "に", "じ", "よん", "じゅー", "ご", "ふん" },
                     Readings(VerbalizeUtcOffset(Offset(positive: true, utcHour: 2, utcMinute: 45), PronType.Prons)));
        Assert.Equal(new[] { "ぷらす", "に", "じ", "よん", "じゅう", "ご", "ふん" },
                     Readings(VerbalizeUtcOffset(Offset(positive: true, utcHour: 2, utcMinute: 45), PronType.Readings)));
    }
}
