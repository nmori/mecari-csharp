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

// C# port of subako_nlp/unicode/unicode_string.h/.cc.
//
// Differences from C++: the UTF-8 data is held as ReadOnlyMemory<byte> (the
// caller's buffer is referenced, not copied, as in C++), and the DCHECK'ed
// index preconditions are always checked and throw
// ArgumentOutOfRangeException.

using System.Text;

namespace Subako.Nlp.Unicode;

/// <summary>
/// A Unicode string representation that provides byte and code point views of
/// UTF-8 strings with the ability to cheaply map positions between the
/// representations.
///
/// Prefer accepting <see cref="UnicodeStringSlice"/> for function parameters.
/// </summary>
public sealed class UnicodeString
{
    private ReadOnlyMemory<byte> _str;
    private int _numCodePoints;
    private int[] _codePoints = [];
    // UTF-8 to code point indices: int[str.Length + 1].
    private int[] _utf8ToCodePoint = [0];
    // Code point to UTF-8 indices: int[numCodePoints + 1].
    private int[] _codePointToUtf8 = [0];

    public UnicodeString()
    {
    }

    /// <summary>Copy constructor.</summary>
    public UnicodeString(UnicodeString other)
    {
        _str = other._str;
        _numCodePoints = other._numCodePoints;
        _codePoints = (int[])other._codePoints.Clone();
        _utf8ToCodePoint = (int[])other._utf8ToCodePoint.Clone();
        _codePointToUtf8 = (int[])other._codePointToUtf8.Clone();
    }

    /// <summary>
    /// Creates a UnicodeString instance of <paramref name="str"/>. Throws a
    /// StatusException (InvalidArgument) if <paramref name="str"/> is not valid
    /// UTF-8. The data backing <paramref name="str"/> is not copied.
    /// </summary>
    public static UnicodeString FromUTF8(ReadOnlyMemory<byte> str)
    {
        var result = new UnicodeString();
        result.Set(str);
        return result;
    }

    /// <summary>Creates a UnicodeString from a .NET string (encoded as UTF-8).</summary>
    public static UnicodeString FromUTF8(string str) => FromUTF8(Encoding.UTF8.GetBytes(str));

    /// <summary>
    /// Throws if the given sentence is not well-formed UTF-8.
    /// Invalidates all slices derived from this instance prior to this call.
    /// </summary>
    public void Set(ReadOnlyMemory<byte> str)
    {
        int numCodePoints = Utf8Decode.Utf8StrLen(str.Span);
        ReadOnlySpan<byte> s = str.Span;
        var codePoints = new int[numCodePoints];
        var utf8ToCodePoint = new int[s.Length + 1];
        var codePointToUtf8 = new int[numCodePoints + 1];

        int codePointIndex = 0;
        int utf8Index = 0;
        while (utf8Index < s.Length)
        {
            // No need to check for errors because well-formedness is validated
            // in the Utf8StrLen call above.
            int codePoint = Utf8Decode.DecodeUtf8(s[utf8Index..], out int cpLen);
            codePoints[codePointIndex] = codePoint;
            codePointToUtf8[codePointIndex] = utf8Index;
            for (int i = 0; i < cpLen; i++)
            {
                utf8ToCodePoint[utf8Index + i] = codePointIndex;
            }
            ++codePointIndex;
            utf8Index += cpLen;
        }
        codePointToUtf8[codePointIndex] = utf8Index;
        utf8ToCodePoint[utf8Index] = codePointIndex;

        _str = str;
        _numCodePoints = numCodePoints;
        _codePoints = codePoints;
        _utf8ToCodePoint = utf8ToCodePoint;
        _codePointToUtf8 = codePointToUtf8;
    }

    /// <summary>Whether the string is empty.</summary>
    public bool IsEmpty => _str.IsEmpty;

    /// <summary>The number of UTF-8 code units (bytes).</summary>
    public int Utf8Size => _str.Length;

    /// <summary>The number of code points.</summary>
    public int Size => _numCodePoints;

    /// <summary>The original UTF-8 string.</summary>
    public ReadOnlyMemory<byte> Str => _str;

    /// <summary>The Unicode code points.</summary>
    public ReadOnlySpan<int> CodePoints => _codePoints;

    /// <summary>Returns the code point at code point index <paramref name="index"/>.</summary>
    public int CodePoint(int index)
    {
        CheckLt(index, _numCodePoints);
        return _codePoints[index];
    }

    /// <summary>The code point at the front as UTF-8. Requires non-empty.</summary>
    public ReadOnlyMemory<byte> Utf8Front() => Utf8CodePoint(0);

