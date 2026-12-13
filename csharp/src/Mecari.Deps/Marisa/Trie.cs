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

// C# port of marisa-trie 0.3.1 include/marisa/trie.h, lib/marisa/trie.cc,
// include/marisa/iostream.h and include/marisa/stdio.h.
//
// Thread safety: a built, loaded or mapped Trie may be searched concurrently
// from many threads as long as each thread uses its own Agent.
//
// Serialization (Save/Write) produces exactly the bytes of the C++ library
// on little-endian 64-bit platforms, and Map/Load/Read accept bytes written by
// it. Map() is zero-copy: the trie refers to the given memory, which must not
// be modified while the trie is in use.

using Mecari.Deps.Marisa.Grimoire;

namespace Mecari.Deps.Marisa;

public sealed class Trie : IDisposable
{
    private LoudsTrie? _trie;

    public void Build(Keyset keyset, int configFlags = 0)
    {
        ArgumentNullException.ThrowIfNull(keyset);
        var temp = new LoudsTrie();

        temp.Build(keyset, configFlags);
        SwapIn(temp);
    }

    /// <summary>Memory-maps a file written by Save()/Write().</summary>
    public void MMap(string filename, MapFlags flags = MapFlags.None)
    {
        MarisaThrow.InvalidArgumentIf(filename is null);

        var temp = new LoudsTrie();

        var mapper = new Mapper();
        try
        {
            mapper.Open(filename!, flags);
            temp.Map(mapper);
        }
        catch
        {
            mapper.Dispose();
            throw;
        }
        SwapIn(temp);
    }

    /// <summary>
    /// Maps serialized trie data without copying. The memory may be a slice of
    /// a larger buffer and need not be aligned; it must stay unmodified while
    /// the trie is in use. Data after the trie is ignored.
    /// </summary>
    public void Map(ReadOnlyMemory<byte> data)
    {
        var temp = new LoudsTrie();

        var mapper = new Mapper();
        try
        {
            mapper.Open(data);
            temp.Map(mapper);
        }
        catch
        {
            mapper.Dispose();
            throw;
        }
        SwapIn(temp);
    }

    public void Load(string filename)
    {
        MarisaThrow.InvalidArgumentIf(filename is null);

        var temp = new LoudsTrie();

        using var reader = new Reader();
        reader.Open(filename!);
        temp.Read(reader);
        SwapIn(temp);
    }

    /// <summary>Reads a trie from a stream (C++ read(fd), fread, operator&gt;&gt;).</summary>
    public void Read(Stream stream)
    {
        MarisaThrow.InvalidArgumentIf(stream is null);

        var temp = new LoudsTrie();

        using var reader = new Reader();
        reader.Open(stream!);
        temp.Read(reader);
        SwapIn(temp);
    }

    public void Save(string filename)
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        MarisaThrow.InvalidArgumentIf(filename is null);

        using var writer = new Writer();
        writer.Open(filename!);
        _trie!.Write(writer);
    }

    /// <summary>Writes the trie to a stream (C++ write(fd), fwrite, operator&lt;&lt;).</summary>
    public void Write(Stream stream)
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        MarisaThrow.InvalidArgumentIf(stream is null);

        using var writer = new Writer();
        writer.Open(stream!);
        _trie!.Write(writer);
    }

    /// <summary>Returns the serialized trie (what Write() would produce).</summary>
    public byte[] ToArray()
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        using var stream = new MemoryStream(checked((int)_trie!.IoSize));
        Write(stream);
        return stream.ToArray();
    }

    public bool Lookup(Agent agent)
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        ArgumentNullException.ThrowIfNull(agent);
        if (!agent.HasState)
        {
            agent.InitState();
        }
        return _trie!.Lookup(agent);
    }

    public void ReverseLookup(Agent agent)
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        ArgumentNullException.ThrowIfNull(agent);
        if (!agent.HasState)
        {
            agent.InitState();
        }
        _trie!.ReverseLookup(agent);
    }

    public bool CommonPrefixSearch(Agent agent)
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        ArgumentNullException.ThrowIfNull(agent);
        if (!agent.HasState)
        {
            agent.InitState();
        }
        return _trie!.CommonPrefixSearch(agent);
    }

    public bool PredictiveSearch(Agent agent)
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        ArgumentNullException.ThrowIfNull(agent);
        if (!agent.HasState)
        {
            agent.InitState();
        }
        return _trie!.PredictiveSearch(agent);
    }

    public int NumTries => Checked().NumTries;

    public int NumKeys => Checked().NumKeys;

    public int NumNodes => Checked().NumNodes;

    public TailMode TailMode => Checked().TailMode;

    public NodeOrder NodeOrder => Checked().NodeOrder;

    public bool Empty => Checked().Empty;

    public int Size => Checked().Size;

    public long TotalSize => Checked().TotalSize;

    public long IoSize => Checked().IoSize;

    /// <summary>Releases the trie (and any mapped file).</summary>
    public void Clear()
    {
        LoudsTrie? old = _trie;
        _trie = null;
        old?.DisposeMapper();
    }

    public void Swap(Trie rhs)
    {
        ArgumentNullException.ThrowIfNull(rhs);
        (_trie, rhs._trie) = (rhs._trie, _trie);
    }

    public void Dispose() => Clear();

    private LoudsTrie Checked()
    {
        MarisaThrow.LogicErrorIf(_trie is null);
        return _trie!;
    }

    private void SwapIn(LoudsTrie temp)
    {
        LoudsTrie? old = _trie;
        _trie = temp;
        old?.DisposeMapper();
    }
}
