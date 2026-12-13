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

// C# port of mecari/semiotic/url_matcher.h/.cc.
//
// The confident-TLD trie (C++: genrule `confident_tlds_txt` + marisa
// `confident_tlds_trie_bin`, embedded with cc_embed_data) is built lazily at
// runtime from the embedded source files.

using System.Text;
using Mecari.Deps.Icu;
using Mecari.Deps.Marisa;
using Subako.Nlp.TextMatchers;
using static Subako.Nlp.TextMatchers.TextMatcher;

namespace Mecari.Semiotic;

public readonly struct UrlSpan
{
#pragma warning disable CA1707 // Identifiers should not contain underscores (kept as in C++).
    public enum Type : byte
    {
        NONE = 0,
        URL_SCHEME = 1,               // ":"
        URL_USER = 2,                 // "user@",
        URL_DOMAIN = 3,               // abc.google.com
        URL_IP = 4,                   // IPv4 or IPv6
        URL_MAC = 5,                  // IPv4 or IPv6
        URL_PORT = 6,                 // ":443"
        URL_PATH_QUERY_FRAGMENT = 7,  // "/?a=1#fragment"
    }
#pragma warning restore CA1707

    public UrlSpan(Type type, int begin, int end)
    {
        SpanType = type;
        Begin = begin;
        End = end;
    }

    public Type SpanType { get; }

    // Code point indices.
    public int Begin { get; }

    /// <summary>Exclusive.</summary>
    public int End { get; }

    public string DebugString(Text text) =>
        $"{UrlMatcher.UrlSpanTypeString(SpanType)}({Encoding.UTF8.GetString(text.Utf8Slice(Begin, End).Span)})";
}

public static class UrlMatcher
{
    public const string ConfidentNonCcTldsPath = "mecari/semiotic/data/confident_non_cc_tlds.txt";
    public const string ConfidentCcTldsPath = "mecari/semiotic/data/confident_cc_tlds.txt";

    private static readonly Lazy<Trie> ConfidentTldsTrie = new(() =>
    {
        var trie = new Trie();
        trie.Map(BuildConfidentTldsTrie());
        return trie;
    });

    private static Trie ConfidentTlds() => ConfidentTldsTrie.Value;

    /// <summary>
    /// The genrule <c>confident_tlds_txt</c>:
    /// <c>cat $(SRCS) | LC_ALL=C sed -r 's/^[a-z]+/&amp;\n\U&amp;/g'</c>.
    /// </summary>
    public static byte[] ConfidentTldsTxt()
    {
        var output = new List<byte>();
        foreach (string path in new[] { ConfidentNonCcTldsPath, ConfidentCcTldsPath })
        {
            foreach (ReadOnlyMemory<byte> lineMem in SemioticResources.ReadLines(SemioticResources.Get(path)))
            {
                ReadOnlySpan<byte> line = lineMem.Span;
                int n = 0;
                while (n < line.Length && line[n] >= 'a' && line[n] <= 'z') ++n;
                if (n > 0)
                {
                    output.AddRange(line[..n]);
                    output.Add((byte)'\n');
                    foreach (byte c in line[..n]) output.Add((byte)(c - 'a' + 'A'));
                    output.AddRange(line[n..]);
                }
                else
                {
                    output.AddRange(line);
                }
                output.Add((byte)'\n');
            }
        }
        return [.. output];
    }

    /// <summary>
    /// The marisa trie <c>confident_tlds_trie.bin</c> (<c>build_marisa_dictionary</c>
    /// with <c>num_tries = 1</c>).
    /// </summary>
    public static byte[] BuildConfidentTldsTrie()
    {
        var keyset = new Keyset();
        byte[] txt = ConfidentTldsTxt();
        int pos = 0;
        while (pos < txt.Length)
        {
            int nl = Array.IndexOf(txt, (byte)'\n', pos);
            int end = nl == -1 ? txt.Length : nl;
            keyset.PushBack(txt.AsSpan(pos, end - pos), 1.0F);
            pos = end + 1;
        }
        var trie = new Trie();
        trie.Build(keyset, 1 | (int)TailMode.Text | (int)NodeOrder.Default | (int)CacheLevel.Normal);
        return trie.ToArray();
    }

    private delegate MatchResult MatchFn(Text text, int begin);

    private delegate int ConsumeFn(ReadOnlySpan<byte> slice);

    private readonly record struct Capture(MatchFn Match, UrlSpan.Type Type);

