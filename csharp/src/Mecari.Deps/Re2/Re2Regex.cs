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

// A facade with the API and semantics of re2::RE2 implemented on top of
// System.Text.RegularExpressions.
//
// * Patterns use RE2 syntax and are validated as RE2 does (Re2Translator).
// * Inputs and outputs are UTF-8 bytes and all positions are byte offsets.
//   The UTF-8 text is decoded to UTF-16 for .NET; ill-formed bytes become
//   lone surrogates that no RE2 construct matches.
// * Matching is leftmost-first (Perl/RE2 default) via .NET's backtracking
//   engine; the emitted pattern only uses constructs whose semantics agree
//   with RE2 (RE2 rejects backreferences and look-arounds, so .NET's extra
//   features are never reachable).
//
// Known deviations from RE2:
// * LongestMatch is not supported (the regexp is not ok()).
// * \C (any byte) is rejected.
// * When Match is called with endpos < text.Length, the text after endpos is
//   not visible to $ and \b (RE2 also refuses $-anchored patterns there).
// * Unicode classes come from the system ICU, whose Unicode version may
//   differ from RE2's built-in tables.

using System.Text;
using System.Text.RegularExpressions;

namespace Mecari.Deps.Re2;

/// <summary>An RE2 regular expression (port of <c>re2::RE2</c>). Thread-safe.</summary>
public sealed class Re2Regex
{
    // A guard ensuring that a match never starts between the two halves of a
    // surrogate pair (the decoded text never contains a lone high surrogate).
    private const string StartGuard = "(?<![\\uD800-\\uDBFF])";

    private static readonly string[] s_errorStrings =
    [
        "no error",
        "unexpected error",
        "invalid escape sequence",
        "invalid character class",
        "invalid character class range",
        "missing ]",
        "missing )",
        "unexpected )",
        "trailing \\",
        "no argument for repetition operator",
        "invalid repetition size",
        "bad repetition operator",
        "invalid perl operator",
        "invalid UTF-8",
        "invalid named capture group",
        "pattern too large - compile failed",
    ];

    private readonly string? _netPattern;
    private readonly Lazy<Regex>? _unanchored;
    private readonly Lazy<Regex>? _anchorStart;
    private readonly Lazy<Regex>? _anchorBoth;
    private readonly IReadOnlyDictionary<string, int> _namedGroups;
    private readonly IReadOnlyDictionary<int, string> _groupNames;

    /// <summary>Compiles <paramref name="pattern"/> with default options.</summary>
    public Re2Regex(string pattern)
        : this(pattern, Re2Options.Default)
    {
    }

    /// <summary>Compiles a UTF-8 pattern.</summary>
    public Re2Regex(ReadOnlySpan<byte> utf8Pattern, Re2Options? options = null)
        : this(DecodePattern(utf8Pattern, out bool valid), options ?? Re2Options.Default, valid)
    {
    }

    /// <summary>Compiles <paramref name="pattern"/> with <paramref name="options"/>.</summary>
    public Re2Regex(string pattern, Re2Options options)
        : this(pattern, options, true)
    {
    }

    private Re2Regex(string pattern, Re2Options options, bool validUtf8)
    {
        Pattern = pattern;
        Options = options;
        _namedGroups = new Dictionary<string, int>();
        _groupNames = new Dictionary<int, string>();
        if (!validUtf8)
        {
            SetError(Re2ErrorCode.ErrorBadUTF8, "");
            return;
        }
        if (options.LongestMatch)
        {
            ErrorCode = Re2ErrorCode.ErrorInternal;
            Error = "longest_match is not supported by this RE2 facade";
            ErrorArg = "";
            NumberOfCapturingGroups = -1;
            return;
        }
        Re2Translator.Result result = Re2Translator.Translate(pattern, options);
        if (result.ErrorCode != Re2ErrorCode.NoError)
        {
            SetError(result.ErrorCode, result.ErrorArg);
            return;
        }
        _netPattern = result.NetPattern!;
        NumberOfCapturingGroups = result.NumberOfCapturingGroups;
        _namedGroups = result.NamedGroups;
        _groupNames = result.NamedGroups.ToDictionary(kv => kv.Value, kv => kv.Key);
        string p = _netPattern;
        _unanchored = new Lazy<Regex>(() => Compile(StartGuard + "(?:" + p + ")"));
        _anchorStart = new Lazy<Regex>(() => Compile("\\G(?:" + p + ")"));
        _anchorBoth = new Lazy<Regex>(() => Compile("\\G(?:" + p + ")" + Re2Translator.EndText));
        try
        {
            // Validate eagerly so that an untranslatable pattern is reported via ok().
            _ = _unanchored.Value;
        }
        catch (ArgumentException e)
        {
            _netPattern = null;
            _unanchored = _anchorStart = _anchorBoth = null;
            ErrorCode = Re2ErrorCode.ErrorPatternTooLarge;
            Error = s_errorStrings[(int)ErrorCode] + ": " + e.Message;
            ErrorArg = "";
            NumberOfCapturingGroups = -1;
        }
    }