    /// <summary>The code point at the back as UTF-8. Requires non-empty.</summary>
    public ReadOnlyMemory<byte> Utf8Back() => Utf8CodePoint(Size - 1);

    /// <summary>The code point at code point index <paramref name="index"/> as UTF-8.</summary>
    public ReadOnlyMemory<byte> Utf8CodePoint(int index) => Utf8Slice(index, index + 1);

    /// <summary>
    /// A mapping from UTF-8 indexes to their corresponding code point index.
    /// Includes an element mapping Utf8Size to Size.
    /// </summary>
    public ReadOnlySpan<int> Utf8ToCodePointIndices => _utf8ToCodePoint;

    /// <summary>Converts a UTF-8 index to a code point index. Requires index &lt;= Utf8Size.</summary>
    public int Utf8ToCodePointIndex(int index)
    {
        CheckLe(index, _str.Length);
        return _utf8ToCodePoint[index];
    }

    /// <summary>
    /// A mapping from code point indexes to their corresponding UTF-8 index.
    /// Includes an element mapping Size to Utf8Size.
    /// </summary>
    public ReadOnlySpan<int> CodePointToUtf8Indices => _codePointToUtf8;

    /// <summary>Converts a code point index to a UTF-8 index. Requires index &lt;= Size.</summary>
    public int CodePointToUtf8Index(int index)
    {
        CheckLe(index, _numCodePoints);
        return _codePointToUtf8[index];
    }

    /// <summary>The code point substring [begin, end).</summary>
    public UnicodeStringSlice Slice(int begin, int end) => new UnicodeStringSlice(this).Slice(begin, end);

    /// <summary>The code point substring from <paramref name="begin"/> until the end.</summary>
    public UnicodeStringSlice Slice(int begin) => Slice(begin, Size);

    /// <summary>The UTF-8 substring of code points [begin, end).</summary>
    public ReadOnlyMemory<byte> Utf8Slice(int begin, int end)
    {
        CheckLe(begin, end);
        CheckLe(end, _numCodePoints);
        int utf8Begin = _codePointToUtf8[begin];
        int utf8End = _codePointToUtf8[end];
        return _str[utf8Begin..utf8End];
    }

    /// <summary>The UTF-8 substring from code point <paramref name="begin"/> until the end.</summary>
    public ReadOnlyMemory<byte> Utf8Slice(int begin)
    {
        CheckLe(begin, _numCodePoints);
        return _str[_codePointToUtf8[begin]..];
    }

    /// <summary>Clears this instance.</summary>
    public void Clear()
    {
        _str = default;
        _numCodePoints = 0;
        _codePoints = [];
        _utf8ToCodePoint = [0];
        _codePointToUtf8 = [0];
    }

    /// <summary>The string decoded as UTF-8 (port of <c>operator&lt;&lt;</c>).</summary>
    public override string ToString() => Encoding.UTF8.GetString(_str.Span);

    internal int[] CodePointsArray => _codePoints;

    internal int[] Utf8ToCodePointArray => _utf8ToCodePoint;

    internal int[] CodePointToUtf8Array => _codePointToUtf8;

    internal static void CheckLt(int index, int bound)
    {
        if ((uint)index >= (uint)bound)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Index must be < {bound}");
        }
    }

    internal static void CheckLe(int index, int bound)
    {
        if (index < 0 || index > bound)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Index must be <= {bound}");
        }
    }
}

