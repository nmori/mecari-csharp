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


// C# port of mecari/semiotic/japanese_monetary_data/japanese_monetary_data_test.cc.
//
// The C++ test reads the genrule-built japanese_monetary_data.bin; the C#
// port builds the same buffer at runtime from the embedded source data.

using System.Text;
using Mecari.Semiotic;
using MonetaryData = Mecari.Semiotic.JapaneseMonetaryData;

namespace Mecari.Tests.Semiotic.JapaneseMonetaryDataTests;

public sealed class JapaneseMonetaryDataTest
{
    private static MonetaryData GetData() => new(MonetaryData.GetDefaultDataBuffer());

    private static MonetaryData.SymbolInfo? FindBySymbol(string symbol) =>
        GetData().FindBySymbol(Encoding.UTF8.GetBytes(symbol));

    private static string Str(ReadOnlySpan<byte> s) => Encoding.UTF8.GetString(s);

    [Fact]
    public void SymbolCaseVariants()
    {
        Assert.True(FindBySymbol("CUC$").HasValue);
        Assert.True(FindBySymbol("Cuc$").HasValue);
        Assert.True(FindBySymbol("$AU").HasValue);
        Assert.True(FindBySymbol("$Au").HasValue);
        Assert.True(FindBySymbol("$au").HasValue);
        Assert.True(FindBySymbol("KČ").HasValue);
        Assert.True(FindBySymbol("Zł").HasValue);
        Assert.True(FindBySymbol("S/.").HasValue);
        Assert.True(FindBySymbol("TK.").HasValue);
        Assert.True(FindBySymbol("Tk.").HasValue);
        Assert.True(FindBySymbol("USD").HasValue);
        Assert.True(FindBySymbol("Usd").HasValue);
        Assert.True(FindBySymbol("usd").HasValue);
        Assert.True(FindBySymbol("£E").HasValue);
    }

    [Fact]
    public void FindBySymbolTest()
    {
        Assert.True(FindBySymbol("USD").HasValue);
        Assert.True(FindBySymbol("€").HasValue);
        Assert.True(FindBySymbol("usd").HasValue);
        Assert.False(FindBySymbol("not a known symbol").HasValue);
    }

    [Fact]
    public void FindByIsoCode()
    {
        Assert.NotNull(GetData().FindByIso4217Code("USD"u8));

        Assert.Null(GetData().FindByIso4217Code("€"u8));
        Assert.Null(GetData().FindByIso4217Code("usd"u8));
    }

    [Fact]
    public void CurrencyInfo_GBP_EI()
    {
        MonetaryData.SymbolInfo? info = FindBySymbol("GBP_EI");
        Assert.True(info.HasValue);
        Assert.Equal("iso4217_code=GBP_EI subunit_type=HUNDRED " +
                     "unit_pron_with_country=えー_1 ぽんど_1 " +
                     "unit_pron_without_country=ぽんど_1 " +
                     "subunit_pron_with_country= subunit_pron_without_country=ぺんす_1",
                     MonetaryData.CurrencyInfoToString(info.Value.CurrencyInfo));
    }

    [Fact]
    public void CurrencyInfo_USD()
    {
        MonetaryData.SymbolInfo? info = FindBySymbol("USD");
        Assert.True(info.HasValue);
        Assert.Equal("iso4217_code=USD subunit_type=HUNDRED " +
                     "unit_pron_with_country=あめりかどる_5 unit_pron_without_country=どる_1 " +
                     "subunit_pron_with_country= subunit_pron_without_country=せんと_0",
                     MonetaryData.CurrencyInfoToString(info.Value.CurrencyInfo));
    }

    [Fact]
    public void CurrencyInfo_BHD()
    {
        MonetaryData.SymbolInfo? info = FindBySymbol("BHD");
        Assert.True(info.HasValue);
        Assert.Equal("iso4217_code=BHD subunit_type=THOUSAND " +
                     "unit_pron_with_country= unit_pron_without_country=でぃなーる " +
                     "subunit_pron_with_country= subunit_pron_without_country=ふぃるす",
                     MonetaryData.CurrencyInfoToString(info.Value.CurrencyInfo));
    }

    [Fact]
    public void CurrencyInfo_MRU()
    {
        MonetaryData.SymbolInfo? info = FindBySymbol("MRU");
        Assert.True(info.HasValue);
        Assert.Equal("iso4217_code=MRU subunit_type=FIVE unit_pron_with_country= " +
                     "unit_pron_without_country=うぎあ subunit_pron_with_country= " +
                     "subunit_pron_without_country=こうむ",
                     MonetaryData.CurrencyInfoToString(info.Value.CurrencyInfo));
    }

    [Fact]
    public void CurrencyInfo_XAU()
    {
        MonetaryData.SymbolInfo? info = FindBySymbol("XAU");
        Assert.True(info.HasValue);
        Assert.Equal("iso4217_code=XAU subunit_type=NONE unit_pron_with_country= " +
                     "unit_pron_without_country=ぎん subunit_pron_with_country= " +
                     "subunit_pron_without_country=ひゃくぶんのいちぐらむ",
                     MonetaryData.CurrencyInfoToString(info.Value.CurrencyInfo));
    }

    [Fact]
    public void LongestSymbolPrefix()
    {
        MonetaryData.SymbolInfo? info = GetData().LongestSymbolPrefix("US$300"u8.ToArray());
        Assert.True(info.HasValue);
        Assert.Equal("US$", Str(info.Value.Symbol.Span));
        Assert.Equal("USD", Str(MonetaryData.Iso4217Code(info.Value.CurrencyInfo)));
    }

    [Fact]
    public void LongestSymbolSuffix()
    {
        MonetaryData.SymbolInfo? info = GetData().LongestSymbolSuffix("This is 300 US$"u8.ToArray());
        Assert.True(info.HasValue);
        Assert.Equal("US$", Str(info.Value.Symbol.Span));
        Assert.Equal("USD", Str(MonetaryData.Iso4217Code(info.Value.CurrencyInfo)));
    }
}
