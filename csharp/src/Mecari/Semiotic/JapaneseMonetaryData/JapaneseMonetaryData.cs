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

// C# port of mecari/semiotic/japanese_monetary_data/japanese_monetary_data.h/.cc.
//
// Namespace: `Mecari.Semiotic` rather than
// `Mecari.Semiotic.JapaneseMonetaryData`, so that the namespace does not clash
// with the `JapaneseMonetaryData` class name.

using System.Diagnostics;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Marisa;
using Fbs = global::mecari;

namespace Mecari.Semiotic;

public sealed class JapaneseMonetaryData
{
    private static readonly Lazy<byte[]> DefaultBuffer = new(JapaneseMonetaryDataBuilder.BuildDefault);
    private static readonly Lazy<JapaneseMonetaryData> DefaultData =
        new(() => new JapaneseMonetaryData(GetDefaultDataBuffer()));

    public readonly record struct SymbolInfo(
        ReadOnlyMemory<byte> Symbol,
        Fbs.CurrencyInfo CurrencyInfo,
        Fbs.CurrencyUnitCountryVerbalizationType VerbalizationType);

    private readonly Fbs.JapaneseMonetaryDataBuffer? _data;
    private readonly int _maxSymbolLen;
    private readonly Trie? _symbolsTrie;
    private readonly Trie? _reverseSymbolsTrie;

    public JapaneseMonetaryData(Fbs.JapaneseMonetaryDataBuffer? data)
    {
        _data = data;
        _maxSymbolLen = data.HasValue ? data.Value.MaxSymbolLen : 0;
        if (data.HasValue)
        {
            _symbolsTrie = new Trie();
            _symbolsTrie.Map(AsMemory(data.Value.GetSymbolsTrieBytes()));
            _reverseSymbolsTrie = new Trie();
            _reverseSymbolsTrie.Map(AsMemory(data.Value.GetReverseSymbolsTrieBytes()));
        }
    }

    /// <summary>
    /// The contents of the C++ genrule output <c>japanese_monetary_data.bin</c>,
    /// built lazily from the embedded source files.
    /// </summary>
    public static byte[] DefaultDataBytes => DefaultBuffer.Value;

    /// <summary>The <c>japanese_monetary_data.bin</c> buffer root.</summary>
    public static Fbs.JapaneseMonetaryDataBuffer GetDefaultDataBuffer() =>
        Fbs.JapaneseMonetaryDataBuffer.GetRootAsJapaneseMonetaryDataBuffer(new ByteBuffer(DefaultDataBytes));

    /// <summary>A shared instance over <see cref="GetDefaultDataBuffer"/>.</summary>
    public static JapaneseMonetaryData Default => DefaultData.Value;

    private static ReadOnlyMemory<byte> AsMemory(ArraySegment<byte>? segment) =>
        segment.HasValue ? segment.Value.AsMemory() : ReadOnlyMemory<byte>.Empty;

    /// <summary>Returns the UTF-8 bytes of the ISO 4217 code of the currency.</summary>
    public static ReadOnlySpan<byte> Iso4217Code(in Fbs.CurrencyInfo info) =>
        info.GetIso4217CodeBytes() is { } bytes ? bytes.AsSpan() : default;

    /// <summary>
    /// <paramref name="code"/> must be uppercase. Returns <c>null</c> if not found.
    /// </summary>
    public Fbs.CurrencyInfo? FindByIso4217Code(ReadOnlySpan<byte> code)
    {
        SymbolInfo? symbolInfo = FindBySymbol(code.ToArray());
        if (!symbolInfo.HasValue || !code.SequenceEqual(Iso4217Code(symbolInfo.Value.CurrencyInfo)))
            return null;
        return symbolInfo.Value.CurrencyInfo;
    }

    /// <summary>Finds a currency by its symbol. Returns <c>null</c> if not found.</summary>
    public SymbolInfo? FindBySymbol(ReadOnlyMemory<byte> symbol)
    {
        if (_symbolsTrie is null) return null;
        var agent = new Agent();
        agent.SetQuery(symbol);
        if (!_symbolsTrie.Lookup(agent)) return null;
        Fbs.CurrencySymbol symbolInfo = _data!.Value.Symbols(agent.Key.Id)!.Value;
        Fbs.CurrencyInfo currencyInfo = _data.Value.Currencies(symbolInfo.CurrencyInfoIndex)!.Value;
        return new SymbolInfo(symbol, currencyInfo, symbolInfo.VerbalizationType);
    }

