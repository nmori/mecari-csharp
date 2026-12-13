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

// C# port of subako_nlp/unicode/unicode_string_test.cc.

using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

internal static class UnicodeStringTestUtil
{
    public static string S(ReadOnlyMemory<byte> s) => Str(s.Span);

    public static void CheckUtf8ToCodePointIndices(UnicodeString text, int[] expected)
    {
        Assert.Equal(expected, text.Utf8ToCodePointIndices.ToArray());
        for (int i = 0; i < expected.Length; ++i)
        {
            Assert.Equal(expected[i], text.Utf8ToCodePointIndex(i));
        }
        // C++: EXPECT_DEATH(text.utf8_to_code_point_index(expected.size()), "") under !NDEBUG.
        Assert.ThrowsAny<Exception>(() => { text.Utf8ToCodePointIndex(expected.Length); });
    }

    public static void CheckCodePointToUtf8Indices(UnicodeString text, int[] expected)
    {
        Assert.Equal(expected, text.CodePointToUtf8Indices.ToArray());
        for (int i = 0; i < expected.Length; ++i)
        {
            Assert.Equal(expected[i], text.CodePointToUtf8Index(i));
        }
        // C++: EXPECT_DEATH(text.code_point_to_utf8_index(expected.size()), "") under !NDEBUG.
        Assert.ThrowsAny<Exception>(() => { text.CodePointToUtf8Index(expected.Length); });
    }

    public static void CheckUtf8ToCodePointIndices(UnicodeStringSlice text, int[] expected)
    {
        for (int i = 0; i < expected.Length; ++i)
        {
            Assert.Equal(expected[i], text.Utf8ToCodePointIndex(i));
        }
    }

    public static void CheckCodePointToUtf8Indices(UnicodeStringSlice text, int[] expected)
    {
        for (int i = 0; i < expected.Length; ++i)
        {
            Assert.Equal(expected[i], text.CodePointToUtf8Index(i));
        }
    }
}

public class UnicodeStringTest
{
    private static string S(ReadOnlyMemory<byte> s) => UnicodeStringTestUtil.S(s);

    [Fact]
    public void Ascii()
    {
        var text = UnicodeString.FromUTF8("Hello!");

        Assert.Equal(6, text.Utf8Size);
        Assert.Equal(6, text.Size);

        UnicodeStringTestUtil.CheckUtf8ToCodePointIndices(text, [0, 1, 2, 3, 4, 5, 6]);
        UnicodeStringTestUtil.CheckCodePointToUtf8Indices(text, [0, 1, 2, 3, 4, 5, 6]);

        Assert.Equal(['H', 'e', 'l', 'l', 'o', '!'], text.CodePoints.ToArray());
    }

    [Fact]
    public void MultiByte()
    {
        var text = UnicodeString.FromUTF8("The 😸 in the 🎩.");

        Assert.Equal(21, text.Utf8Size);
        Assert.Equal(15, text.Size);

        UnicodeStringTestUtil.CheckUtf8ToCodePointIndices(text,
            [0, 1, 2, 3, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 13, 13, 13, 14, 15]);
        UnicodeStringTestUtil.CheckCodePointToUtf8Indices(text,
            [0, 1, 2, 3, 4, 8, 9, 10, 11, 12, 13, 14, 15, 16, 20, 21]);

        Assert.Equal(['T', 'h', 'e', ' ', 0x1F638, ' ', 'i', 'n', ' ', 't', 'h', 'e', ' ', 0x1F3A9, '.'],
            text.CodePoints.ToArray());
    }

    [Fact]
    public void Ellipsis()
    {
        var text = UnicodeString.FromUTF8("…");
        Assert.Equal(['…'], text.CodePoints.ToArray());
    }

    [Fact]
    public void CombiningCharacters()
    {
        var text1 = UnicodeString.FromUTF8("🙌🏾");
        Assert.Equal([0x1F64C, 0x1F3FE], text1.CodePoints.ToArray());

        var text2 = UnicodeString.FromUTF8("👩‍👩‍👧");
        Assert.Equal([0x1F469, 0x200D, 0x1F469, 0x200D, 0x1F467], text2.CodePoints.ToArray());
    }

