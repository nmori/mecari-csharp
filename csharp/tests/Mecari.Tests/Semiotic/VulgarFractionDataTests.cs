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


// C# port of mecari/semiotic/vulgar_fraction_data_test.cc.

using System.Text;
using Mecari.Semiotic;

namespace Mecari.Tests.Semiotic;

public sealed class VulgarFractionDataTest
{
    private static (int, int)? Get(string input)
    {
        VulgarFractionValue? result = VulgarFractionData.GetVulgarFractionValue(Encoding.UTF8.GetBytes(input));
        if (!result.HasValue) return null;
        return (result.Value.Numerator, result.Value.Denominator);
    }

    private static (int, int)? Frac(int num, int denom) => (num, denom);

    [Fact]
    public void GetVulgarFractionValue()
    {
        Assert.Equal(Frac(1, 4), Get("¼"));
        Assert.Equal(Frac(1, 2), Get("½"));
        Assert.Equal(Frac(3, 4), Get("¾"));
        Assert.Equal(Frac(1, 7), Get("⅐"));
        Assert.Equal(Frac(1, 9), Get("⅑"));
        Assert.Equal(Frac(1, 10), Get("⅒"));
        Assert.Equal(Frac(1, 3), Get("⅓"));
        Assert.Equal(Frac(2, 3), Get("⅔"));
        Assert.Equal(Frac(1, 5), Get("⅕"));
        Assert.Equal(Frac(2, 5), Get("⅖"));
        Assert.Equal(Frac(3, 5), Get("⅗"));
        Assert.Equal(Frac(4, 5), Get("⅘"));
        Assert.Equal(Frac(1, 6), Get("⅙"));
        Assert.Equal(Frac(5, 6), Get("⅚"));
        Assert.Equal(Frac(1, 8), Get("⅛"));
        Assert.Equal(Frac(3, 8), Get("⅜"));
        Assert.Equal(Frac(5, 8), Get("⅝"));
        Assert.Equal(Frac(7, 8), Get("⅞"));
    }
}
