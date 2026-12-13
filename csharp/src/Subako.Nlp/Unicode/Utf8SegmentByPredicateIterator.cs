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

// C# port of subako_nlp/unicode/utf8_segment_by_predicate_iterator.h/.cc.

namespace Subako.Nlp.Unicode;

/// <summary>
/// An input iterator over consecutive substrings of a UTF-8 string where each
/// substring is the longest sequence of code points for which the predicate
/// evaluates to the same boolean value.
///
/// Yields segments (<see cref="Utf8"/>) and the boolean value of the predicate
/// for the code points in that segment (<see cref="PredicateResult"/>).
/// Ill-formed UTF-8 bytes are passed to the predicate as U+FFFD, one byte at a
/// time (C++ <c>DecodeUtf8</c> semantics).
/// </summary>
public ref struct Utf8SegmentByPredicateIterator
{
    private readonly ReadOnlySpan<byte> _str;
    private readonly Func<int, bool>? _predicate;
    private int _remaining;       // offset of the remaining text
    private int _segmentStart;
    private int _segmentLength;
    private bool _predicateResult;
    private bool _isEnd;

    /// <summary>Constructs an iterator pointing to the first segment of <paramref name="utf8Str"/>.</summary>
    public Utf8SegmentByPredicateIterator(ReadOnlySpan<byte> utf8Str, Func<int, bool> predicate)
    {
        _str = utf8Str;
        _predicate = predicate;
        _remaining = 0;
        _segmentStart = 0;
        _segmentLength = 0;
        _predicateResult = false;
        _isEnd = false;
        Advance();
    }

    /// <summary>Begin iterator.</summary>
    public static Utf8SegmentByPredicateIterator Begin(ReadOnlySpan<byte> utf8Str, Func<int, bool> predicate) =>
        new(utf8Str, predicate);

    /// <summary>End iterator.</summary>
    public static Utf8SegmentByPredicateIterator End() => default;

    /// <summary>End iterator (the string is ignored).</summary>
    public static Utf8SegmentByPredicateIterator End(ReadOnlySpan<byte> utf8Str) => End();

    /// <summary>Whether this is an end iterator.</summary>
    public readonly bool IsEnd => _isEnd || _predicate is null;

    /// <summary>The UTF-8 byte slice corresponding to the current segment. Requires: not at end.</summary>
    public readonly ReadOnlySpan<byte> Utf8
    {
        get
        {
            CheckNotEnd();
            return _str.Slice(_segmentStart, _segmentLength);
        }
    }

    /// <summary>The byte size of the current segment. Requires: not at end.</summary>
    public readonly int Utf8Size
    {
        get
        {
            CheckNotEnd();
            return _segmentLength;
        }
    }

    /// <summary>The byte offset of the current segment within the string. Requires: not at end.</summary>
    public readonly int Offset
    {
        get
        {
            CheckNotEnd();
            return _segmentStart;
        }
    }

    /// <summary>Whether the predicate holds for the current segment. Requires: not at end.</summary>
    public readonly bool PredicateResult
    {
        get
        {
            CheckNotEnd();
            return _predicateResult;
        }
    }

    /// <summary>The current segment (C++ <c>operator*</c>). Requires: not at end.</summary>
    public readonly Utf8Segment Current => new(Utf8, _segmentStart, _predicateResult);

    /// <summary>Advances to the next segment. Requires: iterator is not at end.</summary>
    public void Increment()
    {
        CheckNotEnd();
        Advance();
    }

    public static Utf8SegmentByPredicateIterator operator ++(Utf8SegmentByPredicateIterator it)
    {
        it.Increment();
        return it;
    }

    public static bool operator ==(Utf8SegmentByPredicateIterator lhs, Utf8SegmentByPredicateIterator rhs)
    {
        if (lhs.IsEnd && rhs.IsEnd) return true;
        if (lhs.IsEnd != rhs.IsEnd) return false;
        return lhs._str == rhs._str &&
               lhs._segmentStart == rhs._segmentStart &&
               lhs._segmentLength == rhs._segmentLength &&
               lhs._remaining == rhs._remaining;
    }

    public static bool operator !=(Utf8SegmentByPredicateIterator lhs, Utf8SegmentByPredicateIterator rhs) =>
        !(lhs == rhs);

    public override readonly bool Equals(object? obj) => false;

    public override readonly int GetHashCode() => _segmentStart;

    private readonly void CheckNotEnd()
    {
        if (IsEnd) throw new InvalidOperationException("Iterator is at end");
    }

    private void Advance()
    {
        if (_remaining >= _str.Length)
        {
            _isEnd = true;
            _segmentStart = 0;
            _segmentLength = 0;
            _predicateResult = false;
            return;
        }
        Func<int, bool> predicate = _predicate!;
        ReadOnlySpan<byte> remaining = _str[_remaining..];
        int c = Utf8Decode.DecodeUtf8(remaining, out int mblen);
        bool currentState = predicate(c);
        int segmentStart = _remaining;
        int segmentLen = mblen;
        remaining = remaining[mblen..];

        while (!remaining.IsEmpty)
        {
            c = Utf8Decode.DecodeUtf8(remaining, out mblen);
            bool state = predicate(c);
            if (state != currentState)
            {
                break;
            }
            segmentLen += mblen;
            remaining = remaining[mblen..];
        }
        _segmentStart = segmentStart;
        _segmentLength = segmentLen;
        _predicateResult = currentState;
        _remaining = segmentStart + segmentLen;
    }
}

