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

// Part of the RE2 facade over System.Text.RegularExpressions: a set of
// Unicode code points (sorted, disjoint ranges) used to translate RE2
// character classes into .NET patterns that match whole code points of the
// UTF-16 text decoded from UTF-8.

using System.Text;
using Mecari.Deps.Icu;

namespace Mecari.Deps.Re2;

/// <summary>A set of code points stored as sorted, disjoint, non-adjacent ranges.</summary>
internal sealed class Re2CodePointSet
{
    internal const int MaxRune = 0x10FFFF;

    private readonly List<(int Lo, int Hi)> _ranges = [];

    public IReadOnlyList<(int Lo, int Hi)> Ranges => _ranges;

    public bool IsEmpty => _ranges.Count == 0;

    public Re2CodePointSet Clone()
    {
        var copy = new Re2CodePointSet();
        copy._ranges.AddRange(_ranges);
        return copy;
    }

    public void Add(int c) => AddRange(c, c);

    public void AddRange(int lo, int hi)
    {
        if (lo > hi) return;
        // Find insertion position and merge overlapping/adjacent ranges.
        int i = 0;
        while (i < _ranges.Count && _ranges[i].Hi < lo - 1) ++i;
        int j = i;
        while (j < _ranges.Count && _ranges[j].Lo <= hi + 1)
        {
            lo = Math.Min(lo, _ranges[j].Lo);
            hi = Math.Max(hi, _ranges[j].Hi);
            ++j;
        }
        _ranges.RemoveRange(i, j - i);
        _ranges.Insert(i, (lo, hi));
    }

    public void AddSet(Re2CodePointSet other)
    {
        foreach (var (lo, hi) in other._ranges) AddRange(lo, hi);
    }

    public bool Contains(int c)
    {
        int lo = 0, hi = _ranges.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            if (c < _ranges[mid].Lo) hi = mid - 1;
            else if (c > _ranges[mid].Hi) lo = mid + 1;
            else return true;
        }
        return false;
    }

    /// <summary>Returns the complement within [0, 0x10FFFF].</summary>
    public Re2CodePointSet Negate()
    {
        var result = new Re2CodePointSet();
        int next = 0;
        foreach (var (lo, hi) in _ranges)
        {
            if (lo > next) result._ranges.Add((next, lo - 1));
            next = hi + 1;
        }
        if (next <= MaxRune) result._ranges.Add((next, MaxRune));
        return result;
    }

    /// <summary>Adds the simple case folding orbit of every member.</summary>
    public void AddFoldClosure()
    {
        var toAdd = new List<int>();
        foreach (var (lo, hi) in _ranges)
        {
            foreach (int c in Re2CaseFolding.FoldableInRange(lo, hi))
            {
                foreach (int o in Re2CaseFolding.Orbit(c))
                {
                    toAdd.Add(o);
                }
            }
        }
        foreach (int c in toAdd) Add(c);
    }

    /// <summary>
    /// Emits a .NET pattern fragment matching exactly one code point of this
    /// set (surrogate code points are never matched: in UTF-8 they are
    /// ill-formed, and the decoded text uses lone low surrogates to represent
    /// ill-formed bytes).
    /// </summary>
    public string ToPattern()
    {
        var bmp = new StringBuilder();
        var astral = new List<string>();
        foreach (var (lo0, hi0) in _ranges)
        {
            int lo = lo0, hi = hi0;
            // BMP part excluding surrogates.
            if (lo <= 0xFFFF)
            {
                int bh = Math.Min(hi, 0xFFFF);
                AppendBmpRange(bmp, lo, Math.Min(bh, 0xD7FF));
                AppendBmpRange(bmp, Math.Max(lo, 0xE000), bh);
                lo = 0x10000;
            }
            if (hi >= 0x10000)
            {
                AppendAstralRange(astral, Math.Max(lo, 0x10000), hi);
            }
        }
        var alternatives = new List<string>();
        if (bmp.Length > 0) alternatives.Add("[" + bmp + "]");
        alternatives.AddRange(astral);
        if (alternatives.Count == 0) return "[^\\s\\S]";
        if (alternatives.Count == 1) return alternatives[0];
        return "(?:" + string.Join("|", alternatives) + ")";
    }

    private static void AppendBmpRange(StringBuilder sb, int lo, int hi)
    {
        if (lo > hi) return;
        sb.Append(EscapeChar(lo));
        if (hi > lo)
        {
            if (hi > lo + 1) sb.Append('-');
            sb.Append(EscapeChar(hi));
        }
    }

    private static void AppendAstralRange(List<string> alternatives, int lo, int hi)
    {
        if (lo > hi) return;
        // Split by high surrogate.
        int hiSurLo = 0xD800 + ((lo - 0x10000) >> 10);
        int hiSurHi = 0xD800 + ((hi - 0x10000) >> 10);
        int loSurLo = 0xDC00 + ((lo - 0x10000) & 0x3FF);
        int loSurHi = 0xDC00 + ((hi - 0x10000) & 0x3FF);
        if (hiSurLo == hiSurHi)
        {
            alternatives.Add(EscapeChar(hiSurLo) + LowClass(loSurLo, loSurHi));
            return;
        }
        int midLo = hiSurLo, midHi = hiSurHi;
        if (loSurLo != 0xDC00)
        {
            alternatives.Add(EscapeChar(hiSurLo) + LowClass(loSurLo, 0xDFFF));
            ++midLo;
        }
        bool tailPartial = loSurHi != 0xDFFF;
        if (tailPartial) --midHi;
        if (midLo <= midHi)
        {
            string highs = midLo == midHi ? EscapeChar(midLo) : "[" + EscapeChar(midLo) + "-" + EscapeChar(midHi) + "]";
            alternatives.Add(highs + "[\\uDC00-\\uDFFF]");
        }
        if (tailPartial)
        {
            alternatives.Add(EscapeChar(hiSurHi) + LowClass(0xDC00, loSurHi));
        }
    }

    private static string LowClass(int lo, int hi) =>
        lo == hi ? EscapeChar(lo) : "[" + EscapeChar(lo) + "-" + EscapeChar(hi) + "]";

    internal static string EscapeChar(int c)
    {
        if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
        {
            return ((char)c).ToString();
        }
        return "\\u" + c.ToString("X4");
    }
}