    /// <summary>
    /// Parses a space-separated pronunciation string of `pron_accent` parts.
    /// <paramref name="pronStr"/> is the UTF-8 flatbuffer string, or <c>null</c> if absent.
    /// </summary>
    public static List<PronAndLexAccent> GetVerbalization(ArraySegment<byte>? pronStr)
    {
        var result = new List<PronAndLexAccent>(4);
        if (!pronStr.HasValue) return result;
        ReadOnlyMemory<byte> str = pronStr.Value.AsMemory();
        int pos = 0;
        while (pos <= str.Length)
        {
            int space = str.Span[pos..].IndexOf((byte)' ');
            int end = space == -1 ? str.Length : pos + space;
            ReadOnlyMemory<byte> part = str[pos..end];
            pos = end + 1;
            if (part.IsEmpty) continue;
            int underscorePos = part.Span.IndexOf((byte)'_');
            if (underscorePos == -1)
            {
                result.Add(new PronAndLexAccent { Pron = part, Accent = PronAndLexAccent.NoAccent });
            }
            else
            {
                if (TimeZoneData.SimpleAtoi(part.Span[(underscorePos + 1)..], out uint lexAccent) &&
                    lexAccent < 0xFF)
                {
                    result.Add(new PronAndLexAccent { Pron = part[..underscorePos], Accent = (byte)lexAccent });
                }
                else
                {
                    Debug.Fail($"Invalid accent in: {Encoding.UTF8.GetString(str.Span)}");
                }
            }
        }
        return result;
    }

    public SymbolInfo? LongestSymbolPrefix(ReadOnlyMemory<byte> str)
    {
        if (_symbolsTrie is null) return null;
        int maxLen = 0;
        int maxLenId = 0;
        {
            var agent = new Agent();
            agent.SetQuery(str);
            while (_symbolsTrie.CommonPrefixSearch(agent))
            {
                if (agent.Key.Length > maxLen)
                {
                    maxLenId = agent.Key.Id;
                    maxLen = agent.Key.Length;
                }
            }
        }
        if (maxLen == 0) return null;

        Fbs.CurrencySymbol symbolInfo = _data!.Value.Symbols(maxLenId)!.Value;
        Fbs.CurrencyInfo currencyInfo = _data.Value.Currencies(symbolInfo.CurrencyInfoIndex)!.Value;
        return new SymbolInfo(str[..maxLen], currencyInfo, symbolInfo.VerbalizationType);
    }

    public SymbolInfo? LongestSymbolSuffix(ReadOnlyMemory<byte> str)
    {
        if (_reverseSymbolsTrie is null) return null;
        if (str.Length > _maxSymbolLen) str = str[(str.Length - _maxSymbolLen)..];
        byte[] reverseStr = str.ToArray();
        Array.Reverse(reverseStr);

        int maxLen = 0;
        int maxLenId = 0;
        {
            var agent = new Agent();
            agent.SetQuery(reverseStr);
            while (_reverseSymbolsTrie.CommonPrefixSearch(agent))
            {
                if (agent.Key.Length > maxLen)
                {
                    maxLenId = agent.Key.Id;
                    maxLen = agent.Key.Length;
                }
            }
        }
        if (maxLen == 0) return null;

        Fbs.CurrencySymbol symbolInfo = _data!.Value.ReverseSymbols(maxLenId)!.Value;
        Fbs.CurrencyInfo currencyInfo = _data.Value.Currencies(symbolInfo.CurrencyInfoIndex)!.Value;
        return new SymbolInfo(str[(str.Length - maxLen)..], currencyInfo, symbolInfo.VerbalizationType);
    }

    /// <summary>C++ <c>operator&lt;&lt;(std::ostream&amp;, const CurrencyInfo&amp;)</c>.</summary>
    public static string CurrencyInfoToString(in Fbs.CurrencyInfo info) =>
        $"iso4217_code={info.Iso4217Code ?? ""} subunit_type={info.SubunitType} " +
        $"unit_pron_with_country={info.UnitPronWithCountry ?? ""} " +
        $"unit_pron_without_country={info.UnitPronWithoutCountry ?? ""} " +
        $"subunit_pron_with_country={info.SubunitPronWithCountry ?? ""} " +
        $"subunit_pron_without_country={info.SubunitPronWithoutCountry ?? ""}";
}
