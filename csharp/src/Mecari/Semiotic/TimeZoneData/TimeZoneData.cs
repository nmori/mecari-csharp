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

// C# port of mecari/semiotic/time_zone_data/time_zone_data.h/.cc.
//
// Namespace: `Mecari.Semiotic` rather than `Mecari.Semiotic.TimeZoneData`, so
// that the namespace does not clash with the `TimeZoneData` class name.

using System.Buffers.Text;
using System.Diagnostics;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Marisa;
using Fbs = global::mecari;

namespace Mecari.Semiotic;

public sealed class TimeZoneData
{
    private static readonly Lazy<byte[]> JaJpBuffer = new(TimeZoneDataBuilder.BuildJaJp);
    private static readonly Lazy<TimeZoneData> JaJp = new(() => new TimeZoneData(GetJaJpDataBuffer()));

    private readonly Fbs.TimeZoneDataBuffer? _data;
    private readonly Trie? _trie;

    public TimeZoneData(Fbs.TimeZoneDataBuffer? data)
    {
        if (data.HasValue)
        {
            _trie = new Trie();
            _trie.Map(data.Value.GetTrieBytes() is { } trie ? trie.AsMemory() : ReadOnlyMemory<byte>.Empty);
            _data = data;
        }
    }

    /// <summary>
    /// The contents of the C++ genrule output <c>time_zone_data_ja_jp.bin</c>,
    /// built lazily from the embedded source files.
    /// </summary>
    public static byte[] JaJpDataBytes => JaJpBuffer.Value;

    /// <summary>The <c>time_zone_data_ja_jp.bin</c> buffer root.</summary>
    public static Fbs.TimeZoneDataBuffer GetJaJpDataBuffer() =>
        Fbs.TimeZoneDataBuffer.GetRootAsTimeZoneDataBuffer(new ByteBuffer(JaJpDataBytes));

    /// <summary>A shared instance over <see cref="GetJaJpDataBuffer"/>.</summary>
    public static TimeZoneData DefaultJaJp => JaJp.Value;

    public static List<PronAndLexAccent> GetJapaneseVerbalization(Fbs.TimeZoneDataBufferEntry? entry)
    {
        var result = new List<PronAndLexAccent>(4);
        if (!entry.HasValue) return result;
        Fbs.TimeZoneDataBufferEntry e = entry.Value;
        int numParts = e.VerbalizationLength;
        int numSpellings = e.SpellingLength;
        for (int i = 0; i < numParts; ++i)
        {
            byte[] part = Encoding.UTF8.GetBytes(e.Verbalization(i) ?? "");
            ReadOnlyMemory<byte> spellingPart = default;
            if (i < numSpellings)
            {
                spellingPart = Encoding.UTF8.GetBytes(e.Spelling(i) ?? "");
            }
            int underscorePos = Array.IndexOf(part, (byte)'_');
            if (underscorePos == -1)
            {
                result.Add(new PronAndLexAccent
                {
                    Pron = part,
                    Accent = PronAndLexAccent.NoAccent,
                    Spelling = spellingPart,
                });
            }
            else
            {
                if (SimpleAtoi(part.AsSpan(underscorePos + 1), out uint lexAccent) && lexAccent < 0xFF)
                {
                    result.Add(new PronAndLexAccent
                    {
                        Pron = part.AsMemory(0, underscorePos),
                        Accent = (byte)lexAccent,
                        Spelling = spellingPart,
                    });
                }
                else
                {
                    Debug.Fail($"Invalid accent in: {Encoding.UTF8.GetString(part)}");
                }
            }
        }
        return result;
    }

    /// <summary>C++ <c>absl::SimpleAtoi</c> for uint32 (no sign, surrounding ASCII whitespace allowed).</summary>
    internal static bool SimpleAtoi(ReadOnlySpan<byte> s, out uint value)
    {
        s = s.Trim(" \t\n\v\f\r"u8);
        if (!s.IsEmpty && s[0] == '+') s = s[1..];
        if (s.IsEmpty || !char.IsAsciiDigit((char)s[0]))
        {
            value = 0;
            return false;
        }
        return Utf8Parser.TryParse(s, out value, out int consumed) && consumed == s.Length;
    }

    public readonly record struct UtcOffset
    {
        public ReadOnlyMemory<byte> Surface { get; init; }
        public bool Positive { get; init; }

        /// <summary>Between 0 and 14.</summary>
        public uint UtcHour { get; init; }

        /// <summary>0, 30, or 45.</summary>
        public uint? UtcMinute { get; init; }
    }

    public struct Match
    {
        public ReadOnlyMemory<byte> Matched;
        public ReadOnlyMemory<byte> Symbol;
        public Fbs.TimeZoneDataBufferEntry? Entry;
        public UtcOffset? UtcOffset;
    }

