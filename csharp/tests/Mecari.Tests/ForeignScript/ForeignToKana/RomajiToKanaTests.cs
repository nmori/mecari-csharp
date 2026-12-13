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

// C# port of mecari/foreign_script/foreign_to_kana/romaji_to_kana_test.cc.

using Mecari.Deps.Abseil;
using static Mecari.ForeignScript.ForeignToKana.RomajiToKana;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

public sealed class RomajiToKanaTest
{
    private static void AssertRoundTrips(string hiragana) => RoundTripUtil.AssertRoundTrips(hiragana);

    [Fact]
    public void NormalRomaji()
    {
        Assert.Equal("さくら", RomajiToHiragana("sakura"));
    }

    [Fact]
    public void Macrons()
    {
        Assert.Equal("あー", RomajiToHiragana("a-"));
        Assert.Equal("かー", RomajiToHiragana("ka-"));
    }

    [Fact]
    public void Gemination()
    {
        Assert.Equal("かっぱ", RomajiToHiragana("kappa"));
    }

    [Fact]
    public void EndOfWordGemination()
    {
        Assert.Equal("かっ", RomajiToHiragana("ka'"));
    }

    [Fact]
    public void ThiConversion()
    {
        Assert.Equal("あくてぃぶ", RomajiToHiragana("akuthibu"));
    }

    [Fact]
    public void TrailingNDot()
    {
        Assert.Equal("じょいん", RomajiToHiragana("join."));
    }

    [Fact]
    public void SeparatorNDot()
    {
        Assert.Equal("じょいんあらいぶ", RomajiToHiragana("join.araibu"));
    }

    [Fact]
    public void ZwiConversion()
    {
        Assert.Equal("ずぃ", RomajiToHiragana("zwi"));
    }

    [Fact]
    public void RoundTrip()
    {
        AssertRoundTrips("おん");
        AssertRoundTrips("あったか");
        AssertRoundTrips("じょいんあらいぶ");
        AssertRoundTrips("ろぅ");
        AssertRoundTrips("あいてぃー");
    }

    [Fact]
    public void Failure()
    {
        Assert.Throws<StatusException>(void () => RomajiToHiragana("xyz"));
    }
}

public sealed class CanConvertRomajiToHiraganaTest
{
    [Fact]
    public void ValidInputs()
    {
        Assert.True(CanConvertRomajiToHiragana("sakura"));
        Assert.True(CanConvertRomajiToHiragana("a-"));
        Assert.True(CanConvertRomajiToHiragana("kappa"));
        Assert.True(CanConvertRomajiToHiragana("ka'"));
        Assert.True(CanConvertRomajiToHiragana("akuthibu"));
        Assert.True(CanConvertRomajiToHiragana("join."));
        Assert.True(CanConvertRomajiToHiragana("join.araibu"));
        Assert.True(CanConvertRomajiToHiragana("zwi"));
    }

    [Fact]
    public void InvalidInputs()
    {
        Assert.False(CanConvertRomajiToHiragana("xyz"));
        Assert.False(CanConvertRomajiToHiragana("q"));
    }

    [Fact]
    public void AgreesWithRomajiToHiragana()
    {
        foreach (string romaji in new[] { "sakura", "a-", "kappa", "ka'", "join.", "join.araibu", "zwi", "xyz", "q" })
        {
            bool ok = TryRomajiToHiragana(System.Text.Encoding.UTF8.GetBytes(romaji)) != null;
            Assert.True(CanConvertRomajiToHiragana(romaji) == ok, $"Mismatch for: {romaji}");
        }
    }
}
