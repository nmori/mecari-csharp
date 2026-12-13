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

// C# port of mecari/semiotic/japanese_populate_base_prefixed_digits_test.cc.

using Mecari.Semiotic;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.Semiotic;

public sealed class JapanesePopulateBasePrefixedDigitsTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static string Run(string text, PronType pronType = PronType.Prons)
    {
        var lattice = new Lattice();
        lattice.SetText(text);
        var semioticPopulator = SemioticLatticePopulator.Create(lattice, pronType);
        JapanesePopulateBasePrefixedDigits.PopulateBasePrefixedDigits(
            JapaneseNumericSpans.FindNumericSpans(lattice.Text), semioticPopulator);
        semioticPopulator.Finish();
        return lattice.DebugString();
    }

    [Fact]
    public void Binary()
    {
        Assert.Equal("0b1011 に_0 しんすー_0 いち_2 ぜろ_1 いち_2 いち_2 0 6 UNK" +
                     " BASE_PREFIXED_DIGITS\n",
                     Run("0b1011"));
    }

    [Fact]
    public void BinaryOutOfRange()
    {
        Assert.Empty(Run("0b123"));
    }

    [Fact]
    public void BinaryDecimal()
    {
        Assert.Empty(Run("1.0b1"));
    }

    [Fact]
    public void Octal()
    {
        Assert.Equal("0o01713 はっ_0 しんすー_0 ぜろ_1 いち_2 なな_1 いち_2 さん_0 0 7" +
                     " UNK BASE_PREFIXED_DIGITS\n",
                     Run("0o01713"));
    }

    [Fact]
    public void OctalOutOfRange()
    {
        Assert.Empty(Run("0o789"));
    }

    [Fact]
    public void Hexadecimal()
    {
        Assert.Equal("0x3fe1 じゅーろく_0 しんすー_0 さん_0 えふ_1 いー_1 いち_2 0 6" +
                     " UNK BASE_PREFIXED_DIGITS\n",
                     Run("0x3fe1"));
    }

    [Fact]
    public void HexadecimalLettersOnly()
    {
        Assert.Equal("0xFF じゅーろく_0 しんすー_0 えふ_1 えふ_1 0 4" +
                     " UNK BASE_PREFIXED_DIGITS\n",
                     Run("0xFF"));
    }

    [Fact]
    public void HexadecimalOutOfRange()
    {
        Assert.Empty(Run("0xFGH"));
    }

    [Fact]
    public void DisallowedContext()
    {
        Assert.Empty(Run("0xFF0xFF"));
    }
}
