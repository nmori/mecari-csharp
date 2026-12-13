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


// C# port of mecari/japanese_moras_test.cc.

using System.Text;

namespace Mecari.Tests;

public class MoraIteratorTest
{
    [Fact]
    public void Basic()
    {
        byte[] input = Encoding.UTF8.GetBytes("きょうと");
        var begin = new MoraIterator(input, NonMoraHandling.OmitNonMora);
        MoraIterator it = begin;
        Assert.Equal("きょ", Encoding.UTF8.GetString(it.Current));
        MoraIterator old = it;
        it.Increment();  // it++
        Assert.True(old.IsSameAs(begin));
        Assert.False(it.IsSameAs(begin));
        Assert.Equal("う", Encoding.UTF8.GetString(it.Current));
        it.Increment();
        Assert.Equal("と", Encoding.UTF8.GetString(it.Current));
        Assert.False(it.AtEnd);
        it.Increment();
        Assert.True(it.IsSameAs(new MoraIterator()));
        Assert.True(it.AtEnd);
    }
}

public class SplitIntoMorasTest
{
    private static string Split(string str, NonMoraHandling nonMoraHandling = NonMoraHandling.OmitNonMora) =>
        string.Join(" ", JapaneseMoras.SplitIntoMoras(Encoding.UTF8.GetBytes(str), nonMoraHandling)
            .Select(m => Encoding.UTF8.GetString(m.Span)));

    [Fact]
    public void Basic()
    {
        Assert.Equal("あ い う", Split("あいう"));
        Assert.Equal("", Split(""));
        Assert.Equal("あ い う", Split("あaいbう"));
        Assert.Equal("あ a い b う", Split("あaいbう", NonMoraHandling.YieldNonMoraAsIndividualCodePoints));
        Assert.Equal("", Split("abc"));
        Assert.Equal("a b c", Split("abc", NonMoraHandling.YieldNonMoraAsIndividualCodePoints));
        Assert.Equal("abc", Split("abc", NonMoraHandling.YieldNonMoraAsContiguousSpans));
        Assert.Equal("きょ ー と", Split("きょーと"));
        Assert.Equal("きょ ー と", Split("きょーと大学"));
        Assert.Equal("きょ ー と 大 学", Split("きょーと大学", NonMoraHandling.YieldNonMoraAsIndividualCodePoints));
        Assert.Equal("きょ ー と 大学", Split("きょーと大学", NonMoraHandling.YieldNonMoraAsContiguousSpans));
        Assert.Equal("あぁ いぃ うぅ えぇ おぉ きゃ きゅ きょ", Split("あぁいぃうぅえぇおぉきゃきゅきょ"));
        Assert.Equal("し ー くゎ ー さ ー", Split("しーくゎーさー"));
        Assert.Equal("し ー くゎ さ ー", Split("しーくゎさー"));
        Assert.Equal("きょ う と", Split("きょうと"));
        Assert.Equal("ふぁ ー む", Split("ふぁーむ"));
        Assert.Equal("け ゔぃ ん", Split("けゔぃん"));
        Assert.Equal("ぐぁ", Split("ぐぁ"));
        Assert.Equal("きぉ ぅ ば", Split("きぉぅば"));
        Assert.Equal("ゔぃ っ ち", Split("ゔぃっち"));
        Assert.Equal("び っ ち", Split("びっち"));
        Assert.Equal("とぅ", Split("とぅ"));
        Assert.Equal("お ま えぇ", Split("おまえぇ"));

        // When there are no valid moras before these non-mora words,
        // do not concatenate them.
        Assert.Equal("ぁ ぃ ぅ ぇ ぉ ゃ ゅ ょ", Split("ぁぃぅぇぉゃゅょ"));
        Assert.Equal("だ い が く い ん", Split("だいがくいん"));
        Assert.Equal("か たぁ い", Split("かたぁい"));
        Assert.Equal("きゃ ぃ っ ぉ", Split("きゃぃっぉ"));
        Assert.Equal("ん ぃ", Split("んぃ"));
        Assert.Equal("くぉ ー と", Split("くぉーと"));
        Assert.Equal("ふぇ ぁ", Split("ふぇぁ"));
    }
}

public class AppendAsMorasTest
{
    [Fact]
    public void AttachesYoonToExistingPron()
    {
        // Tests attachment to the existing pron.
        List<string> results = ["ふ"];
        JapaneseMoras.AppendAsMoras("ぁ", keepAllChars: true, results);
        Assert.Equal(["ふぁ"], results);
    }

    [Fact]
    public void DoesNotAttachYoonToTerminalKana()
    {
        List<string> results = ["ん"];
        JapaneseMoras.AppendAsMoras("ぁ", keepAllChars: true, results);
        Assert.Equal(["ん", "ぁ"], results);
    }

    [Fact]
    public void DoesNotAttachYoonToNonKana()
    {
        List<string> results = ["A"];
        JapaneseMoras.AppendAsMoras("ぁ", keepAllChars: true, results);
        Assert.Equal(["A", "ぁ"], results);
    }
}

public class LengthInMoraTest
{
    [Fact]
    public void Basic()
    {
        Assert.Equal(0, JapaneseMoras.LengthInMora(""));
        Assert.Equal(1, JapaneseMoras.LengthInMora("あ"));
        Assert.Equal(1, JapaneseMoras.LengthInMora("しゃ"));
        Assert.Equal(1, JapaneseMoras.LengthInMora("ゑ"));
        Assert.Equal(1, JapaneseMoras.LengthInMora("っ"));
        Assert.Equal(1, JapaneseMoras.LengthInMora("ー"));
        Assert.Equal(2, JapaneseMoras.LengthInMora("あー"));
        Assert.Equal(2, JapaneseMoras.LengthInMora("ざっ"));
        Assert.Equal(3, JapaneseMoras.LengthInMora("しゃーぷ"));
        Assert.Equal(3, JapaneseMoras.LengthInMora("きょうと"));
        Assert.Equal(9, JapaneseMoras.LengthInMora("ぐーぐるどっとこむ"));
    }
}
