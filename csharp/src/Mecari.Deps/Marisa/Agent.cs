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

// C# port of marisa-trie 0.3.1 include/marisa/agent.h and lib/marisa/agent.cc.
//
// An agent carries a query, a result key and the search state. Agents are
// reusable and allocation-free after warm-up; use one agent per thread (a
// Trie may be shared by many threads, each with its own agent).
//
// Unlike C++, which stores a pointer to the caller's query string, the
// SetQuery(ReadOnlySpan<byte>) and SetQuery(string) overloads copy the query
// into a buffer owned by the agent (reused across calls), so the caller's
// memory need not outlive the call. SetQuery(ReadOnlyMemory<byte>) and
// SetQuery(byte[]) refer to the caller's memory without copying.

using System.Runtime.InteropServices;
using System.Text;
using Mecari.Deps.Marisa.Grimoire;

namespace Mecari.Deps.Marisa;

public sealed class Agent
{
    private Query _query;
    private Key _key;
    private State? _state;
    private byte[] _queryBuf = Array.Empty<byte>();

    public Agent()
    {
    }

    /// <summary>Copy constructor.</summary>
    public Agent(Agent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        CopyFrom(other);
    }

    /// <summary>Copy assignment (operator=).</summary>
    public void CopyFrom(Agent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other))
        {
            return;
        }
        _query = other._query;
        _key = other._key;

        // The query may live in the other agent's buffer: give this agent its
        // own copy so that later queries on either agent do not interfere.
        byte[] newQueryBuf = other._queryBuf.Length == 0 ? Array.Empty<byte>() : (byte[])other._queryBuf.Clone();
        _query.SetStr(Repoint(_query.Memory, other._queryBuf, newQueryBuf));
        _key.SetStr(Repoint(_key.Memory, other._queryBuf, newQueryBuf));
        _queryBuf = newQueryBuf;

        if (other.HasState)
        {
            _state = new State(other._state!);
            UpdateAgentAfterCopyingState(other._state!, _state, this);
        }
        else
        {
            _state = null;
        }
    }

    /// <summary>Returns a copy of this agent.</summary>
    public Agent Clone() => new(this);

    public Query Query => _query;

    public Key Key => _key;

    /// <summary>Sets the query by copying <paramref name="str"/> into an agent-owned buffer.</summary>
    public void SetQuery(ReadOnlySpan<byte> str)
    {
        _state?.Reset();
        if (_queryBuf.Length < str.Length)
        {
            // A new buffer, so that keys pointing to the old one stay intact
            // until the copy completes (str may alias the old buffer).
            var newBuf = new byte[Math.Max(str.Length, Math.Max(_queryBuf.Length * 2, 32))];
            str.CopyTo(newBuf);
            _queryBuf = newBuf;
        }
        else
        {
            str.CopyTo(_queryBuf);
        }
        _query.SetStr(new ReadOnlyMemory<byte>(_queryBuf, 0, str.Length));
    }

    /// <summary>Sets the query to <paramref name="str"/> without copying.</summary>
    public void SetQuery(ReadOnlyMemory<byte> str)
    {
        _state?.Reset();
        _query.SetStr(str);
    }

    /// <summary>Sets the query to <paramref name="str"/> without copying.</summary>
    public void SetQuery(byte[] str)
    {
        MarisaThrow.InvalidArgumentIf(str is null);
        SetQuery(new ReadOnlyMemory<byte>(str));
    }

    /// <summary>Sets the query to the UTF-8 encoding of <paramref name="str"/> (copied).</summary>
    public void SetQuery(string str)
    {
        MarisaThrow.InvalidArgumentIf(str is null);
        _state?.Reset();
        int maxLength = Encoding.UTF8.GetMaxByteCount(str!.Length);
        if (_queryBuf.Length < maxLength)
        {
            int length = Encoding.UTF8.GetByteCount(str);
            if (_queryBuf.Length < length)
            {
                _queryBuf = new byte[Math.Max(length, Math.Max(_queryBuf.Length * 2, 32))];
            }
        }
        int written = Encoding.UTF8.GetBytes(str, _queryBuf);
        _query.SetStr(new ReadOnlyMemory<byte>(_queryBuf, 0, written));
    }

    /// <summary>Sets the key id for reverse lookup.</summary>
    public void SetQuery(int keyId)
    {
        _state?.Reset();
        _query.SetId(keyId);
    }

    public void SetKey(ReadOnlyMemory<byte> str) => _key.SetStr(str);

    public void SetKey(int id) => _key.SetId(id);

    public bool HasState => _state is not null;

    public void InitState()
    {
        MarisaThrow.LogicErrorIf(_state is not null);
        _state = new State();
    }

    public void Clear()
    {
        _query = default;
        _key = default;
        _state = null;
        _queryBuf = Array.Empty<byte>();
    }

    public void Swap(Agent rhs)
    {
        ArgumentNullException.ThrowIfNull(rhs);
        (_query, rhs._query) = (rhs._query, _query);
        (_key, rhs._key) = (rhs._key, _key);
        (_state, rhs._state) = (rhs._state, _state);
        (_queryBuf, rhs._queryBuf) = (rhs._queryBuf, _queryBuf);
    }

    internal State State => _state!;

    internal void SetKeyInternal(ReadOnlyMemory<byte> str, int id)
    {
        _key.SetStr(str);
        _key.SetId(id);
    }

    private static void UpdateAgentAfterCopyingState(State oldState, State state, Agent agent)
    {
        // Point the agent's key to the newly copied buffer if necessary.
        switch (state.StatusCode)
        {
            case StatusCode.ReadyToPredictiveSearch:
            case StatusCode.EndOfPredictiveSearch:
                // In states corresponding to predictive_search, the agent's
                // key points into the state key buffer. We need to repoint
                // after copying the state.
                agent.SetKey(state.KeyBufMemory);
                break;
            default:
                // After reverse_lookup the key also points into the state key
                // buffer; repoint it as well. Otherwise the key is either empty
                // or points to the query.
                agent.SetKey(Repoint(agent._key.Memory, oldState.KeyBufArray, state.KeyBufArray));
                break;
        }
    }

    // If `memory` is a slice of `oldArray`, returns the same slice of `newArray`.
    private static ReadOnlyMemory<byte> Repoint(ReadOnlyMemory<byte> memory, byte[] oldArray, byte[] newArray)
    {
        if (oldArray.Length != 0 &&
            MemoryMarshal.TryGetArray(memory, out ArraySegment<byte> segment) &&
            ReferenceEquals(segment.Array, oldArray) &&
            segment.Offset + segment.Count <= newArray.Length)
        {
            return new ReadOnlyMemory<byte>(newArray, segment.Offset, segment.Count);
        }
        return memory;
    }
}
