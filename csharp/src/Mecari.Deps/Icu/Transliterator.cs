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

// Wrapper of ICU's utrans.h (icu::Transliterator).
//
// ICU transliterators are not safe for concurrent use, while the C++ Mecari
// code calls a shared const Transliterator from several threads. This wrapper
// keeps a pool of clones (utrans_clone) so that Transliterate is thread-safe.

using System.Runtime.InteropServices;

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>Transliterator</c>. <see cref="Transliterate"/> is thread-safe.</summary>
public sealed unsafe class Transliterator : IDisposable
{
    private readonly nint _prototype;
    // Guarded by _disposeLock. Plain Stack (not ConcurrentBag) so the finalizer
    // never touches objects that may already have been finalized.
    private readonly Stack<nint> _pool = new();
    private readonly object _disposeLock = new();
    private bool _disposed;

    private Transliterator(nint handle, string id)
    {
        _prototype = handle;
        Id = id;
    }

    ~Transliterator()
    {
        ReleaseAll();
    }

    /// <summary>The ID the transliterator was created with.</summary>
    public string Id { get; }

    /// <summary>
    /// <c>Transliterator::createInstance(id, dir, parseError, status)</c>,
    /// e.g. "Latin; [^a-z] Latin-ASCII; Lower". Throws <see cref="IcuException"/>
    /// (<see cref="UErrorCode.InvalidId"/> if the ID is unknown).
    /// </summary>
    public static Transliterator CreateInstance(string id, UTransDirection direction = UTransDirection.Forward)
    {
        if (!TryCreateInstance(id, direction, out Transliterator? result, out UErrorCode error, out int offset))
        {
            throw new IcuException(error,
                $"Failed to create transliterator \"{id}\" at offset {offset}: {Icu.ErrorName(error)}", offset);
        }
        return result!;
    }

    /// <summary>Like <see cref="CreateInstance"/>, returning the error code and UParseError offset.</summary>
    public static bool TryCreateInstance(string id, UTransDirection direction, out Transliterator? transliterator,
        out UErrorCode error, out int parseErrorOffset)
    {
        UParseError parseError = default;
        UErrorCode e = UErrorCode.ZeroError;
        nint handle;
        fixed (char* p = id)
        {
            handle = IcuNative.utrans_openU(p, id.Length, (int)direction, null, -1, &parseError, &e);
        }
        error = e;
        parseErrorOffset = parseError.Offset;
        if (Icu.Failure(e))
        {
            if (handle != 0)
            {
                IcuNative.utrans_close(handle);
            }
            transliterator = null;
            return false;
        }
        transliterator = new Transliterator(handle, id);
        return true;
    }

    /// <summary><c>transliterate(UnicodeString&amp;)</c>: transliterates the whole text.</summary>
    public string Transliterate(ReadOnlySpan<char> text)
    {
        nint handle = Rent();
        try
        {
            int capacity = Math.Max(16, text.Length * 2 + 16);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                char[] buffer = new char[capacity];
                text.CopyTo(buffer);
                int length = text.Length;
                int limit = text.Length;
                UErrorCode error = UErrorCode.ZeroError;
                fixed (char* p = buffer)
                {
                    IcuNative.utrans_transUChars(handle, p, &length, buffer.Length, 0, &limit, &error);
                }
                if (error == UErrorCode.BufferOverflowError)
                {
                    capacity = Math.Max(capacity * 2, length + 16);
                    continue;
                }
                Icu.ThrowIfFailure(error, "utrans_transUChars");
                return new string(buffer, 0, length);
            }
            throw new IcuException(UErrorCode.BufferOverflowError, "utrans_transUChars: buffer overflow");
        }
        finally
        {
            Return(handle);
        }
    }

    public void Dispose()
    {
        ReleaseAll();
        GC.SuppressFinalize(this);
    }

    private nint Rent()
    {
        nint handle;
        lock (_disposeLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_pool.TryPop(out handle))
            {
                return handle;
            }
        }
        UErrorCode error = UErrorCode.ZeroError;
        handle = IcuNative.utrans_clone(_prototype, &error);
        Icu.ThrowIfFailure(error, "utrans_clone");
        return handle;
    }

    private void Return(nint handle)
    {
        lock (_disposeLock)
        {
            if (!_disposed)
            {
                _pool.Push(handle);
                return;
            }
        }
        IcuNative.utrans_close(handle);
    }

    private void ReleaseAll()
    {
        lock (_disposeLock)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            while (_pool.TryPop(out nint handle))
            {
                IcuNative.utrans_close(handle);
            }
        }
        IcuNative.utrans_close(_prototype);
    }
}