    // Wraps a function consuming a prefix of the UTF-8 text (returning the
    // consumed byte length, or -1) as a code point MatchFn.
    private static MatchFn AsMatchFn(ConsumeFn consumeFn) => (text, begin) =>
    {
        int utf8Begin = text.CodePointToUtf8Index(begin);
        int consumed = consumeFn(text.Str.Span[utf8Begin..]);
        if (consumed < 0) return new MatchResult(-1);
        return new MatchResult(text.Utf8ToCodePointIndex(utf8Begin + consumed));
    };

    private static bool IsAsciiAlpha(byte c) => char.IsAsciiLetter((char)c);

    private static bool IsAsciiAlnum(byte c) => char.IsAsciiLetterOrDigit((char)c);

    private static bool IsAsciiDigitByte(byte c) => c >= '0' && c <= '9';

    private static int ConsumeScheme(ReadOnlySpan<byte> slice)
    {
        const int maxProtocolLen = 12;
        int n = 0;
        while (n < slice.Length && IsAsciiAlpha(slice[n])) ++n;
        if (n == slice.Length || n > maxProtocolLen || !slice[n..].StartsWith("://"u8))
        {
            return -1;
        }
        return n + 3;
    }

    private static readonly Capture CaptureScheme = new(AsMatchFn(ConsumeScheme), UrlSpan.Type.URL_SCHEME);

    private static int ConsumeUser(ReadOnlySpan<byte> slice)
    {
        int atPos = slice.IndexOf((byte)'@');
        if (atPos == 0 || atPos == -1) return -1;
        if (!IsAsciiAlnum(slice[0])) return -1;
        if (atPos > 2)
        {
            foreach (byte c in slice.Slice(1, atPos - 2))
            {
                if (!(IsAsciiAlnum(c) || c == '_' || c == '-' || c == '.' || c == '+' || c == '~')) return -1;
            }
        }
        if (atPos > 1)
        {
            byte c = slice[atPos - 1];
            if (!(IsAsciiAlnum(c) || c == '_' || c == '-')) return -1;
        }
        return atPos + 1;
    }

    private static readonly Capture CaptureUser = new(AsMatchFn(ConsumeUser), UrlSpan.Type.URL_USER);

    private static readonly ITextMatcher IpV4Segment =
        AnyOf(Seq(Eq('1'), IsAsciiDigit, Opt(IsAsciiDigit)),
              Seq(Eq('2'), AnyOf(Seq(InclusiveRange('0', '4'), IsAsciiDigit),
                                 Seq(Eq('5'), InclusiveRange('0', '4')))),
              Seq(IsAsciiDigit, Opt(IsAsciiDigit)));

    private static readonly ITextMatcher IpV4Matcher =
        Seq(RepeatN(3, Seq(IpV4Segment, Eq('.'))), IpV4Segment,
            Peek(Not(AnyOf(IsAsciiDigit, Seq(Eq('.'), IsAsciiDigit)))));

    private static readonly ITextMatcher IpV6Segment = Repeat(1, 4, IsAsciiXDigit);

    private static readonly ITextMatcher IpV6RightContext = Not(Seq(Eq(':'), AnyOf(IsAsciiXDigit, Eq(':'))));

    private static readonly ITextMatcher IpV6Full =
        Seq(RepeatN(7, Seq(IpV6Segment, Eq(':'))), IpV6Segment, Peek(IpV6RightContext));

    private static readonly ITextMatcher IpAddrMatcher = AnyOf(IpV4Matcher, IpV6Full);

    // Shorthand allows us to replace a single sequence of zero segments with a ::
    private static readonly ITextMatcher IpV6ShorthandLeadingDots =
        Seq(Eq("::"),
            Opt(Seq(Repeat(0, 7, Seq(IpV6Segment, Eq(':'))), IpV6Segment)),
            Peek(IpV6RightContext));

    // Non-leading "::". First, match up to the "::":
    private static readonly ITextMatcher IpV6ShorthandLeft =
        Seq(Repeat(1, 6, Seq(IpV6Segment, Eq(':'), Peek(Not(Eq(':'))))), IpV6Segment, Eq("::"));

    private static MatchResult MatchIpAddr(Text text, int begin)
    {
        MatchResult fullIpMatch = MatchFrom(text, begin, IpAddrMatcher);
        if (fullIpMatch.Ok) return fullIpMatch;
        int maxNext = fullIpMatch.NextPos;

        MatchResult match = MatchFrom(text, begin, IpV6ShorthandLeadingDots);
        if (match.Ok)
        {
            return match;
        }

        MatchResult leftMatch = MatchFrom(text, begin, IpV6ShorthandLeft);
        if (!leftMatch.Ok)
        {
            return new MatchResult(Math.Max(maxNext, leftMatch.NextPos)).Negate();
        }

        // Match the rest.
        int numColons = text.Utf8Slice(begin, leftMatch.Pos).Span.Count((byte)':');
        MatchResult rightMatch =
            MatchFrom(text, leftMatch.Pos,
                      Seq(Opt(Seq(Repeat(0, numColons < 7 ? 7 - numColons : 0, Seq(IpV6Segment, Eq(':'))),
                                  IpV6Segment)),
                          Peek(IpV6RightContext)));
        if (rightMatch.Ok) return rightMatch;
        return new MatchResult(Math.Max(maxNext, rightMatch.NextPos)).Negate();
    }

