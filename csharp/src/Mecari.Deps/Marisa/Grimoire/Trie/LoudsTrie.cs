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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/louds-trie.h/.cc.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PublicKeyset = Mecari.Deps.Marisa.Keyset;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class LoudsTrie
{
    private BitVector _louds = new();
    private BitVector _terminalFlags = new();
    private BitVector _linkFlags = new();
    private Vector<byte> _bases = new();
    private FlatVector _extras = new();
    private Tail _tail = new();
    private LoudsTrie? _nextTrie;
    private Vector<Cache> _cache = new();
    private int _cacheMask;
    private int _numL1Nodes;
    private Config _config = new();
    private Mapper? _mapper;

    public void Build(PublicKeyset keyset, int flags)
    {
        var config = new Config();
        config.Parse(flags);

        var temp = new LoudsTrie();
        temp.BuildInternal(keyset, config);
        Swap(temp);
    }

    /// <summary>Maps the trie; takes ownership of <paramref name="mapper"/>.</summary>
    public void Map(Mapper mapper)
    {
        new Header().Map(mapper);

        var temp = new LoudsTrie();
        temp.MapInternal(mapper);
        temp._mapper = mapper;
        Swap(temp);
    }

    public void Read(Reader reader)
    {
        new Header().Read(reader);

        var temp = new LoudsTrie();
        temp.ReadInternal(reader);
        Swap(temp);
    }

    public void Write(Writer writer)
    {
        new Header().Write(writer);

        WriteInternal(writer);
    }

    public bool Lookup(Agent agent)
    {
        Debug.Assert(agent.HasState);

        State state = agent.State;
        ReadOnlyMemory<byte> queryMemory = agent.Query.Memory;
        ReadOnlySpan<byte> query = queryMemory.Span;
        state.LookupInit();
        while (state.QueryPos < query.Length)
        {
            if (!FindChild(agent, query))
            {
                return false;
            }
        }
        if (!_terminalFlags[state.NodeId])
        {
            return false;
        }
        agent.SetKeyInternal(queryMemory, _terminalFlags.Rank1(state.NodeId));
        return true;
    }

    public void ReverseLookup(Agent agent)
    {
        Debug.Assert(agent.HasState);
        MarisaThrow.OutOfRangeIf((uint)agent.Query.Id >= (uint)Size);

        State state = agent.State;
        state.ReverseLookupInit();

        state.NodeId = _terminalFlags.Select1(agent.Query.Id);
        if (state.NodeId == 0)
        {
            agent.SetKeyInternal(state.KeyBufMemory, agent.Query.Id);
            return;
        }
        for (;;)
        {
            if (_linkFlags[state.NodeId])
            {
                int prevKeyPos = state.KeyBufSize;
                Restore(agent, GetLink(state.NodeId));
                state.KeyBufReverse(prevKeyPos);
            }
            else
            {
                state.KeyBufPushBack(_bases[state.NodeId]);
            }

            if (state.NodeId <= _numL1Nodes)
            {
                state.KeyBufReverse(0);
                agent.SetKeyInternal(state.KeyBufMemory, agent.Query.Id);
                return;
            }
            state.NodeId = _louds.Select1(state.NodeId) - state.NodeId - 1;
        }
    }

    public bool CommonPrefixSearch(Agent agent)
    {
        Debug.Assert(agent.HasState);

        State state = agent.State;
        if (state.StatusCode == StatusCode.EndOfCommonPrefixSearch)
        {
            return false;
        }

        ReadOnlyMemory<byte> queryMemory = agent.Query.Memory;
        ReadOnlySpan<byte> query = queryMemory.Span;
        if (state.StatusCode != StatusCode.ReadyToCommonPrefixSearch)
        {
            state.CommonPrefixSearchInit();
            if (_terminalFlags[state.NodeId])
            {
                agent.SetKeyInternal(queryMemory[..state.QueryPos], _terminalFlags.Rank1(state.NodeId));
                return true;
            }
        }

        while (state.QueryPos < query.Length)
        {
            if (!FindChild(agent, query))
            {
                state.StatusCode = StatusCode.EndOfCommonPrefixSearch;
                return false;
            }
            if (_terminalFlags[state.NodeId])
            {
                agent.SetKeyInternal(queryMemory[..state.QueryPos], _terminalFlags.Rank1(state.NodeId));
                return true;
            }
        }
        state.StatusCode = StatusCode.EndOfCommonPrefixSearch;
        return false;
    }

    public bool PredictiveSearch(Agent agent)
    {
        Debug.Assert(agent.HasState);

        State state = agent.State;
        if (state.StatusCode == StatusCode.EndOfPredictiveSearch)
        {
            return false;
        }

        if (state.StatusCode != StatusCode.ReadyToPredictiveSearch)
        {
            ReadOnlySpan<byte> query = agent.Query.Span;
            state.PredictiveSearchInit();
            while (state.QueryPos < query.Length)
            {
                if (!PredictiveFindChild(agent, query))
                {
                    state.StatusCode = StatusCode.EndOfPredictiveSearch;
                    return false;
                }
            }

            var history = new History();
            history.SetNodeId(state.NodeId);
            history.SetKeyPos(state.KeyBufSize);
            state.HistoryPushBack(history);
            state.HistoryPos = 1;

            if (_terminalFlags[state.NodeId])
            {
                agent.SetKeyInternal(state.KeyBufMemory, _terminalFlags.Rank1(state.NodeId));
                return true;
            }
        }

        for (;;)
        {
            if (state.HistoryPos == state.HistorySize)
            {
                int currentNodeId = state.HistoryBack.NodeId;
                var nextHistory = new History();
                nextHistory.SetLoudsPos(_louds.Select0(currentNodeId) + 1);
                nextHistory.SetNodeId(nextHistory.LoudsPos - currentNodeId - 1);
                state.HistoryPushBack(nextHistory);
            }

            ref History next = ref state.HistoryAt(state.HistoryPos);
            bool linkFlag = _louds[next.LoudsPos];
            next.SetLoudsPos(next.LoudsPos + 1);
            if (linkFlag)
            {
                state.HistoryPos = state.HistoryPos + 1;
                if (_linkFlags[next.NodeId])
                {
                    next.SetLinkId(UpdateLinkId(next.LinkId, next.NodeId));
                    Restore(agent, GetLink(next.NodeId, (int)next.LinkId));
                }
                else
                {
                    state.KeyBufPushBack(_bases[next.NodeId]);
                }
                next.SetKeyPos(state.KeyBufSize);

                if (_terminalFlags[next.NodeId])
                {
                    if (next.KeyId == MarisaConstants.InvalidKeyId)
                    {
                        next.SetKeyId((uint)_terminalFlags.Rank1(next.NodeId));
                    }
                    else
                    {
                        next.SetKeyId(next.KeyId + 1);
                    }
                    agent.SetKeyInternal(state.KeyBufMemory, (int)next.KeyId);
                    return true;
                }
            }
            else if (state.HistoryPos != 1)
            {
                ref History current = ref state.HistoryAt(state.HistoryPos - 1);
                current.SetNodeId(current.NodeId + 1);
                ref History prev = ref state.HistoryAt(state.HistoryPos - 2);
                state.KeyBufResize(prev.KeyPos);
                state.HistoryPos = state.HistoryPos - 1;
            }
            else
            {
                state.StatusCode = StatusCode.EndOfPredictiveSearch;
                return false;
            }
        }
    }

    public int NumTries => _config.NumTries;

    public int NumKeys => Size;

    public int NumNodes => (_louds.Size / 2) - 1;

    public CacheLevel CacheLevel => _config.CacheLevel;

    public TailMode TailMode => _config.TailMode;

    public NodeOrder NodeOrder => _config.NodeOrder;

    public bool Empty => Size == 0;

    public int Size => _terminalFlags.NumOnes;

    public long TotalSize =>
        _louds.TotalSize + _terminalFlags.TotalSize + _linkFlags.TotalSize + _bases.TotalSize +
        _extras.TotalSize + _tail.TotalSize + (_nextTrie?.TotalSize ?? 0) + _cache.TotalSize;

    public long IoSize =>
        new Header().IoSize + _louds.IoSize + _terminalFlags.IoSize + _linkFlags.IoSize +
        _bases.IoSize + _extras.IoSize + _tail.IoSize +
        ((_nextTrie is not null) ? (_nextTrie.IoSize - new Header().IoSize) : 0) +
        _cache.IoSize + (sizeof(uint) * 2);

    public void Clear()
    {
        var temp = new LoudsTrie();
        Swap(temp);
        temp._mapper?.Dispose();
    }

    public void Swap(LoudsTrie rhs)
    {
        _louds.Swap(rhs._louds);
        _terminalFlags.Swap(rhs._terminalFlags);
        _linkFlags.Swap(rhs._linkFlags);
        _bases.Swap(rhs._bases);
        _extras.Swap(rhs._extras);
        _tail.Swap(rhs._tail);
        (_nextTrie, rhs._nextTrie) = (rhs._nextTrie, _nextTrie);
        _cache.Swap(rhs._cache);
        (_cacheMask, rhs._cacheMask) = (rhs._cacheMask, _cacheMask);
        (_numL1Nodes, rhs._numL1Nodes) = (rhs._numL1Nodes, _numL1Nodes);
        _config.Swap(rhs._config);
        (_mapper, rhs._mapper) = (rhs._mapper, _mapper);
    }

    /// <summary>Releases the mapped memory (if any).</summary>
    public void DisposeMapper()
    {
        _mapper?.Dispose();
        _mapper = null;
    }

    private void BuildInternal(PublicKeyset keyset, Config config)
    {
        var keys = new Vector<Key>();
        keys.Resize(keyset.Size);
        for (int i = 0; i < keyset.Size; ++i)
        {
            ReadOnlyMemory<byte> str = keyset[i].Memory;
            byte[] array;
            int offset;
            if (MemoryMarshal.TryGetArray(str, out ArraySegment<byte> segment) && segment.Array is not null)
            {
                array = segment.Array;
                offset = segment.Offset;
            }
            else
            {
                array = str.ToArray();
                offset = 0;
            }
            ref Key key = ref keys.At(i);
            key.SetStr(array, offset, str.Length);
            key.SetWeight(keyset[i].Weight);
        }

        var terminals = new Vector<uint>();
        BuildTrie(keys, terminals, config, 1);

        // std::pair<uint32_t, uint32_t> sorted lexicographically, packed into
        // a uint64 (first in the high half) so that the order is identical.
        int pairsSize = terminals.Size;
        var pairs = new ulong[pairsSize];
        for (int i = 0; i < pairsSize; ++i)
        {
            pairs[i] = ((ulong)terminals[i] << 32) | (uint)i;
        }
        terminals.Clear();
        Array.Sort(pairs);

        int nodeId = 0;
        for (int i = 0; i < pairsSize; ++i)
        {
            int first = (int)(pairs[i] >> 32);
            while (nodeId < first)
            {
                _terminalFlags.PushBack(false);
                ++nodeId;
            }
            if (nodeId == first)
            {
                _terminalFlags.PushBack(true);
                ++nodeId;
            }
        }
        while (nodeId < _bases.Size)
        {
            _terminalFlags.PushBack(false);
            ++nodeId;
        }
        _terminalFlags.PushBack(false);
        _terminalFlags.Build(false, true);

        for (int i = 0; i < keyset.Size; ++i)
        {
            int first = (int)(pairs[i] >> 32);
            int second = (int)(uint)pairs[i];
            keyset[second].SetId(_terminalFlags.Rank1(first));
        }
    }

    private void BuildTrie<T>(Vector<T> keys, Vector<uint> terminals, Config config, int trieId)
        where T : struct, IBuildKey
    {
        BuildCurrentTrie(keys, terminals, config, trieId);

        var nextTerminals = new Vector<uint>();
        if (!keys.Empty)
        {
            BuildNextTrie(keys, nextTerminals, config, trieId);
        }

        if (_nextTrie is not null)
        {
            _config.Parse((_nextTrie.NumTries + 1) | (int)_nextTrie.TailMode | (int)_nextTrie.NodeOrder);
        }
        else
        {
            _config.Parse(1 | (int)_tail.Mode | (int)config.NodeOrder | (int)config.CacheLevel);
        }

        _linkFlags.Build(false, false);
        int nodeId = 0;
        for (int i = 0; i < nextTerminals.Size; ++i)
        {
            while (!_linkFlags[nodeId])
            {
                ++nodeId;
            }
            _bases.At(nodeId) = (byte)(nextTerminals[i] % 256);
            nextTerminals.At(i) /= 256;
            ++nodeId;
        }
        _extras.Build(nextTerminals);
        FillCache();
    }

    private void BuildCurrentTrie<T>(Vector<T> keys, Vector<uint> terminals, Config config, int trieId)
        where T : struct, IBuildKey
    {
        for (int i = 0; i < keys.Size; ++i)
        {
            keys.At(i).SetId(i);
        }
        int numKeys = Sort.Run(keys.AsSpan());
        ReserveCache(config, trieId, numKeys);

        _louds.PushBack(true);
        _louds.PushBack(false);
        _bases.PushBack(0);
        _linkFlags.PushBack(false);

        var nextKeys = new Vector<T>();
        var queue = new Queue<Range>();
        var wRanges = new Vector<WeightedRange>();

        queue.Enqueue(Range.Make(0, keys.Size, 0));
        while (queue.Count != 0)
        {
            int nodeId = _linkFlags.Size - queue.Count;

            Range range = queue.Dequeue();

            while ((range.Begin < range.End) && (keys[range.Begin].Length == range.KeyPos))
            {
                keys.At(range.Begin).SetTerminal(nodeId);
                range.SetBegin(range.Begin + 1);
            }

            if (range.Begin == range.End)
            {
                _louds.PushBack(false);
                continue;
            }

            wRanges.Clear();
            double weight = keys[range.Begin].Weight;
            for (int i = range.Begin + 1; i < range.End; ++i)
            {
                if (keys[i - 1][range.KeyPos] != keys[i][range.KeyPos])
                {
                    wRanges.PushBack(WeightedRange.Make(range.Begin, i, range.KeyPos, (float)weight));
                    range.SetBegin(i);
                    weight = 0.0;
                }
                weight += keys[i].Weight;
            }
            wRanges.PushBack(WeightedRange.Make(range.Begin, range.End, range.KeyPos, (float)weight));
            if (config.NodeOrder == NodeOrder.Weight)
            {
                StableSortDescending(wRanges.AsSpan());
            }

            if (nodeId == 0)
            {
                _numL1Nodes = wRanges.Size;
            }

            for (int i = 0; i < wRanges.Size; ++i)
            {
                ref WeightedRange wRange = ref wRanges.At(i);
                int keyPos = wRange.KeyPos + 1;
                while (keyPos < keys[wRange.Begin].Length)
                {
                    int j;
                    for (j = wRange.Begin + 1; j < wRange.End; ++j)
                    {
                        if (keys[j - 1][keyPos] != keys[j][keyPos])
                        {
                            break;
                        }
                    }
                    if (j < wRange.End)
                    {
                        break;
                    }
                    ++keyPos;
                }
                CacheEntry<T>(nodeId, _bases.Size, wRange.Weight, keys[wRange.Begin][wRange.KeyPos]);

                if (keyPos == wRange.KeyPos + 1)
                {
                    _bases.PushBack(keys[wRange.Begin][wRange.KeyPos]);
                    _linkFlags.PushBack(false);
                }
                else
                {
                    _bases.PushBack(0);
                    _linkFlags.PushBack(true);
                    T nextKey = default;
                    T beginKey = keys[wRange.Begin];
                    nextKey.SetStr(beginKey.Array, beginKey.Ptr, beginKey.Length);
                    nextKey.Substr(wRange.KeyPos, keyPos - wRange.KeyPos);
                    nextKey.SetWeight(wRange.Weight);
                    nextKeys.PushBack(nextKey);
                }
                wRange.SetKeyPos(keyPos);
                queue.Enqueue(wRange.Range);
                _louds.PushBack(true);
            }
            _louds.PushBack(false);
        }

        _louds.PushBack(false);
        _louds.Build(trieId == 1, true);
        _bases.Shrink();

        BuildTerminals(keys, terminals);
        keys.Swap(nextKeys);
    }

    // std::stable_sort(w_ranges.begin(), w_ranges.end(), std::greater<WeightedRange>()).
    private static void StableSortDescending(Span<WeightedRange> ranges)
    {
        // Insertion sort is stable; the number of ranges is at most 256.
        for (int i = 1; i < ranges.Length; ++i)
        {
            WeightedRange x = ranges[i];
            int j = i;
            while (j > 0 && x > ranges[j - 1])
            {
                ranges[j] = ranges[j - 1];
                --j;
            }
            ranges[j] = x;
        }
    }

    private void BuildNextTrie<T>(Vector<T> keys, Vector<uint> terminals, Config config, int trieId)
        where T : struct, IBuildKey
    {
        if (trieId == config.NumTries)
        {
            var entries = new Vector<Entry>();
            entries.Resize(keys.Size);
            for (int i = 0; i < keys.Size; ++i)
            {
                T key = keys[i];
                entries.At(i).SetStr(key.Array, key.Ptr, key.Length);
            }
            _tail.Build(entries, terminals, config.TailMode);
            return;
        }
        Vector<ReverseKey> reverseKeys;
        if (typeof(T) == typeof(ReverseKey))
        {
            reverseKeys = Unsafe.As<Vector<ReverseKey>>(keys);
        }
        else
        {
            reverseKeys = new Vector<ReverseKey>();
            reverseKeys.Resize(keys.Size);
            for (int i = 0; i < keys.Size; ++i)
            {
                T key = keys[i];
                ref ReverseKey reverseKey = ref reverseKeys.At(i);
                reverseKey.SetStr(key.Array, key.Ptr, key.Length);
                reverseKey.SetWeight(key.Weight);
            }
            keys.Clear();
        }
        _nextTrie = new LoudsTrie();
        _nextTrie.BuildTrie(reverseKeys, terminals, config, trieId + 1);
    }

    private static void BuildTerminals<T>(Vector<T> keys, Vector<uint> terminals)
        where T : struct, IBuildKey
    {
        var temp = new Vector<uint>();
        temp.Resize(keys.Size);
        for (int i = 0; i < keys.Size; ++i)
        {
            temp.At(keys[i].Id) = (uint)keys[i].Terminal;
        }
        terminals.Swap(temp);
    }

    private void CacheEntry<T>(int parent, int child, float weight, byte label)
        where T : struct, IBuildKey
    {
        Debug.Assert(parent < child);

        // cache<Key> uses the parent and the label; cache<ReverseKey> uses the
        // child.
        int cacheId = (typeof(T) == typeof(ReverseKey)) ? GetCacheId(child) : GetCacheId(parent, label);
        ref Cache cache = ref _cache.At(cacheId);
        if (weight > cache.Weight)
        {
            cache.SetParent((uint)parent);
            cache.SetChild((uint)child);
            cache.SetWeight(weight);
        }
    }

    private void ReserveCache(Config config, int trieId, int numKeys)
    {
        int cacheSize = (trieId == 1) ? 256 : 1;
        while (cacheSize < (numKeys / (int)config.CacheLevel))
        {
            cacheSize *= 2;
        }
        // Cache() initializes the weight to FLT_MIN, so fill explicitly.
        _cache.Resize(cacheSize, new Cache());
        _cacheMask = cacheSize - 1;
    }

    private void FillCache()
    {
        for (int i = 0; i < _cache.Size; ++i)
        {
            ref Cache cache = ref _cache.At(i);
            int nodeId = (int)cache.Child;
            if (nodeId != 0)
            {
                cache.SetBase(_bases[nodeId]);
                cache.SetExtra(!_linkFlags[nodeId]
                    ? MarisaConstants.InvalidExtra
                    : _extras[_linkFlags.Rank1(nodeId)]);
            }
            else
            {
                cache.SetParent(uint.MaxValue);
                cache.SetChild(uint.MaxValue);
            }
        }
    }

    private void MapInternal(Mapper mapper)
    {
        _louds.Map(mapper);
        _terminalFlags.Map(mapper);
        _linkFlags.Map(mapper);
        _bases.Map(mapper);
        _extras.Map(mapper);
        _tail.Map(mapper);
        if ((_linkFlags.NumOnes != 0) && _tail.Empty)
        {
            _nextTrie = new LoudsTrie();
            _nextTrie.MapInternal(mapper);
        }
        _cache.Map(mapper);
        _cacheMask = _cache.Size - 1;
        {
            uint tempNumL1Nodes = mapper.Map<uint>();
            MarisaThrow.RuntimeErrorIf(tempNumL1Nodes > int.MaxValue);
            _numL1Nodes = (int)tempNumL1Nodes;
        }
        {
            uint tempConfigFlags = mapper.Map<uint>();
            _config.Parse((int)tempConfigFlags);
        }
    }

    private void ReadInternal(Reader reader)
    {
        _louds.Read(reader);
        _terminalFlags.Read(reader);
        _linkFlags.Read(reader);
        _bases.Read(reader);
        _extras.Read(reader);
        _tail.Read(reader);
        if ((_linkFlags.NumOnes != 0) && _tail.Empty)
        {
            _nextTrie = new LoudsTrie();
            _nextTrie.ReadInternal(reader);
        }
        _cache.Read(reader);
        _cacheMask = _cache.Size - 1;
        {
            uint tempNumL1Nodes = reader.Read<uint>();
            MarisaThrow.RuntimeErrorIf(tempNumL1Nodes > int.MaxValue);
            _numL1Nodes = (int)tempNumL1Nodes;
        }
        {
            uint tempConfigFlags = reader.Read<uint>();
            _config.Parse((int)tempConfigFlags);
        }
    }

    private void WriteInternal(Writer writer)
    {
        _louds.Write(writer);
        _terminalFlags.Write(writer);
        _linkFlags.Write(writer);
        _bases.Write(writer);
        _extras.Write(writer);
        _tail.Write(writer);
        _nextTrie?.WriteInternal(writer);
        _cache.Write(writer);
        writer.Write((uint)_numL1Nodes);
        writer.Write((uint)_config.Flags);
    }

    private bool FindChild(Agent agent, ReadOnlySpan<byte> query)
    {
        State state = agent.State;
        Debug.Assert(state.QueryPos < query.Length);

        int cacheId = GetCacheId(state.NodeId, query[state.QueryPos]);
        Cache cache = _cache[cacheId];
        if ((uint)state.NodeId == cache.Parent)
        {
            if (cache.Extra != MarisaConstants.InvalidExtra)
            {
                if (!Match(agent, query, cache.Link))
                {
                    return false;
                }
            }
            else
            {
                state.QueryPos = state.QueryPos + 1;
            }
            state.NodeId = (int)cache.Child;
            return true;
        }

        int loudsPos = _louds.Select0(state.NodeId) + 1;
        if (!_louds[loudsPos])
        {
            return false;
        }
        state.NodeId = loudsPos - state.NodeId - 1;
        uint linkId = MarisaConstants.InvalidLinkId;
        do
        {
            if (_linkFlags[state.NodeId])
            {
                linkId = UpdateLinkId(linkId, state.NodeId);
                int prevQueryPos = state.QueryPos;
                if (Match(agent, query, GetLink(state.NodeId, (int)linkId)))
                {
                    return true;
                }
                if (state.QueryPos != prevQueryPos)
                {
                    return false;
                }
            }
            else if (_bases[state.NodeId] == query[state.QueryPos])
            {
                state.QueryPos = state.QueryPos + 1;
                return true;
            }
            state.NodeId = state.NodeId + 1;
            ++loudsPos;
        }
        while (_louds[loudsPos]);
        return false;
    }

    private bool PredictiveFindChild(Agent agent, ReadOnlySpan<byte> query)
    {
        State state = agent.State;
        Debug.Assert(state.QueryPos < query.Length);

        int cacheId = GetCacheId(state.NodeId, query[state.QueryPos]);
        Cache cache = _cache[cacheId];
        if ((uint)state.NodeId == cache.Parent)
        {
            if (cache.Extra != MarisaConstants.InvalidExtra)
            {
                if (!PrefixMatch(agent, query, cache.Link))
                {
                    return false;
                }
            }
            else
            {
                state.KeyBufPushBack(cache.Label);
                state.QueryPos = state.QueryPos + 1;
            }
            state.NodeId = (int)cache.Child;
            return true;
        }

        int loudsPos = _louds.Select0(state.NodeId) + 1;
        if (!_louds[loudsPos])
        {
            return false;
        }
        state.NodeId = loudsPos - state.NodeId - 1;
        uint linkId = MarisaConstants.InvalidLinkId;
        do
        {
            if (_linkFlags[state.NodeId])
            {
                linkId = UpdateLinkId(linkId, state.NodeId);
                int prevQueryPos = state.QueryPos;
                if (PrefixMatch(agent, query, GetLink(state.NodeId, (int)linkId)))
                {
                    return true;
                }
                if (state.QueryPos != prevQueryPos)
                {
                    return false;
                }
            }
            else if (_bases[state.NodeId] == query[state.QueryPos])
            {
                state.KeyBufPushBack(_bases[state.NodeId]);
                state.QueryPos = state.QueryPos + 1;
                return true;
            }
            state.NodeId = state.NodeId + 1;
            ++loudsPos;
        }
        while (_louds[loudsPos]);
        return false;
    }

    private void Restore(Agent agent, int link)
    {
        if (_nextTrie is not null)
        {
            _nextTrie.RestoreInternal(agent, link);
        }
        else
        {
            _tail.Restore(agent, link);
        }
    }

    private bool Match(Agent agent, ReadOnlySpan<byte> query, int link)
    {
        if (_nextTrie is not null)
        {
            return _nextTrie.MatchInternal(agent, query, link);
        }
        return _tail.Match(agent, query, link);
    }

    private bool PrefixMatch(Agent agent, ReadOnlySpan<byte> query, int link)
    {
        if (_nextTrie is not null)
        {
            return _nextTrie.PrefixMatchInternal(agent, query, link);
        }
        return _tail.PrefixMatch(agent, query, link);
    }

    private void RestoreInternal(Agent agent, int nodeId)
    {
        Debug.Assert(nodeId != 0);

        State state = agent.State;
        for (;;)
        {
            int cacheId = GetCacheId(nodeId);
            Cache cache = _cache[cacheId];
            if ((uint)nodeId == cache.Child)
            {
                if (cache.Extra != MarisaConstants.InvalidExtra)
                {
                    Restore(agent, cache.Link);
                }
                else
                {
                    state.KeyBufPushBack(cache.Label);
                }

                nodeId = (int)cache.Parent;
                if (nodeId == 0)
                {
                    return;
                }
                continue;
            }

            if (_linkFlags[nodeId])
            {
                Restore(agent, GetLink(nodeId));
            }
            else
            {
                state.KeyBufPushBack(_bases[nodeId]);
            }

            if (nodeId <= _numL1Nodes)
            {
                return;
            }
            nodeId = _louds.Select1(nodeId) - nodeId - 1;
        }
    }

    private bool MatchInternal(Agent agent, ReadOnlySpan<byte> query, int nodeId)
    {
        State state = agent.State;
        Debug.Assert(state.QueryPos < query.Length);
        Debug.Assert(nodeId != 0);

        for (;;)
        {
            int cacheId = GetCacheId(nodeId);
            Cache cache = _cache[cacheId];
            if ((uint)nodeId == cache.Child)
            {
                if (cache.Extra != MarisaConstants.InvalidExtra)
                {
                    if (!Match(agent, query, cache.Link))
                    {
                        return false;
                    }
                }
                else if (cache.Label == query[state.QueryPos])
                {
                    state.QueryPos = state.QueryPos + 1;
                }
                else
                {
                    return false;
                }

                nodeId = (int)cache.Parent;
                if (nodeId == 0)
                {
                    return true;
                }
                if (state.QueryPos >= query.Length)
                {
                    return false;
                }
                continue;
            }

            if (_linkFlags[nodeId])
            {
                if (_nextTrie is not null)
                {
                    if (!Match(agent, query, GetLink(nodeId)))
                    {
                        return false;
                    }
                }
                else if (!_tail.Match(agent, query, GetLink(nodeId)))
                {
                    return false;
                }
            }
            else if (_bases[nodeId] == query[state.QueryPos])
            {
                state.QueryPos = state.QueryPos + 1;
            }
            else
            {
                return false;
            }

            if (nodeId <= _numL1Nodes)
            {
                return true;
            }
            if (state.QueryPos >= query.Length)
            {
                return false;
            }
            nodeId = _louds.Select1(nodeId) - nodeId - 1;
        }
    }

    private bool PrefixMatchInternal(Agent agent, ReadOnlySpan<byte> query, int nodeId)
    {
        State state = agent.State;
        Debug.Assert(state.QueryPos < query.Length);
        Debug.Assert(nodeId != 0);

        for (;;)
        {
            int cacheId = GetCacheId(nodeId);
            Cache cache = _cache[cacheId];
            if ((uint)nodeId == cache.Child)
            {
                if (cache.Extra != MarisaConstants.InvalidExtra)
                {
                    if (!PrefixMatch(agent, query, cache.Link))
                    {
                        return false;
                    }
                }
                else if (cache.Label == query[state.QueryPos])
                {
                    state.KeyBufPushBack(cache.Label);
                    state.QueryPos = state.QueryPos + 1;
                }
                else
                {
                    return false;
                }

                nodeId = (int)cache.Parent;
                if (nodeId == 0)
                {
                    return true;
                }
            }
            else
            {
                if (_linkFlags[nodeId])
                {
                    if (!PrefixMatch(agent, query, GetLink(nodeId)))
                    {
                        return false;
                    }
                }
                else if (_bases[nodeId] == query[state.QueryPos])
                {
                    state.KeyBufPushBack(_bases[nodeId]);
                    state.QueryPos = state.QueryPos + 1;
                }
                else
                {
                    return false;
                }

                if (nodeId <= _numL1Nodes)
                {
                    return true;
                }
                nodeId = _louds.Select1(nodeId) - nodeId - 1;
            }

            if (state.QueryPos >= query.Length)
            {
                RestoreInternal(agent, nodeId);
                return true;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetCacheId(int nodeId, byte label) =>
        (int)(((uint)nodeId ^ ((uint)nodeId << 5) ^ label) & (uint)_cacheMask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetCacheId(int nodeId) => nodeId & _cacheMask;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetLink(int nodeId) =>
        (int)(_bases[nodeId] | (_extras[_linkFlags.Rank1(nodeId)] * 256));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetLink(int nodeId, int linkId) =>
        (int)(_bases[nodeId] | (_extras[linkId] * 256));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private uint UpdateLinkId(uint linkId, int nodeId) =>
        (linkId == MarisaConstants.InvalidLinkId) ? (uint)_linkFlags.Rank1(nodeId) : (linkId + 1);
}
