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

// C# port of subako_nlp/unicode/utf8_decode_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class Utf8DecodeTest
{
    private const int kReplacementCharacter = Utf8Decode.ReplacementCharacter;

    [Fact]
    public void DecodeUtf8Test()
    {
        int mblen = 0;

        {
            Assert.Equal(1, Utf8Decode.DecodeUtf8(Raw("\u0001"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(0x7F, Utf8Decode.DecodeUtf8(Raw("\u007F"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(0x80, Utf8Decode.DecodeUtf8(Raw("Â\u0080 "), out mblen));
            Assert.Equal(2, mblen);
        }

        {
            Assert.Equal(0x7FF, Utf8Decode.DecodeUtf8(Raw("ß¿ "), out mblen));
            Assert.Equal(2, mblen);
        }

        {
            Assert.Equal(0x800, Utf8Decode.DecodeUtf8(Raw("à \u0080 "), out mblen));
            Assert.Equal(3, mblen);
        }

        {
            Assert.Equal(0x10000, Utf8Decode.DecodeUtf8(Raw("ð\u0090\u0080\u0080 "), out mblen));
            Assert.Equal(4, mblen);
        }

        // Invalid UTF8
        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("÷¿¿¿ "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter,
                Utf8Decode.DecodeUtf8(Raw("ø\u0088\u0080\u0080\u0080 "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter,
                Utf8Decode.DecodeUtf8(Raw("ü\u0084\u0080\u0080\u0080\u0080 "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            byte[][] kInvalidData =
            [
                Raw("Â"), // must be 2byte.
                Raw("àà"), // must be 3byte.
                Raw("ÿ"), // BOM
                Raw("þ"), // BOM
            ];

            for (int i = 0; i < 4; ++i)
            {
                Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(kInvalidData[i], out mblen));
                Assert.False(Utf8Decode.IsStructurallyValidUtf8(kInvalidData[i]));
                Assert.Equal(1, mblen);
            }
        }

        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("ßß "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("ààà "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("ðððÿ "), out mblen));
            Assert.Equal(1, mblen);
        }
    }

    [Fact]
    public void DecodeLastUtf8Test()
    {
        int mblen = 0;

        {
            Assert.Equal(1, Utf8Decode.DecodeLastUtf8(Raw("\u0001"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(0x7F, Utf8Decode.DecodeLastUtf8(Raw("\u007F"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(0x80, Utf8Decode.DecodeLastUtf8(Raw(" Â\u0080"), out mblen));
            Assert.Equal(2, mblen);
        }

        {
            Assert.Equal(0x7FF, Utf8Decode.DecodeLastUtf8(Raw(" ß¿"), out mblen));
            Assert.Equal(2, mblen);
        }

        {
            Assert.Equal(0x800, Utf8Decode.DecodeLastUtf8(Raw(" à \u0080"), out mblen));
            Assert.Equal(3, mblen);
        }

        {
            Assert.Equal(0x10000, Utf8Decode.DecodeLastUtf8(Raw(" ð\u0090\u0080\u0080"), out mblen));
            Assert.Equal(4, mblen);
        }

        // Invalid UTF8
        {
            Assert.Equal(kReplacementCharacter,
                Utf8Decode.DecodeLastUtf8(Raw(" ÷¿¿¿"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter,
                Utf8Decode.DecodeLastUtf8(Raw(" ø\u0088\u0080\u0080\u0080"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter,
                Utf8Decode.DecodeLastUtf8(Raw(" ü\u0084\u0080\u0080\u0080\u0080"), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            byte[][] kInvalidData =
            [
                Raw("Â"), // must be 2byte.
                Raw("àà"), // must be 3byte.
                Raw("ÿ"), // BOM
                Raw("þ"), // BOM
            ];

            for (int i = 0; i < 4; ++i)
            {
                Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeLastUtf8(kInvalidData[i], out mblen));
                Assert.False(Utf8Decode.IsStructurallyValidUtf8(kInvalidData[i]));
                Assert.Equal(1, mblen);
            }
        }

        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("ßß "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("ààà "), out mblen));
            Assert.Equal(1, mblen);
        }

        {
            Assert.Equal(kReplacementCharacter, Utf8Decode.DecodeUtf8(Raw("ðððÿ "), out mblen));
            Assert.Equal(1, mblen);
        }
    }

    [Fact]
    public void FirstUtf8CodePointLenTest()
    {
        Assert.Equal(1, Utf8Decode.FirstUtf8CodePointLen("abc"u8));
        Assert.Equal(3, Utf8Decode.FirstUtf8CodePointLen("テスト"u8));
    }

    [Fact]
    public void UnsafeLastUtf8CodePointStart()
    {
        Assert.Equal(6, Utf8Decode.UnsafeLastUtf8CodePointStart("これは"u8));
    }

    [Fact]
    public void UnsafeLastUtf8CodePoint()
    {
        Assert.Equal('は', Utf8Decode.UnsafeLastUtf8CodePoint("これは"u8));
    }

    [Fact]
    public void UnsafeConsumeLastUtf8CodePointSlice()
    {
        ReadOnlySpan<byte> str = "これは"u8;
        Assert.Equal("は", Str(Utf8Decode.UnsafeConsumeLastUtf8CodePointSlice(ref str)));
        Assert.Equal("これ", Str(str));
    }

    [Fact]
    public void IsStructurallyValidUtf8Test()
    {
        Assert.True(Utf8Decode.IsStructurallyValidUtf8("abcd"u8));
        Assert.True(Utf8Decode.IsStructurallyValidUtf8(Raw("a\0cd"))); // NUL
        Assert.True(Utf8Decode.IsStructurallyValidUtf8(Raw("abÃ\u0081"))); // 2-byte
        Assert.True(Utf8Decode.IsStructurallyValidUtf8(Raw("aã\u0081\u0081"))); // 3-byte
        Assert.True(Utf8Decode.IsStructurallyValidUtf8(Raw("ò\u0082\u0081\u0084"))); // 4
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("abc\u0080")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("abcÃ")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("abã\u0081")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("aó\u0081\u0081")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("abÀ\u0082")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("aà\u0082\u0081")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("ð\u0082\u0083\u0084")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("ô½¾¿")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("í \u0080")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("í¿¿")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("À\u0081")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("Á¿")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("à\u0081\u0082")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("à\u009f¿")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("ð\u0080\u0081\u0082")));
        Assert.False(Utf8Decode.IsStructurallyValidUtf8(Raw("ð\u0083¾½")));
    }

    [Fact]
    public void UnsafeConsumeFirstUtf8CodePoint()
    {
        ReadOnlySpan<byte> input = "これは"u8;
        Assert.Equal('こ', Utf8Decode.UnsafeConsumeFirstUtf8CodePoint(ref input));
        Assert.Equal("れは", Str(input));
    }

    [Fact]
    public void ConsumeFirstUtf8CodePoint_Invalid()
    {
        Assert.Throws<StatusException>(() =>
        {
            ReadOnlySpan<byte> input = Raw("Â"); // missing a byte
            Utf8Decode.ConsumeFirstUtf8CodePoint(ref input);
        });
    }

    [Fact]
    public void ConsumeLastUtf8CodePoint_OneArg_OK()
    {
        ReadOnlySpan<byte> str = "これは"u8;
        Assert.Equal('は', Utf8Decode.ConsumeLastUtf8CodePoint(ref str));
        Assert.Equal("これ", Str(str));
    }

    [Fact]
    public void ConsumeLastUtf8CodePoint_OneArg_Invalid()
    {
        Assert.Throws<StatusException>(() =>
        {
            ReadOnlySpan<byte> input = Raw("Â"); // missing a byte
            Utf8Decode.ConsumeLastUtf8CodePoint(ref input);
        });
    }

    [Fact]
    public void ConsumeLastUtf8CodePoint_ThreeArg_OK()
    {
        ReadOnlySpan<byte> str = "これは"u8;
        Utf8Decode.ConsumeLastUtf8CodePoint(ref str, out ReadOnlySpan<byte> cpUtf8, out int cp);
        Assert.Equal("は", Str(cpUtf8));
        Assert.Equal('は', cp);
        Assert.Equal("これ", Str(str));
    }

    [Fact]
    public void ConsumeLastUtf8CodePoint_ThreeArg_Invalid()
    {
        Assert.Throws<StatusException>(() =>
        {
            ReadOnlySpan<byte> str = Raw("Â"); // missing a byte
            Utf8Decode.ConsumeLastUtf8CodePoint(ref str, out _, out _);
        });
    }

    [Fact]
    public void Utf8StrLenTest()
    {
        Assert.Equal(0, Utf8Decode.Utf8StrLen(""u8));
        Assert.Equal(4, Utf8Decode.Utf8StrLen("abcd"u8));
        Assert.Equal(3, Utf8Decode.Utf8StrLen("これは"u8));
        Assert.Equal(2, Utf8Decode.Utf8StrLen(Raw("aã\u0081\u0081"))); // 3-byte character
        Assert.Throws<StatusException>(() => { Utf8Decode.Utf8StrLen(Raw("abc\u0080")); });
    }

    private static List<byte[]> Slices(byte[] input) =>
        Utf8Decode.Utf8CodePointSlices(input).Select(s => s.ToArray()).ToList();

    [Fact]
    public void Utf8CodePointSlicesTest()
    {
        Assert.Empty(Slices([]));
        Assert.Equal([U8("a"), U8("b"), U8("c"), U8("d")], Slices(U8("abcd")));
        Assert.Equal([U8("こ"), U8("れ"), U8("は")], Slices(U8("これは")));
        Assert.Equal([U8("a"), Raw("ã\u0081\u0081")], Slices(Raw("aã\u0081\u0081")));
        Assert.Throws<StatusException>(() => { Utf8Decode.Utf8CodePointSlices(Raw("abc\u0080")); });
    }
}
