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

// Wrapper of ICU's USet C API (icu::UnicodeSet).

using System.Runtime.InteropServices;
using System.Text;

namespace Mecari.Deps.Icu;

/// <summary>
/// ICU <c>UnicodeSet</c>. Read-only operations are thread-safe; mutation is not
/// (call <see cref="Freeze"/> before sharing, as the C++ code does).
/// </summary>
public sealed unsafe class UnicodeSet : IDisposable
{
    /// <summary><c>USET_IGNORE_SPACE</c></summary>
    public const int IgnoreSpace = 1;
    /// <summary><c>USET_CASE_INSENSITIVE</c></summary>
    public const int CaseInsensitive = 2;
    /// <summary><c>USET_ADD_CASE_MAPPINGS</c></summary>
    public const int AddCaseMappings = 4;
    /// <summary><c>USET_SIMPLE_CASE_INSENSITIVE</c> (ICU 73+)</summary>
    public const int SimpleCaseInsensitive = 6;

    private readonly SetHandle _handle;

    private UnicodeSet(nint handle)
    {
        _handle = new SetHandle(handle);
    }

    /// <summary>uset_openPattern: e.g. "[a-zA-Z]", "[:Hiragana:]", "\p{Lu}". Throws <see cref="IcuException"/>.</summary>
    public UnicodeSet(string pattern)
    {
        nint handle = OpenPattern(pattern, out UErrorCode error);
        if (Icu.Failure(error))
        {
            throw new IcuException(error, $"Failed to parse UnicodeSet pattern {pattern}: {Icu.ErrorName(error)}");
        }
        _handle = new SetHandle(handle);
    }

    /// <summary>uset_open(start, end): the range [start, end] (empty if start &gt; end).</summary>
    public UnicodeSet(int start, int end)
    {
        _handle = new SetHandle(IcuNative.uset_open(start, end));
    }

    /// <summary>uset_openPattern returning the error code instead of throwing.</summary>
    public static bool TryCreate(string pattern, out UnicodeSet? set, out UErrorCode error)
    {
        nint handle = OpenPattern(pattern, out error);
        if (Icu.Failure(error))
        {
            set = null;
            return false;
        }
        set = new UnicodeSet(handle);
        return true;
    }

    /// <summary>A new empty set.</summary>
    public static UnicodeSet CreateEmpty() => new(1, 0);

    /// <summary>uset_contains.</summary>
    public bool Contains(int c) => IcuNative.uset_contains(_handle.Value, c) != 0;

    /// <summary>uset_containsAllCodePoints: all code points of the UTF-16 string are in the set.</summary>
    public bool ContainsAll(ReadOnlySpan<char> text)
    {
        fixed (char* p = text)
        {
            return IcuNative.uset_containsAllCodePoints(_handle.Value, p, text.Length) != 0;
        }
    }

    /// <summary>
    /// Like <c>containsAll(icu::UnicodeString::fromUTF8(utf8))</c>: ill-formed
    /// UTF-8 sequences become U+FFFD, as in ICU's fromUTF8.
    /// </summary>
    public bool ContainsAllUtf8(ReadOnlySpan<byte> utf8) => ContainsAll(Encoding.UTF8.GetString(utf8));

    /// <summary>uset_containsString: the set contains this string (or single code point) as an element.</summary>
    public bool ContainsString(ReadOnlySpan<char> text)
    {
        fixed (char* p = text)
        {
            return IcuNative.uset_containsString(_handle.Value, p, text.Length) != 0;
        }
    }

    /// <summary>uset_add.</summary>
    public void Add(int c) => IcuNative.uset_add(_handle.Value, c);

    /// <summary>uset_addRange.</summary>
    public void AddRange(int start, int end) => IcuNative.uset_addRange(_handle.Value, start, end);

    /// <summary>uset_closeOver with <see cref="CaseInsensitive"/> etc.</summary>
    public void CloseOver(int attributes) => IcuNative.uset_closeOver(_handle.Value, attributes);

    /// <summary>uset_freeze: makes the set immutable and faster to query.</summary>
    public void Freeze() => IcuNative.uset_freeze(_handle.Value);

    /// <summary>uset_isFrozen.</summary>
    public bool IsFrozen => IcuNative.uset_isFrozen(_handle.Value) != 0;

    /// <summary>uset_size: number of code points and strings.</summary>
    public int Size => IcuNative.uset_size(_handle.Value);

    /// <summary>uset_cloneAsThawed.</summary>
    public UnicodeSet CloneAsThawed() => new(IcuNative.uset_cloneAsThawed(_handle.Value));

    /// <summary>The code point ranges of the set (uset_getItem), ignoring strings.</summary>
    public List<(int Start, int End)> GetRanges()
    {
        var result = new List<(int Start, int End)>();
        int count = IcuNative.uset_getItemCount(_handle.Value);
        for (int i = 0; i < count; i++)
        {
            int start, end;
            UErrorCode error = UErrorCode.ZeroError;
            int stringLength = IcuNative.uset_getItem(_handle.Value, i, &start, &end, null, 0, &error);
            if (stringLength == 0)
            {
                result.Add((start, end));
            }
        }
        return result;
    }

    public void Dispose() => _handle.Dispose();

    private static nint OpenPattern(string pattern, out UErrorCode error)
    {
        UErrorCode e = UErrorCode.ZeroError;
        nint handle;
        fixed (char* p = pattern)
        {
            handle = IcuNative.uset_openPattern(p, pattern.Length, &e);
        }
        error = e;
        if (Icu.Failure(e) && handle != 0)
        {
            IcuNative.uset_close(handle);
            handle = 0;
        }
        return handle;
    }

    private sealed class SetHandle : SafeHandle
    {
        public SetHandle(nint handle)
            : base(0, ownsHandle: true)
        {
            SetHandle(handle);
        }

        public nint Value
        {
            get
            {
                ObjectDisposedException.ThrowIf(IsClosed, this);
                return handle;
            }
        }

        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle()
        {
            IcuNative.uset_close(handle);
            return true;
        }
    }
}