/// <summary>A segment yielded by <see cref="Utf8SegmentsByPredicate"/>.</summary>
public readonly ref struct Utf8Segment
{
    public Utf8Segment(ReadOnlySpan<byte> utf8, int offset, bool predicateResult)
    {
        Utf8 = utf8;
        Offset = offset;
        PredicateResult = predicateResult;
    }

    /// <summary>The segment text.</summary>
    public ReadOnlySpan<byte> Utf8 { get; }

    /// <summary>Byte offset of the segment in the whole string.</summary>
    public int Offset { get; }

    /// <summary>The predicate value shared by all code points of the segment.</summary>
    public bool PredicateResult { get; }

    public void Deconstruct(out ReadOnlySpan<byte> utf8, out bool predicateResult)
    {
        utf8 = Utf8;
        predicateResult = PredicateResult;
    }
}

/// <summary>
/// A lightweight range representing a sequence of UTF-8 segments partitioned
/// by a predicate (port of <c>Utf8SegmentsByPredicate</c>):
/// <c>foreach (var (segment, matches) in new Utf8SegmentsByPredicate(text, pred))</c>.
/// </summary>
public readonly ref struct Utf8SegmentsByPredicate
{
    private readonly ReadOnlySpan<byte> _str;
    private readonly Func<int, bool> _predicate;

    public Utf8SegmentsByPredicate(ReadOnlySpan<byte> utf8Str, Func<int, bool> predicate)
    {
        _str = utf8Str;
        _predicate = predicate;
    }

    public Utf8SegmentByPredicateIterator Begin() => Utf8SegmentByPredicateIterator.Begin(_str, _predicate);

    public Utf8SegmentByPredicateIterator End() => Utf8SegmentByPredicateIterator.End();

    public bool IsEmpty => _str.IsEmpty;

    public ReadOnlySpan<byte> Str => _str;

    public Enumerator GetEnumerator() => new(_str, _predicate);

    public ref struct Enumerator
    {
        private Utf8SegmentByPredicateIterator _it;
        private bool _started;

        internal Enumerator(ReadOnlySpan<byte> str, Func<int, bool> predicate)
        {
            _it = Utf8SegmentByPredicateIterator.Begin(str, predicate);
            _started = false;
        }

        public readonly Utf8Segment Current => _it.Current;

        public bool MoveNext()
        {
            if (_started && !_it.IsEnd)
            {
                _it.Increment();
            }
            _started = true;
            return !_it.IsEnd;
        }
    }
}