    [Fact]
    public void SmartQuotes()
    {
        var text = UnicodeString.FromUTF8("the ‘?’ icon");
        Assert.Equal(['t', 'h', 'e', ' ', 0x2018, '?', 0x2019, ' ', 'i', 'c', 'o', 'n'],
            text.CodePoints.ToArray());
    }

    [Fact]
    public void Empty()
    {
        var text = UnicodeString.FromUTF8("");

        Assert.Equal(0, text.Utf8Size);
        Assert.Equal(0, text.Size);

        UnicodeStringTestUtil.CheckUtf8ToCodePointIndices(text, [0]);
        UnicodeStringTestUtil.CheckCodePointToUtf8Indices(text, [0]);
        Assert.True(text.IsEmpty);
        Assert.Empty(text.CodePoints.ToArray());
    }

    [Fact]
    public void Slice()
    {
        var text = UnicodeString.FromUTF8("The 😸 in the 🎩.");

        Assert.Equal("😸", S(text.Slice(4, 5).Str));
        Assert.Equal(" 😸 ", S(text.Slice(3, 6).Str));
        Assert.Equal("", S(text.Slice(4, 4).Str));

        Assert.Equal(S(text.Str), S(text.Slice(0, text.Size).Str));
    }

    [Fact]
    public void SuccessiveSlices()
    {
        var text = UnicodeString.FromUTF8("The 😸 in the 🎩.");

        Assert.Equal("The 😸 in the 🎩.", S(text.Slice(0).Str));
        Assert.Equal("😸 in the 🎩.", S(text.Slice(0).Slice(4).Str));
        Assert.Equal("in the 🎩.", S(text.Slice(0).Slice(4).Slice(2).Str));
        Assert.Equal("🎩.", S(text.Slice(0).Slice(4).Slice(2).Slice(7).Str));
        Assert.True(text.Slice(0).Slice(4).Slice(2).Slice(7).Slice(2).Str.IsEmpty);
    }

    [Fact]
    public void Utf8Slice_Ascii()
    {
        var text = UnicodeString.FromUTF8("test");

        Assert.Equal("test", S(text.Utf8Slice(0)));
        Assert.Equal("est", S(text.Utf8Slice(1)));
        Assert.Equal("st", S(text.Utf8Slice(2)));
        Assert.Equal("t", S(text.Utf8Slice(3)));
        Assert.Equal("", S(text.Utf8Slice(0, 0)));
        Assert.Equal("t", S(text.Utf8Slice(0, 1)));
        Assert.Equal("te", S(text.Utf8Slice(0, 2)));
        Assert.Equal("tes", S(text.Utf8Slice(0, 3)));
        Assert.Equal("test", S(text.Utf8Slice(0, 4)));
        Assert.Equal("", S(text.Utf8Slice(1, 1)));
        Assert.Equal("e", S(text.Utf8Slice(1, 2)));
        Assert.Equal("es", S(text.Utf8Slice(1, 3)));
        Assert.Equal("est", S(text.Utf8Slice(1, 4)));
        Assert.Equal("", S(text.Utf8Slice(2, 2)));
        Assert.Equal("s", S(text.Utf8Slice(2, 3)));
        Assert.Equal("st", S(text.Utf8Slice(2, 4)));
        Assert.Equal("", S(text.Utf8Slice(3, 3)));
        Assert.Equal("t", S(text.Utf8Slice(3, 4)));
    }

    [Fact]
    public void Utf8Slice()
    {
        var text = UnicodeString.FromUTF8("テストab");

        Assert.Equal("テストab", S(text.Utf8Slice(0)));
        Assert.Equal("ストab", S(text.Utf8Slice(1)));
        Assert.Equal("トab", S(text.Utf8Slice(2)));
        Assert.Equal("ab", S(text.Utf8Slice(3)));
        Assert.Equal("b", S(text.Utf8Slice(4)));
        Assert.Equal("テ", S(text.Utf8Slice(0, 1)));
        Assert.Equal("ス", S(text.Utf8Slice(1, 2)));
        Assert.Equal("ト", S(text.Utf8Slice(2, 3)));
        Assert.Equal("a", S(text.Utf8Slice(3, 4)));
        Assert.Equal("b", S(text.Utf8Slice(4, 5)));
        Assert.Equal("テスト", S(text.Utf8Slice(0, 3)));
        Assert.Equal("スト", S(text.Utf8Slice(1, 3)));
    }

