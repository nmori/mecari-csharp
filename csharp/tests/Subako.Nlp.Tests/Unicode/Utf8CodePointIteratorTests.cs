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

// C# port of subako_nlp/unicode/utf8_code_point_iterator_test.cc.

using Mecari.Deps.Abseil;
using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

internal static class CodePointIteratorTestUtil
{
    // std::distance(begin, end).
    public static int Distance(UnsafeUtf8CodePointIterator begin, UnsafeUtf8CodePointIterator end)
    {
        int n = 0;
        for (; begin != end; begin.Increment()) ++n;
        return n;
    }

    public static int Distance(Utf8CodePointIterator begin, Utf8CodePointIterator end)
    {
        int n = 0;
        for (; begin != end; begin.Increment()) ++n;
        return n;
    }

    // 1-byte ('A'), 2-byte ('é' U+00E9), 3-byte ('文' U+6587), 4-byte ('😀' U+1F600)
    public static readonly byte[] kMixed = Raw("AÃ©æ\u0096\u0087ð\u009F\u0098\u0080");
}

public class UnsafeUtf8CodePointIteratorTest
{
    [Fact]
    public void EmptyString()
    {
        ReadOnlySpan<byte> empty = ""u8;
        var begin = UnsafeUtf8CodePointIterator.Begin(empty);
        var end = UnsafeUtf8CodePointIterator.End(empty);
        Assert.True(begin == end);
        Assert.True(new UnsafeUtf8CodePoints(empty).IsEmpty);
        Assert.Equal(0, CodePointIteratorTestUtil.Distance(begin, end));
    }

    [Fact]
    public void AsciiForwardAndBackward()
    {
        ReadOnlySpan<byte> str = "Hello"u8;
        var forwardChars = new List<int>();
        var slices = new List<string>();

        for (var it = UnsafeUtf8CodePointIterator.Begin(str); it != UnsafeUtf8CodePointIterator.End(str); ++it)
        {
            forwardChars.Add(it.Current);
            slices.Add(Str(it.Utf8));
            Assert.Equal(1, it.Utf8Size);
        }

        Assert.Equal(['H', 'e', 'l', 'l', 'o'], forwardChars);
        Assert.Equal(["H", "e", "l", "l", "o"], slices);

        // Backward iteration
        var backwardChars = new List<int>();
        var it2 = UnsafeUtf8CodePointIterator.End(str);
        while (it2 != UnsafeUtf8CodePointIterator.Begin(str))
        {
            --it2;
            backwardChars.Add(it2.Current);
        }
        Assert.Equal(['o', 'l', 'l', 'e', 'H'], backwardChars);
    }

    [Fact]
    public void PostIncrementAndDecrement()
    {
        ReadOnlySpan<byte> str = "ABC"u8;
        var it = UnsafeUtf8CodePointIterator.Begin(str);

        var it1 = it++;
        Assert.Equal('A', it1.Current);
        Assert.Equal('B', it.Current);

        var it2 = it--;
        Assert.Equal('B', it2.Current);
        Assert.Equal('A', it.Current);
    }

    [Fact]
    public void MultibyteCharacters()
    {
        ReadOnlySpan<byte> str = CodePointIteratorTestUtil.kMixed;
        var begin = UnsafeUtf8CodePointIterator.Begin(str);
        var end = UnsafeUtf8CodePointIterator.End(str);

        Assert.Equal(4, CodePointIteratorTestUtil.Distance(begin, end));

        var it = begin;
        Assert.Equal('A', it.Current);
        Assert.Equal("A"u8, it.Utf8);
        Assert.Equal(1, it.Utf8Size);

        ++it;
        Assert.Equal(0x00E9, it.Current);
        Assert.Equal(Raw("Ã©"), it.Utf8);
        Assert.Equal(2, it.Utf8Size);

        ++it;
        Assert.Equal(0x6587, it.Current);
        Assert.Equal(Raw("æ\u0096\u0087"), it.Utf8);
        Assert.Equal(3, it.Utf8Size);

        ++it;
        Assert.Equal(0x1F600, it.Current);
        Assert.Equal(Raw("ð\u009F\u0098\u0080"), it.Utf8);
        Assert.Equal(4, it.Utf8Size);

        ++it;
        Assert.True(it == end);

        // Retreat step by step
        --it;
        Assert.Equal(0x1F600, it.Current);
        --it;
        Assert.Equal(0x6587, it.Current);
        --it;
        Assert.Equal(0x00E9, it.Current);
        --it;
        Assert.Equal('A', it.Current);
        Assert.True(it == begin);
    }

