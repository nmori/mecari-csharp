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

// C# port of mecari/foreign_script/icu_transliterator_to_latin_test.cc.

using Mecari.Deps.Abseil;
using Mecari.ForeignScript;

namespace Mecari.Tests.ForeignScript;

public sealed class IcuTransliteratorToLatinTest
{
    private static readonly Lazy<IcuTransliteratorToLatin> ToEnTransliterator =
        new(() => IcuTransliteratorToLatin.Build("[a-zA-Z]"));

    private static readonly Lazy<IcuTransliteratorToLatin> ToEsTransliterator =
        new(() => IcuTransliteratorToLatin.Build("[a-zA-ZàáäçèéíñòóöúüÀÁÄÇÈÉÍÑÒÓÖÚÜ]"));

    private static readonly Lazy<IcuTransliteratorToLatin> ToRomajiTransliterator =
        new(() => IcuTransliteratorToLatin.Build("[a-zA-ZāēīōūĀĒĪŌŪ']"));

    private static List<string> ToEn(string input) => ToEnTransliterator.Value.Transliterate(input);

    private static List<string> ToEs(string input) => ToEsTransliterator.Value.Transliterate(input);

    private static List<string> ToRomaji(string input) => ToRomajiTransliterator.Value.Transliterate(input);

    [Fact]
    public void FromHanToEn()
    {
        Assert.Equal(["jian", "pan"], ToEn("键盘"));
    }

    [Fact]
    public void FromGreekToEn()
    {
        Assert.Equal(["thessalonike"], ToEn("Θεσσαλονίκη"));
    }

    [Fact]
    public void FromGreekToEs()
    {
        Assert.Equal(["thessaloníke"], ToEs("Θεσσαλονίκη"));
    }

    [Fact]
    public void AsciiPassThrough()
    {
        Assert.Equal(["hello", "world"], ToEn("hello world"));
    }

    [Fact]
    public void RomajiWithMacrons()
    {
        // Characters already in the output set are preserved as-is.
        Assert.Equal(["Tōkyō"], ToRomaji("Tōkyō"));
        // Characters outside the output set are transliterated to ASCII lowercase.
        Assert.Equal(["tokyo"], ToEn("Tōkyō"));
    }

    [Fact]
    public void EmptyInput()
    {
        Assert.Empty(ToEn(""));
    }

    [Fact]
    public void InvalidPatternReturnsError()
    {
        Assert.Throws<StatusException>(void () => IcuTransliteratorToLatin.Build("[unclosed"));
    }
}
