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


// C# port of the library logic of mecari/importers/convert_mozc_dic_main.cc.
//
// The dictionary files are loaded in parallel (Parallel.For, results by
// index). `Filesystem.Match` is the C++ no-glob stub, so
// `<mozc_dictionary_dir>/dictionary*.txt` is used verbatim as a path, as in
// C++.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Re2;
using Mecari.PronConverter;
using static Mecari.Internal.AbslStrings;
using Fbs = global::mecari;

namespace Mecari.Importers;

public static class ConvertMozcDicMain
{
    public const string Usage = """
        Converts Mozc dictionary to a Mecari dictionary

        Adds pronunciations from readings and assigns lexical accents using a Mecari
        model.

        Usage:
          bazel run -c opt //mecari/importers:convert_mozc_dic_main -- \
            --mozc_dictionary_dir=/path/to/mozc/dictionary/ \
            --mecari_model_path=/path/to/mecari_ja_readings_server.fb.xz \
            --pron_aligner_data_path=/path/to/mecari_pron_aligner.bin \
            --output=/tmp/mozc_dic.ltsv \
            --logtostderr

        """;

    /// <summary>Command-line flags (absl flag names in the comments). All are required.</summary>
    public sealed record Options
    {
        /// <summary><c>--mozc_dictionary_dir</c>: Mozc dictionary directory with id.def and dictionary*.txt.</summary>
        public string MozcDictionaryDir { get; init; } = "";

        /// <summary><c>--mecari_model_path</c>: Mecari model path (used to assign lexical accents)</summary>
        public string MecariModelPath { get; init; } = "";

        /// <summary><c>--pron_aligner_data_path</c>: Pronunciation aligner data path (mecari_pron_aligner.bin).</summary>
        public string PronAlignerDataPath { get; init; } = "";

        /// <summary><c>--output</c>: Path to the output LTSV</summary>
        public string Output { get; init; } = "";
    }

    // Subset of Mozc DictionaryEntry.
    internal sealed class MozcDictionaryEntry
    {
        public string Key = "";
        public string Value = "";
        public int Lid;
        public int Rid;
        public int Cost;
        public string Label = "";

        public static void ParseFromLtsvLine(string line, MozcDictionaryEntry entry)
        {
            List<KeyValuePair<string, string>> ltsv = Ltsv.FromLtsvLine(line);
            foreach (var (key, value) in ltsv)
            {
                if (key == "key")
                {
                    entry.Key = InputNormalization.NormalizeText(value);
                }
                else if (key == "value")
                {
                    entry.Value = InputNormalization.NormalizeText(value);
                }
                else if (key == "label")
                {
                    entry.Label = value;
                }
                else if (key == "lid")
                {
                    Status.RetCheck(SimpleAtoi(value, out entry.Lid), "absl::SimpleAtoi(value, &entry->lid)");
                }
                else if (key == "rid")
                {
                    Status.RetCheck(SimpleAtoi(value, out entry.Rid), "absl::SimpleAtoi(value, &entry->rid)");
                }
                else if (key == "cost")
                {
                    Status.RetCheck(SimpleAtoi(value, out entry.Cost), "absl::SimpleAtoi(value, &entry->cost)");
                }
            }
        }

        public static void ParseFromTsvLine(string line, MozcDictionaryEntry entry)
        {
            string[] w = line.Split('\t');
            if (w.Length >= 6)
            {
                entry.Label = w[5];
            }

            Status.RetCheck(w.Length >= 5, $"w.size() >= 5 ({w.Length} vs. 5)");
            entry.Key = InputNormalization.NormalizeText(w[0]);
            Status.RetCheck(SimpleAtoi(w[1], out entry.Cost), "absl::SimpleAtoi(w[1], &entry->cost)");
            Status.RetCheck(SimpleAtoi(w[2], out entry.Lid), "absl::SimpleAtoi(w[2], &entry->lid)");
            Status.RetCheck(SimpleAtoi(w[3], out entry.Rid), "absl::SimpleAtoi(w[3], &entry->rid)");
            entry.Value = InputNormalization.NormalizeText(w[4]);
        }

