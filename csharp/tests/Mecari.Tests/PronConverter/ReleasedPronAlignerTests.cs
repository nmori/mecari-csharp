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


// Additional tests (no C++ counterpart): exercise the released
// `mecari_pron_aligner.bin` from MECARI_MODELS_DIR. Expectations are the
// examples documented in the C++ headers and README.

using System.Text;
using Mecari.Deps.Testing;
using Mecari.OutputAnnotation;
using Mecari.PronConverter;

namespace Mecari.Tests.PronConverter;

internal static class ReleasedPronAligner
{
    private static readonly Lazy<OwnedPronAlignerData?> Data = new(() =>
    {
        string path = Path.Combine(RepoPaths.ModelsDir, "mecari_pron_aligner.bin");
        return File.Exists(path) ? PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(path) : null;
    });

    public static PronAlignerData Get()
    {
        OwnedPronAlignerData? data = Data.Value;
        Assert.SkipWhen(data is null, "mecari_pron_aligner.bin not downloaded");
        return data!.Data;
    }
}

public class ReleasedPronAlignerTest
{
    private static List<(string, string)> Align(string surface, string pron) =>
        PronAligner.GetPronAlignment(surface, pron, ReleasedPronAligner.Get()).ToStringPairs();

    [Fact]
    public void GetPronAlignment()
    {
        Assert.Equal([("東", "とう"), ("京", "きょう")], Align("東京", "とうきょう"));
        Assert.Equal([("東", "とう"), ("京", "きょー")], Align("東京", "とうきょー"));
        Assert.Equal([("武", "たけ"), ("井", "ー")], Align("武井", "たけー"));
        Assert.NotEqual(PronAligner.UnalignedCost,
                        PronAligner.GetPronAlignmentCost("東京", "とうきょう", ReleasedPronAligner.Get()));
    }

    [Fact]
    public void Unaligned()
    {
        PronAlignerData data = ReleasedPronAligner.Get();
        PronAlignment alignment = PronAligner.GetPronAlignment(
            Encoding.UTF8.GetBytes("東京"), Encoding.UTF8.GetBytes("あ"), data, out uint cost);
        Assert.Equal(PronAligner.UnalignedCost, cost);
        Assert.Equal([("東京", "あ")], alignment.ToStringPairs());
    }

    [Fact]
    public void SlicePron()
    {
        var aligner = new PronAligner(ReleasedPronAligner.Get(), "東京大学", "とうきょうだいがく");
        Assert.Equal(4, aligner.Size);
        Assert.Equal("とう", Encoding.UTF8.GetString(aligner.SlicePron(0, 1)));
        Assert.Equal("とうきょう", Encoding.UTF8.GetString(aligner.SlicePron(0, 2)));
        Assert.Equal("きょうだいがく", Encoding.UTF8.GetString(aligner.SlicePron(1, 4)));
        Assert.Equal("", Encoding.UTF8.GetString(aligner.SlicePron(0, 0)));
    }

    [Fact]
    public void ToPron()
    {
        PronAlignerData data = ReleasedPronAligner.Get();
        var tenji = new ToPronConversionOptions { Mode = ToPronConversionOptions.ConversionMode.ForTenji };
        Assert.Equal("たけい", JapanesePronConverter.ToPron(data, "武井", "たけい"));
        Assert.Equal("じょおー", JapanesePronConverter.ToPron(data, "女王", "じょおう"));
        Assert.Equal("とーきょー", JapanesePronConverter.ToPron(data, "東京", "とうきょう"));
        Assert.Equal("とーきょー", JapanesePronConverter.ToPron(data, "東京", "とうきょう", tenji));
        Assert.Equal("へーせー", JapanesePronConverter.ToPron(data, "平成", "へいせい"));
        Assert.Equal("へいせい", JapanesePronConverter.ToPron(data, "平成", "へいせい", tenji));
    }
}

public class ToPronWithoutAlignerTest
{
    [Fact]
    public void ToPron()
    {
        Assert.Equal("とーきょー", JapanesePronConverter.ToPron("とうきょう"));
        Assert.Equal("へーせー", JapanesePronConverter.ToPron("ヘイセイ"));
        Assert.Equal("おーきー", JapanesePronConverter.ToPron("おおきい"));
        Assert.Equal("ずじお", JapanesePronConverter.ToPron("づぢを"));
        var tenji = new ToPronConversionOptions { Mode = ToPronConversionOptions.ConversionMode.ForTenji };
        Assert.Equal("へいせい", JapanesePronConverter.ToPron("へいせい", tenji));
        Assert.Equal("とーきょー", JapanesePronConverter.ToPron("とうきょう", tenji));
        Assert.Equal("おおきい", JapanesePronConverter.ToPron("おおきい", tenji));
    }

    [Fact]
    public void RomajiReadingToPron()
    {
        Assert.Equal("せかいのおわり", JapanesePronConverter.RomajiReadingToPron("SEKAI NO OWARI", "せかいのおわり"));
        Assert.Equal("とーほく", JapanesePronConverter.RomajiReadingToPron("tohoku", "とうほく"));
    }
}

public class ReleasedNonTrivialSpansTest
{
    [Fact]
    public void AlignPronunciationAndOmitTrivialSpans()
    {
        byte[] text = Encoding.UTF8.GetBytes("この話は可笑しい");
        byte[] pron = Encoding.UTF8.GetBytes("このはなしわおかしー");
        var result = NonTrivialSpans.AlignPronunciationAndOmitTrivialSpans(
            text, pron,
            new AlignPronunciationAndOmitTrivialSpansConfig
            {
                PronComparisonConfig = new CustomKanaToPronunciationComparison { VowelEqChoonpu = true, HaEqWa = true },
            },
            ReleasedPronAligner.Get());
        Assert.Equal(
            [("この", null), ("話", "はなし"), ("は", null), ("可", "お"), ("笑", "か"), ("しい", null)],
            result.Select(r => (Encoding.UTF8.GetString(r.Text),
                                r.Pronunciation is null ? null : Encoding.UTF8.GetString(r.Pronunciation)))
                .ToList<(string, string?)>());
    }
}
