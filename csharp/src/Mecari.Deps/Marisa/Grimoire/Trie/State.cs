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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/state.h.

using System.Runtime.CompilerServices;

namespace Mecari.Deps.Marisa.Grimoire;

// A search agent has its internal state and the status codes are defined
// below.
internal enum StatusCode
{
    ReadyToAll,
    ReadyToCommonPrefixSearch,
    ReadyToPredictiveSearch,
    EndOfCommonPrefixSearch,
    EndOfPredictiveSearch,
}

internal sealed class State
{
    // key_buf_ (std::vector<char>).
    private byte[] _keyBuf = System.Array.Empty<byte>();
    private int _keyBufSize;

    // history_ (std::vector<History>).
    private History[] _history = System.Array.Empty<History>();
    private int _historySize;

    private int _nodeId;
    private int _queryPos;
    private int _historyPos;
    private StatusCode _statusCode = StatusCode.ReadyToAll;

    public State()
    {
    }

    /// <summary>Copy constructor (deep copy of the buffers).</summary>
    public State(State other)
    {
        _keyBuf = other._keyBuf.AsSpan(0, other._keyBufSize).ToArray();
        _keyBufSize = other._keyBufSize;
        _history = other._history.AsSpan(0, other._historySize).ToArray();
        _historySize = other._historySize;
        _nodeId = other._nodeId;
        _queryPos = other._queryPos;
        _historyPos = other._historyPos;
        _statusCode = other._statusCode;
    }

    public int NodeId
    {
        get => _nodeId;
        set => _nodeId = value;
    }

    public int QueryPos
    {
        get => _queryPos;
        set => _queryPos = value;
    }

    public int HistoryPos
    {
        get => _historyPos;
        set => _historyPos = value;
    }

    public StatusCode StatusCode
    {
        get => _statusCode;
        set => _statusCode = value;
    }

    public void SetNodeId(int nodeId) => _nodeId = nodeId;

    public void SetQueryPos(int queryPos) => _queryPos = queryPos;

    public void SetHistoryPos(int historyPos) => _historyPos = historyPos;

    public void SetStatusCode(StatusCode statusCode) => _statusCode = statusCode;

    // ---- key_buf() ----

    /// <summary>The backing array of key_buf (valid up to KeyBufSize).</summary>
    public byte[] KeyBufArray => _keyBuf;

    public int KeyBufSize => _keyBufSize;

    public ReadOnlySpan<byte> KeyBuf => new(_keyBuf, 0, _keyBufSize);

    public ReadOnlyMemory<byte> KeyBufMemory => new(_keyBuf, 0, _keyBufSize);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void KeyBufPushBack(byte c)
    {
        if (_keyBufSize == _keyBuf.Length)
        {
            GrowKeyBuf(_keyBufSize + 1);
        }
        _keyBuf[_keyBufSize++] = c;
    }

    public void KeyBufResize(int size)
    {
        if (size > _keyBuf.Length)
        {
            GrowKeyBuf(size);
        }
        if (size > _keyBufSize)
        {
            System.Array.Clear(_keyBuf, _keyBufSize, size - _keyBufSize);
        }
        _keyBufSize = size;
    }

    public void KeyBufReserve(int capacity)
    {
        if (capacity > _keyBuf.Length)
        {
            System.Array.Resize(ref _keyBuf, capacity);
        }
    }

    /// <summary>std::reverse(key_buf.begin() + start, key_buf.end()).</summary>
    public void KeyBufReverse(int start) => _keyBuf.AsSpan(start, _keyBufSize - start).Reverse();

    // ---- history() ----

    public int HistorySize => _historySize;

    public ref History HistoryAt(int i)
    {
        if ((uint)i >= (uint)_historySize)
        {
            throw new IndexOutOfRangeException();
        }
        return ref _history[i];
    }

    public ref History HistoryBack => ref HistoryAt(_historySize - 1);

    public void HistoryPushBack(History history)
    {
        if (_historySize == _history.Length)
        {
            System.Array.Resize(ref _history, Math.Max(_historySize * 2, 4));
        }
        _history[_historySize++] = history;
    }

    public void HistoryResize(int size)
    {
        if (size > _history.Length)
        {
            System.Array.Resize(ref _history, size);
        }
        for (int i = _historySize; i < size; ++i)
        {
            _history[i] = new History();
        }
        _historySize = size;
    }

    public void HistoryReserve(int capacity)
    {
        if (capacity > _history.Length)
        {
            System.Array.Resize(ref _history, capacity);
        }
    }

    public void Reset() => _statusCode = StatusCode.ReadyToAll;

    public void LookupInit()
    {
        _nodeId = 0;
        _queryPos = 0;
        _statusCode = StatusCode.ReadyToAll;
    }

    public void ReverseLookupInit()
    {
        KeyBufResize(0);
        KeyBufReserve(32);
        _statusCode = StatusCode.ReadyToAll;
    }

    public void CommonPrefixSearchInit()
    {
        _nodeId = 0;
        _queryPos = 0;
        _statusCode = StatusCode.ReadyToCommonPrefixSearch;
    }

    public void PredictiveSearchInit()
    {
        KeyBufResize(0);
        KeyBufReserve(64);
        HistoryResize(0);
        HistoryReserve(4);
        _nodeId = 0;
        _queryPos = 0;
        _historyPos = 0;
        _statusCode = StatusCode.ReadyToPredictiveSearch;
    }

    private void GrowKeyBuf(int minCapacity)
    {
        int newCapacity = Math.Max(minCapacity, Math.Max(_keyBuf.Length * 2, 16));
        System.Array.Resize(ref _keyBuf, newCapacity);
    }
}
