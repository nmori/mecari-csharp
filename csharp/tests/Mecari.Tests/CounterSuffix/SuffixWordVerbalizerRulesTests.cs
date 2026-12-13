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


// C# port of mecari/counter_suffix/suffix_word_verbalizer_rules_test.cc.

using static Mecari.CounterSuffix.SuffixWordVerbalizerRulesUtil;
using GeneralCategory = global::mecari.counter_suffix.GeneralCategory;

namespace Mecari.Tests.CounterSuffix;

public class GetGeneralCounterCategoryTest
{
    [Fact]
    public void Default6()
    {
        Assert.Equal(GeneralCategory.DEFAULT_6, GetGeneralCounterCategory("パーセント"u8, "ぱーせんと"u8));
        Assert.Equal(GeneralCategory.DEFAULT_6, GetGeneralCounterCategory("%"u8, "ぱーせんと"u8));
    }

    [Fact]
    public void Default7()
    {
        Assert.Equal(GeneralCategory.DEFAULT_7, GetGeneralCounterCategory("ヶ月"u8, "かげつ"u8));
        Assert.Equal(GeneralCategory.DEFAULT_7, GetGeneralCounterCategory("ヶ国"u8, "かこく"u8));
        Assert.Equal(GeneralCategory.DEFAULT_7, GetGeneralCounterCategory("カ国"u8, "かこく"u8));
        Assert.Equal(GeneralCategory.DEFAULT_7, GetGeneralCounterCategory("ケ国"u8, "かこく"u8));
        Assert.Equal(GeneralCategory.DEFAULT_7, GetGeneralCounterCategory("ヵ年"u8, "かねん"u8));
    }

    [Fact]
    public void Default8()
    {
        Assert.Equal(GeneralCategory.DEFAULT_8, GetGeneralCounterCategory("チーム"u8, "ちーむ"u8));

        Assert.Equal(GeneralCategory.DEFAULT_8, GetGeneralCounterCategory("棟"u8, "とー"u8));
    }

    [Fact]
    public void Nano()
    {
        Assert.Equal(GeneralCategory.NONE, GetGeneralCounterCategory("ナノ"u8, "なの"u8));
        Assert.Equal(GeneralCategory.NONE, GetGeneralCounterCategory("nK"u8, "なのけるびん"u8));
    }

    [Fact]
    public void KaiFloor()
    {
        Assert.Equal(GeneralCategory.KAI_FLOOR, GetGeneralCounterCategory("階"u8, "かい"u8));
        Assert.Equal(GeneralCategory.KAI_FLOOR, GetGeneralCounterCategory("F"u8, "かい"u8));
    }
}