    private static readonly Capture CaptureIpAddr = new(MatchIpAddr, UrlSpan.Type.URL_IP);

    private static readonly ITextMatcher MacAddrMatcher =
        Seq(RepeatN(5, Seq(IsAsciiXDigit, IsAsciiXDigit, AnyOf(Eq('-'), Eq(':')))), IsAsciiXDigit, IsAsciiXDigit);

    private static MatchResult MatchMacAddr(Text text, int begin) => MatchFrom(text, begin, MacAddrMatcher);

    private static readonly Capture CaptureMacAddr = new(MatchMacAddr, UrlSpan.Type.URL_MAC);

    private static int ConsumePort(ReadOnlySpan<byte> slice)
    {
        if (slice.IsEmpty || slice[0] != ':') return -1;
        int len = slice.Length;
        int pos = 1;
        if (pos >= len || !IsAsciiDigitByte(slice[pos++])) return -1;

        // Maximum of 5 digits
        int maxPos = Math.Min(len, pos + 4);
        for (; pos < maxPos; ++pos)
            if (!IsAsciiDigitByte(slice[pos])) break;

        if (pos < len && IsAsciiDigitByte(slice[pos])) return -1;
        return pos;
    }

    private static readonly Capture CapturePort = new(AsMatchFn(ConsumePort), UrlSpan.Type.URL_PORT);

    // See http://tools.ietf.org/html/rfc3986#section-2.1 for information on this
    // set.
    private static ReadOnlySpan<byte> UrlChars =>
    [
        // Generated with this Ruby snippet:
        // (0..0x7f).map{|x| x.chr =~ /[a-zA-Z0-9_.~!*'();:@&=+$,\/?%#\[\]-]/ ? 1 : 0}
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 1, 0, 1, 1, 1,
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        1, 1, 1, 1, 0, 1, 0, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 1, 0,
    ];

    private static bool IsUrlChar(byte c)
    {
        if (c > 0x7f) return false;
        return UrlChars[c] != 0;
    }

    // This is not strict, so it will match even malformed URLs.
    // We allow all ASCII except the final dot.
    private static int ConsumePathQueryFragment(ReadOnlySpan<byte> slice)
    {
        if (slice.IsEmpty) return -1;

        byte first = slice[0];
        if (!(first == '/' || first == '?' || first == '#')) return -1;
        int pos = 1;

        while (pos < slice.Length)
        {
            byte c = slice[pos];
            if (!IsUrlChar(c) || (c == '.' && (slice.Length - pos == 1 || !IsUrlChar(slice[pos + 1]))))
                break;
            ++pos;
        }
        return pos;
    }

    private static readonly Capture CapturePathQueryFragment =
        new(AsMatchFn(ConsumePathQueryFragment), UrlSpan.Type.URL_PATH_QUERY_FRAGMENT);

    private static readonly ITextMatcher DomainPartMatcher = Plus(CodePointIs((int cp) =>
        // Internationalized domain names might have non-ASCII letters.
        UChar.HasBinaryProperty(cp, UProperty.CaseSensitive) || cp == '_' || cp == '-'));

    private static MatchResult MatchDomain(Text text, int begin)
    {
        int len = text.Size;
        MatchResult match;
        MatchResult lastMatch = new(-1);
        while ((match = MatchFrom(text, begin, DomainPartMatcher)).Ok)
        {
            lastMatch = match;
            if (match.Pos == len || text.CodePoint(match.Pos) != '.') break;
            begin = match.Pos + 1;
        }
        return lastMatch;
    }

    private static readonly Capture CaptureDomain = new(MatchDomain, UrlSpan.Type.URL_DOMAIN);

    private sealed class CaptureResult
    {
        public List<UrlSpan> Matches { get; } = new(6);
        public int NextPos { get; set; }
    }

    private static bool Try(Capture capture, Text text, ref int begin, CaptureResult result)
    {
        MatchResult match = capture.Match(text, begin);
        if (!match.Ok) return false;
        result.Matches.Add(new UrlSpan(capture.Type, begin, match.Pos));
        result.NextPos = match.Pos;
        begin = match.Pos;
        return true;
    }

