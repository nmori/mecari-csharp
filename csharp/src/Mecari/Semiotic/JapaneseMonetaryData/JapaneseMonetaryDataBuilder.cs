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

// C# port of the logic of
// mecari/semiotic/japanese_monetary_data/build_japanese_monetary_data_main.cc,
// run lazily at runtime on the embedded source files (C++ genrules
// `currencies_with_dollar_affix_tsv` and `japanese_monetary_data_bin`).

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Collections;
using Mecari.Deps.Icu;
using Mecari.Deps.Marisa;
using Mecari.Internal;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.Unicode;
using Fbs = global::mecari;

namespace Mecari.Semiotic;

public static class JapaneseMonetaryDataBuilder
{
    private const string DataDir = "mecari/semiotic/japanese_monetary_data/data/";

    /// <summary>Flag values of the C++ <c>build_japanese_monetary_data_main</c> binary (file contents).</summary>
    public sealed class Inputs
    {
        public List<ReadOnlyMemory<byte>> Iso4217Subunits100 { get; } = [];
        public List<ReadOnlyMemory<byte>> Iso4217Subunits100EurozoneLegacy { get; } = [];
        public List<ReadOnlyMemory<byte>> Iso4217Subunits1000 { get; } = [];
        public List<ReadOnlyMemory<byte>> Iso4217Subunits5 { get; } = [];
        public List<ReadOnlyMemory<byte>> Iso4217Subunits0 { get; } = [];

        // TSV mappings from a symbol to ISO4217 code.
        public List<ReadOnlyMemory<byte>> SymbolsToIso4217 { get; } = [];
        public List<ReadOnlyMemory<byte>> SymbolsToIso4217WithCountry { get; } = [];
        public List<ReadOnlyMemory<byte>> SymbolsToIso4217WithoutCountry { get; } = [];

        // Mappings from symbols to symbols (symbol alisases).
        public List<ReadOnlyMemory<byte>> SymbolsToSymbols { get; } = [];

        // TSV mappings from ISO4217 code to pronunciations.
        public List<ReadOnlyMemory<byte>> PronSubunitWithCountry { get; } = [];
        public List<ReadOnlyMemory<byte>> PronSubunitWithoutCountry { get; } = [];
        public List<ReadOnlyMemory<byte>> PronUnitWithCountry { get; } = [];
        public List<ReadOnlyMemory<byte>> PronUnitWithoutCountry { get; } = [];
    }

    /// <summary>
    /// Builds <c>japanese_monetary_data.bin</c> from the embedded source files,
    /// with the same inputs as the C++ <c>japanese_monetary_data_bin</c> genrule.
    /// </summary>
    public static byte[] BuildDefault()
    {
        static byte[] Get(string name) => SemioticResources.Get(DataDir + name);
        var inputs = new Inputs();
        inputs.Iso4217Subunits100.Add(Get("iso4217_currencies_100_subunits.txt"));
        inputs.Iso4217Subunits100EurozoneLegacy.Add(Get("iso4217_currencies_100_subunits_eurozone_legacy.txt"));
        inputs.Iso4217Subunits1000.Add(Get("iso4217_currencies_1000_subunits.txt"));
        inputs.Iso4217Subunits5.Add(Get("iso4217_currencies_5_subunits.txt"));
        inputs.Iso4217Subunits0.Add(Get("iso4217_currencies_0_subunits.txt"));
        inputs.SymbolsToIso4217.Add(Get("iso4217_code_mappings.tsv"));
        inputs.SymbolsToIso4217.Add(Get("symbol_to_iso4217.tsv"));
        inputs.SymbolsToIso4217WithCountry.Add(Get("currency_symbols_with_abbreviated_country_to_iso.tsv"));
        inputs.SymbolsToIso4217WithCountry.Add(Get("symbol_to_iso4217_with_country.tsv"));
        inputs.SymbolsToIso4217WithoutCountry.Add(Get("currency_symbols_to_iso.tsv"));
        inputs.SymbolsToIso4217WithoutCountry.Add(Get("symbol_to_iso4217_without_country.tsv"));
        inputs.SymbolsToSymbols.Add(CurrenciesWithDollarAffixTsv(Get("currencies_with_dollar_affix.txt")));
        inputs.PronSubunitWithCountry.Add(Get("pron_subunit_with_country.tsv"));
        inputs.PronSubunitWithoutCountry.Add(Get("pron_subunit_without_country.tsv"));
        inputs.PronUnitWithCountry.Add(Get("pron_unit_with_country.tsv"));
        inputs.PronUnitWithoutCountry.Add(Get("pron_unit_without_country.tsv"));
        return Build(inputs);
    }

