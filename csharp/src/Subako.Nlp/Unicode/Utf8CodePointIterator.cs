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

// C# port of subako_nlp/unicode/utf8_code_point_iterator.h/.cc.
//
// The C++ bidirectional iterators hold a pointer into the string; here they
// are ref structs holding the whole UTF-8 span and a byte offset
// (<see cref="Offset"/> corresponds to ptr() - begin). The C++ operators
// *it, ++it, --it map to Current, ++ and --; the range classes support
// foreach and reverse iteration.

using Mecari.Deps.Abseil;

namespace Subako.Nlp.Unicode;

/// <summary>
/// Bidirectional iterator over the code points of a structurally valid UTF-8
/// string (port of <c>UnsafeUtf8CodePointIterator</c>).
/// </summary>
public ref struct UnsafeUtf8CodePointIterator
{
    private readonly ReadOnlySpan<byte> _str;
    private int _pos;

    /// <summary>Constructs an iterator pointing to the beginning of <paramref name="utf8Str"/>.</summary>
    public UnsafeUtf8CodePointIterator(ReadOnlySpan<byte> utf8Str)
    {
        _str = utf8Str;
        _pos = 0;
    }

    /// <summary>
    /// Constructs an iterator pointing to <paramref name="byteOffset"/> within <paramref name="utf8Str"/>.
    /// Requires: <c>byteOffset &lt;= utf8Str.Length</c>.
    /// </summary>
    public UnsafeUtf8CodePointIterator(ReadOnlySpan<byte> utf8Str, int byteOffset)
    {
        if ((uint)byteOffset > (uint)utf8Str.Length) throw new ArgumentOutOfRangeException(nameof(byteOffset));
        _str = utf8Str;
        _pos = byteOffset;
    }

    /// <summary>Begin iterator.</summary>
    public static UnsafeUtf8CodePointIterator Begin(ReadOnlySpan<byte> utf8Str) => new(utf8Str, 0);

    /// <summary>End iterator.</summary>
    public static UnsafeUtf8CodePointIterator End(ReadOnlySpan<byte> utf8Str) => new(utf8Str, utf8Str.Length);

    /// <summary>
    /// Dereferences the iterator to obtain the current Unicode code point.
    /// Input must be structurally valid UTF-8.
    /// Requires: iterator is not at end.
    /// </summary>
    public readonly int Current => Utf8Decode.UnsafeFirstUtf8CodePoint(_str[_pos..]);

    /// <summary>The byte offset of the iterator in the string (C++ <c>ptr() - begin</c>).</summary>
    public readonly int Offset => _pos;

    /// <summary>The underlying string.</summary>
    public readonly ReadOnlySpan<byte> String => _str;

    /// <summary>
    /// Returns the current code point and the UTF-8 byte slice corresponding to it.
    /// Requires: iterator is not at end.
    /// </summary>
    public readonly int Decode(out ReadOnlySpan<byte> utf8)
    {
        ReadOnlySpan<byte> rest = _str[_pos..];
        int cp = Utf8Decode.DecodeUtf8(rest, out int len);
        utf8 = rest[..len];
        return cp;
    }

    /// <summary>
    /// Returns the UTF-8 byte slice corresponding to the current code point.
    /// Requires: iterator is not at end.
    /// </summary>
    public readonly ReadOnlySpan<byte> Utf8 => _str.Slice(_pos, Utf8Size);

    /// <summary>
    /// Returns the byte size of the current code point (1 to 4).
    /// Requires: iterator is not at end.
    /// </summary>
    public readonly int Utf8Size => Math.Min(Utf8Decode.FirstUtf8CodePointLen(_str[_pos]), _str.Length - _pos);

    /// <summary>Advances to the next code point. Requires: iterator is not at end.</summary>
    public void Increment()
    {
        if (_pos >= _str.Length) throw new InvalidOperationException("Iterator is at end");
        // Clamped to the end for truncated input (undefined behavior in C++).
        _pos = Math.Min(_pos + Utf8Decode.FirstUtf8CodePointLen(_str[_pos]), _str.Length);
    }

    /// <summary>Retreats to the previous code point. Requires: iterator is not at begin.</summary>
    public void Decrement()
    {
        if (_pos <= 0) throw new InvalidOperationException("Iterator is at begin");
        _pos = Utf8Decode.UnsafeLastUtf8CodePointStart(_str[.._pos]);
    }

    public static UnsafeUtf8CodePointIterator operator ++(UnsafeUtf8CodePointIterator it)
    {
        it.Increment();
        return it;
    }

    public static UnsafeUtf8CodePointIterator operator --(UnsafeUtf8CodePointIterator it)
    {
        it.Decrement();
        return it;
    }

    public static bool operator ==(UnsafeUtf8CodePointIterator lhs, UnsafeUtf8CodePointIterator rhs) =>
        lhs._pos == rhs._pos;

    public static bool operator !=(UnsafeUtf8CodePointIterator lhs, UnsafeUtf8CodePointIterator rhs) =>
        !(lhs == rhs);

    public static bool operator <(UnsafeUtf8CodePointIterator lhs, UnsafeUtf8CodePointIterator rhs) =>
        lhs._pos < rhs._pos;

    public static bool operator <=(UnsafeUtf8CodePointIterator lhs, UnsafeUtf8CodePointIterator rhs) =>
        !(rhs < lhs);

    public static bool operator >(UnsafeUtf8CodePointIterator lhs, UnsafeUtf8CodePointIterator rhs) =>
        rhs < lhs;

    public static bool operator >=(UnsafeUtf8CodePointIterator lhs, UnsafeUtf8CodePointIterator rhs) =>
        !(lhs < rhs);

    public override readonly bool Equals(object? obj) => false;

    public override readonly int GetHashCode() => _pos;
}

