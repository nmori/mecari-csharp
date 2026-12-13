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


// C# port of mecari/pron_converter/convert_to_tenji_reading_test.cc.

using Mecari.PronConverter;
using static Mecari.PronConverter.ConvertToTenjiReadingUtil;

namespace Mecari.Tests.PronConverter;

public class ConvertToTenjiReadingTest
{
    [Fact]
    public void Basic()
    {
        Assert.Equal("とーきょー", ConvertToTenjiReading("とうきょう", "とーきょー"));
        Assert.Equal("へいせい", ConvertToTenjiReading("へいせい", "へーせー"));
        Assert.Equal("おおきい", ConvertToTenjiReading("おおきい", "おーきー"));
        Assert.Equal("じょおー", ConvertToTenjiReading("じょおう", "じょおー"));
        Assert.Equal("おとーさん", ConvertToTenjiReading("おとうさん", "おとーさん"));
        Assert.Equal("おねえさん", ConvertToTenjiReading("おねえさん", "おねーさん"));
        Assert.Equal("いう", ConvertToTenjiReading("いう", "ゆー"));
        Assert.Equal("おもう", ConvertToTenjiReading("おもう", "おもう"));
    }
}

public class PreserveArchaicWiWeTest
{
    private static byte[] MakeTestPronAlignerDataBuffer() =>
        PronAlignerTestData.MakeFlatBuffer([
            ("ゑ", "え", 0), ("び", "び", 0), ("す", "す", 0), ("う", "う", 0),
            ("ゐ", "い", 0), ("き", "き", 0), ("ー", "ー", 0), ("ウ", "う", 0),
            ("ヰ", "い", 0), ("ス", "す", 0), ("キ", "き", 0),
        ]);

    [Fact]
    public void Basic()
    {
        byte[] fbb = MakeTestPronAlignerDataBuffer();
        PronAlignerData alignerData = PronAlignerData.FromFlatBuffer(fbb);
        {
            string pron = "えびす";
            PreserveArchaicWiWe(alignerData, "ゑびす", ref pron);
            Assert.Equal("ゑびす", pron);
        }
        {
            string pron = "ういすきー";
            PreserveArchaicWiWe(alignerData, "うゐすきー", ref pron);
            Assert.Equal("うゐすきー", pron);
        }
        {
            string pron = "ういすきー";
            PreserveArchaicWiWe(alignerData, "ウヰスキー", ref pron);
            Assert.Equal("うゐすきー", pron);
        }
    }
}