    /// <summary>
    /// The genrule <c>currencies_with_dollar_affix_tsv</c>:
    /// <c>sed '/^#/d; s/.*/$\0\t\0$/'</c>.
    /// </summary>
    public static byte[] CurrenciesWithDollarAffixTsv(ReadOnlyMemory<byte> txt)
    {
        var output = new List<byte>();
        foreach (ReadOnlyMemory<byte> line in SemioticResources.ReadLines(txt))
        {
            if (!line.IsEmpty && line.Span[0] == '#') continue;
            output.Add((byte)'$');
            output.AddRange(line.Span);
            output.Add((byte)'\t');
            output.AddRange(line.Span);
            output.Add((byte)'$');
            output.Add((byte)'\n');
        }
        return [.. output];
    }

    // Parses a 2-column TSV file.
    // The TSV file may contain #-comments.
    // Initial # can be escaped as \#.
    private static void AddMappingsFromTsvFile(ReadOnlyMemory<byte> file, Dictionary<string, string> output)
    {
        int lineNum = 0;
        foreach (ReadOnlyMemory<byte> lineBuffer in SemioticResources.ReadLines(file))
        {
            ++lineNum;
            ReadOnlySpan<byte> line = lineBuffer.Span;
            if (line.IsEmpty || line[0] == '#') continue;
            if (line.StartsWith("\\#"u8)) line = line[1..];
            List<string> fields = TimeZoneDataBuilder.SplitSkipEmpty(line, (byte)'\t');
            if (fields.Count != 2)
            {
                throw Status.InvalidArgument(
                    $"Expected 2 fields in {lineNum}\n{AbslStrings.Utf8SafeCHexEscape(lineBuffer.Span)}");
            }
            output[fields[0]] = fields[1];
        }
    }

