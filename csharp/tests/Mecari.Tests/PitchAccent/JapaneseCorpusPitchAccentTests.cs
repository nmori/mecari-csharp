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


// C# port of mecari/pitch_accent/japanese_corpus_pitch_accent_test.cc.

using Mecari.PitchAccent;

namespace Mecari.Tests.PitchAccent;

public class IsPronAccentAnnotationAllowedTest
{
    [Fact]
    public void AnnotatedSentence()
    {
        var s = new AnnotatedSentence();
        Assert.False(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(s));

        var token = new Token();
        s.Tokens.Add(token);
        Assert.False(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(s));

        var pron = new Token.Types.PronPart();
        token.PronParts.Add(pron);
        Assert.False(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(s));

        pron.Accent = new Token.Types.PronPart.Types.Accent();
        Assert.True(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(s));
    }

    [Fact]
    public void Token()
    {
        var token = new Token();
        var pronPart = new Token.Types.PronPart();
        token.PronParts.Add(pronPart);

        pronPart.Pron = "あ";
        Assert.True(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(pronPart));

        pronPart.Pron = SpecialProns.AnySil + "-test";
        Assert.False(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(pronPart));

        pronPart.Pron = SpecialProns.UnkPron;
        Assert.False(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(pronPart));

        pronPart.Pron = SpecialProns.EmptyPron;
        Assert.False(JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(pronPart));
    }
}

public class PopulateFlatAccentsInPronPartsTest
{
    [Fact]
    public void BasicTest()
    {
        var token = new Token();
        token.PronParts.Add(new Token.Types.PronPart { Pron = "あ" });
        token.PronParts.Add(new Token.Types.PronPart { Pron = SpecialProns.AnySil });
        JapaneseCorpusPitchAccent.PopulateFlatAccentsInPronParts(token.PronParts);
        Assert.NotNull(token.PronParts[0].Accent);
        Assert.Null(token.PronParts[1].Accent);
    }
}