    [Fact]
    public void Decode()
    {
        ReadOnlySpan<byte> str = CodePointIteratorTestUtil.kMixed;
        var it = UnsafeUtf8CodePointIterator.Begin(str);
        ReadOnlySpan<byte> utf8;

        Assert.Equal('A', it.Decode(out utf8));
        Assert.Equal("A"u8, utf8);
        ++it;
        Assert.Equal(0x00E9, it.Decode(out utf8));
        Assert.Equal(Raw("Ã©"), utf8);
        ++it;
        Assert.Equal(0x6587, it.Decode(out utf8));
        Assert.Equal(Raw("æ\u0096\u0087"), utf8);
        ++it;
        Assert.Equal(0x1F600, it.Decode(out utf8));
        Assert.Equal(Raw("ð\u009F\u0098\u0080"), utf8);
    }

    [Fact]
    public void ReverseIterator()
    {
        ReadOnlySpan<byte> str = CodePointIteratorTestUtil.kMixed;
        var range = new UnsafeUtf8CodePoints(str);
        var reversed = new List<int>();
        foreach (int cp in range.Reverse()) reversed.Add(cp);
        Assert.Equal([0x1F600, 0x6587, 0x00E9, 'A'], reversed);
    }

    [Fact]
    public void RangeForLoop()
    {
        ReadOnlySpan<byte> str = "テスト"u8;
        var collected = new List<int>();
        foreach (int cp in new UnsafeUtf8CodePoints(str))
        {
            collected.Add(cp);
        }
        Assert.Equal(['テ', 'ス', 'ト'], collected);
    }

    [Fact]
    public void RelationalOperators()
    {
        ReadOnlySpan<byte> str = "ABC"u8;
        var it0 = new UnsafeUtf8CodePointIterator(str, 0);
        var it1 = new UnsafeUtf8CodePointIterator(str, 1);
        var it2 = new UnsafeUtf8CodePointIterator(str, 2);

#pragma warning disable CS1718 // Comparison made to same variable
        Assert.True(it0 == it0);
        Assert.True(it0 != it1);
        Assert.True(it0 < it1);
        Assert.True(it0 <= it1);
        Assert.True(it0 <= it0);
        Assert.True(it1 > it0);
        Assert.True(it1 >= it0);
        Assert.True(it1 >= it1);
        Assert.True(it1 < it2);
#pragma warning restore CS1718
    }
}

public class Utf8CodePointIteratorTest
{
    [Fact]
    public void EmptyString()
    {
        ReadOnlySpan<byte> empty = ""u8;
        var begin = Utf8CodePointIterator.Begin(empty);
        var end = Utf8CodePointIterator.End(empty);
        Assert.True(begin == end);
        Assert.True(new Utf8CodePoints(empty).IsEmpty);
        Assert.Equal(0, CodePointIteratorTestUtil.Distance(begin, end));
    }

    [Fact]
    public void ValidCharactersForwardAndBackward()
    {
        ReadOnlySpan<byte> str = CodePointIteratorTestUtil.kMixed;
        var begin = Utf8CodePointIterator.Begin(str);
        var end = Utf8CodePointIterator.End(str);

        Assert.Equal(4, CodePointIteratorTestUtil.Distance(begin, end));

        var it = begin;
        Assert.Equal('A', it.Current);
        Assert.Equal("A"u8, it.Utf8);
        Assert.Equal(1, it.Utf8Size);

        ++it;
        Assert.Equal(0x00E9, it.Current);
        Assert.Equal(Raw("Ã©"), it.Utf8);
        Assert.Equal(2, it.Utf8Size);

        ++it;
        Assert.Equal(0x6587, it.Current);
        Assert.Equal(Raw("æ\u0096\u0087"), it.Utf8);
        Assert.Equal(3, it.Utf8Size);

        ++it;
        Assert.Equal(0x1F600, it.Current);
        Assert.Equal(Raw("ð\u009F\u0098\u0080"), it.Utf8);
        Assert.Equal(4, it.Utf8Size);

        ++it;
        Assert.True(it == end);

        // Retreat
        --it;
        Assert.Equal(0x1F600, it.Current);
        --it;
        Assert.Equal(0x6587, it.Current);
        --it;
        Assert.Equal(0x00E9, it.Current);
        --it;
        Assert.Equal('A', it.Current);
        Assert.True(it == begin);
    }