        public static MozcDictionaryEntry CreateFromTsvOrLtsvLine(string line)
        {
            var entry = new MozcDictionaryEntry();
            try
            {
                ParseFromLtsvLine(line, entry);
                return entry;
            }
            catch (StatusException)
            {
                // Fall back to TSV (the partially parsed fields are kept, as in C++).
            }
            ParseFromTsvLine(line, entry);
            return entry;
        }
    }

    private static readonly Lazy<Re2Regex> ValidPronRe = new(() => new Re2Regex("^[\\p{Hiragana}ー]+$"));

    private static bool IsValidPron(string pron) => Re2Regex.PartialMatch(pron, ValidPronRe.Value);

    private static readonly Lazy<Re2Regex> JapaneseCharactersRe =
        new(() => new Re2Regex(@"[\p{Hiragana}\p{Katakana}\p{Han}ー々]"));

    private static bool ContainsJapaneseCharacters(string text) =>
        Re2Regex.PartialMatch(text, JapaneseCharactersRe.Value);

    private static void InitializeCost(int lid, int rid, int cost, Token token)
    {
        token.Lid = unchecked((uint)lid);
        token.Rid = unchecked((uint)rid);
        token.Cost = cost;
    }

    private static readonly Dictionary<(string, string), uint> LexicalAccentExceptions = new()
    {
        [("紗里", "さり")] = 1,
    };

    internal static void AssignLexicalAccentWithMecari(JapaneseAnalyzerLinear analyzer, Token token)
    {
        if (token.PronParts.Count == 1 &&
            LexicalAccentExceptions.TryGetValue((token.Surface, token.PronParts[0].Pron), out uint exception))
        {
            token.PronParts[0].LexAccentType.Add(exception);
            if (token.ReadingParts.Count != 0) token.ReadingParts[0].LexAccentType.Add(exception);
            return;
        }

        var input = new AnnotatedSentence();
        Token inputToken = token.Clone();
        input.Tokens.Add(inputToken);
        inputToken.TokenType = Token.Types.TokenType.Compound;

        var lattice = new JapaneseLatticeMecari();
        List<JapaneseNodeMecari> bestPath = analyzer.Analyze(input, lattice, diagnostics: null);
        analyzer.PredictAccents(lattice, bestPath, diagnostics: null);

        var downPitchPositions = new List<int>();
        {
            int curLen = 0;
            foreach (JapaneseNodeMecari node in bestPath)
            {
                for (int k = 0; k < node.SubNodes.Count; ++k)
                {
                    ref JapaneseSubNodeWithAccentLabel subnode = ref node.SubNodes[k];
                    if (SpecialProns.IsSpecialPron(subnode.Pron.Span)) continue;
                    if (subnode.PredictedAccent is { } accent && accent.Type != 0)
                    {
                        downPitchPositions.Add(curLen + accent.Type);
                    }
                    curLen += JapaneseMoras.LengthInMora(subnode.Pron.Span);
                }
            }
        }
        {
            int curLen = 0;
            foreach (Token.Types.PronPart pronPart in token.PronParts)
            {
                if (SpecialProns.IsSpecialPron(pronPart.Pron)) continue;
                int begin = curLen;
                curLen += JapaneseMoras.LengthInMora(pronPart.Pron);
                int end = curLen;
                foreach (int pos in downPitchPositions)
                {
                    if (pos > begin && pos <= end)
                    {
                        pronPart.LexAccentType.Add((uint)(pos - begin));
                        break;
                    }
                }
                if (pronPart.LexAccentType.Count == 0) pronPart.LexAccentType.Add(0);
            }
        }
    }

