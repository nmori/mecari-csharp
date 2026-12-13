// Copyright (c) 2010-2025, Susumu Yata
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// - Redistributions of source code must retain the above copyright notice,
//   this list of conditions and the following disclaimer.
// - Redistributions in binary form must reproduce the above copyright notice,
//   this list of conditions and the following disclaimer in the documentation
//   and/or other materials provided with the distribution.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
// ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
// LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
// CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
// SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
// INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
// CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
// ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
//
// marisa-trie is dual licensed under BSD-2-Clause OR LGPL-2.1-or-later; this
// port is distributed under the BSD-2-Clause option.

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/io/reader.h/.cc.
//
// The C++ reader accepts a file name, a FILE*, a file descriptor or a
// std::istream; the C# reader accepts a file name or a Stream.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class Reader : IDisposable
{
    private Stream? _stream;
    private bool _needsClose;

    public void Open(string filename)
    {
        MarisaThrow.InvalidArgumentIf(filename is null);

        var temp = new Reader();
        temp._stream = new FileStream(filename!, FileMode.Open, FileAccess.Read, FileShare.Read);
        temp._needsClose = true;
        Swap(temp);
        temp.Dispose();
    }

    public void Open(Stream stream)
    {
        MarisaThrow.InvalidArgumentIf(stream is null);

        var temp = new Reader();
        temp._stream = stream;
        Swap(temp);
        temp.Dispose();
    }

    /// <summary>Reads one object of type T.</summary>
    public T Read<T>()
        where T : unmanaged
    {
        T obj = default;
        ReadData(MemoryMarshal.AsBytes(new Span<T>(ref obj)));
        return obj;
    }

    /// <summary>Reads objects into <paramref name="objs"/>.</summary>
    public void Read<T>(Span<T> objs)
        where T : struct
    {
        ReadData(MemoryMarshal.AsBytes(objs));
    }

    public void Seek(long size)
    {
        MarisaThrow.LogicErrorIf(!IsOpen);
        if (size == 0)
        {
            return;
        }
        Span<byte> buf = stackalloc byte[1024];
        while (size != 0)
        {
            int count = (int)Math.Min(size, buf.Length);
            ReadData(buf[..count]);
            size -= count;
        }
    }

    public bool IsOpen => _stream is not null;

    public void Clear()
    {
        var temp = new Reader();
        Swap(temp);
        temp.Dispose();
    }

    public void Swap(Reader rhs)
    {
        (_stream, rhs._stream) = (rhs._stream, _stream);
        (_needsClose, rhs._needsClose) = (rhs._needsClose, _needsClose);
    }

    public void Dispose()
    {
        if (_needsClose)
        {
            _stream!.Dispose();
        }
        _stream = null;
        _needsClose = false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ReadData(Span<byte> buf)
    {
        MarisaThrow.LogicErrorIf(!IsOpen);
        if (buf.Length == 0)
        {
            return;
        }
        int read = _stream!.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false);
        MarisaThrow.RuntimeErrorIf(read != buf.Length);
    }
}