/// <summary>
/// Bidirectional iterator over the code points of a possibly invalid UTF-8
/// string (port of <c>Utf8CodePointIterator</c>). Ill-formed bytes are stepped
/// over one byte at a time, and accessing them throws InvalidArgument (the
/// C++ iterator returns an error status).
/// </summary>
public ref struct Utf8CodePointIterator
{
    private readonly ReadOnlySpan<byte> _str;
    private int _pos;

    /// <summary>Constructs an iterator pointing to the beginning of <paramref name="utf8Str"/>.</summary>
    public Utf8CodePointIterator(ReadOnlySpan<byte> utf8Str)
    {
        _str = utf8Str;
        _pos = 0;
    }

    /// <summary>
    /// Constructs an iterator pointing to <paramref name="byteOffset"/> within <paramref name="utf8Str"/>.
    /// Requires: <c>byteOffset &lt;= utf8Str.Length</c>.
    /// </summary>
    public Utf8CodePointIterator(ReadOnlySpan<byte> utf8Str, int byteOffset)
    {
        if ((uint)byteOffset > (uint)utf8Str.Length) throw new ArgumentOutOfRangeException(nameof(byteOffset));
        _str = utf8Str;
        _pos = byteOffset;
    }

    /// <summary>Begin iterator.</summary>
    public static Utf8CodePointIterator Begin(ReadOnlySpan<byte> utf8Str) => new(utf8Str, 0);

    /// <summary>End iterator.</summary>
    public static Utf8CodePointIterator End(ReadOnlySpan<byte> utf8Str) => new(utf8Str, utf8Str.Length);

    /// <summary>The byte offset of the iterator in the string (C++ <c>ptr() - begin</c>).</summary>
    public readonly int Offset => _pos;

    /// <summary>The underlying string.</summary>
    public readonly ReadOnlySpan<byte> String => _str;

    /// <summary>
    /// Dereferences the iterator to obtain the current Unicode code point.
    /// Throws InvalidArgument if the byte sequence is invalid UTF-8.
    /// Requires: iterator is not at end.
    /// </summary>
    public readonly int Current
    {
        get
        {
            if (!Utf8Decode.DecodeUtf8(_str[_pos..], out int cp, out _))
            {
                throw Status.InvalidArgument("Invalid UTF-8");
            }
            return cp;
        }
    }

    /// <summary>Non-throwing variant of <see cref="Current"/>: false on invalid UTF-8.</summary>
    public readonly bool TryGetCurrent(out int codePoint) => Utf8Decode.DecodeUtf8(_str[_pos..], out codePoint, out _);

    /// <summary>
    /// Returns the current code point and the UTF-8 byte slice corresponding to it.
    /// Throws InvalidArgument if the byte sequence is invalid UTF-8.
    /// Requires: iterator is not at end.
    /// </summary>
    public readonly int Decode(out ReadOnlySpan<byte> utf8)
    {
        ReadOnlySpan<byte> rest = _str[_pos..];
        if (!Utf8Decode.DecodeUtf8(rest, out int cp, out int len))
        {
            throw Status.InvalidArgument("Invalid UTF-8");
        }
        utf8 = rest[..len];
        return cp;
    }

    /// <summary>
    /// Returns the UTF-8 byte slice corresponding to the current code point.
    /// Throws InvalidArgument if the byte sequence is invalid UTF-8.
    /// </summary>
    public readonly ReadOnlySpan<byte> Utf8
    {
        get
        {
            Decode(out ReadOnlySpan<byte> utf8);
            return utf8;
        }
    }

    /// <summary>
    /// Returns the byte size of the current code point (1 to 4).
    /// Throws InvalidArgument if the byte sequence is invalid UTF-8.
    /// </summary>
    public readonly int Utf8Size
    {
        get
        {
            if (!Utf8Decode.DecodeUtf8(_str[_pos..], out _, out int len))
            {
                throw Status.InvalidArgument("Invalid UTF-8");
            }
            return len;
        }
    }

    /// <summary>
    /// Advances to the next code point. On invalid UTF-8, advances by 1 byte.
    /// Requires: iterator is not at end.
    /// </summary>
    public void Increment()
    {
        if (_pos >= _str.Length) throw new InvalidOperationException("Iterator is at end");
        if (!Utf8Decode.DecodeUtf8(_str[_pos..], out _, out int len))
        {
            _pos += 1;
        }
        else
        {
            _pos += len;
        }
    }

    /// <summary>
    /// Retreats to the previous code point. On invalid UTF-8, retreats by 1 byte.
    /// Requires: iterator is not at begin.
    /// </summary>
    public void Decrement()
    {
        if (_pos <= 0) throw new InvalidOperationException("Iterator is at begin");
        if (!Utf8Decode.DecodeLastUtf8(_str[.._pos], out _, out int len))
        {
            _pos -= 1;
        }
        else
        {
            _pos -= len;
        }
    }

    public static Utf8CodePointIterator operator ++(Utf8CodePointIterator it)
    {
        it.Increment();
        return it;
    }

    public static Utf8CodePointIterator operator --(Utf8CodePointIterator it)
    {
        it.Decrement();
        return it;
    }

    public static bool operator ==(Utf8CodePointIterator lhs, Utf8CodePointIterator rhs) => lhs._pos == rhs._pos;

    public static bool operator !=(Utf8CodePointIterator lhs, Utf8CodePointIterator rhs) => !(lhs == rhs);

    public static bool operator <(Utf8CodePointIterator lhs, Utf8CodePointIterator rhs) => lhs._pos < rhs._pos;

    public static bool operator <=(Utf8CodePointIterator lhs, Utf8CodePointIterator rhs) => !(rhs < lhs);

    public static bool operator >(Utf8CodePointIterator lhs, Utf8CodePointIterator rhs) => rhs < lhs;

    public static bool operator >=(Utf8CodePointIterator lhs, Utf8CodePointIterator rhs) => !(lhs < rhs);

    public override readonly bool Equals(object? obj) => false;

    public override readonly int GetHashCode() => _pos;
}