    private static Regex Compile(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    private void SetError(Re2ErrorCode code, string arg)
    {
        ErrorCode = code;
        ErrorArg = arg;
        Error = arg.Length == 0 ? s_errorStrings[(int)code] : s_errorStrings[(int)code] + ": " + arg;
        NumberOfCapturingGroups = -1;
    }

    private static string DecodePattern(ReadOnlySpan<byte> utf8, out bool valid)
    {
        var decoder = new UTF8Encoding(false, true);
        try
        {
            valid = true;
            return decoder.GetString(utf8);
        }
        catch (DecoderFallbackException)
        {
            valid = false;
            return Encoding.UTF8.GetString(utf8);
        }
    }

    /// <summary>The pattern string.</summary>
    public string Pattern { get; }

    /// <summary>The options.</summary>
    public Re2Options Options { get; }

    /// <summary>Whether the regexp compiled successfully (<c>ok()</c>).</summary>
    public bool Ok => ErrorCode == Re2ErrorCode.NoError;

    /// <summary>The error message (<c>error()</c>), empty if ok.</summary>
    public string Error { get; private set; } = "";

    /// <summary>The error code (<c>error_code()</c>).</summary>
    public Re2ErrorCode ErrorCode { get; private set; }

    /// <summary>The offending part of the pattern (<c>error_arg()</c>).</summary>
    public string ErrorArg { get; private set; } = "";

    /// <summary>The number of capturing groups, or -1 if the regexp is not ok.</summary>
    public int NumberOfCapturingGroups { get; private set; }

    /// <summary>Map from capture group names to indices.</summary>
    public IReadOnlyDictionary<string, int> NamedCapturingGroups => _namedGroups;

    /// <summary>Map from capture group indices to names.</summary>
    public IReadOnlyDictionary<int, string> CapturingGroupNames => _groupNames;

    /// <summary>The translated .NET pattern (for diagnostics), or null if not ok.</summary>
    public string? NetPattern => _netPattern;

    public override string ToString() => Pattern;

    // ---------------------------------------------------------------------
    // Text decoding.

    internal sealed class DecodedText
    {
        public required string Text { get; init; }
        // Byte offset of each char (the start of its code point / byte), plus
        // the end offset.
        public required int[] CharToByte { get; init; }
        // Char index of each byte offset that starts a code point, else -1.
        public required int[] ByteToChar { get; init; }
    }

    // Decodes bytes [0, end) as segments [0, split) and [split, end).
    internal static DecodedText Decode(ReadOnlySpan<byte> text, int split, int end)
    {
        var chars = new char[end];
        var charToByte = new int[end + 1];
        var byteToChar = new int[end + 1];
        Array.Fill(byteToChar, -1);
        int n = 0;
        DecodeSegment(text[..split], 0, chars, charToByte, byteToChar, ref n);
        DecodeSegment(text[split..end], split, chars, charToByte, byteToChar, ref n);
        charToByte[n] = end;
        byteToChar[end] = n;
        return new DecodedText
        {
            Text = new string(chars, 0, n),
            CharToByte = charToByte,
            ByteToChar = byteToChar,
        };
    }

    private static void DecodeSegment(ReadOnlySpan<byte> s, int offset, char[] chars, int[] charToByte,
                                      int[] byteToChar, ref int n)
    {
        int i = 0;
        while (i < s.Length)
        {
            int len = WellFormedLength(s[i..], out int cp);
            byteToChar[offset + i] = n;
            if (len == 0)
            {
                // Ill-formed byte: lone low surrogate that never matches.
                charToByte[n] = offset + i;
                chars[n++] = (char)(0xDC00 + s[i]);
                ++i;
                continue;
            }
            if (cp > 0xFFFF)
            {
                cp -= 0x10000;
                charToByte[n] = offset + i;
                chars[n++] = (char)(0xD800 + (cp >> 10));
                charToByte[n] = offset + i;
                chars[n++] = (char)(0xDC00 + (cp & 0x3FF));
            }
            else
            {
                charToByte[n] = offset + i;
                chars[n++] = (char)cp;
            }
            i += len;
        }
    }

    // Returns the length of the well-formed UTF-8 sequence at the start of s,
    // or 0 if it is ill-formed.
    internal static int WellFormedLength(ReadOnlySpan<byte> s, out int cp)
    {
        byte b0 = s[0];
        cp = b0;
        if (b0 < 0x80) return 1;
        if (b0 < 0xC2) return 0;
        if (b0 < 0xE0)
        {
            if (s.Length < 2 || (s[1] & 0xC0) != 0x80) return 0;
            cp = ((b0 & 0x1F) << 6) | (s[1] & 0x3F);
            return 2;
        }
        if (b0 < 0xF0)
        {
            if (s.Length < 3) return 0;
            byte b1 = s[1];
            byte lo = b0 == 0xE0 ? (byte)0xA0 : (byte)0x80;
            byte hi = b0 == 0xED ? (byte)0x9F : (byte)0xBF;
            if (b1 < lo || b1 > hi || (s[2] & 0xC0) != 0x80) return 0;
            cp = ((b0 & 0x0F) << 12) | ((b1 & 0x3F) << 6) | (s[2] & 0x3F);
            return 3;
        }
        if (b0 < 0xF5)
        {
            if (s.Length < 4) return 0;
            byte b1 = s[1];
            byte lo = b0 == 0xF0 ? (byte)0x90 : (byte)0x80;
            byte hi = b0 == 0xF4 ? (byte)0x8F : (byte)0xBF;
            if (b1 < lo || b1 > hi || (s[2] & 0xC0) != 0x80 || (s[3] & 0xC0) != 0x80) return 0;
            cp = ((b0 & 0x07) << 18) | ((b1 & 0x3F) << 12) | ((s[2] & 0x3F) << 6) | (s[3] & 0x3F);
            return 4;
        }
        return 0;
    }

    private Regex RegexFor(Re2Anchor anchor) => anchor switch
    {
        Re2Anchor.AnchorStart => _anchorStart!.Value,
        Re2Anchor.AnchorBoth => _anchorBoth!.Value,
        _ => _unanchored!.Value,
    };

    internal bool MatchDecoded(DecodedText decoded, int startChar, Re2Anchor anchor, Span<Re2Group> submatch)
    {
        Match m = RegexFor(anchor).Match(decoded.Text, startChar);
        if (!m.Success) return false;
        for (int i = 0; i < submatch.Length; ++i)
        {
            if (i > NumberOfCapturingGroups)
            {
                submatch[i] = Re2Group.Unmatched;
                continue;
            }
            Group g = m.Groups[i];
            if (!g.Success)
            {
                submatch[i] = Re2Group.Unmatched;
                continue;
            }
            int start = decoded.CharToByte[g.Index];
            int end = decoded.CharToByte[g.Index + g.Length];
            submatch[i] = new Re2Group(start, end - start);
        }
        return true;
    }

    // ---------------------------------------------------------------------
    // Generic matching.

    /// <summary>
    /// Searches for the regexp in <c>text[startpos..endpos]</c> (port of
    /// <c>RE2::Match</c>). The text before <paramref name="startpos"/> is
    /// context for ^ and \b. Fills <paramref name="submatch"/> (whole match
    /// first) with byte ranges of <paramref name="text"/>; entries beyond the
    /// number of groups are unmatched. Returns false if the regexp is not ok
    /// or the positions are invalid.
    /// </summary>
    public bool Match(ReadOnlySpan<byte> text, int startpos, int endpos, Re2Anchor anchor, Span<Re2Group> submatch)
    {
        if (!Ok) return false;
        if (startpos < 0 || startpos > endpos || endpos > text.Length) return false;
        DecodedText decoded = Decode(text, startpos, endpos);
        return MatchDecoded(decoded, decoded.ByteToChar[startpos], anchor, submatch);
    }

    /// <summary>Convenience overload of <see cref="Match(ReadOnlySpan{byte}, int, int, Re2Anchor, Span{Re2Group})"/> for a .NET string (encoded as UTF-8).</summary>
    public bool Match(string text, int startpos, int endpos, Re2Anchor anchor, Span<Re2Group> submatch) =>
        Match(Encoding.UTF8.GetBytes(text), startpos, endpos, anchor, submatch);

    private static bool DoMatch(ReadOnlySpan<byte> text, Re2Anchor anchor, out int consumed, Re2Regex re,
                                Re2Arg?[] args)
    {
        consumed = 0;
        if (!re.Ok) return false;
        int n = args.Length;
        if (re.NumberOfCapturingGroups < n) return false;
        Span<Re2Group> vec = n + 1 <= 32 ? stackalloc Re2Group[n + 1] : new Re2Group[n + 1];
        if (!re.Match(text, 0, text.Length, anchor, vec)) return false;
        consumed = vec[0].End;
        for (int i = 0; i < n; ++i)
        {
            Re2Arg? arg = args[i];
            if (arg != null && !arg.Parse(text, vec[i + 1])) return false;
        }
        return true;
    }

    /// <summary>Whether <paramref name="re"/> matches all of <paramref name="text"/>; fills the typed captures.</summary>
    public static bool FullMatch(ReadOnlySpan<byte> text, Re2Regex re, params Re2Arg?[] args) =>
        DoMatch(text, Re2Anchor.AnchorBoth, out _, re, args);

    /// <summary>String overload of FullMatch (the text is encoded as UTF-8).</summary>
    public static bool FullMatch(string text, Re2Regex re, params Re2Arg?[] args) =>
        FullMatch(Encoding.UTF8.GetBytes(text), re, args);

    /// <summary>Whether <paramref name="re"/> matches a substring of <paramref name="text"/>; fills the typed captures.</summary>
    public static bool PartialMatch(ReadOnlySpan<byte> text, Re2Regex re, params Re2Arg?[] args) =>
        DoMatch(text, Re2Anchor.Unanchored, out _, re, args);

    /// <summary>String overload of PartialMatch (the text is encoded as UTF-8).</summary>
    public static bool PartialMatch(string text, Re2Regex re, params Re2Arg?[] args) =>
        PartialMatch(Encoding.UTF8.GetBytes(text), re, args);

    /// <summary>
    /// Like FullMatch but anchored only at the start; on success advances
    /// <paramref name="input"/> past the match.
    /// </summary>
    public static bool Consume(ref ReadOnlySpan<byte> input, Re2Regex re, params Re2Arg?[] args)
    {
        if (!DoMatch(input, Re2Anchor.AnchorStart, out int consumed, re, args)) return false;
        input = input[consumed..];
        return true;
    }

    /// <summary>
    /// Like Consume but unanchored: finds the first match and advances
    /// <paramref name="input"/> past it.
    /// </summary>
    public static bool FindAndConsume(ref ReadOnlySpan<byte> input, Re2Regex re, params Re2Arg?[] args)
    {
        if (!DoMatch(input, Re2Anchor.Unanchored, out int consumed, re, args)) return false;
        input = input[consumed..];
        return true;
    }

    // ---------------------------------------------------------------------
    // Rewriting.

    /// <summary>The maximum submatch index referenced by \N in <paramref name="rewrite"/> (<c>MaxSubmatch</c>).</summary>
    public static int MaxSubmatch(ReadOnlySpan<byte> rewrite)
    {
        int max = 0;
        for (int i = 0; i < rewrite.Length; ++i)
        {
            if (rewrite[i] == '\\')
            {
                ++i;
                int c = i < rewrite.Length ? rewrite[i] : -1;
                if (c >= '0' && c <= '9')
                {
                    int n = c - '0';
                    if (n > max) max = n;
                }
            }
        }
        return max;
    }

    /// <summary>
    /// Checks that <paramref name="rewrite"/> is valid for this regexp
    /// (<c>CheckRewriteString</c>); on failure <paramref name="error"/> explains why.
    /// </summary>
    public bool CheckRewriteString(ReadOnlySpan<byte> rewrite, out string error)
    {
        int maxToken = -1;
        for (int i = 0; i < rewrite.Length; ++i)
        {
            if (rewrite[i] != '\\') continue;
            if (++i == rewrite.Length)
            {
                error = "Rewrite schema error: '\\' not allowed at end.";
                return false;
            }
            int c = rewrite[i];
            if (c == '\\') continue;
            if (c < '0' || c > '9')
            {
                error = "Rewrite schema error: '\\' must be followed by a digit or '\\'.";
                return false;
            }
            int n = c - '0';
            if (maxToken < n) maxToken = n;
        }
        if (maxToken > NumberOfCapturingGroups)
        {
            error = $"Rewrite schema requests {maxToken} matches, but the regexp only has " +
                    $"{NumberOfCapturingGroups} parenthesized subexpressions.";
            return false;
        }
        error = "";
        return true;
    }

    /// <summary>
    /// Appends <paramref name="rewrite"/> to <paramref name="output"/>, replacing
    /// \0-\9 with submatches of <paramref name="text"/> and \\ with a backslash
    /// (<c>Rewrite</c>). Returns false on an invalid rewrite string.
    /// </summary>
    public bool Rewrite(List<byte> output, ReadOnlySpan<byte> rewrite, ReadOnlySpan<byte> text,
                        ReadOnlySpan<Re2Group> vec)
    {
        for (int i = 0; i < rewrite.Length; ++i)
        {
            byte b = rewrite[i];
            if (b != '\\')
            {
                output.Add(b);
                continue;
            }
            ++i;
            int c = i < rewrite.Length ? rewrite[i] : -1;
            if (c >= '0' && c <= '9')
            {
                int n = c - '0';
                if (n >= vec.Length) return false;
                ReadOnlySpan<byte> snip = vec[n].Slice(text);
                for (int k = 0; k < snip.Length; ++k) output.Add(snip[k]);
            }
            else if (c == '\\')
            {
                output.Add((byte)'\\');
            }
            else
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Replaces the first match of <paramref name="re"/> in <paramref name="str"/>
    /// with <paramref name="rewrite"/> (<c>Replace</c>). Returns whether a
    /// replacement was made.
    /// </summary>
    public static bool Replace(ref byte[] str, Re2Regex re, ReadOnlySpan<byte> rewrite)
    {
        int nvec = 1 + MaxSubmatch(rewrite);
        if (nvec > 1 + re.NumberOfCapturingGroups) return false;
        Span<Re2Group> vec = stackalloc Re2Group[nvec];
        if (!re.Match(str, 0, str.Length, Re2Anchor.Unanchored, vec)) return false;
        var s = new List<byte>();
        if (!re.Rewrite(s, rewrite, str, vec)) return false;
        var result = new byte[str.Length - vec[0].Length + s.Count];
        str.AsSpan(0, vec[0].Start).CopyTo(result);
        s.CopyTo(result, vec[0].Start);
        str.AsSpan(vec[0].End).CopyTo(result.AsSpan(vec[0].Start + s.Count));
        str = result;
        return true;
    }

    /// <summary>String overload of Replace.</summary>
    public static bool Replace(ref string str, Re2Regex re, string rewrite)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(str);
        if (!Replace(ref bytes, re, Encoding.UTF8.GetBytes(rewrite))) return false;
        str = Encoding.UTF8.GetString(bytes);
        return true;
    }

    /// <summary>
    /// Replaces all non-overlapping matches of <paramref name="re"/> in
    /// <paramref name="str"/> with <paramref name="rewrite"/>
    /// (<c>GlobalReplace</c>). Returns the number of replacements.
    /// </summary>
    public static int GlobalReplace(ref byte[] str, Re2Regex re, ReadOnlySpan<byte> rewrite)
    {
        int nvec = 1 + MaxSubmatch(rewrite);
        if (nvec > 1 + re.NumberOfCapturingGroups) return 0;
        if (!re.Ok) return 0;
        byte[] text = str;
        DecodedText decoded = Decode(text, 0, text.Length);
        Span<Re2Group> vec = stackalloc Re2Group[nvec];
        int p = 0;
        int ep = text.Length;
        int lastEnd = -1;
        var output = new List<byte>(text.Length);
        int count = 0;
        while (p <= ep)
        {
            int startChar = decoded.ByteToChar[p];
            if (startChar < 0) break;  // Not reachable: p is always a decoding boundary.
            if (!re.MatchDecoded(decoded, startChar, Re2Anchor.Unanchored, vec)) break;
            if (p < vec[0].Start)
            {
                for (int k = p; k < vec[0].Start; ++k) output.Add(text[k]);
            }
            if (vec[0].Start == lastEnd && vec[0].IsEmpty)
            {
                // Disallow empty match at end of last match: skip ahead one
                // code point (or one byte if ill-formed).
                if (p < ep)
                {
                    int n = WellFormedLength(text.AsSpan(p), out _);
                    if (n == 0) n = 1;
                    for (int k = 0; k < n; ++k) output.Add(text[p + k]);
                    p += n;
                }
                else
                {
                    p++;
                }
                continue;
            }
            re.Rewrite(output, rewrite, text, vec);
            p = vec[0].End;
            lastEnd = p;
            count++;
        }
        if (count == 0) return 0;
        if (p < ep)
        {
            for (int k = p; k < ep; ++k) output.Add(text[k]);
        }
        str = output.ToArray();
        return count;
    }

    /// <summary>String overload of GlobalReplace.</summary>
    public static int GlobalReplace(ref string str, Re2Regex re, string rewrite)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(str);
        int count = GlobalReplace(ref bytes, re, Encoding.UTF8.GetBytes(rewrite));
        if (count > 0) str = Encoding.UTF8.GetString(bytes);
        return count;
    }

    /// <summary>
    /// Like Replace, except that if the pattern matches, <paramref name="rewrite"/>
    /// with substitutions is returned in <paramref name="output"/> and the
    /// text is not modified (<c>Extract</c>).
    /// </summary>
    public static bool Extract(ReadOnlySpan<byte> text, Re2Regex re, ReadOnlySpan<byte> rewrite, out byte[] output)
    {
        output = [];
        int nvec = 1 + MaxSubmatch(rewrite);
        if (nvec > 1 + re.NumberOfCapturingGroups) return false;
        Span<Re2Group> vec = stackalloc Re2Group[nvec];
        if (!re.Match(text, 0, text.Length, Re2Anchor.Unanchored, vec)) return false;
        var o = new List<byte>();
        bool ok = re.Rewrite(o, rewrite, text, vec);
        output = o.ToArray();
        return ok;
    }

    /// <summary>String overload of Extract.</summary>
    public static bool Extract(string text, Re2Regex re, string rewrite, out string output)
    {
        bool ok = Extract(Encoding.UTF8.GetBytes(text), re, Encoding.UTF8.GetBytes(rewrite), out byte[] o);
        output = Encoding.UTF8.GetString(o);
        return ok;
    }

    /// <summary>
    /// Escapes all potentially meaningful regexp characters (<c>QuoteMeta</c>):
    /// every byte except [A-Za-z0-9_] and bytes &gt;= 0x80 is preceded by a
    /// backslash; NUL becomes \x00.
    /// </summary>
    public static byte[] QuoteMeta(ReadOnlySpan<byte> unquoted)
    {
        var result = new List<byte>(unquoted.Length * 2);
        foreach (byte b in unquoted)
        {
            if ((b < 'a' || b > 'z') && (b < 'A' || b > 'Z') && (b < '0' || b > '9') && b != '_' && (b & 128) == 0)
            {
                if (b == 0)
                {
                    result.AddRange("\\x00"u8.ToArray());
                    continue;
                }
                result.Add((byte)'\\');
            }
            result.Add(b);
        }
        return result.ToArray();
    }

    /// <summary>String overload of QuoteMeta.</summary>
    public static string QuoteMeta(string unquoted) =>
        Encoding.UTF8.GetString(QuoteMeta(Encoding.UTF8.GetBytes(unquoted)));
}
