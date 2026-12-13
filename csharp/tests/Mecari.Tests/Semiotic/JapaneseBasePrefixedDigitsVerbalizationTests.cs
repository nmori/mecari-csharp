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


// C# port of mecari/semiotic/japanese_base_prefixed_digits_verbalization_test.cc.

using Mecari.Deps.Abseil;
using static Mecari.Semiotic.JapaneseBasePrefixedDigitsVerbalization;
using static Mecari.Tests.Semiotic.Testing.ReadingsMatcher;

namespace Mecari.Tests.Semiotic;

public sealed class VerbalizeBasePrefixedBinaryDigitsTest
{
    [Fact]
    public void BasicProns()
    {
        Assert.Equal(new[] { "に", "しんすう", "ぜろ", "いち", "いち", "ぜろ" },
                     Readings(VerbalizeBasePrefixedBinaryDigits([0, 1, 1, 0], PronType.Readings)));
    }

    [Fact]
    public void BasicReadings()
    {
        Assert.Equal(new[] { "に", "しんすー", "ぜろ", "いち", "いち", "ぜろ" },
                     Readings(VerbalizeBasePrefixedBinaryDigits([0, 1, 1, 0], PronType.Prons)));
    }

    [Fact]
    public void InvalidEmpty()
    {
        Assert.ThrowsAny<StatusException>(() => VerbalizeBasePrefixedBinaryDigits([], PronType.Readings));
    }

    [Fact]
    public void InvalidOutOfRange()
    {
        Assert.ThrowsAny<StatusException>(() => VerbalizeBasePrefixedBinaryDigits([2], PronType.Readings));
    }
}

public sealed class VerbalizeBasePrefixedOctalDigitsTest
{
    [Fact]
    public void BasicProns()
    {
        Assert.Equal(new[] { "はっ", "しんすう", "いち", "にー", "さん", "なな" },
                     Readings(VerbalizeBasePrefixedOctalDigits([1, 2, 3, 7], PronType.Readings)));
    }

    [Fact]
    public void BasicReadings()
    {
        Assert.Equal(new[] { "はっ", "しんすー", "いち", "にー", "さん", "なな" },
                     Readings(VerbalizeBasePrefixedOctalDigits([1, 2, 3, 7], PronType.Prons)));
    }

    [Fact]
    public void InvalidEmpty()
    {
        Assert.ThrowsAny<StatusException>(() => VerbalizeBasePrefixedOctalDigits([], PronType.Readings));
    }

    [Fact]
    public void InvalidOutOfRange()
    {
        Assert.ThrowsAny<StatusException>(() => VerbalizeBasePrefixedOctalDigits([8], PronType.Readings));
    }
}

public sealed class VerbalizeBasePrefixedHexadecimalDigitsTest
{
    [Fact]
    public void BasicProns()
    {
        Assert.Equal(new[] { "じゅうろく", "しんすう", "ぜろ", "えー", "いち", "えふ" },
                     Readings(VerbalizeBasePrefixedHexadecimalDigits("0A1F"u8, PronType.Readings)));
    }

    [Fact]
    public void BasicReadings()
    {
        Assert.Equal(new[] { "じゅーろく", "しんすー", "ぜろ", "えー", "いち", "えふ" },
                     Readings(VerbalizeBasePrefixedHexadecimalDigits("0a1f"u8, PronType.Prons)));
    }

    [Fact]
    public void InvalidEmpty()
    {
        Assert.ThrowsAny<StatusException>(() => VerbalizeBasePrefixedHexadecimalDigits(""u8, PronType.Readings));
    }

    [Fact]
    public void InvalidOutOfRange()
    {
        Assert.ThrowsAny<StatusException>(() => VerbalizeBasePrefixedHexadecimalDigits("G"u8, PronType.Readings));
    }
}