    private static bool Require(Capture capture, Text text, ref int begin, CaptureResult result)
    {
        MatchResult match = capture.Match(text, begin);
        if (!match.Ok)
        {
            result.NextPos = match.NextPos;
            return false;
        }
        result.Matches.Add(new UrlSpan(capture.Type, begin, match.Pos));
        result.NextPos = match.Pos;
        begin = match.Pos;
        return true;
    }

    private static bool RequireAny(Text text, ref int begin, CaptureResult result, params ReadOnlySpan<Capture> captures)
    {
        int maxNext = begin;
        bool matched = false;
        foreach (Capture capture in captures)
        {
            if (Require(capture, text, ref begin, result))
            {
                matched = true;
                break;
            }
            maxNext = Math.Max(maxNext, result.NextPos);
        }
        if (!matched) result.NextPos = maxNext;
        return matched;
    }

    private static CaptureResult MatchUrlWithScheme(Text text, int begin)
    {
        var result = new CaptureResult();
        if (!Require(CaptureScheme, text, ref begin, result)) return result;
        Try(CaptureUser, text, ref begin, result);
        if (!RequireAny(text, ref begin, result, CaptureDomain, CaptureIpAddr, CaptureMacAddr))
            return result;
        Try(CapturePort, text, ref begin, result);
        Try(CapturePathQueryFragment, text, ref begin, result);
        return result;
    }

    private static CaptureResult MatchUrlWithoutScheme(Text text, int begin)
    {
        var result = new CaptureResult();
        Try(CaptureUser, text, ref begin, result);
        if (Require(CaptureDomain, text, ref begin, result))
        {
            // Check that the last part of the domain is a likely TLD.
            UrlSpan last = result.Matches[^1];
            ReadOnlySpan<byte> domain = text.Utf8Slice(last.Begin, last.End).Span;
            int dotPos = domain.LastIndexOf((byte)'.');
            if (dotPos == -1) return new CaptureResult();
            ReadOnlySpan<byte> tld = domain[(dotPos + 1)..];
            var agent = new Agent();
            agent.SetQuery(tld);
            if (!ConfidentTlds().Lookup(agent))
            {
                result.Matches.Clear();
                return result;
            }
        }
        else if (!RequireAny(text, ref begin, result, CaptureIpAddr, CaptureMacAddr))
        {
            return result;
        }

        Try(CapturePort, text, ref begin, result);
        Try(CapturePathQueryFragment, text, ref begin, result);
        return result;
    }

    private static CaptureResult MatchUrl(Text text, int begin)
    {
        CaptureResult result = MatchUrlWithScheme(text, begin);
        int nextPos = result.NextPos;
        if (result.Matches.Count == 0)
        {
            result = MatchUrlWithoutScheme(text, begin);
            if (result.Matches.Count == 0) result.NextPos = Math.Max(nextPos, result.NextPos);
        }
        if (result.Matches.Count != 0)
        {
            result.NextPos = Math.Min(result.Matches[^1].End, result.NextPos);
        }
        return result;
    }

    public static string UrlSpanTypeString(UrlSpan.Type type) => type switch
    {
        UrlSpan.Type.NONE => "NONE",
        UrlSpan.Type.URL_SCHEME => "URL_SCHEME",
        UrlSpan.Type.URL_USER => "URL_USER",
        UrlSpan.Type.URL_DOMAIN => "URL_DOMAIN",
        UrlSpan.Type.URL_IP => "URL_IP",
        UrlSpan.Type.URL_MAC => "URL_MAC",
        UrlSpan.Type.URL_PORT => "URL_PORT",
        UrlSpan.Type.URL_PATH_QUERY_FRAGMENT => "URL_PATH_QUERY_FRAGMENT",
        _ => "",
    };

    /// <summary>Finds URL-looking spans in text. Used to provide features to the ML model.</summary>
    public static List<UrlSpan> FindUrls(Text text)
    {
        var result = new List<UrlSpan>();
        int len = text.Size;
        int pos = 0;
        while (pos < len)
        {
            byte c = text.Utf8CodePoint(pos).Span[0];
            if (!IsAsciiAlnum(c) && c != ':')
            {
                ++pos;
                continue;
            }
            CaptureResult match = MatchUrl(text, pos);
            if (match.Matches.Count != 0)
            {
                result.AddRange(match.Matches);
            }
            if (match.NextPos > pos)
            {
                pos = match.NextPos;
            }
            else
            {
                do
                {
                    ++pos;
                } while (pos < len && IsAsciiAlnum(text.Utf8CodePoint(pos).Span[0]));
            }
        }
        return result;
    }
}