    internal static Dictionary<int, string> LoadIdDef(string path)
    {
        var result = new Dictionary<int, string>();
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(path);
        Console.Error.WriteLine("Loading id.def");
        while (input.ReadLine(out string line))
        {
            string[] w = line.Split(' ');
            Status.RetCheck(w.Length >= 2, $"w.size() >= 2 ({w.Length} vs. 2)");
            Status.RetCheck(SimpleAtoi(w[0], out int id), "absl::SimpleAtoi(w[0], &id)");
            result[id] = w[1];
        }
        return result;
    }

    private static readonly Lazy<Re2Regex> LongVowelEiRe = new(() => new Re2Regex("([けせてねへめれげぜでべぺぇ])い"));
    private static readonly Lazy<Re2Regex> LongVowelNotHRe = new(() => new Re2Regex("えい([^ち]|$)"));

    // Converts a foreign word reading to a pronunciations.
    //
    // These readings are close to pronunciations to begin with
    // but tend to not elongate "ei", e.g. ケイ instead of ケー.
    //
    // Performs limited conversion to avoid mistaken elongations across word
    // boundaries.
    internal static void ForeignWordReadingToPron(ref string pron)
    {
        // absl::StrReplaceAll with single-character, non-overlapping patterns.
        pron = pron.Replace("づ", "ず").Replace("ぢ", "じ").Replace("ゑ", "え").Replace("ゐ", "い").Replace("を", "お");
        Re2Regex.GlobalReplace(ref pron, LongVowelEiRe.Value, "\\1ー");

        // えいち is an exception, we do not elongate it as えーち
        Re2Regex.GlobalReplace(ref pron, LongVowelNotHRe.Value, "えー\\1");
    }

    internal static TextDictionary LoadDictionaryFile(string path, Dictionary<int, string> posId,
                                                      JapaneseAnalyzerLinear analyzer,
                                                      PronAlignerData pronAlignerData)
    {
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(path);
        var output = new TextDictionary();

        while (input.ReadLine(out string line))
        {
            MozcDictionaryEntry mozcEntry = MozcDictionaryEntry.CreateFromTsvOrLtsvLine(line);

            if (mozcEntry.Label == "ZIP_CODE" || mozcEntry.Label == "SPELLING_CORRECTION")
            {
                continue;
            }

            string surface = mozcEntry.Value;
            string reading = mozcEntry.Key;

            // We skip Japanese surfaces with unknown prons, because most of the
            // time we can pronounce them (perhaps with a different segmentation),
            // so we don't want Mecari to ever choose "*" here.
            if (ContainsJapaneseCharacters(surface) && reading.StartsWith('*')) continue;

            var token = new Token { Surface = surface };

            reading = JapanesePronConverter.HeuristicallyReplaceHaWithWa(pronAlignerData, token.Surface, reading);
            string pron = JapanesePronConverter.ToPron(pronAlignerData, token.Surface, reading);

            // The aligner does not work for foreign words, except LSEQs.
            if (!ContainsJapaneseCharacters(token.Surface))
            {
                // There are two types of entries here:
                // 1. Foreign words. These are usually specified using katakana and are
                //    close to pronunciations, except "ei" is not elongated (e.g. ケイ
                //    instead of ケー).
                // 2. Romaji.　These are specified as readings.
                string? romajiPron = JapanesePronConverter.RomajiReadingToPron(token.Surface, pron);
                if (romajiPron != null)
                {
                    pron = romajiPron;
                }
                else
                {
                    ForeignWordReadingToPron(ref pron);
                }
            }

            foreach (string partPron in pron.Split('|'))
            {
                token.PronParts.Add(new Token.Types.PronPart { Pron = partPron });
            }
            AssignLexicalAccentWithMecari(analyzer, token);
            if (pron != reading)
            {
                int i = 0;
                foreach (string partReading in reading.Split('|'))
                {
                    var part = new Token.Types.PronPart { Pron = partReading };
                    token.ReadingParts.Add(part);
                    // C++ indexes pron_parts(i) unchecked.
                    part.LexAccentType.Add(token.PronParts[i].LexAccentType);
                    ++i;
                }
            }

            // Silently skip entries with digits or ASCII in the pron to reduce logging
            // noise.
            if (token.PronParts.Any(pronPart => pronPart.Pron.Any(char.IsAsciiLetterOrDigit))) continue;

            if (!token.PronParts.All(pronPart => IsValidPron(pronPart.Pron)))
            {
                Console.Error.WriteLine("WARNING: Invalid pron. skipped: " + token.Surface + " (" +
                                        string.Join(" ", token.PronParts.Select(part => part.Pron)) + ")");
                continue;
            }

            Import.NormalizeDictionarySurface(token);
            InitializeCost(mozcEntry.Lid, mozcEntry.Rid, mozcEntry.Cost, token);

            token.Pos = token.Lid == token.Rid
                ? PosAt(posId, (int)token.Lid)
                : PosAt(posId, (int)token.Lid) + "|" + PosAt(posId, (int)token.Rid);
            token.Summary = "mozc:" + surface + ":" + pron;

            output.Entries.Add(token);
        }
        return output;
    }