/// <summary>
/// A view into a <see cref="UnicodeString"/> that doesn't own its contents.
/// Analogous to a span.
/// </summary>
public readonly struct UnicodeStringSlice
{
    private readonly ReadOnlyMemory<byte> _str;
    private readonly int[]? _codePoints;
    private readonly int[]? _codePointToUtf8Indices;
    // Offset of this slice with respect to _codePoints.
    private readonly int _offset;
    // Offset of this slice with respect to _str.
    private readonly int _utf8Offset;
    private readonly int _size;
    private readonly int[]? _utf8ToCodePointIndices;
    private readonly int _utf8Size;

    /// <summary>A slice of <paramref name="size"/> code points starting at code point <paramref name="begin"/>.</summary>
    public UnicodeStringSlice(UnicodeString src, int begin, int size)
    {
        UnicodeString.CheckLe(begin, src.Size);
        UnicodeString.CheckLe(begin + size, src.Size);
        _str = src.Str;
        _codePoints = src.CodePointsArray;
        _codePointToUtf8Indices = src.CodePointToUtf8Array;
        _offset = begin;
        _utf8Offset = _codePointToUtf8Indices[begin];
        _size = size;
        _utf8ToCodePointIndices = src.Utf8ToCodePointArray;
        _utf8Size = _codePointToUtf8Indices[begin + size] - _codePointToUtf8Indices[begin];
    }

    /// <summary>A slice from code point <paramref name="begin"/> until the end.</summary>
    public UnicodeStringSlice(UnicodeString src, int begin = 0)
        : this(src, begin, src.Size - begin)
    {
    }

    private UnicodeStringSlice(ReadOnlyMemory<byte> str, int[] codePoints, int[] codePointToUtf8Indices, int offset,
                               int utf8Offset, int size, int[] utf8ToCodePointIndices, int utf8Size)
    {
        _str = str;
        _codePoints = codePoints;
        _codePointToUtf8Indices = codePointToUtf8Indices;
        _offset = offset;
        _utf8Offset = utf8Offset;
        _size = size;
        _utf8ToCodePointIndices = utf8ToCodePointIndices;
        _utf8Size = utf8Size;
    }

    /// <summary>Whether the slice is empty.</summary>
    public bool IsEmpty => _size == 0;

    /// <summary>The number of UTF-8 code units (bytes).</summary>
    public int Utf8Size => _utf8Size;

    /// <summary>The number of code points.</summary>
    public int Size => _size;

    /// <summary>The UTF-8 text of this slice.</summary>
    public ReadOnlyMemory<byte> Str => _str.Slice(_utf8Offset, _utf8Size);

    /// <summary>The Unicode code points.</summary>
    public ReadOnlySpan<int> CodePoints => _codePoints is null ? default : _codePoints.AsSpan(_offset, _size);

    /// <summary>Returns the code point at code point index <paramref name="index"/>.</summary>
    public int CodePoint(int index)
    {
        UnicodeString.CheckLt(index, _size);
        return _codePoints![_offset + index];
    }

    /// <summary>The code point at <paramref name="index"/> as UTF-8.</summary>
    public ReadOnlyMemory<byte> Utf8CodePoint(int index) => Utf8Slice(index, index + 1);

    /// <summary>Converts a UTF-8 index to a code point index. Requires index &lt;= Utf8Size.</summary>
    public int Utf8ToCodePointIndex(int index)
    {
        UnicodeString.CheckLe(index, _utf8Size);
        return _utf8ToCodePointIndices![_utf8Offset + index] - _offset;
    }

    /// <summary>Converts a code point index to a UTF-8 index. Requires index &lt;= Size.</summary>
    public int CodePointToUtf8Index(int index)
    {
        UnicodeString.CheckLe(index, _size);
        return _codePointToUtf8Indices![_offset + index] - _utf8Offset;
    }

    /// <summary>The code point substring [begin, end).</summary>
    public UnicodeStringSlice Slice(int begin, int end)
    {
        UnicodeString.CheckLe(begin, end);
        UnicodeString.CheckLe(end, _size);
        if (_codePoints is null) return this;
        int utf8Begin = _codePointToUtf8Indices![_offset + begin];
        int utf8End = _codePointToUtf8Indices[_offset + end];
        return new UnicodeStringSlice(_str, _codePoints, _codePointToUtf8Indices, _offset + begin, utf8Begin,
                                      end - begin, _utf8ToCodePointIndices!, utf8End - utf8Begin);
    }

    /// <summary>The code point substring from <paramref name="begin"/> until the end.</summary>
    public UnicodeStringSlice Slice(int begin) => Slice(begin, Size);

    /// <summary>The UTF-8 substring of code points [begin, end).</summary>
    public ReadOnlyMemory<byte> Utf8Slice(int begin, int end)
    {
        UnicodeString.CheckLe(begin, end);
        UnicodeString.CheckLe(end, _size);
        if (_codePointToUtf8Indices is null) return default;
        int utf8Begin = _codePointToUtf8Indices[_offset + begin];
        int utf8End = _codePointToUtf8Indices[_offset + end];
        return _str[utf8Begin..utf8End];
    }

    /// <summary>The UTF-8 substring from code point <paramref name="begin"/> until the end.</summary>
    public ReadOnlyMemory<byte> Utf8Slice(int begin)
    {
        UnicodeString.CheckLe(begin, _size);
        if (_codePointToUtf8Indices is null) return default;
        int utf8Begin = _codePointToUtf8Indices[_offset + begin];
        return _str.Slice(utf8Begin, _utf8Size - (utf8Begin - _utf8Offset));
    }

    /// <summary>The code point at the front as UTF-8. Requires non-empty.</summary>
    public ReadOnlyMemory<byte> Utf8Front() => Utf8CodePoint(0);

    /// <summary>The code point at the back as UTF-8. Requires non-empty.</summary>
    public ReadOnlyMemory<byte> Utf8Back() => Utf8CodePoint(Size - 1);

    public override string ToString() => Encoding.UTF8.GetString(Str.Span);
}