/// <summary>Simple case folding orbits (RE2's (?i) semantics), computed from ICU.</summary>
internal static class Re2CaseFolding
{
    private static readonly Lazy<(int[] Foldable, Dictionary<int, int[]> Orbits)> s_data = new(Build);

    private static (int[] Foldable, Dictionary<int, int[]> Orbits) Build()
    {
        // Group code points by their simple case folding.
        var groups = new Dictionary<int, List<int>>();
        for (int c = 0; c <= Re2CodePointSet.MaxRune; ++c)
        {
            if (c == 0x20000)
            {
                // No cased characters beyond plane 1; skip to save time.
                break;
            }
            int f = UChar.FoldCase(c);
            if (f != c)
            {
                if (!groups.TryGetValue(f, out var list))
                {
                    list = [f];
                    groups.Add(f, list);
                }
                list.Add(c);
            }
        }
        var orbits = new Dictionary<int, int[]>();
        foreach (var (_, members) in groups)
        {
            int[] orbit = [.. members.Distinct().Order()];
            foreach (int m in orbit) orbits[m] = orbit;
        }
        int[] foldable = [.. orbits.Keys.Order()];
        return (foldable, orbits);
    }

    /// <summary>All code points equivalent to c under simple case folding (including c).</summary>
    public static IReadOnlyList<int> Orbit(int c) =>
        s_data.Value.Orbits.TryGetValue(c, out int[]? orbit) ? orbit : [c];

    /// <summary>Code points in [lo, hi] with a non-trivial orbit.</summary>
    public static IEnumerable<int> FoldableInRange(int lo, int hi)
    {
        int[] foldable = s_data.Value.Foldable;
        int i = Array.BinarySearch(foldable, lo);
        if (i < 0) i = ~i;
        for (; i < foldable.Length && foldable[i] <= hi; ++i)
        {
            yield return foldable[i];
        }
    }
}

/// <summary>Unicode and Perl/POSIX character class tables (RE2 names) computed from ICU.</summary>
internal static class Re2UnicodeTables
{
    private static readonly Dictionary<string, Re2CodePointSet?> s_cache = new(StringComparer.Ordinal);
    private static readonly Lock s_lock = new();

