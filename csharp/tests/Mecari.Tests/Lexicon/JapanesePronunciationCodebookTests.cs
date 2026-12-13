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


// C# port of mecari/lexicon/japanese_pronunciation_codebook_test.cc.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Lexicon;

namespace Mecari.Tests.Lexicon;

public class JapanesePronunciationCodeBookSymbolTest
{
    internal static readonly string[] kEncodableSymbols =
    [
        // Empty pron:
        "∅",
        // Silences:
        "sil-s", "sil-m", "sil-l",
        // Choonpu (vowel elongation):
        "ー",
        // Hiragana:
        "ぁ", "あ", "ぃ", "い", "ぅ", "う", "ぇ", "え", "ぉ", "お", "か", "が",
        "き", "ぎ", "く", "ぐ", "け", "げ", "こ", "ご", "さ", "ざ", "し", "じ",
        "す", "ず", "せ", "ぜ", "そ", "ぞ", "た", "だ", "ち", "ぢ", "っ", "つ",
        "づ", "て", "で", "と", "ど", "な", "に", "ぬ", "ね", "の", "は", "ば",
        "ぱ", "ひ", "び", "ぴ", "ふ", "ぶ", "ぷ", "へ", "べ", "ぺ", "ほ", "ぼ",
        "ぽ", "ま", "み", "む", "め", "も", "ゃ", "や", "ゅ", "ゆ", "ょ", "よ",
        "ら", "り", "る", "れ", "ろ", "ゎ", "わ", "ゐ", "ゑ", "を", "ん", "ゔ",
        "ゕ", "ゖ",
    ];

    public static TheoryData<string> Symbols => new(kEncodableSymbols);

    [Theory]
    [MemberData(nameof(Symbols))]
    public void RoundTripEncodable(string param)
    {
        ReadOnlySpan<byte> encoded = Encoding.UTF8.GetBytes(param);
        byte code = JapanesePronunciationCodebook.ToJapanesePronunciationSymbolCode(ref encoded);
        Assert.True(encoded.IsEmpty);
        Assert.Equal(param, Encoding.UTF8.GetString(JapanesePronunciationCodebook.FromJapanesePronunciationSymbolCode(code)));
    }
}

public class JapanesePronunciationCodeBookTest
{
    [Fact]
    public void MaxCode()
    {
        Assert.Equal(JapanesePronunciationCodeBookSymbolTest.kEncodableSymbols[^1],
                     Encoding.UTF8.GetString(JapanesePronunciationCodebook.FromJapanesePronunciationSymbolCode(
                         JapanesePronunciationCodebook.MaxCode)));
        Assert.Throws<StatusException>(
            () => JapanesePronunciationCodebook.FromJapanesePronunciationSymbolCode(
                JapanesePronunciationCodebook.MaxCode + 1));
    }
}
