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


// C# port of mecari/counter_suffix/suffix_word_map_builder.h/.cc.

using System.Globalization;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Csv;
using Mecari.Deps.Re2;
using Mecari.Importers;
using Mecari.PronConverter;
using static Mecari.FuzzyPron.JapaneseFuzzyPronMatch;
using Fb = global::mecari.counter_suffix;

namespace Mecari.CounterSuffix;

public sealed class SuffixWordMapBuilder
{
    public sealed class EntryInfo
    {
        public string Type = "";
        public string CanonicalPron = "";
        public string Comment = "";
    }

    // surface -> reading -> info.
    private readonly Dictionary<string, Dictionary<string, EntryInfo>> _entries = new(StringComparer.Ordinal);
    private readonly PronType _pronType;
    private readonly PronAlignerData? _pronAlignerData;

    public SuffixWordMapBuilder(PronType pronType, PronAlignerData? pronAlignerData = null)
    {
        _pronType = pronType;
        _pronAlignerData = pronAlignerData;
    }

    private static List<KeyValuePair<string, TValue>> SortedMapEntries<TValue>(Dictionary<string, TValue> map)
    {
        List<KeyValuePair<string, TValue>> sortedEntries = [.. map];
        sortedEntries.Sort((a, b) => Utf8StringComparer.Instance.Compare(a.Key, b.Key));
        return sortedEntries;
    }

    private static bool IsExcluded(string surface, string pron) =>
        (surface == "分" && (pron == "ぶん" || pron == "ぶ")) || (surface == "ナノ" && pron == "なの");

    // absl::AsciiStrToLower.
    private static string AsciiStrToLower(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append(c is >= 'A' and <= 'Z' ? (char)(c + ('a' - 'A')) : c);
        return sb.ToString();
    }

    private static string NormalizeSurface(string surface)
    {
        // Lowercase ASCII, so that at runtime matches are case-insensitive.
        // We only lowercase ASCII, because Greek letters in units are
        // case-sensitive, e.g. "kΩ" is kilo-ohms but "kω" is not.
        return AsciiStrToLower(InputNormalization.NormalizeText(surface));
    }

