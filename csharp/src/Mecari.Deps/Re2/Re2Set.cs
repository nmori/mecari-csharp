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

// Port of re2::RE2::Set on top of Re2Regex (each pattern is matched
// separately).

namespace Mecari.Deps.Re2;

/// <summary>A set of regexps matched together (port of <c>RE2::Set</c>).</summary>
public sealed class Re2Set
{
    private readonly Re2Options _options;
    private readonly Re2Anchor _anchor;
    private readonly List<Re2Regex> _regexps = [];
    private bool _compiled;

    public Re2Set(Re2Options options, Re2Anchor anchor)
    {
        _options = options;
        _anchor = anchor;
    }

    /// <summary>The number of patterns added.</summary>
    public int Size => _regexps.Count;

    /// <summary>
    /// Adds <paramref name="pattern"/> and returns its index, or -1 on a
    /// parse error (described in <paramref name="error"/>). Must not be
    /// called after <see cref="Compile"/>.
    /// </summary>
    public int Add(string pattern, out string error)
    {
        if (_compiled) throw new InvalidOperationException("RE2::Set::Add() called after compiling");
        var re = new Re2Regex(pattern, _options);
        if (!re.Ok)
        {
            error = re.Error;
            return -1;
        }
        error = "";
        _regexps.Add(re);
        return _regexps.Count - 1;
    }

    /// <summary>Compiles the set. Returns false if already compiled.</summary>
    public bool Compile()
    {
        if (_compiled) return false;
        _compiled = true;
        return true;
    }

    /// <summary>
    /// Returns whether any pattern matches <paramref name="text"/>; if
    /// <paramref name="matches"/> is non-null it receives the indices of all
    /// matching patterns in ascending order.
    /// </summary>
    public bool Match(ReadOnlySpan<byte> text, List<int>? matches)
    {
        if (!_compiled) throw new InvalidOperationException("RE2::Set::Match() called before compiling");
        matches?.Clear();
        bool any = false;
        for (int i = 0; i < _regexps.Count; ++i)
        {
            if (_regexps[i].Match(text, 0, text.Length, _anchor, default))
            {
                any = true;
                if (matches is null) return true;
                matches.Add(i);
            }
        }
        return any;
    }
}
