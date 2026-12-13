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

// C# port of mecari/semiotic/japanese_populate_times_test.cc.
//
// C++ loads the genrule output time_zone_data_ja_jp.bin; here the same data is
// built from the embedded sources (`TimeZoneData.DefaultJaJp`).

using Mecari.Semiotic;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.Semiotic;

public sealed class JapanesePopulateTimesTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static string Run(string text)
    {
        var lattice = new Lattice();
        lattice.SetText(text);
        var semioticPopulator = SemioticLatticePopulator.Create(lattice, PronType.Prons);
        JapanesePopulateTimes.PopulateTimes(TimeZoneData.DefaultJaJp, JapaneseNumericSpans.FindNumericSpans(lattice.Text),
                                            semioticPopulator);
        semioticPopulator.Finish();
        return lattice.DebugString();
    }

    [Fact]
    public void BasicTest()
    {
        Assert.Equal(
            "15:30 じゅー_1 ご_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 5 UNK TIME_OF_DAY_24\n" +
            "15:30 ごご_1 さん_0 じ_0 さん_0 じゅっ_0 ぷん_0 0 5 UNK" +
            " TIME_OF_DAY_12\n",
            Run("15:30"));
    }

    [Fact]
    public void SupportsLatinPeriodAMPrefix()
    {
        Assert.Equal("AM 2:30 ごぜん_1 に_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 7 UNK" +
                     " TIME_OF_DAY_12\n",
                     Run("AM 2:30"));
    }

    [Fact]
    public void SupportsLatinPeriodPMPrefix()
    {
        Assert.Equal("PM 2:30 ごご_1 に_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 7 UNK" +
                     " TIME_OF_DAY_12\n",
                     Run("PM 2:30"));
    }

    [Fact]
    public void SupportsLatinPeriodAMSuffix()
    {
        Assert.Equal("2:30 AM ごぜん_1 に_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 7 UNK" +
                     " TIME_OF_DAY_12\n",
                     Run("2:30 AM"));
    }

    [Fact]
    public void SupportsLatinPeriodPMSuffix()
    {
        Assert.Equal("2:30 PM ごご_1 に_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 7 UNK" +
                     " TIME_OF_DAY_12\n",
                     Run("2:30 PM"));
    }

    [Fact]
    public void Supports24hWithLatinPeriodPMSuffix()
    {
        Assert.Equal("14:30 PM ごご_1 に_1 じ_0 さん_0 じゅっ_0 ぷん_0 0 8 UNK" +
                     " TIME_OF_DAY_12\n",
                     Run("14:30 PM"));
    }

    [Fact]
    public void AvoidsRedundant12h()
    {
        Assert.Equal("12:30 じゅー_1 に_1 じ_0 さん_0 じゅっ_0 ぷん_0 2 7 UNK" +
                     " TIME_OF_DAY_24\n",
                     Run("ごご12:30"));
    }

    [Fact]
    public void SupportsHoursLargerThan24()
    {
        Assert.Equal("26:00 に_1 じゅー_1 ろく_2 じ_0 0 5 UNK TIME_OF_DAY_24\n" +
                     "26:00 ごぜん_1 に_1 じ_0 0 5 UNK TIME_OF_DAY_12\n",
                     Run("26:00"));
    }

    [Fact]
    public void Seconds()
    {
        Assert.Equal("22:59:11 に_1 じゅー_1 に_1 じ_0 ご_1 じゅー_1 きゅー_1 ふん_0" +
                     " じゅー_1 いち_2 びょー_1 0 8 UNK TIME_OF_DAY_24\n" +
                     "22:59:11 ごご_1 じゅー_1 じ_0 ご_1 じゅー_1 きゅー_1 ふん_0" +
                     " じゅー_1 いち_2 びょー_1 0 8 UNK TIME_OF_DAY_12\n",
                     Run("22:59:11"));
    }

    [Fact]
    public void SecondsWithDot()
    {
        Assert.Equal("22:59.11 に_1 じゅー_1 に_1 じ_0 ご_1 じゅー_1 きゅー_1 ふん_0" +
                     " じゅー_1 いち_2 びょー_1 0 8 UNK TIME_OF_DAY_24\n" +
                     "22:59.11 ごご_1 じゅー_1 じ_0 ご_1 じゅー_1 きゅー_1 ふん_0" +
                     " じゅー_1 いち_2 びょー_1 0 8 UNK TIME_OF_DAY_12\n",
                     Run("22:59.11"));
    }

    [Fact]
    public void TimeZoneJST()
    {
        Assert.Equal("12:30 JST にほん_2 ひょーじゅんじ_3 じゅー_1 に_1 じ_0 さん_0" +
                     " じゅっ_0 ぷん_0 0 9 UNK TIME_OF_DAY_24\n",
                     Run("12:30 JST"));
    }

    [Fact]
    public void TimeZoneGmtPlusOne()
    {
        Assert.Equal(
            "12:30 GMT+1 ぐりにっじ_3 ひょーじゅんじ_3 ぷらす_0 いち_2 じゅー_1 に_1" +
            " じ_0 さん_0 じゅっ_0 ぷん_0 0 11 UNK TIME_OF_DAY_24\n",
            Run("12:30 GMT+1"));
    }

    [Fact]
    public void ColonBefore()
    {
        Assert.Equal("12:00 じゅー_1 に_1 じ_0 5 10 UNK TIME_OF_DAY_24\n" +
                     "12:00 ごぜん_1 じゅー_1 に_1 じ_0 5 10 UNK TIME_OF_DAY_12\n",
                     Run("Time:12:00"));
    }

    [Fact]
    public void DigitAndColonBefore()
    {
        Assert.Equal("", Run("99:10:10"));
    }
}
