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


// C# port of mecari/japanese_moras.h/.cc.

using System.Text;
using Subako.Nlp.Unicode;

namespace Mecari;

/// <summary>How <see cref="MoraIterator"/> handles non-mora parts of the input.</summary>
public enum NonMoraHandling : byte
{
    /// <summary>Omits non-mora parts of the string.</summary>
    OmitNonMora,

    /// <summary>Yields non-mora parts of the string as individual code points.</summary>
    YieldNonMoraAsIndividualCodePoints,

    /// <summary>Yields non-mora parts of the string as contiguous spans.</summary>
    YieldNonMoraAsContiguousSpans,
}

/// <summary>
/// Iterates over hiragana or katakana mora of a UTF-8 string.
/// <see cref="Current"/> is the current mora; <see cref="CurrentOffset"/> /
/// <see cref="CurrentLength"/> give its byte range in the original input.
/// Also usable with <c>foreach</c> (<see cref="GetEnumerator"/>).
/// </summary>
public ref struct MoraIterator
{
    private ReadOnlySpan<byte> _input;
    private readonly ReadOnlySpan<byte> _original;
    private int _pos;
    private int _curStart;
    private int _curLen;
    private bool _atEnd;
    private readonly NonMoraHandling _nonMoraHandling;
    private bool _started;

    /// <summary><paramref name="nonMoraHandling"/> controls how non-mora parts are yielded.</summary>
    public MoraIterator(ReadOnlySpan<byte> input, NonMoraHandling nonMoraHandling)
    {
        _original = input;
        _input = input;
        _pos = 0;
        _nonMoraHandling = nonMoraHandling;
        _atEnd = false;
        _started = true;
        Next();
    }

    /// <summary>The end iterator.</summary>
    public MoraIterator()
    {
        _atEnd = true;
    }

    /// <summary>The current mora.</summary>
    public readonly ReadOnlySpan<byte> Current => _original.Slice(_curStart, _curLen);

    /// <summary>Byte offset of the current mora in the original input.</summary>
    public readonly int CurrentOffset => _curStart;

    /// <summary>Byte length of the current mora.</summary>
    public readonly int CurrentLength => _curLen;

    /// <summary>Advances to the next mora (C++ <c>operator++</c>).</summary>
    public void Increment() => Next();

    public readonly bool AtEnd => _atEnd;

    /// <summary>
    /// Iterator equality as in C++: two iterators are equal when both are at
    /// the end or both point at the same remaining input position.
    /// </summary>
    public readonly bool IsSameAs(in MoraIterator other) =>
        _atEnd ? other._atEnd : !other._atEnd && _pos == other._pos;

    /// <summary>foreach support: the first <see cref="MoveNext"/> keeps the first mora.</summary>
    public readonly MoraIterator GetEnumerator()
    {
        MoraIterator copy = this;
        copy._started = false;
        return copy;
    }

    public bool MoveNext()
    {
        if (!_started)
        {
            _started = true;
            return !_atEnd;
        }
        if (_atEnd) return false;
        Next();
        return !_atEnd;
    }

    private void Next()
    {
        while (true)
        {
            if (_input.IsEmpty)
            {
                _atEnd = true;
                return;
            }
            int w = Utf8Decode.DecodeUtf8(_input, out int mblen);
            if (JapaneseMoras.IsKana(w))
            {
                // Hiragana, Katakana or ー
                _curStart = _pos;
                _curLen = mblen;
                Advance(mblen);
                if (!JapaneseMoras.IsNoYoonAfter(w) && !_input.IsEmpty)
                {
                    int next = Utf8Decode.DecodeUtf8(_input, out mblen);
                    if (JapaneseMoras.IsYoon(next))
                    {
                        _curLen += mblen;
                        Advance(mblen);
                    }
                }
                break;
            }
            else if (_nonMoraHandling != NonMoraHandling.OmitNonMora)
            {
                int nonMoraLen = mblen;
                if (_nonMoraHandling == NonMoraHandling.YieldNonMoraAsContiguousSpans)
                {
                    while (nonMoraLen < _input.Length)
                    {
                        int cp = Utf8Decode.DecodeUtf8(_input[nonMoraLen..], out mblen);
                        if (JapaneseMoras.IsKana(cp)) break;
                        nonMoraLen += mblen;
                    }
                }
                _curStart = _pos;
                _curLen = nonMoraLen;
                Advance(nonMoraLen);
                break;
            }
            Advance(mblen);
        }
    }

    private void Advance(int n)
    {
        _input = _input[n..];
        _pos += n;
    }
}