    [Fact]
    public void Utf8CodePointAscii()
    {
        var text = UnicodeString.FromUTF8("test");

        Assert.Equal("t", S(text.Utf8CodePoint(0)));
        Assert.Equal("e", S(text.Utf8CodePoint(1)));
        Assert.Equal("s", S(text.Utf8CodePoint(2)));
        Assert.Equal("t", S(text.Utf8CodePoint(3)));
    }

    [Fact]
    public void Utf8CodePoint()
    {
        var text = UnicodeString.FromUTF8("テストab");

        Assert.Equal("テ", S(text.Utf8CodePoint(0)));
        Assert.Equal("ス", S(text.Utf8CodePoint(1)));
        Assert.Equal("ト", S(text.Utf8CodePoint(2)));
        Assert.Equal("a", S(text.Utf8CodePoint(3)));
        Assert.Equal("b", S(text.Utf8CodePoint(4)));
    }

    [Fact]
    public void Utf8Front_1Byte()
    {
        var text = UnicodeString.FromUTF8("carrot");

        Assert.Equal("c", S(text.Utf8Front()));
    }

    [Fact]
    public void Utf8Front_4Bytes()
    {
        var text = UnicodeString.FromUTF8("🥕&🦯");

        Assert.Equal("🥕", S(text.Utf8Front()));
        Assert.Equal("🦯", S(text.Slice(2).Utf8Front()));
    }

    [Fact]
    public void Utf8Back_1Byte()
    {
        var text = UnicodeString.FromUTF8("carrot");

        Assert.Equal("t", S(text.Utf8Back()));
    }

    [Fact]
    public void Utf8Back_4Bytes()
    {
        var text = UnicodeString.FromUTF8("🥕&🦯");

        Assert.Equal("🦯", S(text.Utf8Back()));
        Assert.Equal("🥕", S(text.Slice(0, 1).Utf8Back()));
    }
}

public class UnicodeStringSliceTest
{
    private static string S(ReadOnlyMemory<byte> s) => UnicodeStringTestUtil.S(s);

    [Fact]
    public void Conversion()
    {
        UnicodeString text = UnicodeString.FromUTF8("The 😸 in the 🎩.");

        var converted = new UnicodeStringSlice(text);

        Assert.Equal(text.Utf8Size, converted.Utf8Size);
        Assert.Equal(text.Size, converted.Size);

        Assert.Equal(text.CodePoints.ToArray(), converted.CodePoints.ToArray());
    }

    [Fact]
    public void Ascii()
    {
        var text = UnicodeString.FromUTF8("Hello!");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal(6, slice.Utf8Size);
        Assert.Equal(6, slice.Size);

        UnicodeStringTestUtil.CheckUtf8ToCodePointIndices(slice, [0, 1, 2, 3, 4, 5, 6]);
        UnicodeStringTestUtil.CheckCodePointToUtf8Indices(slice, [0, 1, 2, 3, 4, 5, 6]);

        Assert.Equal(['H', 'e', 'l', 'l', 'o', '!'], slice.CodePoints.ToArray());
    }

    [Fact]
    public void MultiByte()
    {
        var text = UnicodeString.FromUTF8("The 😸 in the 🎩.");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal(21, slice.Utf8Size);
        Assert.Equal(15, slice.Size);

        UnicodeStringTestUtil.CheckUtf8ToCodePointIndices(slice,
            [0, 1, 2, 3, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 13, 13, 13, 14, 15]);
        UnicodeStringTestUtil.CheckCodePointToUtf8Indices(slice,
            [0, 1, 2, 3, 4, 8, 9, 10, 11, 12, 13, 14, 15, 16, 20, 21]);

        Assert.Equal(['T', 'h', 'e', ' ', 0x1F638, ' ', 'i', 'n', ' ', 't', 'h', 'e', ' ', 0x1F3A9, '.'],
            slice.CodePoints.ToArray());
    }

    [Fact]
    public void Ellipsis()
    {
        var text = UnicodeString.FromUTF8("…");
        var slice = new UnicodeStringSlice(text);
        Assert.Equal(['…'], slice.CodePoints.ToArray());
    }