    // Asserts that accessing the iterator at byte offset `pos` of `str` fails
    // (C++: `*it`, `it.utf8()` and `it.utf8_size()` are Not(IsOk())).
    private static void ExpectInvalidAt(byte[] str, int pos)
    {
        Assert.Throws<StatusException>(() => { _ = new Utf8CodePointIterator(str, pos).Current; });
        Assert.Throws<StatusException>(() => { _ = new Utf8CodePointIterator(str, pos).Utf8; });
        Assert.Throws<StatusException>(() => { _ = new Utf8CodePointIterator(str, pos).Utf8Size; });
    }

    [Fact]
    public void InvalidUtf8Handling()
    {
        // Incomplete 2-byte lead (\xC2) followed by valid ASCII 'a'
        byte[] invalidStr = Raw("Â" + "a");
        var it = Utf8CodePointIterator.Begin(invalidStr);
        var end = Utf8CodePointIterator.End(invalidStr);

        // First byte is invalid
        Assert.Equal(0, it.Offset);
        ExpectInvalidAt(invalidStr, it.Offset);

        // Advances by 1 byte past the bad byte
        ++it;
        Assert.Equal('a', it.Current);
        Assert.Equal("a"u8, it.Utf8);
        Assert.Equal(1, it.Utf8Size);

        ++it;
        Assert.True(it == end);

        // Retreat step by step
        --it;
        Assert.Equal('a', it.Current);
        --it;
        Assert.False(it.TryGetCurrent(out _));
        ExpectInvalidAt(invalidStr, it.Offset);
        Assert.True(it == Utf8CodePointIterator.Begin(invalidStr));
    }

    [Fact]
    public void DecodeValid()
    {
        ReadOnlySpan<byte> str = CodePointIteratorTestUtil.kMixed;
        var it = Utf8CodePointIterator.Begin(str);
        ReadOnlySpan<byte> utf8;

        Assert.Equal('A', it.Decode(out utf8));
        Assert.Equal("A"u8, utf8);
        ++it;
        Assert.Equal(0x00E9, it.Decode(out utf8));
        Assert.Equal(Raw("Ã©"), utf8);
        ++it;
        Assert.Equal(0x6587, it.Decode(out utf8));
        Assert.Equal(Raw("æ\u0096\u0087"), utf8);
        ++it;
        Assert.Equal(0x1F600, it.Decode(out utf8));
        Assert.Equal(Raw("ð\u009F\u0098\u0080"), utf8);
    }

    [Fact]
    public void DecodeInvalid()
    {
        byte[] invalidStr = Raw("Â" + "a");
        var it = Utf8CodePointIterator.Begin(invalidStr);

        int pos = it.Offset;
        Assert.Throws<StatusException>(() => { new Utf8CodePointIterator(invalidStr, pos).Decode(out _); });
        ++it;
        Assert.Equal('a', it.Decode(out ReadOnlySpan<byte> utf8));
        Assert.Equal("a"u8, utf8);
    }

    [Fact]
    public void IsolatedOrphanTrailBytes()
    {
        // Orphan trail byte '\x80'
        byte[] str = Raw("a\u0080" + "b");
        var it = Utf8CodePointIterator.Begin(str);

        Assert.Equal('a', it.Current);
        ++it;
        int pos = it.Offset;
        Assert.Throws<StatusException>(() => { _ = new Utf8CodePointIterator(str, pos).Current; });
        ++it;
        Assert.Equal('b', it.Current);
        ++it;
        Assert.True(it == Utf8CodePointIterator.End(str));
    }

    [Fact]
    public void RangeForLoop()
    {
        ReadOnlySpan<byte> str = Raw("AÃ©");
        var cps = new List<int>();
        foreach (int? cp in new Utf8CodePoints(str))
        {
            Assert.NotNull(cp);
            cps.Add(cp.Value);
        }
        Assert.Equal(['A', 0x00E9], cps);
    }

    [Fact]
    public void ReverseIterator()
    {
        ReadOnlySpan<byte> str = Raw("AÃ©");
        var range = new Utf8CodePoints(str);
        var reversed = new List<int>();
        foreach (int? cp in range.Reverse())
        {
            Assert.NotNull(cp);
            reversed.Add(cp.Value);
        }
        Assert.Equal([0x00E9, 'A'], reversed);
    }
}
