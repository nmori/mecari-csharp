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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/trie/config.h.

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class Config
{
    private int _numTries = Marisa.NumTries.Default;
    private CacheLevel _cacheLevel = CacheLevel.Default;
    private TailMode _tailMode = TailMode.Default;
    private NodeOrder _nodeOrder = NodeOrder.Default;

    public void Parse(int configFlags)
    {
        var temp = new Config();
        temp.ParseInternal(configFlags);
        Swap(temp);
    }

    public int Flags => _numTries | (int)_tailMode | (int)_nodeOrder;

    public int NumTries => _numTries;

    public CacheLevel CacheLevel => _cacheLevel;

    public TailMode TailMode => _tailMode;

    public NodeOrder NodeOrder => _nodeOrder;

    public void Clear()
    {
        var temp = new Config();
        Swap(temp);
    }

    public void Swap(Config rhs)
    {
        (_numTries, rhs._numTries) = (rhs._numTries, _numTries);
        (_cacheLevel, rhs._cacheLevel) = (rhs._cacheLevel, _cacheLevel);
        (_tailMode, rhs._tailMode) = (rhs._tailMode, _tailMode);
        (_nodeOrder, rhs._nodeOrder) = (rhs._nodeOrder, _nodeOrder);
    }

    private void ParseInternal(int configFlags)
    {
        MarisaThrow.InvalidArgumentIf((configFlags & ~ConfigMask.Config) != 0);
        ParseNumTries(configFlags);
        ParseCacheLevel(configFlags);
        ParseTailMode(configFlags);
        ParseNodeOrder(configFlags);
    }

    private void ParseNumTries(int configFlags)
    {
        int numTries = configFlags & ConfigMask.NumTries;
        if (numTries != 0)
        {
            _numTries = numTries;
        }
    }

    private void ParseCacheLevel(int configFlags)
    {
        switch (configFlags & ConfigMask.CacheLevel)
        {
            case 0:
                _cacheLevel = CacheLevel.Default;
                break;
            case (int)CacheLevel.Huge:
                _cacheLevel = CacheLevel.Huge;
                break;
            case (int)CacheLevel.Large:
                _cacheLevel = CacheLevel.Large;
                break;
            case (int)CacheLevel.Normal:
                _cacheLevel = CacheLevel.Normal;
                break;
            case (int)CacheLevel.Small:
                _cacheLevel = CacheLevel.Small;
                break;
            case (int)CacheLevel.Tiny:
                _cacheLevel = CacheLevel.Tiny;
                break;
            default:
                throw MarisaThrow.InvalidArgument("undefined cache level");
        }
    }

    private void ParseTailMode(int configFlags)
    {
        switch (configFlags & ConfigMask.TailMode)
        {
            case 0:
                _tailMode = TailMode.Default;
                break;
            case (int)TailMode.Text:
                _tailMode = TailMode.Text;
                break;
            case (int)TailMode.Binary:
                _tailMode = TailMode.Binary;
                break;
            default:
                throw MarisaThrow.InvalidArgument("undefined tail mode");
        }
    }

    private void ParseNodeOrder(int configFlags)
    {
        switch (configFlags & ConfigMask.NodeOrder)
        {
            case 0:
                _nodeOrder = NodeOrder.Default;
                break;
            case (int)NodeOrder.Label:
                _nodeOrder = NodeOrder.Label;
                break;
            case (int)NodeOrder.Weight:
                _nodeOrder = NodeOrder.Weight;
                break;
            default:
                throw MarisaThrow.InvalidArgument("undefined node order");
        }
    }
}