    [Fact]
    public void CombiningCharacters()
    {
        var text1 = UnicodeString.FromUTF8("🙌🏾");
        Assert.Equal([0x1F64C, 0x1F3FE], new UnicodeStringSlice(text1).CodePoints.ToArray());

        var text2 = UnicodeString.FromUTF8("👩‍👩‍👧");
        Assert.Equal([0x1F469, 0x200D, 0x1F469, 0x200D, 0x1F467],
            new UnicodeStringSlice(text2).CodePoints.ToArray());
    }

    [Fact]
    public void SmartQuotes()
    {
        var text = UnicodeString.FromUTF8("the ‘?’ icon");
        Assert.Equal(['t', 'h', 'e', ' ', 0x2018, '?', 0x2019, ' ', 'i', 'c', 'o', 'n'],
            new UnicodeStringSlice(text).CodePoints.ToArray());
    }

    [Fact]
    public void Empty()
    {
        var text = UnicodeString.FromUTF8("");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal(0, slice.Utf8Size);
        Assert.Equal(0, slice.Size);

        UnicodeStringTestUtil.CheckUtf8ToCodePointIndices(slice, [0]);
        UnicodeStringTestUtil.CheckCodePointToUtf8Indices(slice, [0]);
        Assert.True(slice.IsEmpty);
        Assert.Empty(slice.CodePoints.ToArray());
    }

    [Fact]
    public void Utf8Slice()
    {
        var src = UnicodeString.FromUTF8("テストab");
        UnicodeStringSlice text = src.Slice(1);

        Assert.Equal("ストab", S(text.Utf8Slice(0)));
        Assert.Equal("トab", S(text.Utf8Slice(1)));
        Assert.Equal("ab", S(text.Utf8Slice(2)));
        Assert.Equal("b", S(text.Utf8Slice(3)));
        Assert.Equal("ス", S(text.Utf8Slice(0, 1)));
        Assert.Equal("ト", S(text.Utf8Slice(1, 2)));
        Assert.Equal("a", S(text.Utf8Slice(2, 3)));
        Assert.Equal("b", S(text.Utf8Slice(3, 4)));
        Assert.Equal("ストa", S(text.Utf8Slice(0, 3)));
        Assert.Equal("スト", S(text.Utf8Slice(0, 2)));
    }

    [Fact]
    public void Utf8CodePointAscii()
    {
        var text = UnicodeString.FromUTF8("test");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal("t", S(slice.Utf8CodePoint(0)));
        Assert.Equal("e", S(slice.Utf8CodePoint(1)));
        Assert.Equal("s", S(slice.Utf8CodePoint(2)));
        Assert.Equal("t", S(slice.Utf8CodePoint(3)));
    }

    [Fact]
    public void Utf8CodePoint()
    {
        var text = UnicodeString.FromUTF8("テストab");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal("テ", S(slice.Utf8CodePoint(0)));
        Assert.Equal("ス", S(slice.Utf8CodePoint(1)));
        Assert.Equal("ト", S(slice.Utf8CodePoint(2)));
        Assert.Equal("a", S(slice.Utf8CodePoint(3)));
        Assert.Equal("b", S(slice.Utf8CodePoint(4)));
    }

    [Fact]
    public void Utf8Front_1Byte()
    {
        var text = UnicodeString.FromUTF8("carrot");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal("c", S(slice.Utf8Front()));
    }

    [Fact]
    public void Utf8Front_4Bytes()
    {
        var text = UnicodeString.FromUTF8("🥕&🦯");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal("🥕", S(slice.Utf8Front()));
        Assert.Equal("🦯", S(slice.Slice(2).Utf8Front()));
    }

    [Fact]
    public void Utf8Back_1Byte()
    {
        var text = UnicodeString.FromUTF8("carrot");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal("t", S(slice.Utf8Back()));
    }

    [Fact]
    public void Utf8Back_4Bytes()
    {
        var text = UnicodeString.FromUTF8("🥕&🦯");
        var slice = new UnicodeStringSlice(text);

        Assert.Equal("🦯", S(slice.Utf8Back()));
        Assert.Equal("🥕", S(slice.Slice(0, 1).Utf8Back()));
    }
}