    private static Dictionary<string, string> LoadMappingsFromTsvFiles(IEnumerable<ReadOnlyMemory<byte>> files)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (ReadOnlyMemory<byte> file in files) AddMappingsFromTsvFile(file, result);
        return result;
    }

    // Loads newline-separated strings from a text file.
    // The text file may contain #-comments.
    // Initial # can be escaped as \#.
    private static void AddStringsFromTxtFile(ReadOnlyMemory<byte> file, List<string> output)
    {
        foreach (ReadOnlyMemory<byte> lineBuffer in SemioticResources.ReadLines(file))
        {
            ReadOnlySpan<byte> line = lineBuffer.Span;
            if (line.IsEmpty || line[0] == '#') continue;
            if (line.StartsWith("\\#"u8)) line = line[1..];
            output.Add(Encoding.UTF8.GetString(line));
        }
    }

    private static List<string> LoadStringsFromTxtFiles(IEnumerable<ReadOnlyMemory<byte>> files)
    {
        var result = new List<string>();
        foreach (ReadOnlyMemory<byte> file in files) AddStringsFromTxtFile(file, result);
        return result;
    }

    // Sorted by UTF-8 bytes of the keys, like `std::sort` on `std::string` keys.
    private static List<(byte[] Key, TValue Value)> SortedMapEntries<TValue>(Dictionary<string, TValue> map)
    {
        var sortedEntries = new List<(byte[] Key, TValue Value)>(map.Count);
        foreach ((string k, TValue v) in map) sortedEntries.Add((Encoding.UTF8.GetBytes(k), v));
        sortedEntries.Sort((a, b) => ByteArrayComparer.Instance.Compare(a.Key, b.Key));
        return sortedEntries;
    }

    private static string AsciiStrToUpper(string s) => string.Create(s.Length, s, static (dst, src) =>
    {
        for (int i = 0; i < src.Length; ++i) dst[i] = char.IsAsciiLetterLower(src[i]) ? (char)(src[i] - 32) : src[i];
    });

    private static string AsciiStrToLower(string s) => string.Create(s.Length, s, static (dst, src) =>
    {
        for (int i = 0; i < src.Length; ++i) dst[i] = char.IsAsciiLetterUpper(src[i]) ? (char)(src[i] + 32) : src[i];
    });

    private static Dictionary<string, string> AsciiKeysToUpper(Dictionary<string, string> map)
    {
        var newMap = new Dictionary<string, string>(map.Count, StringComparer.Ordinal);
        foreach ((string key, string value) in map) newMap[AsciiStrToUpper(key)] = value;
        return newMap;
    }

    private readonly record struct IsoCodeAndCountryType
    {
        public IsoCodeAndCountryType(string isoCode, Fbs.CurrencyUnitCountryVerbalizationType countryType)
        {
            IsoCode = isoCode;
            CountryType = countryType;
            int found = isoCode.IndexOf('_', StringComparison.Ordinal);
            if (found == -1)
            {
                Status.Check(Encoding.UTF8.GetByteCount(isoCode) == 3, isoCode);
            }
            else
            {  // some code in the input has a special suffix.
                string isoCountryCode = isoCode[..found];
                Status.Check(Encoding.UTF8.GetByteCount(isoCountryCode) == 3, isoCountryCode);
            }
        }

        public string IsoCode { get; }
        public Fbs.CurrencyUnitCountryVerbalizationType CountryType { get; }
    }

    private static (VectorOffset Symbols, VectorOffset Trie) BuildSymbolsTrie(
        FlatBufferBuilder fbb, List<(byte[] Key, IsoCodeAndCountryType Value)> keyToIso4217,
        Dictionary<string, ushort> iso4217ToIndex)
    {
        var keyset = new Keyset();
        foreach ((byte[] key, _) in keyToIso4217) keyset.PushBack(key);
        var trie = new Trie();
        trie.Build(keyset);

        var currencySymbols = new (ushort Index, Fbs.CurrencyUnitCountryVerbalizationType Type)[keyToIso4217.Count];
        for (int i = 0; i < keyset.NumKeys; ++i)
        {
            (byte[] symbol, IsoCodeAndCountryType isoInfo) = keyToIso4217[i];
            if (!iso4217ToIndex.TryGetValue(isoInfo.IsoCode, out ushort index))
            {
                Status.Check(false,
                    $"ISO code \"{isoInfo.IsoCode}\" not found. Symbol: \"{AbslStrings.CHexEscape(symbol, utf8Safe: true)}\"");
            }
            currencySymbols[keyset[i].Id] = (index, isoInfo.CountryType);
        }
        Fbs.JapaneseMonetaryDataBuffer.StartSymbolsVector(fbb, currencySymbols.Length);
        for (int i = currencySymbols.Length - 1; i >= 0; --i)
        {
            Fbs.CurrencySymbol.CreateCurrencySymbol(fbb, currencySymbols[i].Index, currencySymbols[i].Type);
        }
        VectorOffset currencySymbolsOffset = fbb.EndVector();

        byte[] trieIndexData = trie.ToArray();

        // Marisa requires alignof(uint64_t) alignment, as it stores 64-bit
        // integers for vector lengths.
        return (currencySymbolsOffset, FlatbuffersBuild.CreateVectorFromVector(trieIndexData, fbb, alignment: 8));
    }

    private static string IcuToUpperJapanese(string s) => UCaseMap.ToUpper(s, "ja");

    // Adds ALL CAPS and Capitalized symbol variants.
    // Assumes that the symbols are lowercase to begin with.
    private static void AddSymbolCaseVariants(Dictionary<string, IsoCodeAndCountryType> map)
    {
        var variants = new List<(string, IsoCodeAndCountryType)>();
        void Add(string symbol, IsoCodeAndCountryType data)
        {
            if (!map.ContainsKey(symbol)) variants.Add((symbol, data));
        }
        foreach ((string symbol, IsoCodeAndCountryType data) in map)
        {
            // Add Capitalized.
            {
                byte[] symbolUtf8 = Encoding.UTF8.GetBytes(symbol);
                ReadOnlySpan<byte> prefix = symbolUtf8;
                while (!prefix.IsEmpty)
                {
                    int cp = Utf8Decode.DecodeUtf8(prefix, out int len);
                    if (UChar.HasBinaryProperty(cp, UProperty.CaseSensitive))
                    {
                        string uppercaseCp = IcuToUpperJapanese(Encoding.UTF8.GetString(prefix[..len]));
                        int consumed = symbolUtf8.Length - prefix.Length;
                        Add(Encoding.UTF8.GetString(symbolUtf8, 0, consumed) + uppercaseCp +
                                Encoding.UTF8.GetString(prefix[len..]),
                            data);
                        break;
                    }
                    prefix = prefix[len..];
                }
            }

            // Add ALL-CAPS
            Add(IcuToUpperJapanese(symbol), data);
        }
        foreach ((string symbol, IsoCodeAndCountryType data) in variants) map.TryAdd(symbol, data);
    }

    /// <summary>C++ <c>Run()</c>. Returns the serialized <c>JapaneseMonetaryDataBuffer</c>.</summary>
    public static byte[] Build(Inputs inputs)
    {
        // ISO 4217 codes and their subunit types.
        var iso4217ToSubunit = new Dictionary<string, Fbs.CurrencySubunitsType>(StringComparer.Ordinal);
        HashSet<string> iso4217EurozoneLegacySet;
        {
            List<string> iso4217Subunits100 = LoadStringsFromTxtFiles(inputs.Iso4217Subunits100);
            List<string> iso4217Subunits100EurozoneLegacy =
                LoadStringsFromTxtFiles(inputs.Iso4217Subunits100EurozoneLegacy);
            iso4217EurozoneLegacySet = new HashSet<string>(iso4217Subunits100EurozoneLegacy, StringComparer.Ordinal);
            List<string> iso4217Subunits1000 = LoadStringsFromTxtFiles(inputs.Iso4217Subunits1000);
            List<string> iso4217Subunits5 = LoadStringsFromTxtFiles(inputs.Iso4217Subunits5);
            List<string> iso4217Subunits0 = LoadStringsFromTxtFiles(inputs.Iso4217Subunits0);
            void Add(List<string> codes, Fbs.CurrencySubunitsType type)
            {
                foreach (string c in codes)
                {
                    string code = AsciiStrToUpper(c);
                    if (!iso4217ToSubunit.TryAdd(code, type))
                    {
                        throw Status.InvalidArgument($"Duplicate ISO code {code}");
                    }
                }
            }
            Add(iso4217Subunits100, Fbs.CurrencySubunitsType.HUNDRED);
            Add(iso4217Subunits100EurozoneLegacy, Fbs.CurrencySubunitsType.HUNDRED);
            Add(iso4217Subunits1000, Fbs.CurrencySubunitsType.THOUSAND);
            Add(iso4217Subunits5, Fbs.CurrencySubunitsType.FIVE);
            Add(iso4217Subunits0, Fbs.CurrencySubunitsType.NONE);
        }

        // Mappings of symbols to the ISO 4217 codes.
        var symbolToIso4217 = new Dictionary<string, IsoCodeAndCountryType>(StringComparer.Ordinal);
        {
            Dictionary<string, string> symbolsToIso4217 = LoadMappingsFromTsvFiles(inputs.SymbolsToIso4217);
            Dictionary<string, string> symbolsToIso4217WithCountry =
                LoadMappingsFromTsvFiles(inputs.SymbolsToIso4217WithCountry);
            Dictionary<string, string> symbolsToIso4217WithoutCountry =
                LoadMappingsFromTsvFiles(inputs.SymbolsToIso4217WithoutCountry);
            void Add(Dictionary<string, string> map, Fbs.CurrencyUnitCountryVerbalizationType type)
            {
                foreach ((string symbol, string code) in map)
                {
                    Status.Check(code.Length != 0, $"Empty ISO code for symbol->code mapping: {symbol}");
                    if (!symbolToIso4217.TryAdd(symbol, new IsoCodeAndCountryType(AsciiStrToUpper(code), type)))
                    {
                        throw Status.InvalidArgument($"Duplicate symbol {symbol}");
                    }
                }
            }
            Add(symbolsToIso4217, Fbs.CurrencyUnitCountryVerbalizationType.ANY);
            Add(symbolsToIso4217WithCountry, Fbs.CurrencyUnitCountryVerbalizationType.WITH_COUNTRY);
            Add(symbolsToIso4217WithoutCountry, Fbs.CurrencyUnitCountryVerbalizationType.WITHOUT_COUNTRY);

            // Add ISO codes themselves as symbols.
            var isoCodeMap = new Dictionary<string, string>(iso4217ToSubunit.Count, StringComparer.Ordinal);
            foreach (string code in iso4217ToSubunit.Keys)
            {
                isoCodeMap[code] = code;
                isoCodeMap[AsciiStrToLower(code)] = code;
            }
            Add(isoCodeMap, Fbs.CurrencyUnitCountryVerbalizationType.ANY);
        }

        // Symbol-to-symbol mappings:
        {
            Dictionary<string, string> symToSym = LoadMappingsFromTsvFiles(inputs.SymbolsToSymbols);
            foreach ((string key, string value) in symToSym)
            {
                Status.Check(key.Length != 0,
                    $"Invalid symbol-to-symbol mapping \"\"->\"{AbslStrings.Utf8SafeCHexEscape(value)}\"");
                if (!symbolToIso4217.TryGetValue(value, out IsoCodeAndCountryType target))
                {
                    throw Status.InvalidArgument(
                        $"Invalid symbol-to-symbol mapping {AbslStrings.Utf8SafeCHexEscape(key)} -> " +
                        $"{AbslStrings.Utf8SafeCHexEscape(value)} (target symbol not found)");
                }
                if (!symbolToIso4217.TryAdd(key, target))
                {
                    throw Status.InvalidArgument($"Duplicate symbol-to-symbol mapping key {key}");
                }
            }
        }

        AddSymbolCaseVariants(symbolToIso4217);

        // Pron maps. Keys are ISO 4217 codes.
        Dictionary<string, string> pronSubunitWithCountry =
            AsciiKeysToUpper(LoadMappingsFromTsvFiles(inputs.PronSubunitWithCountry));
        Dictionary<string, string> pronSubunitWithoutCountry =
            AsciiKeysToUpper(LoadMappingsFromTsvFiles(inputs.PronSubunitWithoutCountry));
        Dictionary<string, string> pronUnitWithCountry =
            AsciiKeysToUpper(LoadMappingsFromTsvFiles(inputs.PronUnitWithCountry));
        Dictionary<string, string> pronUnitWithoutCountry =
            AsciiKeysToUpper(LoadMappingsFromTsvFiles(inputs.PronUnitWithoutCountry));
        foreach (Dictionary<string, string> map in new[]
                 {
                     pronSubunitWithCountry, pronSubunitWithoutCountry, pronUnitWithCountry,
                     pronUnitWithoutCountry,
                 })
        {
            foreach ((string key, string value) in map)
            {
                try
                {
                    TimeZoneDataBuilder.ValidatePron(value);
                }
                catch (StatusException e)
                {
                    throw new StatusException(e.Code, $"{e.Message} for {key}", e);
                }
            }
        }

        var fbb = new FlatBufferBuilder(1024);

        List<(byte[] Key, Fbs.CurrencySubunitsType Value)> sortedIso4217ToSubunit =
            SortedMapEntries(iso4217ToSubunit);
        var iso4217ToIndex = new Dictionary<string, ushort>(iso4217ToSubunit.Count, StringComparer.Ordinal);
        foreach ((byte[] iso, _) in sortedIso4217ToSubunit)
        {
            iso4217ToIndex.TryAdd(Encoding.UTF8.GetString(iso), (ushort)iso4217ToIndex.Count);
        }

        StringOffset CreateSharedStringUnlessEmpty(Dictionary<string, string> map, string code) =>
            map.TryGetValue(code, out string? str) && str.Length != 0 ? fbb.CreateSharedString(str) : default;

        var prons = new (StringOffset UnitWithCountry, StringOffset UnitWithoutCountry,
            StringOffset SubunitWithCountry, StringOffset SubunitWithoutCountry)[sortedIso4217ToSubunit.Count];
        for (int i = 0; i < sortedIso4217ToSubunit.Count; ++i)
        {
            string code = Encoding.UTF8.GetString(sortedIso4217ToSubunit[i].Key);
            prons[i] = (CreateSharedStringUnlessEmpty(pronUnitWithCountry, code),
                        CreateSharedStringUnlessEmpty(pronUnitWithoutCountry, code),
                        CreateSharedStringUnlessEmpty(pronSubunitWithCountry, code),
                        CreateSharedStringUnlessEmpty(pronSubunitWithoutCountry, code));
        }

        var fbIsoCodes = new StringOffset[sortedIso4217ToSubunit.Count];
        for (int i = 0; i < fbIsoCodes.Length; ++i)
        {
            fbIsoCodes[i] = fbb.CreateSharedString(Encoding.UTF8.GetString(sortedIso4217ToSubunit[i].Key));
        }
        var currencyInfos = new Offset<Fbs.CurrencyInfo>[sortedIso4217ToSubunit.Count];
        for (int i = 0; i < currencyInfos.Length; ++i)
        {
            (byte[] isoCode, Fbs.CurrencySubunitsType subunitsType) = sortedIso4217ToSubunit[i];
            var pron = prons[i];
            currencyInfos[i] = Fbs.CurrencyInfo.CreateCurrencyInfo(
                fbb, fbIsoCodes[i], subunitsType, pron.UnitWithCountry, pron.UnitWithoutCountry,
                pron.SubunitWithCountry, pron.SubunitWithoutCountry,
                /*eurozone_legacy=*/ iso4217EurozoneLegacySet.Contains(AsciiStrToUpper(Encoding.UTF8.GetString(isoCode))));
        }
        VectorOffset currenciesOffset = Fbs.JapaneseMonetaryDataBuffer.CreateCurrenciesVector(fbb, currencyInfos);

        List<(byte[] Key, IsoCodeAndCountryType Value)> entries = SortedMapEntries(symbolToIso4217);
        (VectorOffset currencySymbolsOffset, VectorOffset trieOffset) =
            BuildSymbolsTrie(fbb, entries, iso4217ToIndex);

        uint maxSymbolLen = 0;
        foreach ((byte[] k, _) in entries)
        {
            if (k.Length > maxSymbolLen) maxSymbolLen = (uint)k.Length;
            Array.Reverse(k);
        }
        (VectorOffset reverseCurrencySymbolsOffset, VectorOffset reverseTrieOffset) =
            BuildSymbolsTrie(fbb, entries, iso4217ToIndex);

        fbb.Finish(Fbs.JapaneseMonetaryDataBuffer.CreateJapaneseMonetaryDataBuffer(
            fbb, currenciesOffset, currencySymbolsOffset, trieOffset, reverseCurrencySymbolsOffset,
            reverseTrieOffset, (ushort)maxSymbolLen).Value);
        return fbb.SizedByteArray();
    }
}