    private static bool SimpleAtoi(string s, out int value) =>
        int.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite |
                        NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out value);

    private static Dictionary<int, string> LoadMozcIdDef(string filename)
    {
        var result = new Dictionary<int, string>();
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(filename);
        Console.Error.WriteLine("Loading id.def");
        while (input.ReadLine(out string line))
        {
            string[] w = line.Split(' ');
            Status.RetCheck(w.Length >= 2, "w.size() >= 2");
            Status.RetCheck(SimpleAtoi(w[0], out int id), "absl::SimpleAtoi(w[0], &id)");
            result[id] = w[1];
        }
        return result;
    }

    private static string RemoveAccent(string pron)
    {
        int pos = pron.LastIndexOf('_');
        return pos < 0 ? pron : pron[..pos];
    }

    public Offset<Fb.SuffixWordMapData> BuildFlatBuffer(FlatBufferBuilder fbb)
    {
        var xs = new List<Offset<Fb.SuffixWordMapEntry>>(_entries.Count);

        // Use sorted entries for output determinism.
        foreach (var (surface, words) in SortedMapEntries(_entries)) xs.Add(From(fbb, surface, words));
        // Already sorted by key (C++ `CreateVectorOfSortedTables`).
        return Fb.SuffixWordMapData.CreateSuffixWordMapData(fbb,
                                                            Fb.SuffixWordMapData.CreateEntriesVector(fbb, [.. xs]));
    }

    private static Offset<Fb.SuffixWordMapEntry> From(FlatBufferBuilder fbb, string surface,
                                                      Dictionary<string, EntryInfo> pronEntries)
    {
        var words = new List<Offset<Fb.SuffixWordMapWord>>(pronEntries.Count);

        // Use sorted entries for output determinism.
        foreach (var (pron, entryInfo) in SortedMapEntries(pronEntries))
        {
            StringOffset pronOffset = fbb.CreateSharedString(pron);
            StringOffset typeOffset = entryInfo.Type.Length == 0 ? default : fbb.CreateSharedString(entryInfo.Type);
            StringOffset canonicalPronOffset = entryInfo.CanonicalPron.Length == 0
                ? default
                : fbb.CreateSharedString(entryInfo.CanonicalPron);
            words.Add(Fb.SuffixWordMapWord.CreateSuffixWordMapWord(fbb, pronOffset, typeOffset, canonicalPronOffset));
        }
        StringOffset surfaceOffset = fbb.CreateSharedString(surface);
        VectorOffset wordsOffset = Fb.SuffixWordMapEntry.CreateWordsVector(fbb, [.. words]);
        return Fb.SuffixWordMapEntry.CreateSuffixWordMapEntry(fbb, surfaceOffset, wordsOffset);
    }

    public void Print(WritableFile output)
    {
        foreach (var (surface, words) in SortedMapEntries(_entries))
        {
            foreach (var (pron, info) in SortedMapEntries(words))
            {
                Status.RetCheck(output.WriteString(surface));
                Status.RetCheck(output.WriteString("\t"));
                Status.RetCheck(output.WriteString(pron));
                Status.RetCheck(output.WriteString("\t"));
                Status.RetCheck(output.WriteString(info.Type));
                Status.RetCheck(output.WriteString("\t"));
                Status.RetCheck(output.WriteString(info.CanonicalPron));
                Status.RetCheck(output.WriteString("\t"));
                Status.RetCheck(output.WriteLine(info.Comment));
            }
        }
    }

    public void LoadUniDic(string filename, int maxSize = 33)
    {
        if (_pronType != PronType.Readings && _pronAlignerData is null)
        {
            throw Status.InvalidArgument(
                "PronAlignerData is required to load UniDic when pron_type is not readings");
        }
        Console.Error.WriteLine($"Loading {filename} ...");
        using ReadableFile input = Filesystem.NewReadableFile(filename);
        input.CheckOk();
        while (input.ReadLine(out byte[] lineBytes))
        {
            int len = lineBytes.Length;
            while (len > 0 && lineBytes[len - 1] == '\r') --len;
            CsvRecord record = CsvParser.ParseLine(lineBytes.AsMemory(0, len));
            Status.RetCheck(record.Fields.Count <= maxSize, "record.fields().size() <= max_size");
            LoadUniDicEntry(record.FieldStrings());
        }
    }

    private static readonly Lazy<Re2Regex> TypeRe = new(() => new Re2Regex(
        "^(ハ半濁|ハ混合|ヒ半濁|ヒ混合|フ半濁|フ混合|ヘ半濁|ヘ混合|ホ半濁|" +
        "ホ混合|ワ半濁)"));

    private void LoadUniDicEntry(string[] w)
    {
        string key1 = $"{w[4]},{w[5]},{w[6]}";
        string key2 = $"{w[4]},{w[5]}";
        if (!(key1 == "名詞,普通名詞,助数詞可能" || key2 == "接尾辞,名詞的")) return;

        if (_pronType != PronType.Readings && _pronAlignerData is null)
        {
            throw Status.InvalidArgument(
                "PronAlignerData is required to load UniDic when pron_type is not readings");
        }

        string surfaceField = w[0];
        string readingField = w[24];
        string pronField = w[13];
        var token = new Token();
        if (!Import.InitializeToken(surfaceField, readingField, pronField, _pronType, token, _pronAlignerData))
        {
            return;
        }
        string surface = token.Surface;
        string reading = token.PronParts[0].Pron;

        string unidicType = w[17];

        string type = "", canonicalPron = "";

        if (surface == "歩" && unidicType == "ホ混合")
        {
            // Bug in unidic 2.3.0.
            unidicType = "ホ半濁";
        }

        if (Re2Regex.PartialMatch(unidicType, TypeRe.Value))
        {
            type = unidicType;
            if (w[18] != "*" && w[18] != "基本形")
            {
                canonicalPron = InputNormalization.NormalizeText(JapaneseUtil.ToHiragana(w[10]));
                switch (_pronType)
                {
                    case PronType.Prons:
                        canonicalPron = JapanesePronConverter.ToPron(_pronAlignerData!, token.Surface, canonicalPron);
                        break;
                    case PronType.Readings:
                        break;
                    case PronType.Tenji:
                        canonicalPron = JapanesePronConverter.ToPron(
                            _pronAlignerData!, token.Surface, canonicalPron,
                            new ToPronConversionOptions { Mode = ToPronConversionOptions.ConversionMode.ForTenji });
                        ConvertToTenjiReadingUtil.PreserveArchaicWiWe(_pronAlignerData!, token.Surface,
                                                                      ref canonicalPron);
                        break;
                }
            }
        }
        if (type.Length == 0 || IsExcluded(surface, reading)) return;
        Add(surface, reading, type, canonicalPron);
        byte[] surfaceBytes = Encoding.UTF8.GetBytes(surface);
        if (surfaceBytes.Length >= 2 && !char.IsAsciiDigit((char)surfaceBytes[^2]))
        {
            // UniDic doesn't have entries for UniCode powers. Add them.
            if (surfaceBytes[^1] == '2')
            {
                Add(Encoding.UTF8.GetString(surfaceBytes, 0, surfaceBytes.Length - 1) + "²", reading, type,
                    canonicalPron);
            }
            else if (surfaceBytes[^1] == '3')
            {
                Add(Encoding.UTF8.GetString(surfaceBytes, 0, surfaceBytes.Length - 1) + "³", reading, type,
                    canonicalPron);
            }
        }
    }

    private static bool IsMozcCounterSuffix(string pos)
    {
        // TODO: What else should go here?
        return pos.StartsWith("名詞,接尾,助数詞,", StringComparison.Ordinal);  // e.g. パック, 部屋
    }

    private static (string Surface, string Pron)? ParseMozcEntry(string[] w, HashSet<int> counterSuffixIds)
    {
        if (w.Length > 6 && (w[5] == "ZIP_CODE" || w[5] == "SPELLING_CORRECTION"))
        {
            return null;
        }
        Status.RetCheck(SimpleAtoi(w[1], out int lid), "absl::SimpleAtoi(w[1], &lid)");
        Status.RetCheck(SimpleAtoi(w[2], out int rid), "absl::SimpleAtoi(w[2], &rid)");
        if (lid != rid) return null;
        if (!counterSuffixIds.Contains(lid)) return null;
        string surface = w[4];
        if (surface.Contains('|')) return null;
        string pron = RemoveAccent(w[0]);
        if (pron.Contains('|')) return null;

        if (IsExcluded(surface, pron)) return null;

        return (NormalizeSurface(surface), pron);
    }

    private static HashSet<int> LoadCounterSuffixIds(string mozcDictionaryDir)
    {
        Dictionary<int, string> posId = LoadMozcIdDef($"{mozcDictionaryDir}/id.def");
        var counterSuffixIds = new HashSet<int>();
        foreach (var (k, v) in posId)
        {
            if (IsMozcCounterSuffix(v)) counterSuffixIds.Add(k);
        }
        return counterSuffixIds;
    }

    private static List<string> MozcDictionaryFiles(string mozcDictionaryDir)
    {
        List<string> files = Filesystem.Match($"{mozcDictionaryDir}/dictionary*.txt");
        files.Sort(Utf8StringComparer.Instance);
        return files;
    }

    private static Dictionary<string, List<string>> LoadMozcEntries(string mozcDictionaryDir)
    {
        HashSet<int> counterSuffixIds = LoadCounterSuffixIds(mozcDictionaryDir);
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (string fn in MozcDictionaryFiles(mozcDictionaryDir))
        {
            Console.Error.WriteLine($"Loading {fn}");
            using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(fn);
            while (input.ReadLine(out string line))
            {
                string[] fields = line.Split('\t');
                (string Surface, string Pron)? entry = ParseMozcEntry(fields, counterSuffixIds);
                if (entry is not { } e) continue;
                if (!result.TryGetValue(e.Surface, out List<string>? prons)) result[e.Surface] = prons = [];
                prons.Add(e.Pron);
            }
        }
        return result;
    }

    public void LoadMozc(string mozcDictionaryDir)
    {
        HashSet<int> counterSuffixIds = LoadCounterSuffixIds(mozcDictionaryDir);
        foreach (string fn in MozcDictionaryFiles(mozcDictionaryDir))
        {
            Console.Error.WriteLine($"Loading {fn}");
            using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(fn);
            while (input.ReadLine(out string line))
            {
                string[] fields = line.Split('\t');
                LoadMozcEntry(fields, counterSuffixIds);
            }
        }
    }

    public void LoadMozcForTenji(string mozcReadingsDictionaryDir, string mozcPronsDictionaryDir)
    {
        Dictionary<string, List<string>> readingEntries = LoadMozcEntries(mozcReadingsDictionaryDir);
        Dictionary<string, List<string>> pronEntries = LoadMozcEntries(mozcPronsDictionaryDir);
        var entries = new List<(string Surface, string Pron)>();
        foreach (var (surface, prons) in pronEntries)
        {
            foreach (string pron in prons)
            {
                if (!readingEntries.TryGetValue(surface, out List<string>? readings)) continue;
                foreach (string reading in readings)
                {
                    if (FuzzyPronEq(reading, pron))
                    {
                        string tenjiReading = ConvertToTenjiReadingUtil.ConvertToTenjiReading(reading, pron);
                        entries.Add((surface, tenjiReading));
                        break;
                    }
                }
            }
        }
        entries.Sort((a, b) =>
        {
            int c = Utf8StringComparer.Instance.Compare(a.Surface, b.Surface);
            return c != 0 ? c : Utf8StringComparer.Instance.Compare(a.Pron, b.Pron);
        });
        foreach (var (surface, pron) in entries)
        {
            Add(surface, pron, "", "", comment: "mozc");
        }
    }

    private void LoadMozcEntry(string[] w, HashSet<int> counterSuffixIds)
    {
        (string Surface, string Pron)? entry = ParseMozcEntry(w, counterSuffixIds);
        if (entry is not { } e) return;
        Add(e.Surface, e.Pron, "", "", comment: "mozc");
    }

    public void Add(string surface, string reading, string type, string canonicalPron, string comment = "")
    {
        if (!_entries.TryGetValue(surface, out Dictionary<string, EntryInfo>? words))
        {
            _entries[surface] = words = new Dictionary<string, EntryInfo>(StringComparer.Ordinal);
        }
        bool inserted = false;
        if (!words.TryGetValue(reading, out EntryInfo? entry))
        {
            words[reading] = entry = new EntryInfo();
            inserted = true;
        }
        if (inserted || type.Length != 0)
        {
            entry.Type = type;
            entry.CanonicalPron = canonicalPron;
            entry.Comment = comment;
        }
    }

    public void LoadManual(string filename)
    {
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(filename);
        var ltsv = new List<KeyValuePair<string, string>>();
        int lineNum = 0;

        while (input.ReadLine(out string line))
        {
            ++lineNum;
            // Not in C++: tolerate CRLF line endings (e.g. a Windows checkout).
            if (line.EndsWith('\r')) line = line[..^1];
            if (line.Length == 0 || line[0] == '#') continue;
            try
            {
                Ltsv.FromLtsvLine(line, ltsv);
            }
            catch (StatusException e)
            {
                throw new StatusException(e.Code, $"{e.Message} at {filename} on line {lineNum}:\n{line}");
            }
            string surface = "";
            string pron = "";
            string reading = "";
            string category = "";
            foreach (var (key, value) in ltsv)
            {
                if (key == "surface")
                {
                    surface = value;
                }
                else if (key == "pron")
                {
                    pron = value;
                }
                else if (key == "reading")
                {
                    reading = value;
                }
                else if (key == "category")
                {
                    category = value;
                }
            }

            if (surface.Length == 0)
            {
                throw Status.InvalidArgument(
                    $"Malformed input at {filename} on line {lineNum}: Missing `surface:` key in:\n{line}");
            }

            if (pron.Length == 0)
            {
                throw Status.InvalidArgument(
                    $"Malformed input at {filename} on line {lineNum}: Missing `pron:` in\n{line}");
            }
            ValidatePron(pron, filename, lineNum, line);
            if (reading.Length != 0)
            {
                ValidatePron(reading, filename, lineNum, line);
            }

            string pronOrReading = _pronType switch
            {
                PronType.Prons => pron,
                PronType.Readings => reading.Length != 0 ? reading : pron,
                _ => ConvertToTenjiReadingUtil.ConvertToTenjiReading(reading, pron),
            };

            Add(NormalizeSurface(surface), pronOrReading, category, canonicalPron: "", comment: "manual");
        }
    }

    private static void ValidatePron(string pron, string filename, int lineNum, string line)
    {
        try
        {
            JapaneseUtil.ValidatePron(pron);
        }
        catch (StatusException e)
        {
            throw new StatusException(e.Code, $"{e.Message} at {filename} on line {lineNum}:\n{line}");
        }
    }
}