    // C++ `flat_hash_map::at` (throws std::out_of_range).
    private static string PosAt(Dictionary<int, string> posId, int id) =>
        posId.TryGetValue(id, out string? pos) ? pos : throw Status.OutOfRange("pos id not found: " + id);

    internal static TextDictionary LoadDictionaryFiles(IReadOnlyList<string> paths, Dictionary<int, string> posId,
                                                       JapaneseAnalyzerLinear analyzer,
                                                       PronAlignerData pronAlignerData)
    {
        var results = new (TextDictionary? Value, StatusException? Error)[paths.Count];
        // Load the files in parallel.
        foreach (string path in paths) Console.Error.WriteLine("Loading " + path);
        Parallel.For(0, paths.Count, i =>
        {
            try
            {
                results[i] = (LoadDictionaryFile(paths[i], posId, analyzer, pronAlignerData), null);
            }
            catch (StatusException e)
            {
                results[i] = (null, e);
            }
        });
        var output = new TextDictionary();
        Io.ConcatenateTextDictionaries(results, output);
        return output;
    }

    internal static JapaneseAnalyzerLinear LoadMecariModel(string path)
    {
        byte[] data = Filesystem.GetBinaryContents(path);
        if (path.EndsWith(".xz", StringComparison.Ordinal))
        {
            data = Xz.XzDecompress(data);
        }
        OwnedJapaneseAnalyzerLinearResources resources = OwnedJapaneseAnalyzerLinearResources.Build(
            Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(new ByteBuffer(data)),
            data);
        return new JapaneseAnalyzerLinear(resources);
    }

    /// <summary>Converts the Mozc dictionary (C++ <c>Run</c> without the file output).</summary>
    public static TextDictionary Convert(Options options)
    {
        Dictionary<int, string> posId = LoadIdDef(options.MozcDictionaryDir + "/id.def");
        List<string> files = Filesystem.Match(options.MozcDictionaryDir + "/dictionary*.txt");
        using JapaneseAnalyzerLinear analyzer = LoadMecariModel(options.MecariModelPath);
        OwnedPronAlignerData pronAlignerData =
            PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(options.PronAlignerDataPath);
        return LoadDictionaryFiles(files, posId, analyzer, pronAlignerData.Data);
    }

    /// <summary>
    /// C++ <c>main</c> + <c>Run</c>. The C++ QCHECKs on missing flags become
    /// InvalidArgument errors with the same messages.
    /// </summary>
    public static void Run(Options options)
    {
        if (options.MecariModelPath.Length == 0) throw Status.InvalidArgument("--mecari_model_path is required.");
        if (options.PronAlignerDataPath.Length == 0)
        {
            throw Status.InvalidArgument("--pron_aligner_data_path is required.");
        }
        if (options.MozcDictionaryDir.Length == 0) throw Status.InvalidArgument("--mozc_dictionary_dir is required.");
        if (options.Output.Length == 0) throw Status.InvalidArgument("--output is required.");
        TextDictionary dictionary = Convert(options);
        Io.SaveTextDictionaryAsLtsv(options.Output, dictionary);
    }
}