/// <summary>
/// Range over the code points of a structurally valid UTF-8 string (port of
/// <c>UnsafeUtf8CodePoints</c>). Supports <c>foreach</c> (yielding code points)
/// and <see cref="Reverse"/>.
/// </summary>
public readonly ref struct UnsafeUtf8CodePoints
{
    private readonly ReadOnlySpan<byte> _str;

    public UnsafeUtf8CodePoints(ReadOnlySpan<byte> utf8Str)
    {
        _str = utf8Str;
    }

    public UnsafeUtf8CodePointIterator Begin() => UnsafeUtf8CodePointIterator.Begin(_str);

    public UnsafeUtf8CodePointIterator End() => UnsafeUtf8CodePointIterator.End(_str);

    public bool IsEmpty => _str.IsEmpty;

    public ReadOnlySpan<byte> Str => _str;

    public Enumerator GetEnumerator() => new(_str);

    /// <summary>Iterates the code points from last to first (C++ rbegin()/rend()).</summary>
    public ReverseEnumerable Reverse() => new(_str);

    public ref struct Enumerator
    {
        private UnsafeUtf8CodePointIterator _it;
        private int _next;
        private readonly int _end;

        internal Enumerator(ReadOnlySpan<byte> str)
        {
            _it = UnsafeUtf8CodePointIterator.Begin(str);
            _next = 0;
            _end = str.Length;
        }

        public readonly int Current => _it.Current;

        /// <summary>The iterator positioned at the current code point.</summary>
        public readonly UnsafeUtf8CodePointIterator Iterator => _it;

        public bool MoveNext()
        {
            if (_next >= _end) return false;
            _it = new UnsafeUtf8CodePointIterator(_it.String, _next);
            _next = _it.Offset + _it.Utf8Size;
            return true;
        }
    }

    public readonly ref struct ReverseEnumerable
    {
        private readonly ReadOnlySpan<byte> _str;

        internal ReverseEnumerable(ReadOnlySpan<byte> str)
        {
            _str = str;
        }

        public ReverseEnumerator GetEnumerator() => new(_str);
    }

    public ref struct ReverseEnumerator
    {
        private UnsafeUtf8CodePointIterator _it;

        internal ReverseEnumerator(ReadOnlySpan<byte> str)
        {
            _it = UnsafeUtf8CodePointIterator.End(str);
        }

        public readonly int Current => _it.Current;

        /// <summary>The iterator positioned at the current code point (C++ <c>std::prev(rit.base())</c>).</summary>
        public readonly UnsafeUtf8CodePointIterator Iterator => _it;

        public bool MoveNext()
        {
            if (_it.Offset <= 0) return false;
            _it.Decrement();
            return true;
        }
    }
}

