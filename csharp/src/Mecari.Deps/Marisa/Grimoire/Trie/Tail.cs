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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/tail.h/.cc.

using System.Diagnostics;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class Tail
{
    private Vector<byte> _buf = new();
    private BitVector _endFlags = new();

    public void Build(Vector<Entry> entries, Vector<uint> offsets, TailMode mode)
    {
        MarisaThrow.InvalidArgumentIf(offsets is null);

        switch (mode)
        {
            case TailMode.Text:
                for (int i = 0; i < entries.Size; ++i)
                {
                    Entry entry = entries[i];
                    ReadOnlySpan<byte> ptr = entry.Array.AsSpan(entry.Ptr, entry.Length);
                    if (ptr.IndexOf((byte)0) >= 0)
                    {
                        mode = TailMode.Binary;
                        break;
                    }
                }
                break;
            case TailMode.Binary:
                break;
            default:
                throw MarisaThrow.InvalidArgument("undefined tail mode");
        }

        var temp = new Tail();
        temp.BuildInternal(entries, offsets!, mode);
        Swap(temp);
    }

    public void Map(Mapper mapper)
    {
        var temp = new Tail();
        temp.MapInternal(mapper);
        Swap(temp);
    }

    public void Read(Reader reader)
    {
        var temp = new Tail();
        temp.ReadInternal(reader);
        Swap(temp);
    }

    public void Write(Writer writer) => WriteInternal(writer);

    public void Restore(Agent agent, int offset)
    {
        Debug.Assert(!_buf.Empty);

        State state = agent.State;
        if (_endFlags.Empty)
        {
            ReadOnlySpan<byte> buf = _buf.AsReadOnlySpan();
            for (int ptr = offset; buf[ptr] != 0; ++ptr)
            {
                state.KeyBufPushBack(buf[ptr]);
            }
        }
        else
        {
            do
            {
                state.KeyBufPushBack(_buf[offset]);
            }
            while (!_endFlags[offset++]);
        }
    }

    public bool Match(Agent agent, ReadOnlySpan<byte> query, int offset)
    {
        Debug.Assert(!_buf.Empty);
        Debug.Assert(agent.State.QueryPos < query.Length);

        State state = agent.State;
        if (_endFlags.Empty)
        {
            ReadOnlySpan<byte> buf = _buf.AsReadOnlySpan();
            int ptr = offset - state.QueryPos;
            do
            {
                if (buf[ptr + state.QueryPos] != query[state.QueryPos])
                {
                    return false;
                }
                state.QueryPos = state.QueryPos + 1;
                if (buf[ptr + state.QueryPos] == 0)
                {
                    return true;
                }
            }
            while (state.QueryPos < query.Length);
            return false;
        }

        do
        {
            if (_buf[offset] != query[state.QueryPos])
            {
                return false;
            }
            state.QueryPos = state.QueryPos + 1;
            if (_endFlags[offset++])
            {
                return true;
            }
        }
        while (state.QueryPos < query.Length);
        return false;
    }

    public bool PrefixMatch(Agent agent, ReadOnlySpan<byte> query, int offset)
    {
        Debug.Assert(!_buf.Empty);

        State state = agent.State;
        if (_endFlags.Empty)
        {
            ReadOnlySpan<byte> buf = _buf.AsReadOnlySpan();
            int ptr = offset - state.QueryPos;
            do
            {
                if (buf[ptr + state.QueryPos] != query[state.QueryPos])
                {
                    return false;
                }
                state.KeyBufPushBack(buf[ptr + state.QueryPos]);
                state.QueryPos = state.QueryPos + 1;
                if (buf[ptr + state.QueryPos] == 0)
                {
                    return true;
                }
            }
            while (state.QueryPos < query.Length);
            ptr += state.QueryPos;
            do
            {
                state.KeyBufPushBack(buf[ptr]);
            }
            while (buf[++ptr] != 0);
            return true;
        }

        do
        {
            if (_buf[offset] != query[state.QueryPos])
            {
                return false;
            }
            state.KeyBufPushBack(_buf[offset]);
            state.QueryPos = state.QueryPos + 1;
            if (_endFlags[offset++])
            {
                return true;
            }
        }
        while (state.QueryPos < query.Length);
        do
        {
            state.KeyBufPushBack(_buf[offset]);
        }
        while (!_endFlags[offset++]);
        return true;
    }

    public byte this[int offset]
    {
        get
        {
            Debug.Assert(offset < _buf.Size);
            return _buf[offset];
        }
    }

    public TailMode Mode => _endFlags.Empty ? TailMode.Text : TailMode.Binary;

    public bool Empty => _buf.Empty;

    public int Size => _buf.Size;

    public long TotalSize => _buf.TotalSize + _endFlags.TotalSize;

    public long IoSize => _buf.IoSize + _endFlags.IoSize;

    public void Clear()
    {
        var temp = new Tail();
        Swap(temp);
    }

    public void Swap(Tail rhs)
    {
        _buf.Swap(rhs._buf);
        _endFlags.Swap(rhs._endFlags);
    }

    private void BuildInternal(Vector<Entry> entries, Vector<uint> offsets, TailMode mode)
    {
        for (int i = 0; i < entries.Size; ++i)
        {
            entries.At(i).SetId(i);
        }
        Sort.Run(entries.AsSpan());

        var tempOffsets = new Vector<uint>();
        tempOffsets.Resize(entries.Size, 0);

        Entry dummy = default;
        Entry last = dummy;
        for (int i = entries.Size; i > 0; --i)
        {
            Entry current = entries[i - 1];
            MarisaThrow.OutOfRangeIf(current.Length == 0);
            int match = 0;
            while ((match < current.Length) && (match < last.Length) &&
                   (last[match] == current[match]))
            {
                ++match;
            }
            if ((match == current.Length) && (last.Length != 0))
            {
                tempOffsets.At(current.Id) =
                    (uint)(tempOffsets[last.Id] + (last.Length - match));
            }
            else
            {
                tempOffsets.At(current.Id) = (uint)_buf.Size;
                for (int j = 1; j <= current.Length; ++j)
                {
                    _buf.PushBack(current[current.Length - j]);
                }
                if (mode == TailMode.Text)
                {
                    _buf.PushBack(0);
                }
                else
                {
                    for (int j = 1; j < current.Length; ++j)
                    {
                        _endFlags.PushBack(false);
                    }
                    _endFlags.PushBack(true);
                }
                MarisaThrow.LengthErrorIf(_buf.Size == int.MaxValue);
            }
            last = current;
        }
        _buf.Shrink();

        offsets.Swap(tempOffsets);
    }

    private void MapInternal(Mapper mapper)
    {
        _buf.Map(mapper);
        _endFlags.Map(mapper);
    }

    private void ReadInternal(Reader reader)
    {
        _buf.Read(reader);
        _endFlags.Read(reader);
    }

    private void WriteInternal(Writer writer)
    {
        _buf.Write(writer);
        _endFlags.Write(writer);
    }
}