    private static readonly string[] s_generalCategories =
    [
        "C", "Cc", "Cf", "Co", "Cs", "L", "Ll", "Lm", "Lo", "Lt", "Lu", "M", "Mc", "Me", "Mn", "N", "Nd", "Nl", "No",
        "P", "Pc", "Pd", "Pe", "Pf", "Pi", "Po", "Ps", "S", "Sc", "Sk", "Sm", "So", "Z", "Zl", "Zp", "Zs",
    ];

    /// <summary>Returns the set for an RE2 Unicode class name (\p{name}), or null if unknown.</summary>
    public static Re2CodePointSet? Lookup(string name)
    {
        lock (s_lock)
        {
            if (s_cache.TryGetValue(name, out Re2CodePointSet? cached)) return cached;
            Re2CodePointSet? set = Compute(name);
            s_cache[name] = set;
            return set;
        }
    }

    private static Re2CodePointSet? Compute(string name)
    {
        if (name == "Any")
        {
            var any = new Re2CodePointSet();
            any.AddRange(0, Re2CodePointSet.MaxRune);
            return any;
        }
        if (Array.IndexOf(s_generalCategories, name) >= 0)
        {
            if (name == "C")
            {
                // RE2's C group is Cc | Cf | Co | Cs (no Cn).
                var c = new Re2CodePointSet();
                foreach (string sub in new[] { "Cc", "Cf", "Co", "Cs" }) c.AddSet(FromIcuPattern("[:gc=" + sub + ":]"));
                return c;
            }
            return FromIcuPattern("[:gc=" + name + ":]");
        }
        // Scripts: the name must be ICU's long script name (as in RE2's tables).
        int value = UChar.GetPropertyValueEnum(UProperty.Script, name);
        if (value < 0) return null;
        string? longName = UChar.GetPropertyValueName(UProperty.Script, value, UPropertyNameChoice.LongPropertyName);
        if (longName != name) return null;
        return FromIcuPattern("[:sc=" + name + ":]");
    }

    private static Re2CodePointSet FromIcuPattern(string pattern)
    {
        using var uset = new UnicodeSet(pattern);
        var set = new Re2CodePointSet();
        foreach (var (start, end) in uset.GetRanges()) set.AddRange(start, end);
        return set;
    }

    /// <summary>Perl classes \d \s \w (ASCII only, as RE2).</summary>
    public static Re2CodePointSet? Perl(char c)
    {
        var set = new Re2CodePointSet();
        switch (char.ToLowerInvariant(c))
        {
            case 'd':
                set.AddRange('0', '9');
                break;
            case 's':
                set.AddRange('\t', '\n');
                set.Add('\f');
                set.Add('\r');
                set.Add(' ');
                break;
            case 'w':
                set.AddRange('0', '9');
                set.AddRange('A', 'Z');
                set.AddRange('a', 'z');
                set.Add('_');
                break;
            default:
                return null;
        }
        return char.IsUpper(c) ? set.Negate() : set;
    }

    /// <summary>POSIX classes [:name:] (ASCII only, as RE2).</summary>
    public static Re2CodePointSet? Posix(string name)
    {
        var s = new Re2CodePointSet();
        switch (name)
        {
            case "alnum": s.AddRange('0', '9'); s.AddRange('A', 'Z'); s.AddRange('a', 'z'); break;
            case "alpha": s.AddRange('A', 'Z'); s.AddRange('a', 'z'); break;
            case "ascii": s.AddRange(0, 0x7F); break;
            case "blank": s.Add('\t'); s.Add(' '); break;
            case "cntrl": s.AddRange(0, 0x1F); s.Add(0x7F); break;
            case "digit": s.AddRange('0', '9'); break;
            case "graph": s.AddRange('!', '~'); break;
            case "lower": s.AddRange('a', 'z'); break;
            case "print": s.AddRange(' ', '~'); break;
            case "punct": s.AddRange('!', '/'); s.AddRange(':', '@'); s.AddRange('[', '`'); s.AddRange('{', '~'); break;
            case "space": s.AddRange('\t', '\r'); s.Add(' '); break;
            case "upper": s.AddRange('A', 'Z'); break;
            case "word": s.AddRange('0', '9'); s.AddRange('A', 'Z'); s.AddRange('a', 'z'); s.Add('_'); break;
            case "xdigit": s.AddRange('0', '9'); s.AddRange('A', 'F'); s.AddRange('a', 'f'); break;
            default: return null;
        }
        return s;
    }
}