/// <summary>
/// Range over the code points of a possibly invalid UTF-8 string (port of
/// <c>Utf8CodePoints</c>). <c>foreach</c> yields <c>int?</c>: the code point,
/// or null for an ill-formed byte (the C++ range yields an error status).
/// </summary>
public readonly ref struct Utf8CodePoints
{
    private readonly ReadOnlySpan<byte> _str;

    public Utf8CodePoints(ReadOnlySpan<byte> utf8Str)
    {
        _str = utf8Str;
    }

    public Utf8CodePointIterator Begin() => Utf8CodePointIterator.Begin(_str);

    public Utf8CodePointIterator End() => Utf8CodePointIterator.End(_str);

    public bool IsEmpty => _str.IsEmpty;

    public ReadOnlySpan<byte> Str => _str;

    public Enumerator GetEnumerator() => new(_str);

    /// <summary>Iterates the code points from last to first (C++ rbegin()/rend()).</summary>
    public ReverseEnumerable Reverse() => new(_str);

    public ref struct Enumerator
    {
        private Utf8CodePointIterator _it;
        private bool _started;

        internal Enumerator(ReadOnlySpan<byte> str)
        {
            _it = Utf8CodePointIterator.Begin(str);
            _started = false;
        }

        public readonly int? Current => _it.TryGetCurrent(out int cp) ? cp : null;

        /// <summary>The iterator positioned at the current code point.</summary>
        public readonly Utf8CodePointIterator Iterator => _it;

        public bool MoveNext()
        {
            if (_started)
            {
                _it.Increment();
            }
            _started = true;
            return _it.Offset < _it.String.Length;
        }
    }

    public readonly ref struct ReverseEnumerable
    {
        private readonly ReadOnlySpan<byte> _str;

        internal ReverseEnumerable(ReadOnlySpan<byte> str)
        {
            _str = str;
        }

        public ReverseEnumerator GetEnumerator() => new(_str);
    }

    public ref struct ReverseEnumerator
    {
        private Utf8CodePointIterator _it;

        internal ReverseEnumerator(ReadOnlySpan<byte> str)
        {
            _it = Utf8CodePointIterator.End(str);
        }

        public readonly int? Current => _it.TryGetCurrent(out int cp) ? cp : null;

        /// <summary>The iterator positioned at the current code point.</summary>
        public readonly Utf8CodePointIterator Iterator => _it;

        public bool MoveNext()
        {
            if (_it.Offset <= 0) return false;
            _it.Decrement();
            return true;
        }
    }
}