/// <summary>Mora splitting helpers (port of <c>japanese_moras.h</c>).</summary>
public static class JapaneseMoras
{
    internal static bool IsKana(int c) =>
        (c >= 'ぁ' && c <= 'ゖ') || (c >= 'ァ' && c <= 'ヺ') || c == 'ー';

    internal static bool IsYoon(int c) =>
        c == 'ぁ' || c == 'ぃ' || c == 'ぅ' || c == 'ぇ' || c == 'ぉ' ||
        c == 'ゎ' || c == 'ゃ' || c == 'ゅ' || c == 'ょ' || c == 'ァ' ||
        c == 'ィ' || c == 'ゥ' || c == 'ェ' || c == 'ォ' || c == 'ヮ' ||
        c == 'ャ' || c == 'ュ' || c == 'ョ';

    internal static bool IsNoYoonAfter(int c) =>
        IsYoon(c) || c == 'ー' || c == 'ッ' || c == 'ン' || c == 'っ' || c == 'ん';

    /// <summary>
    /// Splits the given hiragana or katakana <paramref name="pron"/> into moras
    /// (slices of <paramref name="pron"/>).
    /// </summary>
    public static List<ReadOnlyMemory<byte>> SplitIntoMoras(
        ReadOnlyMemory<byte> pron, NonMoraHandling nonMoraHandling = NonMoraHandling.OmitNonMora)
    {
        var result = new List<ReadOnlyMemory<byte>>();
        for (var it = new MoraIterator(pron.Span, nonMoraHandling); !it.AtEnd; it.Increment())
        {
            result.Add(pron.Slice(it.CurrentOffset, it.CurrentLength));
        }
        return result;
    }

    /// <summary>String convenience overload of <see cref="SplitIntoMoras(ReadOnlyMemory{byte}, NonMoraHandling)"/>.</summary>
    public static List<string> SplitIntoMoras(
        string pron, NonMoraHandling nonMoraHandling = NonMoraHandling.OmitNonMora)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(pron);
        var result = new List<string>();
        for (var it = new MoraIterator(bytes, nonMoraHandling); !it.AtEnd; it.Increment())
        {
            result.Add(Encoding.UTF8.GetString(it.Current));
        }
        return result;
    }

    /// <summary>Returns the number of moras in a hiragana or katakana <paramref name="pron"/>.</summary>
    public static int LengthInMora(ReadOnlySpan<byte> pron)
    {
        var it = new MoraIterator(pron, NonMoraHandling.OmitNonMora);
        int result = 0;
        for (; !it.AtEnd; it.Increment())
        {
            ++result;
        }
        return result;
    }

    /// <inheritdoc cref="LengthInMora(ReadOnlySpan{byte})"/>
    public static int LengthInMora(string pron) => LengthInMora(Encoding.UTF8.GetBytes(pron));

    /// <summary>
    /// Splits into moras and appends the results to the given list.
    /// If the given list already contains moras, this method may attach
    /// yoon to the last one.
    /// </summary>
    public static void AppendAsMoras(ReadOnlySpan<byte> pron, bool keepAllChars, List<byte[]> results)
    {
        var it = new MoraIterator(pron, keepAllChars
            ? NonMoraHandling.YieldNonMoraAsContiguousSpans
            : NonMoraHandling.OmitNonMora);
        if (it.AtEnd) return;

        ReadOnlySpan<byte> firstMora = it.Current;
        if (results.Count == 0 || firstMora.Length != 3 ||
            !IsYoon(Utf8Decode.UnsafeFirstUtf8CodePoint(firstMora)))
        {
            results.Add(firstMora.ToArray());
        }
        else
        {
            int last = Utf8Decode.UnsafeLastUtf8CodePoint(results[^1]);
            if (!IsKana(last) || IsNoYoonAfter(last))
            {
                results.Add(firstMora.ToArray());
            }
            else
            {
                results[^1] = [.. results[^1], .. firstMora];
            }
        }
        it.Increment();

        for (; !it.AtEnd; it.Increment())
        {
            results.Add(it.Current.ToArray());
        }
    }

    /// <summary>String convenience overload of <see cref="AppendAsMoras(ReadOnlySpan{byte}, bool, List{byte[]})"/>.</summary>
    public static void AppendAsMoras(string pron, bool keepAllChars, List<string> results)
    {
        var bytes = results.ConvertAll(Encoding.UTF8.GetBytes);
        AppendAsMoras(Encoding.UTF8.GetBytes(pron), keepAllChars, bytes);
        results.Clear();
        results.AddRange(bytes.ConvertAll(b => Encoding.UTF8.GetString(b)));
    }
}
