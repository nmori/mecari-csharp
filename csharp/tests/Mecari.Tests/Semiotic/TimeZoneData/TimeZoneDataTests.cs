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


// C# port of mecari/semiotic/time_zone_data/time_zone_data_test.cc.
//
// The C++ test reads the genrule-built time_zone_data_ja_jp.bin; the C#
// port builds the same buffer at runtime from the embedded source data.

using System.Text;
using Mecari.Semiotic;
using Fbs = global::mecari;
using Tzd = Mecari.Semiotic.TimeZoneData;

namespace Mecari.Tests.Semiotic.TimeZoneDataTests;

public sealed class TimeZoneDataTest
{
    private static Tzd GetData() => new(Tzd.GetJaJpDataBuffer());

    private static string Str(ReadOnlyMemory<byte> s) => Encoding.UTF8.GetString(s.Span);

    private static string ToString(Fbs.TimeZoneDataBufferEntry? entry)
    {
        if (entry is null || entry.Value.VerbalizationLength == 0) return "";
        var os = new StringBuilder(entry.Value.Verbalization(0));
        for (int i = 1; i < entry.Value.VerbalizationLength; ++i)
        {
            os.Append(' ').Append(entry.Value.Verbalization(i));
        }
        return os.ToString();
    }

    private static Tzd.Match? MatchPrefix(string str) => GetData().MatchPrefix(Encoding.UTF8.GetBytes(str));

    [Fact]
    public void MatchingSymbolPrefix()
    {
        Tzd.Match? match = MatchPrefix("JST ");
        Assert.True(match.HasValue);
        Assert.Equal("JST", Str(match.Value.Matched));
        Assert.Equal("JST", Str(match.Value.Symbol));
        Assert.Equal("にほん_2 ひょーじゅんじ_3", ToString(match.Value.Entry));
    }

    [Fact]
    public void UtcOffset()
    {
        Tzd.Match? match = MatchPrefix("UTC+2");
        Assert.True(match.HasValue);
        Assert.Equal("UTC+2", Str(match.Value.Matched));
        Assert.Equal("UTC", Str(match.Value.Symbol));
        Assert.True(match.Value.UtcOffset.HasValue);
        Tzd.UtcOffset offset = match.Value.UtcOffset.Value;
        Assert.Equal("+2", Str(offset.Surface));
        Assert.True(offset.Positive);
        Assert.Equal(2u, offset.UtcHour);
        Assert.Null(offset.UtcMinute);
    }

    [Fact]
    public void UtcOffsetWithMinutes()
    {
        Tzd.Match? match = MatchPrefix("UTC+2:45");
        Assert.True(match.HasValue);
        Assert.Equal("UTC+2:45", Str(match.Value.Matched));
        Assert.Equal("UTC", Str(match.Value.Symbol));
        Assert.True(match.Value.UtcOffset.HasValue);
        Tzd.UtcOffset offset = match.Value.UtcOffset.Value;
        Assert.Equal("+2:45", Str(offset.Surface));
        Assert.True(offset.Positive);
        Assert.Equal(2u, offset.UtcHour);
        Assert.Equal(45u, offset.UtcMinute);
    }

    [Fact]
    public void UtcOffsetWithZ()
    {
        Tzd.Match? match = MatchPrefix("UTC+2:45.Z");
        Assert.True(match.HasValue);
        Assert.Equal("UTC+2:45.Z", Str(match.Value.Matched));
        Assert.Equal("UTC", Str(match.Value.Symbol));
        Assert.True(match.Value.UtcOffset.HasValue);
        Tzd.UtcOffset offset = match.Value.UtcOffset.Value;
        Assert.Equal("+2:45", Str(offset.Surface));
        Assert.True(offset.Positive);
        Assert.Equal(2u, offset.UtcHour);
        Assert.Equal(45u, offset.UtcMinute);
    }

    [Fact]
    public void Spelling()
    {
        Tzd.Match? match = MatchPrefix("JST ");
        Assert.True(match.HasValue);
        Assert.Equal("JST", Str(match.Value.Matched));
        List<PronAndLexAccent> verbalization = Tzd.GetJapaneseVerbalization(match.Value.Entry);
        Assert.Equal(2, verbalization.Count);
        Assert.Equal("日本", Str(verbalization[0].Spelling));
        Assert.Equal("標準時", Str(verbalization[1].Spelling));
    }
}
