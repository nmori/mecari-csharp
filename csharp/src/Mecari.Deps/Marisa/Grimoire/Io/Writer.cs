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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/io/writer.h/.cc.
//
// The C++ writer accepts a file name, a FILE*, a file descriptor or a
// std::ostream; the C# writer accepts a file name or a Stream.

using System.Runtime.InteropServices;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class Writer : IDisposable
{
    private Stream? _stream;
    private bool _needsClose;

    public void Open(string filename)
    {
        MarisaThrow.InvalidArgumentIf(filename is null);

        var temp = new Writer();
        temp._stream = new FileStream(filename!, FileMode.Create, FileAccess.Write, FileShare.None);
        temp._needsClose = true;
        Swap(temp);
        temp.Dispose();
    }

    public void Open(Stream stream)
    {
        MarisaThrow.InvalidArgumentIf(stream is null);

        var temp = new Writer();
        temp._stream = stream;
        Swap(temp);
        temp.Dispose();
    }

    /// <summary>Writes one object of type T.</summary>
    public void Write<T>(T obj)
        where T : unmanaged
    {
        WriteData(MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in obj)));
    }

    /// <summary>Writes objects from <paramref name="objs"/>.</summary>
    public void Write<T>(ReadOnlySpan<T> objs)
        where T : struct
    {
        WriteData(MemoryMarshal.AsBytes(objs));
    }

    public void Seek(long size)
    {
        MarisaThrow.LogicErrorIf(!IsOpen);
        if (size == 0)
        {
            return;
        }
        Span<byte> buf = stackalloc byte[1024];
        buf.Clear();
        do
        {
            int count = (int)Math.Min(size, buf.Length);
            WriteData(buf[..count]);
            size -= count;
        }
        while (size != 0);
    }

    public bool IsOpen => _stream is not null;

    public void Clear()
    {
        var temp = new Writer();
        Swap(temp);
        temp.Dispose();
    }

    public void Swap(Writer rhs)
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

    private void WriteData(ReadOnlySpan<byte> data)
    {
        MarisaThrow.LogicErrorIf(!IsOpen);
        if (data.Length == 0)
        {
            return;
        }
        _stream!.Write(data);
        _stream.Flush();
    }
}
