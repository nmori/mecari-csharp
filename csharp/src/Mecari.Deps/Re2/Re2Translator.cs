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

// Part of the RE2 facade over System.Text.RegularExpressions: a parser of RE2
// syntax (following re2/parse.cc, Perl-like default flags) that validates the
// pattern exactly as RE2 does (same error codes and arguments) and emits an
// equivalent .NET pattern.
//
// The emitted pattern runs over UTF-16 text decoded from the UTF-8 input in
// which every ill-formed UTF-8 byte b is represented by the lone surrogate
// U+DC00+b. Every emitted character class matches exactly one whole code point
// and never matches a surrogate, so ill-formed bytes are never matched (as in
// RE2, which only matches well-formed UTF-8 sequences).

using System.Text;

namespace Mecari.Deps.Re2;

internal sealed class Re2Translator
{
    [Flags]
    private enum ParseFlags
    {
        None = 0,
        FoldCase = 1,
        DotNL = 2,
        OneLine = 4,
        NonGreedy = 8,
    }

    private const int MaxRepeat = 1000;

    // A lookbehind that is true at the start of the text only.
    internal const string BeginText = "(?<![\\s\\S])";
    // A lookahead that is true at the end of the text only.
    internal const string EndText = "(?![\\s\\S])";
    private const string BeginLine = "(?<![^\\n])";
    private const string EndLine = "(?![^\\n])";
    private const string WordClass = "[0-9A-Za-z_]";
    private const string WordBoundary =
        "(?:(?<=" + WordClass + ")(?!" + WordClass + ")|(?<!" + WordClass + ")(?=" + WordClass + "))";
    private const string NonWordBoundary =
        "(?:(?<=" + WordClass + ")(?=" + WordClass + ")|(?<!" + WordClass + ")(?!" + WordClass + "))";

    private readonly string _p;
    private readonly bool _neverCapture;
    private int _pos;
    private int _numGroups;
    private readonly Dictionary<string, int> _names = new(StringComparer.Ordinal);

    private Re2Translator(string pattern, bool neverCapture)
    {
        _p = pattern;
        _neverCapture = neverCapture;
    }

    internal sealed class Result
    {
        public string? NetPattern { get; init; }
        public int NumberOfCapturingGroups { get; init; }
        public IReadOnlyDictionary<string, int> NamedGroups { get; init; } = new Dictionary<string, int>();
        public Re2ErrorCode ErrorCode { get; init; }
        public string ErrorArg { get; init; } = "";
    }

    private sealed class ParseException(Re2ErrorCode code, string arg) : Exception(code.ToString())
    {
        public Re2ErrorCode Code { get; } = code;
        public string Arg { get; } = arg;
    }

    // An emitted item: the .NET pattern text plus the nested repetition
    // product (for RE2's limit on nested repetition counts).
    private readonly record struct Item(string Text, int RepeatProduct);

    public static Result Translate(string pattern, Re2Options options)
    {
        var t = new Re2Translator(pattern, options.NeverCapture);
        try
        {
            ValidateUtf16(pattern);
            ParseFlags flags = ParseFlags.OneLine;
            if (!options.CaseSensitive) flags |= ParseFlags.FoldCase;
            if (options.DotNl) flags |= ParseFlags.DotNL;
            string net;
            if (options.Literal)
            {
                var sb = new StringBuilder();
                int i = 0;
                while (i < pattern.Length)
                {
                    int r = char.ConvertToUtf32(pattern, i);
                    i += r > 0xFFFF ? 2 : 1;
                    sb.Append(Literal(r, flags));
                }
                net = sb.ToString();
            }
            else
            {
                net = t.ParseSequence(flags, 0).Text;
            }
            return new Result
            {
                NetPattern = net,
                NumberOfCapturingGroups = t._numGroups,
                NamedGroups = t._names,
                ErrorCode = Re2ErrorCode.NoError,
            };
        }
        catch (ParseException e)
        {
            return new Result { ErrorCode = e.Code, ErrorArg = e.Arg };
        }
    }

