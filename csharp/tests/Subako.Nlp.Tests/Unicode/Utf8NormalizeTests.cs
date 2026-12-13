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

// C# port of subako_nlp/unicode/utf8_normalize_test.cc.

using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class Utf8NormalizeTest
{
    [Fact]
    public void Utf8IsNFCNormalized()
    {
        Assert.True(Utf8Normalize.Utf8IsNFCNormalized(U8("fiancé")));
        Assert.False(Utf8Normalize.Utf8IsNFCNormalized(U8("fiancé")));
    }

    [Fact]
    public void Utf8NormalizeToNFC()
    {
        const string kNormalized = "fiancé";

        byte[] text = U8("fiancé");
        Utf8Normalize.Utf8NormalizeToNFC(ref text);
        Assert.Equal(kNormalized, Str(text));

        text = U8("fiancé");
        Utf8Normalize.Utf8NormalizeToNFC(ref text);
        Assert.Equal(kNormalized, Str(text));
    }

    [Fact]
    public void Normalization()
    {
        byte[] normalized = Utf8Normalize.Utf8NormalizeToNFC(U8("ḍ̇"));
        Assert.Equal("ḍ̇", Str(normalized));
    }

    [Fact]
    public void DevanagariNormalization()
    {
        // NFD form of characters present in Character exclusion table
        // (http://www.unicode.org/Public/UCD/latest/ucd/CompositionExclusions.txt)
        // is not composed to NFC by NormalizeToGNFC.
        byte[] normalized = Utf8Normalize.Utf8NormalizeToNFC(U8("ड़"));
        Assert.Equal("ड़", Str(normalized));
    }

    [Fact]
    public void DevanagariNormalization2()
    {
        // Characters present in Character exclusion table
        // (http://www.unicode.org/Public/UCD/latest/ucd/CompositionExclusions.txt)
        // are decomposed when processed by NormalizeToGNFC.
        byte[] normalized = Utf8Normalize.Utf8NormalizeToNFC(U8("ड़"));
        Assert.Equal("ड़", Str(normalized));
    }

    // Basic test that offsets are output
    [Fact]
    public void NormalizationWithOffsets()
    {
        var edits = new IcuEdits();
        // e with COMBINING ACUTE ACCENT
        byte[] normalized = Utf8Normalize.Utf8NormalizeToNFC(U8("é"), edits);
        Assert.Equal("é", Str(normalized));

        IcuEdits.Iterator it = edits.GetFineIterator();
        // [0..3) --> [0..2)
        Assert.Equal(0, IcuEdits.MapForward(it, 0));
        Assert.Equal(0, IcuEdits.MapBack(it, 0));
        Assert.Equal(2, IcuEdits.MapForward(it, 3));
        Assert.Equal(3, IcuEdits.MapBack(it, 2));
    }

    [Fact]
    public void Utf8NormalizeToNFD()
    {
        const string kNormalized =
            "lóòtóọ́ ni pé ọjọ́ gbogbo ni ti olè";

        byte[] text = U8("lóòtóọ́ ni pé ọjọ́ gbogbo ni ti olè");
        Assert.NotEqual(kNormalized, Str(text));
        Utf8Normalize.Utf8NormalizeToNFD(ref text);
        Assert.Equal(kNormalized, Str(text));
    }
}
