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

// C# port of subako_nlp/unicode/utf8_segment_by_predicate_iterator_test.cc.

using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

public class Utf8SegmentByPredicateIteratorTest
{
    // std::vector<std::pair<absl::string_view, bool>> results(begin, end).
    private static List<(string, bool)> Collect(Utf8SegmentByPredicateIterator begin,
        Utf8SegmentByPredicateIterator end)
    {
        var results = new List<(string, bool)>();
        for (; begin != end; ++begin)
        {
            var (segment, matches) = begin.Current;
            results.Add((Str(segment), matches));
        }
        return results;
    }

    // std::distance(begin, end).
    private static int Distance(Utf8SegmentByPredicateIterator begin, Utf8SegmentByPredicateIterator end)
    {
        int n = 0;
        for (; begin != end; ++begin) ++n;
        return n;
    }

    private static readonly Func<int, bool> IsA = c => c == 'a';

    [Fact]
    public void EmptyString()
    {
        ReadOnlySpan<byte> empty = ""u8;
        Func<int, bool> isA = c => c == 'a';
        var begin = Utf8SegmentByPredicateIterator.Begin(empty, isA);
        var end = Utf8SegmentByPredicateIterator.End();
        Assert.True(begin == end);
        Assert.True(begin == Utf8SegmentByPredicateIterator.End(empty));
        Assert.Equal(0, Distance(begin, end));

        var range = new Utf8SegmentsByPredicate(empty, isA);
        Assert.True(range.IsEmpty);
        Assert.True(range.Begin() == range.End());
    }

    [Fact]
    public void FirstSpan()
    {
        byte[] text = U8("aardvark");
        var begin = Utf8SegmentByPredicateIterator.Begin(text, IsA);
        var end = Utf8SegmentByPredicateIterator.End();
        var results = Collect(begin, end);

        Assert.Equal([("aa", true), ("rdv", false), ("a", true), ("rk", false)], results);
    }

    [Fact]
    public void FirstSpanNot()
    {
        byte[] text = U8("baboon");
        var begin = Utf8SegmentByPredicateIterator.Begin(text, IsA);
        var end = Utf8SegmentByPredicateIterator.End();
        var results = Collect(begin, end);

        Assert.Equal([("b", false), ("a", true), ("boon", false)], results);
    }

    [Fact]
    public void CallableLambda()
    {
        byte[] text = U8("aardvark");
        Func<int, bool> isA = c => c == 'a';
        var results = new List<(string, bool)>();
        foreach (var (segment, matches) in new Utf8SegmentsByPredicate(text, isA))
        {
            results.Add((Str(segment), matches));
        }
        Assert.Equal([("aa", true), ("rdv", false), ("a", true), ("rk", false)], results);
    }

    [Fact]
    public void TemporaryLambda()
    {
        byte[] text = U8("aardvark");
        var results = new List<(string, bool)>();
        foreach (var (segment, matches) in new Utf8SegmentsByPredicate(text, c => c == 'a'))
        {
            results.Add((Str(segment), matches));
        }
        Assert.Equal([("aa", true), ("rdv", false), ("a", true), ("rk", false)], results);
    }

    [Fact]
    public void SingleCharacterMatch()
    {
        byte[] text = U8("a");
        var begin = Utf8SegmentByPredicateIterator.Begin(text, IsA);
        var end = Utf8SegmentByPredicateIterator.End();
        Assert.Equal([("a", true)], Collect(begin, end));
    }

    [Fact]
    public void SingleCharacterNoMatch()
    {
        byte[] text = U8("b");
        var begin = Utf8SegmentByPredicateIterator.Begin(text, IsA);
        var end = Utf8SegmentByPredicateIterator.End();
        Assert.Equal([("b", false)], Collect(begin, end));
    }

    [Fact]
    public void AllMatch()
    {
        byte[] text = U8("aaaa");
        var begin = Utf8SegmentByPredicateIterator.Begin(text, IsA);
        var end = Utf8SegmentByPredicateIterator.End();
        Assert.Equal([("aaaa", true)], Collect(begin, end));
    }

    [Fact]
    public void NoneMatch()
    {
        byte[] text = U8("bbbb");
        var begin = Utf8SegmentByPredicateIterator.Begin(text, IsA);
        var end = Utf8SegmentByPredicateIterator.End();
        Assert.Equal([("bbbb", false)], Collect(begin, end));
    }

    [Fact]
    public void PostIncrement()
    {
        byte[] text = U8("ab");
        var it = Utf8SegmentByPredicateIterator.Begin(text, IsA);

        var it1 = it++;
        Assert.Equal("a", Str(it1.Current.Utf8));
        Assert.True(it1.Current.PredicateResult);
        Assert.Equal("b", Str(it.Current.Utf8));
        Assert.False(it.Current.PredicateResult);
    }

    [Fact]
    public void AccessorMethods()
    {
        byte[] text = U8("hello123world");
        Func<int, bool> isDigit = c => c >= '0' && c <= '9';
        var it = Utf8SegmentByPredicateIterator.Begin(text, isDigit);

        Assert.Equal("hello", Str(it.Utf8));
        Assert.Equal(5, it.Utf8Size);
        Assert.False(it.PredicateResult);

        ++it;
        Assert.Equal("123", Str(it.Utf8));
        Assert.Equal(3, it.Utf8Size);
        Assert.True(it.PredicateResult);

        ++it;
        Assert.Equal("world", Str(it.Utf8));
        Assert.Equal(5, it.Utf8Size);
        Assert.False(it.PredicateResult);

        ++it;
        Assert.True(it == Utf8SegmentByPredicateIterator.End());
    }

    [Fact]
    public void AlternatingSegments()
    {
        byte[] text = U8("123abc456def789");
        Func<int, bool> isDigit = c => c >= '0' && c <= '9';
        var begin = Utf8SegmentByPredicateIterator.Begin(text, isDigit);
        var end = Utf8SegmentByPredicateIterator.End();

        Assert.Equal([("123", true), ("abc", false), ("456", true), ("def", false), ("789", true)],
            Collect(begin, end));
    }

    [Fact]
    public void MixedPunctuationAndWords()
    {
        byte[] text = U8("!!!hello???world!!!");
        Func<int, bool> isPunct = c => c == '!' || c == '?';
        var begin = Utf8SegmentByPredicateIterator.Begin(text, isPunct);
        var end = Utf8SegmentByPredicateIterator.End();

        Assert.Equal([("!!!", true), ("hello", false), ("???", true), ("world", false), ("!!!", true)],
            Collect(begin, end));
    }
}
