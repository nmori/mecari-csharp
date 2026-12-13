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

// C# port of mecari/semiotic/japanese_populate_dates_test.cc.

using Mecari.Semiotic;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.Semiotic;

public sealed class JapanesePopulateDatesTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static void PopulateDates(Lattice lattice, PronType pronType = PronType.Prons)
    {
        var semioticPopulator = SemioticLatticePopulator.Create(lattice, pronType);
        JapanesePopulateDates.PopulateDates(JapaneseNumericSpans.FindNumericSpans(lattice.Text), semioticPopulator);
        semioticPopulator.Finish();
    }

    private static string Run(string text)
    {
        var lattice = new Lattice();
        lattice.SetText(text);
        PopulateDates(lattice);
        return lattice.DebugString();
    }

    [Fact]
    public void AllFormats()
    {
        Assert.Equal(
            "09/10/11 きゅー_1 ねん_0 じゅー_1 がつ_0 じゅー_0 いち_0 にち_0 0 8 UNK" +
            " DATE_YMD\n" +
            "09/10/11 じゅー_1 いち_2 ねん_0 じゅー_1 がつ_0 ここの_0 か_0 0 8 UNK" +
            " DATE_DMY\n" +
            "09/10/11 じゅー_1 いち_2 ねん_0 く_1 がつ_0 とー_0 か_0 0 8 UNK" +
            " DATE_MDY\n",
            Run("09/10/11"));
    }

    [Fact]
    public void RegnalYMD()
    {
        Assert.Equal(
            "大11-10-09 たいしょー_0 じゅー_1 いち_2 ねん_0 じゅー_1 がつ_0 ここの_0 " +
            "か_0 0 9 UNK" +
            " DATE_RYMD\n",
            Run("大11-10-09"));
    }

    [Fact]
    public void RegnalYMDWithSingleDigitYear()
    {
        Assert.Equal(
            "H8.01.02 へーせー_1 はち_2 ねん_0 いち_2 がつ_0 ふつ_1 か_0 0 8 UNK" +
            " DATE_RYMD\n",
            Run("H8.01.02"));
    }

    [Fact]
    public void RegnalYMDJaSingleDigits()
    {
        Assert.Equal(
            "昭6.1.1 しょーわ_0 ろく_2 ねん_0 いち_2 がつ_0 ついたち_4 0 6 UNK" +
            " DATE_RYMD\n",
            Run("昭6.1.1"));
    }

    [Fact]
    public void ConsecutiveRegnalEras()
    {
        Assert.Equal(
            "明1.02.03 めーじ_1 いち_2 ねん_0 に_1 がつ_0 みっ_0 か_0 0 8 UNK " +
            "DATE_RYMD\n" +
            "明10.10.10 めーじ_1 じゅー_1 ねん_0 じゅー_1 がつ_0 とー_0 か_0 8 17 " +
            "UNK DATE_RYMD\n",
            Run("明1.02.03明10.10.10"));
    }

    [Fact]
    public void NonRegnalYMD_LeftContextIsLatin()
    {
        Assert.Equal(
            "8.01.02 に_1 ねん_0 いち_2 がつ_0 よー_0 か_0 2 9 UNK" +
            " DATE_DMY\n" +
            "8.01.02 に_1 ねん_0 はち_2 がつ_0 ついたち_4 2 9 UNK" +
            " DATE_MDY\n",
            Run("HH8.01.02"));
    }

    [Fact]
    public void AllFormats_RepeatedDigits()
    {
        Assert.Equal(
            "09/09/09 きゅー_1 ねん_0 く_1 がつ_0 ここの_0 か_0 0 8 UNK" +
            " DATE_YMD\n" +
            "09/09/09 きゅー_1 ねん_0 く_1 がつ_0 ここの_0 か_0 0 8 UNK" +
            " DATE_DMY\n" +
            "09/09/09 きゅー_1 ねん_0 く_1 がつ_0 ここの_0 か_0 0 8 UNK" +
            " DATE_MDY\n",
            Run("09/09/09"));
    }

    [Fact]
    public void YearMDOrDM()
    {
        Assert.Equal(
            "2018/01/02 にせん_2 じゅー_1 はち_2 ねん_0 いち_2 がつ_0 ふつ_1 か_0" +
            " 0 10 UNK DATE_YMD\n",
            Run("2018/01/02"));
    }

    [Fact]
    public void NonDate_TwoDigitYearMonth()
    {
        Assert.Equal("", Run("51/02"));
    }

    [Fact]
    public void FourDigitYearMonth()
    {
        Assert.Equal(
            "1951/02 せん_1 きゅーひゃく_1 ご_1 じゅー_1 いち_2 ねん_0 に_1 がつ_0" +
            " 0 7 UNK DATE_YM\n",
            Run("1951/02"));
    }

    [Fact]
    public void MonthDay()
    {
        Assert.Equal(
            "01/20 いち_2 がつ_0 はつか_0 0 5 UNK DATE_MD\n" +
            "01/20 に_1 じゅー_1 ねん_0 いち_2 がつ_0 0 5 UNK DATE_MY\n",
            Run("01/20"));
    }

    [Fact]
    public void MonthDaySingleDigits()
    {
        Assert.Equal("1/4 いち_2 がつ_0 よっ_0 か_0 0 3 UNK DATE_MD\n", Run("1/4"));
    }

    [Fact]
    public void DayMonth()
    {
        Assert.Equal("20.05 ご_1 がつ_0 はつか_0 0 5 UNK DATE_DM\n", Run("20.05"));
    }

    [Fact]
    public void Date_SeparatorContext()
    {
        Assert.Equal("20/05 ご_1 がつ_0 はつか_0 1 6 UNK DATE_DM\n", Run("/20/05/"));
    }

    [Fact]
    public void NonDate_SeparatorContextWithNum()
    {
        Assert.Equal("", Run("1/20/05/2"));
    }

    [Fact]
    public void TwoPartDate_MixedSeparators()
    {
        Assert.Equal("27/05 ご_1 がつ_0 に_0 じゅー_0 しち_0 にち_0 0 5 UNK DATE_DM\n", Run("27/05-23:00"));
    }

    [Fact]
    public void NonDate_ColonNumberContext()
    {
        Assert.Equal("", Run("19:00-20:00"));
    }

    [Fact]
    public void NonDate_AllSingleDigits()
    {
        Assert.Equal("", Run("1/2/3"));
    }

    [Fact]
    public void YearsList()
    {
        Assert.Equal(
            "1962、1967、1972、1980 せん_1 きゅーひゃく_1 ろく_2 じゅー_1 に_1 " +
            "sil-s せん_1 きゅーひゃく_1 ろく_2 じゅー_1 なな_1 sil-s せん_1 " +
            "きゅーひゃく_1 なな_1 じゅー_1 に_1 sil-s せん_1 きゅーひゃく_1 " +
            "はち_2 じゅー_1 0 19 UNK YEARS_LIST\n",
            Run("1962、1967、1972、1980"));
    }
}
