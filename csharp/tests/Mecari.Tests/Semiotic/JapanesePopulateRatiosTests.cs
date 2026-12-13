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

// C# port of mecari/semiotic/japanese_populate_ratios_test.cc.

using Mecari.Semiotic;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.Semiotic;

public sealed class JapanesePopulateRatiosTest
{
    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static void PopulateRatios(Lattice lattice, PronType pronType = PronType.Prons)
    {
        var semioticPopulator = SemioticLatticePopulator.Create(lattice, pronType);
        JapanesePopulateRatios.PopulateRatios(JapaneseNumericSpans.FindNumericSpans(lattice.Text),
                                              semioticPopulator);
        semioticPopulator.Finish();
    }

    [Fact]
    public void Basic()
    {
        var lattice = new Lattice();
        lattice.SetText("1:2 16:9 4:3");
        PopulateRatios(lattice);
        Assert.Equal("1:2 いっ_2 たい_1 に_1 0 3 UNK RATIO\n" +
                     "16:9 じゅー_1 ろく_2 たい_1 きゅー_1 3 8 UNK RATIO\n" +
                     "4:3 よん_1 たい_1 さん_0 8 12 UNK RATIO\n",
                     lattice.DebugString());
    }

    [Fact]
    public void NonFractionContext()
    {
        var lattice = new Lattice();
        lattice.SetText("1:2:3 :1:2 16:54.30");
        PopulateRatios(lattice);
        Assert.Empty(lattice.DebugString());
    }
}