    private static void ValidateUtf16(string s)
    {
        for (int i = 0; i < s.Length; ++i)
        {
            char c = s[i];
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                ++i;
                continue;
            }
            if (char.IsSurrogate(c)) throw new ParseException(Re2ErrorCode.ErrorBadUTF8, "");
        }
    }

    private int NextRune()
    {
        int r = char.ConvertToUtf32(_p, _pos);
        _pos += r > 0xFFFF ? 2 : 1;
        return r;
    }

    private bool StartsWith(string s) => string.CompareOrdinal(_p, _pos, s, 0, s.Length) == 0;

    private Item ParseSequence(ParseFlags flags, int depth)
    {
        var alternatives = new List<string>();
        var items = new List<Item>();
        int maxProduct = 1;
        int lastUnaryStart = -1;
        while (_pos < _p.Length)
        {
            int isUnaryStart = -1;
            int tokenStart = _pos;
            char c = _p[_pos];
            switch (c)
            {
                case '(':
                    if (_pos + 1 < _p.Length && _p[_pos + 1] == '?')
                    {
                        ParsePerlFlags(ref flags, depth, items);
                        break;
                    }
                    ++_pos;
                    if (_neverCapture)
                    {
                        Item inner = ParseSequence(flags, depth + 1);
                        items.Add(new Item("(?:" + inner.Text + ")", inner.RepeatProduct));
                    }
                    else
                    {
                        ++_numGroups;
                        Item inner = ParseSequence(flags, depth + 1);
                        items.Add(new Item("(" + inner.Text + ")", inner.RepeatProduct));
                    }
                    break;

                case '|':
                    ++_pos;
                    alternatives.Add(Concat(items, ref maxProduct));
                    items.Clear();
                    break;

                case ')':
                    if (depth == 0) throw new ParseException(Re2ErrorCode.ErrorUnexpectedParen, _p);
                    ++_pos;
                    alternatives.Add(Concat(items, ref maxProduct));
                    return new Item(string.Join("|", alternatives), maxProduct);

                case '^':
                    ++_pos;
                    items.Add(new Item((flags & ParseFlags.OneLine) != 0 ? BeginText : BeginLine, 1));
                    break;

                case '$':
                    ++_pos;
                    items.Add(new Item((flags & ParseFlags.OneLine) != 0 ? EndText : EndLine, 1));
                    break;

                case '.':
                {
                    ++_pos;
                    var set = new Re2CodePointSet();
                    set.AddRange(0, Re2CodePointSet.MaxRune);
                    if ((flags & ParseFlags.DotNL) == 0)
                    {
                        set = new Re2CodePointSet();
                        set.AddRange(0, '\n' - 1);
                        set.AddRange('\n' + 1, Re2CodePointSet.MaxRune);
                    }
                    items.Add(new Item(set.ToPattern(), 1));
                    break;
                }

                case '[':
                    items.Add(new Item(ParseCharClass(flags).ToPattern(), 1));
                    break;

                case '*':
                case '+':
                case '?':
                {
                    ++_pos;
                    bool nongreedy = false;
                    if (_pos < _p.Length && _p[_pos] == '?')
                    {
                        nongreedy = true;
                        ++_pos;
                    }
                    if (lastUnaryStart >= 0)
                    {
                        throw new ParseException(Re2ErrorCode.ErrorRepeatOp, _p[lastUnaryStart.._pos]);
                    }
                    string opstr = _p[tokenStart.._pos];
                    if (items.Count == 0) throw new ParseException(Re2ErrorCode.ErrorRepeatArgument, opstr);
                    bool lazy = nongreedy ^ ((flags & ParseFlags.NonGreedy) != 0);
                    Item last = items[^1];
                    items[^1] = new Item(Quantify(last.Text) + c + (lazy ? "?" : ""), last.RepeatProduct);
                    isUnaryStart = tokenStart;
                    break;
                }

                case '{':
                {
                    if (!MaybeParseRepetition(out int lo, out int hi))
                    {
                        ++_pos;
                        items.Add(new Item(Literal('{', flags), 1));
                        break;
                    }
                    bool nongreedy = false;
                    if (_pos < _p.Length && _p[_pos] == '?')
                    {
                        nongreedy = true;
                        ++_pos;
                    }
                    if (lastUnaryStart >= 0)
                    {
                        throw new ParseException(Re2ErrorCode.ErrorRepeatOp, _p[lastUnaryStart.._pos]);
                    }
                    string opstr = _p[tokenStart.._pos];
                    if ((hi != -1 && hi < lo) || lo > MaxRepeat || hi > MaxRepeat)
                    {
                        throw new ParseException(Re2ErrorCode.ErrorRepeatSize, opstr);
                    }
                    if (items.Count == 0) throw new ParseException(Re2ErrorCode.ErrorRepeatArgument, opstr);
                    Item last = items[^1];
                    int product = last.RepeatProduct;
                    int m = hi == -1 ? lo : hi;
                    if (m > 0) product *= m;
                    if ((lo >= 2 || hi >= 2) && product > MaxRepeat)
                    {
                        throw new ParseException(Re2ErrorCode.ErrorRepeatSize, opstr);
                    }
                    bool lazy = nongreedy ^ ((flags & ParseFlags.NonGreedy) != 0);
                    string quant = hi == -1 ? "{" + lo + ",}" : hi == lo ? "{" + lo + "}" : "{" + lo + "," + hi + "}";
                    items[^1] = new Item(Quantify(last.Text) + quant + (lazy ? "?" : ""), Math.Min(product, MaxRepeat + 1));
                    isUnaryStart = tokenStart;
                    break;
                }

                case '\\':
                    ParseBackslash(flags, items);
                    break;

                default:
                    items.Add(new Item(Literal(NextRune(), flags), 1));
                    break;
            }
            lastUnaryStart = isUnaryStart;
        }
        if (depth > 0) throw new ParseException(Re2ErrorCode.ErrorMissingParen, _p);
        alternatives.Add(Concat(items, ref maxProduct));
        return new Item(string.Join("|", alternatives), maxProduct);
    }

    private static string Concat(List<Item> items, ref int maxProduct)
    {
        var sb = new StringBuilder();
        foreach (Item item in items)
        {
            sb.Append(item.Text);
            maxProduct = Math.Max(maxProduct, item.RepeatProduct);
        }
        return sb.ToString();
    }

    private static string Quantify(string atom) => "(?:" + atom + ")";

    private void ParsePerlFlags(ref ParseFlags flags, int depth, List<Item> items)
    {
        int start = _pos;
        int n = _p.Length - _pos;
        // Look-around assertions are not supported.
        if ((n > 3 && (_p[_pos + 2] == '=' || _p[_pos + 2] == '!')) ||
            (n > 4 && _p[_pos + 2] == '<' && (_p[_pos + 3] == '=' || _p[_pos + 3] == '!')))
        {
            throw new ParseException(Re2ErrorCode.ErrorBadPerlOp, _p.Substring(_pos, _p[_pos + 2] == '<' ? 4 : 3));
        }

        // Named captures: (?P<name>expr) and (?<name>expr).
        if ((n > 4 && _p[_pos + 2] == 'P' && _p[_pos + 3] == '<') || (n > 3 && _p[_pos + 2] == '<'))
        {
            int begin = _pos + (_p[_pos + 2] == 'P' ? 4 : 3);
            int end = _p.IndexOf('>', begin);
            if (end < 0) throw new ParseException(Re2ErrorCode.ErrorBadNamedCapture, _p[_pos..]);
            string capture = _p[_pos..(end + 1)];
            string name = _p[begin..end];
            if (!IsValidCaptureName(name)) throw new ParseException(Re2ErrorCode.ErrorBadNamedCapture, capture);
            _pos = end + 1;
            if (_neverCapture)
            {
                Item inner0 = ParseSequence(flags, depth + 1);
                items.Add(new Item("(?:" + inner0.Text + ")", inner0.RepeatProduct));
                return;
            }
            if (_names.ContainsKey(name))
            {
                throw new ParseException(Re2ErrorCode.ErrorBadNamedCapture, capture);
            }
            int index = ++_numGroups;
            _names.Add(name, index);
            Item inner = ParseSequence(flags, depth + 1);
            items.Add(new Item("(" + inner.Text + ")", inner.RepeatProduct));
            return;
        }

        _pos += 2;  // "(?"
        bool negated = false;
        bool sawFlags = false;
        ParseFlags nflags = flags;
        while (true)
        {
            if (_pos >= _p.Length) throw new ParseException(Re2ErrorCode.ErrorBadPerlOp, _p[start.._pos]);
            int c = NextRune();
            switch (c)
            {
                case 'i':
                    sawFlags = true;
                    nflags = negated ? nflags & ~ParseFlags.FoldCase : nflags | ParseFlags.FoldCase;
                    continue;
                case 'm':  // opposite of OneLine
                    sawFlags = true;
                    nflags = negated ? nflags | ParseFlags.OneLine : nflags & ~ParseFlags.OneLine;
                    continue;
                case 's':
                    sawFlags = true;
                    nflags = negated ? nflags & ~ParseFlags.DotNL : nflags | ParseFlags.DotNL;
                    continue;
                case 'U':
                    sawFlags = true;
                    nflags = negated ? nflags & ~ParseFlags.NonGreedy : nflags | ParseFlags.NonGreedy;
                    continue;
                case '-':
                    if (negated) throw new ParseException(Re2ErrorCode.ErrorBadPerlOp, _p[start.._pos]);
                    negated = true;
                    sawFlags = false;
                    continue;
                case ':':
                {
                    if (negated && !sawFlags) throw new ParseException(Re2ErrorCode.ErrorBadPerlOp, _p[start.._pos]);
                    Item inner = ParseSequence(nflags, depth + 1);
                    items.Add(new Item("(?:" + inner.Text + ")", inner.RepeatProduct));
                    return;
                }
                case ')':
                    if (negated && !sawFlags) throw new ParseException(Re2ErrorCode.ErrorBadPerlOp, _p[start.._pos]);
                    flags = nflags;
                    return;
                default:
                    throw new ParseException(Re2ErrorCode.ErrorBadPerlOp, _p[start.._pos]);
            }
        }
    }

    private static bool IsValidCaptureName(string name)
    {
        if (name.Length == 0) return false;
        for (int i = 0; i < name.Length;)
        {
            int r = char.ConvertToUtf32(name, i);
            i += r > 0xFFFF ? 2 : 1;
            var cat = (Icu.UCharCategory)Icu.UChar.CharType(r);
            switch (cat)
            {
                case Icu.UCharCategory.UppercaseLetter:
                case Icu.UCharCategory.LowercaseLetter:
                case Icu.UCharCategory.TitlecaseLetter:
                case Icu.UCharCategory.ModifierLetter:
                case Icu.UCharCategory.OtherLetter:
                case Icu.UCharCategory.LetterNumber:
                case Icu.UCharCategory.NonSpacingMark:
                case Icu.UCharCategory.CombiningSpacingMark:
                case Icu.UCharCategory.DecimalDigitNumber:
                case Icu.UCharCategory.ConnectorPunctuation:
                    continue;
                default:
                    return false;
            }
        }
        return true;
    }

    private static bool ParseInteger(string s, ref int pos, out int value)
    {
        value = 0;
        if (pos >= s.Length || !char.IsAsciiDigit(s[pos])) return false;
        // Disallow leading zeros.
        if (pos + 1 < s.Length && s[pos] == '0' && char.IsAsciiDigit(s[pos + 1])) return false;
        int n = 0;
        while (pos < s.Length && char.IsAsciiDigit(s[pos]))
        {
            if (n >= 100000000) return false;
            n = n * 10 + (s[pos] - '0');
            ++pos;
        }
        value = n;
        return true;
    }

    private bool MaybeParseRepetition(out int lo, out int hi)
    {
        lo = 0;
        hi = 0;
        int p = _pos;
        if (p >= _p.Length || _p[p] != '{') return false;
        ++p;
        if (!ParseInteger(_p, ref p, out lo)) return false;
        if (p >= _p.Length) return false;
        if (_p[p] == ',')
        {
            ++p;
            if (p >= _p.Length) return false;
            if (_p[p] == '}')
            {
                hi = -1;
            }
            else if (!ParseInteger(_p, ref p, out hi))
            {
                return false;
            }
        }
        else
        {
            hi = lo;
        }
        if (p >= _p.Length || _p[p] != '}') return false;
        ++p;
        _pos = p;
        return true;
    }

    private void ParseBackslash(ParseFlags flags, List<Item> items)
    {
        if (_pos + 1 < _p.Length)
        {
            char c1 = _p[_pos + 1];
            switch (c1)
            {
                case 'b':
                    _pos += 2;
                    items.Add(new Item(WordBoundary, 1));
                    return;
                case 'B':
                    _pos += 2;
                    items.Add(new Item(NonWordBoundary, 1));
                    return;
                case 'A':
                    _pos += 2;
                    items.Add(new Item(BeginText, 1));
                    return;
                case 'z':
                    _pos += 2;
                    items.Add(new Item(EndText, 1));
                    return;
                case 'C':
                    // \C (any byte) cannot be expressed over decoded text.
                    throw new ParseException(Re2ErrorCode.ErrorBadEscape, "\\C");
                case 'Q':
                    _pos += 2;
                    while (_pos < _p.Length)
                    {
                        if (StartsWith("\\E"))
                        {
                            _pos += 2;
                            break;
                        }
                        items.Add(new Item(Literal(NextRune(), flags), 1));
                    }
                    return;
                case 'p':
                case 'P':
                {
                    var set = new Re2CodePointSet();
                    if (ParseUnicodeGroup(flags, set))
                    {
                        items.Add(new Item(set.ToPattern(), 1));
                        return;
                    }
                    break;
                }
            }
            Re2CodePointSet? perl = MaybeParsePerlClass(flags);
            if (perl != null)
            {
                items.Add(new Item(perl.ToPattern(), 1));
                return;
            }
        }
        int r = ParseEscape();
        items.Add(new Item(Literal(r, flags), 1));
    }

    private Re2CodePointSet? MaybeParsePerlClass(ParseFlags flags)
    {
        if (_pos + 1 >= _p.Length || _p[_pos] != '\\') return null;
        char c = _p[_pos + 1];
        if ("dDsSwW".IndexOf(c) < 0) return null;
        _pos += 2;
        Re2CodePointSet positive = Re2UnicodeTables.Perl(char.ToLowerInvariant(c))!;
        var result = new Re2CodePointSet();
        AddGroup(result, positive, char.IsUpper(c) ? -1 : +1, flags);
        return result;
    }

    // Adds a group (positive set) with sign to cc, following RE2's AddUGroup.
    private static void AddGroup(Re2CodePointSet cc, Re2CodePointSet group, int sign, ParseFlags flags)
    {
        bool fold = (flags & ParseFlags.FoldCase) != 0;
        if (sign > 0)
        {
            var g = group.Clone();
            if (fold) g.AddFoldClosure();
            cc.AddSet(g);
            return;
        }
        if (fold)
        {
            var g = group.Clone();
            g.AddFoldClosure();
            cc.AddSet(g.Negate());
            return;
        }
        cc.AddSet(group.Negate());
    }

    // Parses \p{Name}, \pN, \P{Name}, \PN, \p{^Name}; returns false if not a
    // Unicode group (never happens for \p/\P prefix: errors are thrown).
    private bool ParseUnicodeGroup(ParseFlags flags, Re2CodePointSet cc)
    {
        if (_pos + 1 >= _p.Length || _p[_pos] != '\\') return false;
        char c = _p[_pos + 1];
        if (c != 'p' && c != 'P') return false;
        int sign = c == 'P' ? -1 : +1;
        int seqStart = _pos;
        _pos += 2;
        if (_pos >= _p.Length)
        {
            throw new ParseException(Re2ErrorCode.ErrorBadUTF8, "");
        }
        string name;
        int nameStart = _pos;
        int r = NextRune();
        if (r != '{')
        {
            name = _p[nameStart.._pos];
        }
        else
        {
            int end = _p.IndexOf('}', _pos);
            if (end < 0) throw new ParseException(Re2ErrorCode.ErrorBadCharRange, _p[seqStart..]);
            name = _p[_pos..end];
            _pos = end + 1;
        }
        string seq = _p[seqStart.._pos];
        if (name.Length > 0 && name[0] == '^')
        {
            sign = -sign;
            name = name[1..];
        }
        Re2CodePointSet? group = Re2UnicodeTables.Lookup(name);
        if (group is null) throw new ParseException(Re2ErrorCode.ErrorBadCharRange, seq);
        AddGroup(cc, group, sign, flags);
        return true;
    }

    // Parses an escape sequence (RE2 ParseEscape) and returns the rune.
    private int ParseEscape()
    {
        int begin = _pos;
        if (_pos + 1 >= _p.Length)
        {
            throw new ParseException(Re2ErrorCode.ErrorTrailingBackslash, "");
        }
        ++_pos;  // backslash
        int c = NextRune();
        int code;
        switch (c)
        {
            case '1':
            case '2':
            case '3':
            case '4':
            case '5':
            case '6':
            case '7':
                // Single non-zero octal digit is a backreference; not supported.
                if (_pos >= _p.Length || _p[_pos] < '0' || _p[_pos] > '7') goto BadEscape;
                goto case '0';
            case '0':
                code = c - '0';
                if (_pos < _p.Length && _p[_pos] >= '0' && _p[_pos] <= '7')
                {
                    code = code * 8 + _p[_pos] - '0';
                    ++_pos;
                    if (_pos < _p.Length && _p[_pos] >= '0' && _p[_pos] <= '7')
                    {
                        code = code * 8 + _p[_pos] - '0';
                        ++_pos;
                    }
                }
                return code;

            case 'x':
            {
                if (_pos >= _p.Length) goto BadEscape;
                c = NextRune();
                if (c == '{')
                {
                    if (_pos >= _p.Length) goto BadEscape;
                    c = NextRune();
                    int nhex = 0;
                    code = 0;
                    while (IsHex(c))
                    {
                        nhex++;
                        code = code * 16 + UnHex(c);
                        if (code > Re2CodePointSet.MaxRune) goto BadEscape;
                        if (_pos >= _p.Length) goto BadEscape;
                        c = NextRune();
                    }
                    if (c != '}' || nhex == 0) goto BadEscape;
                    return code;
                }
                if (_pos >= _p.Length) goto BadEscape;
                int c1 = NextRune();
                if (!IsHex(c) || !IsHex(c1)) goto BadEscape;
                return UnHex(c) * 16 + UnHex(c1);
            }

            case 'n': return '\n';
            case 'r': return '\r';
            case 't': return '\t';
            case 'a': return '\a';
            case 'f': return '\f';
            case 'v': return '\v';

            default:
                if (c < 0x80 && !char.IsAsciiLetterOrDigit((char)c))
                {
                    // Escaped non-word characters are always themselves.
                    return c;
                }
                goto BadEscape;
        }

    BadEscape:
        throw new ParseException(Re2ErrorCode.ErrorBadEscape, _p[begin.._pos]);
    }

    private static bool IsHex(int c) => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');

    private static int UnHex(int c) => c <= '9' ? c - '0' : c <= 'F' ? c - 'A' + 10 : c - 'a' + 10;

    private Re2CodePointSet ParseCharClass(ParseFlags flags)
    {
        int wholeStart = _pos;
        ++_pos;  // '['
        var cc = new Re2CodePointSet();
        bool negated = false;
        if (_pos < _p.Length && _p[_pos] == '^')
        {
            ++_pos;
            negated = true;
        }
        bool first = true;  // ']' is okay as first char in class
        while (_pos < _p.Length && (_p[_pos] != ']' || first))
        {
            first = false;
            int remaining = _p.Length - _pos;

            // [:alnum:]
            if (remaining > 2 && _p[_pos] == '[' && _p[_pos + 1] == ':')
            {
                int q = _p.IndexOf(":]", _pos + 2, StringComparison.Ordinal);
                if (q >= 0)
                {
                    string name = _p[_pos..(q + 2)];
                    bool neg = name.StartsWith("[:^", StringComparison.Ordinal);
                    Re2CodePointSet? posix = Re2UnicodeTables.Posix(name[(neg ? 3 : 2)..^2]);
                    if (posix is null)
                    {
                        throw new ParseException(Re2ErrorCode.ErrorBadCharRange, name);
                    }
                    _pos = q + 2;
                    AddGroup(cc, posix, neg ? -1 : +1, flags);
                    continue;
                }
            }

            // \p{Han}
            if (remaining > 2 && _p[_pos] == '\\' && (_p[_pos + 1] == 'p' || _p[_pos + 1] == 'P'))
            {
                if (ParseUnicodeGroup(flags, cc)) continue;
            }

            // \d
            Re2CodePointSet? perl = MaybeParsePerlClass(flags);
            if (perl != null)
            {
                cc.AddSet(perl);
                continue;
            }

            // Single character or simple range.
            int rangeStart = _pos;
            int lo = ParseClassCharacter(wholeStart);
            int hi = lo;
            if (_p.Length - _pos >= 2 && _p[_pos] == '-' && _p[_pos + 1] != ']')
            {
                ++_pos;  // '-'
                hi = ParseClassCharacter(wholeStart);
                if (hi < lo)
                {
                    throw new ParseException(Re2ErrorCode.ErrorBadCharRange, _p[rangeStart.._pos]);
                }
            }
            var range = new Re2CodePointSet();
            range.AddRange(lo, hi);
            if ((flags & ParseFlags.FoldCase) != 0) range.AddFoldClosure();
            cc.AddSet(range);
        }
        if (_pos >= _p.Length)
        {
            throw new ParseException(Re2ErrorCode.ErrorMissingBracket, _p[wholeStart..]);
        }
        ++_pos;  // ']'
        return negated ? cc.Negate() : cc;
    }

    private int ParseClassCharacter(int wholeStart)
    {
        if (_pos >= _p.Length)
        {
            throw new ParseException(Re2ErrorCode.ErrorMissingBracket, _p[wholeStart..]);
        }
        if (_p[_pos] == '\\') return ParseEscape();
        return NextRune();
    }

    private static string Literal(int r, ParseFlags flags)
    {
        if ((flags & ParseFlags.FoldCase) != 0)
        {
            IReadOnlyList<int> orbit = Re2CaseFolding.Orbit(r);
            if (orbit.Count > 1)
            {
                var set = new Re2CodePointSet();
                foreach (int o in orbit) set.Add(o);
                return set.ToPattern();
            }
        }
        if (r >= 0xD800 && r <= 0xDFFF)
        {
            // A surrogate code point (e.g. \x{D800}) can never match well-formed UTF-8.
            return "[^\\s\\S]";
        }
        if (r > 0xFFFF)
        {
            string s = char.ConvertFromUtf32(r);
            return "(?:" + Re2CodePointSet.EscapeChar(s[0]) + Re2CodePointSet.EscapeChar(s[1]) + ")";
        }
        return Re2CodePointSet.EscapeChar(r);
    }
}