    public Match? MatchPrefix(ReadOnlyMemory<byte> str)
    {
        Match? found = LongestSymbolPrefix(str);
        if (!found.HasValue) return found;
        Match match = found.Value;

        match.Matched = match.Symbol;

        ReadOnlyMemory<byte> remaining = str[match.Symbol.Length..];
        remaining = StripLeadingAsciiWhitespace(remaining);
        if (remaining.IsEmpty) return match;
        if (IsAsciiAlnum(remaining.Span[0])) return null;

        void UpdateMatched(ref Match m, ReadOnlyMemory<byte> rest) => m.Matched = str[..(str.Length - rest.Length)];

        if (match.Symbol.Span.SequenceEqual("UTC"u8) || match.Symbol.Span.SequenceEqual("GMT"u8))
        {
            UtcOffset? utcOffset = MatchUtcOffset(remaining);
            if (utcOffset.HasValue)
            {
                remaining = remaining[utcOffset.Value.Surface.Length..];
                UpdateMatched(ref match, remaining);
                match.UtcOffset = utcOffset;
            }
        }

        if (remaining.IsEmpty) return match;

        ReadOnlyMemory<byte> zSuf = remaining;
        bool consumed = false;
        if (zSuf.Span.StartsWith(".Z"u8))
        {
            zSuf = zSuf[2..];
            consumed = true;
        }
        else if (zSuf.Span.StartsWith("Z"u8))
        {
            zSuf = zSuf[1..];
            consumed = true;
        }
        if (consumed && (zSuf.IsEmpty || !IsAsciiAlnum(zSuf.Span[0])))
        {
            remaining = zSuf;
            UpdateMatched(ref match, remaining);
        }

        return match;
    }

    private Match? LongestSymbolPrefix(ReadOnlyMemory<byte> str)
    {
        if (_trie is null || !_data.HasValue) return null;
        int maxLen = 0;
        int maxLenId = 0;
        {
            var agent = new Agent();
            agent.SetQuery(str);
            while (_trie.CommonPrefixSearch(agent))
            {
                if (agent.Key.Length > maxLen)
                {
                    maxLenId = agent.Key.Id;
                    maxLen = agent.Key.Length;
                }
            }
        }
        if (maxLen == 0) return null;
        return new Match
        {
            Matched = default,
            Symbol = str[..maxLen],
            Entry = _data.Value.TimeZones(maxLenId),
        };
    }

    private static UtcOffset? MatchUtcOffset(ReadOnlyMemory<byte> strMem)
    {
        ReadOnlySpan<byte> str = strMem.Span;
        bool positive;
        if (str[0] == '+')
        {
            positive = true;
        }
        else if (str[0] == '-')
        {
            positive = false;
        }
        else
        {
            return null;
        }
        ReadOnlySpan<byte> remaining = str[1..];
        if (remaining.IsEmpty || !IsAsciiDigit(remaining[0])) return null;

        // UTC hour: between 0 and 14, with an optional leading zero.
        uint utcHour;
        if (remaining.Length > 1 && IsAsciiDigit(remaining[1]))
        {
            utcHour = (uint)((remaining[0] - '0') * 10 + (remaining[1] - '0'));
            if (utcHour > 14) return null;
            remaining = remaining[2..];
        }
        else
        {
            utcHour = (uint)(remaining[0] - '0');
            remaining = remaining[1..];
        }
        if (!remaining.IsEmpty && IsAsciiDigit(remaining[0])) return null;

        // UTC minute: 00, 30, or 45.
        uint? utcMinute = null;
        if (remaining.StartsWith(":00"u8))
        {
            remaining = remaining[3..];
            utcMinute = 0;
        }
        else if (remaining.StartsWith(":30"u8))
        {
            remaining = remaining[3..];
            utcMinute = 30;
        }
        else if (remaining.StartsWith(":45"u8))
        {
            remaining = remaining[3..];
            utcMinute = 45;
        }
        if (!remaining.IsEmpty && IsAsciiDigit(remaining[0])) return null;

        return new UtcOffset
        {
            Surface = strMem[..(str.Length - remaining.Length)],
            Positive = positive,
            UtcHour = utcHour,
            UtcMinute = utcMinute,
        };
    }

    private static bool IsAsciiDigit(byte c) => c >= '0' && c <= '9';

    private static bool IsAsciiAlnum(byte c) => char.IsAsciiLetterOrDigit((char)c);

    private static ReadOnlyMemory<byte> StripLeadingAsciiWhitespace(ReadOnlyMemory<byte> s)
    {
        int i = 0;
        ReadOnlySpan<byte> span = s.Span;
        while (i < span.Length && (span[i] == ' ' || (span[i] >= '\t' && span[i] <= '\r'))) ++i;
        return s[i..];
    }
}
