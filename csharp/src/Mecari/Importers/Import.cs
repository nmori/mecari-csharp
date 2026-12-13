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


// C# port of mecari/importers/import.h/.cc (C++ namespace mecari::import).
//
// LOG(INFO)/LOG(WARNING) go to Console.Error. The unused C++ helper
// `MaybeAssignLexAccentFromMozc` is not ported.

using System.Diagnostics;
using System.Text;
using Google.Protobuf;
using Mecari.Deps.Abseil;
using Mecari.Deps.Csv;
using Mecari.Deps.Re2;
using Mecari.ForeignScript.ForeignToKana;
using Mecari.PronConverter;
using Subako.Nlp.Unicode;
using static Mecari.FuzzyPron.JapaneseFuzzyPronMatch;
using static Mecari.Internal.AbslStrings;

namespace Mecari.Importers;

public static class Import
{
    private static readonly Lazy<Re2Regex> ValidPronRe = new(() => new Re2Regex("^[\\p{Hiragana}ー]+$"));
    private static readonly Lazy<Re2Regex> MozcAccentRe = new(() => new Re2Regex(@"_\d+(,\d+)*"));
    private static readonly Lazy<Re2Regex> AccentMarkersRe = new(() => new Re2Regex("['/_]"));

    private static bool IsValidPron(string pron) =>
        Re2Regex.PartialMatch(RemoveAccentAnnotation(pron), ValidPronRe.Value);

    /// <summary>
    /// Initializes <paramref name="token"/> from a dictionary entry. Returns false
    /// if the (normalized) surface is empty.
    ///
    /// The token's single pron part is set from <paramref name="reading"/>.
    /// This conversion depends on the <paramref name="pronType"/> argument and
    /// the optional <paramref name="pron"/> argument.
    /// <paramref name="pronAlignerData"/> must be non-null when
    /// <c>pronType != PronType.Readings</c>.
    /// </summary>
    public static bool InitializeToken(string surface, string reading, string pron, PronType pronType, Token token,
                                       PronAlignerData? pronAlignerData = null)
    {
        token.Surface = InputNormalization.NormalizeText(surface);
        string normalizedReading = JapaneseUtil.ToHiragana(InputNormalization.NormalizeText(reading));
        if (token.PronParts.Count == 0) token.PronParts.Add(new Token.Types.PronPart());
        Status.Check(token.PronParts.Count == 1, $"surface [{surface}] pron [{reading}]");
        Token.Types.PronPart pronPart = token.PronParts[0];
        string convertedPron;
        switch (pronType)
        {
            case PronType.Prons:
                Status.Check(pronAlignerData is not null);
                convertedPron = JapanesePronConverter.ToPron(pronAlignerData, token.Surface, normalizedReading);
                if (pron.Length != 0)
                {
                    string tmp = JapaneseUtil.ToHiragana(pron);
                    if (FuzzyPronMatch(tmp, convertedPron) != 0) convertedPron = tmp;
                }
                break;
            case PronType.Readings:
                convertedPron = normalizedReading;
                break;
            case PronType.Tenji:
            default:
                Status.Check(pronAlignerData is not null);
                convertedPron = JapanesePronConverter.ToPron(
                    pronAlignerData, token.Surface, normalizedReading,
                    new ToPronConversionOptions { Mode = ToPronConversionOptions.ConversionMode.ForTenji });
                if (pron.Length != 0)
                {
                    string tmp = JapaneseUtil.ToHiragana(pron);
                    if (FuzzyPronMatch(tmp, convertedPron) != 0)
                    {
                        convertedPron = ConvertToTenjiReadingUtil.ConvertToTenjiReading(normalizedReading, tmp);
                    }
                }
                ConvertToTenjiReadingUtil.PreserveArchaicWiWe(pronAlignerData, token.Surface, ref convertedPron);
                break;
        }

        pronPart.Pron = convertedPron;

        string normalizedPron = RemoveAccentAnnotation(pronPart.Pron);

        if (normalizedPron.Length == 0 || normalizedPron == "*" || !IsValidPron(normalizedPron))
        {
            if (JapaneseUtil.IsKana(token.Surface) && token.Surface != "・")
            {
                pronPart.Pron = JapaneseUtil.ToHiragana(token.Surface);
            }
            else
            {
                pronPart.Pron = "*";
            }
        }

        return token.Surface.Length != 0;
    }

    /// <summary>Removes mozc accent annotation, e.g. これ_0 => これ.</summary>
    public static void RemoveMozcAccentAnnotation(ref string pron) =>
        Re2Regex.GlobalReplace(ref pron, MozcAccentRe.Value, "");

    /// <summary>
    /// Parses the pron_accent representation (e.g., Mozc) and returns pron
    /// part. e.g., これ_0 => これ
    /// </summary>
    public static string RemoveAccentAnnotation(string pron)
    {
        string output = pron;
        RemoveMozcAccentAnnotation(ref output);
        Re2Regex.GlobalReplace(ref output, AccentMarkersRe.Value, "");
        Status.Check(!output.Contains('\''));
        return output;
    }

    // Entry = std::vector<std::string>.

    internal static void NormalizeDictionarySurface(Token token)
    {
        // Decapitalize ASCII words to reduce duplication.
        // Note that words in all caps are not modified.
        //
        // Examples:
        // Energy => energy
        // NASA => NASA
        // X => X
        string surface = token.Surface;
        if (surface != "’") surface = surface.Replace("’", "'");
        if (surface.Length > 1 && surface.All(char.IsAscii) && char.IsAsciiLetterUpper(surface[0]) &&
            surface.AsSpan(1).ToString().All(char.IsAsciiLetterLower))
        {
            surface = surface.ToLowerInvariant();
        }
        token.Surface = surface;
    }

    private static bool InitializeCost(string slid, string srid, string scost, Token token)
    {
        if (!SimpleAtoi(slid, out int lid) || !SimpleAtoi(srid, out int rid) || !SimpleAtoi(scost, out int cost))
        {
            return false;
        }
        token.Lid = unchecked((uint)lid);
        token.Rid = unchecked((uint)rid);
        token.Cost = cost;
        return true;
    }

    private static string UnidicKey(string[] w) => w[31] + "," + w[32];

    private static string BccwjKey(string[] w) => w[10] + "," + w[11];

    private static readonly Lazy<Re2Regex> JapaneseCharactersRe =
        new(() => new Re2Regex(@"[\p{Hiragana}\p{Katakana}\p{Han}ー々]"));

    private static bool ContainsJapaneseCharacters(string text) =>
        Re2Regex.PartialMatch(text, JapaneseCharactersRe.Value);

    /// <summary>Returns a concatenation of the pron parts' prons.</summary>
    public static string ConcatProns(Token token)
    {
        var result = new StringBuilder();
        foreach (Token.Types.PronPart part in token.PronParts) result.Append(part.Pron);
        return result.ToString();
    }

    /// <summary>
    /// Normalizes a corpus token by applying the following transformations:
    /// 1. Token and pron surfaces are NF(K)C-normalized via
    /// `japanese_util::NormalizeString`.
    /// 2. Empty prons are set to "*" or converted from surface kana.
    /// </summary>
    public static void NormalizeToken(Token token)
    {
        token.Surface = InputNormalization.NormalizeAndRewrite(token.Surface);
        foreach (Token.Types.PronPart pronPart in token.PronParts)
        {
            pronPart.Pron = InputNormalization.NormalizeText(pronPart.Pron);
        }

        // C++ iterates over the pron parts while replacing them (the loop then
        // continues over the new single part). Reproduced with an index loop.
        for (int i = 0; i < token.PronParts.Count; ++i)
        {
            Token.Types.PronPart part = token.PronParts[i];
            if (part.Pron.Length == 0 || part.Pron == "*" || !IsValidPron(part.Pron))
            {
                token.PronParts.Clear();
                if (JapaneseUtil.IsKana(token.Surface) && token.Surface != "・")
                {
                    token.PronParts.Add(new Token.Types.PronPart { Pron = JapaneseUtil.ToHiragana(token.Surface) });
                }
                else
                {
                    token.PronParts.Add(new Token.Types.PronPart { Pron = "*" });
                }
            }
        }
    }

    /// <summary>Returns the unique key for token.</summary>
    public static string GetTokenKey(Token token) =>
        token.Surface + "\t" + RemoveAccentAnnotation(ConcatProns(token));

    /// <summary>Dictionary and Corpus import functions.</summary>
    public static void LoadRawCorpus(string filename, TrainingCorpus corpus)
    {
        Console.Error.WriteLine("Loading raw corpus from " + filename + " ...");
        List<string> files = Io.GetFilenames(filename);
        int numSentencesStart = corpus.Sentences.Count;
        foreach (string path in files)
        {
            Console.Error.WriteLine("  Loading " + path + " ...");
            using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(path);
            int numSentencesBefore = corpus.Sentences.Count;
            Io.ReadTextOrXzFileLinesWithStatus(path, inputLine =>
            {
                string line = InputNormalization.NormalizeText(inputLine);
                if (line.Length == 0) return;
                var sentence = new AnnotatedSentence();
                sentence.Tokens.Add(new Token { Surface = line, TokenType = Token.Types.TokenType.Compound });
                corpus.Sentences.Add(sentence);
            });
            Console.Error.WriteLine("  Loaded " + (corpus.Sentences.Count - numSentencesBefore) + " sentences");
        }
        Console.Error.WriteLine("Loaded " + (corpus.Sentences.Count - numSentencesStart) + " sentences");
    }

    /// <summary>Replaces the pron prefix of all entries that start with 言う{いう} with ゆー.</summary>
    public static void ReplaceSayIuWithYuu(TextDictionary dictionary)
    {
        foreach (Token entry in dictionary.Entries)
        {
            if (entry.PronParts.Count != 0 && entry.Surface.StartsWith("言う", StringComparison.Ordinal) &&
                entry.PronParts[0].Pron.StartsWith("いう", StringComparison.Ordinal))
            {
                // C++ replaces the first 6 bytes ("いう").
                entry.PronParts[0].Pron = "ゆー" + entry.PronParts[0].Pron[2..];
            }
        }
    }

    /// <summary>Spelling of a single digit entry (not in the C++ header, but not file-local either).</summary>
    public static string GetDigitSpelling(string pron, int digit)
    {
        Debug.Assert(digit >= 0 && digit <= 9);
        return digit switch
        {
            0 => pron == "まる" ? "丸" : "零",
            1 => pron == "わん" ? "ワン" : "一",
            2 => pron == "つー" ? "ツー" : "二",
            3 => pron == "すりー" ? "スリー" : "三",
            4 => pron == "ふぉー" ? "フォー" : "四",
            5 => pron == "ふぁいぶ" ? "ファイブ" : "五",
            6 => pron == "しっくす" ? "シックス" : "六",
            7 => pron == "せぶん" ? "セブン" : "七",
            8 => pron == "えいと" ? "エイト" : "八",
            9 => pron == "ないん" ? "ナイン" : "九",
            _ => throw new UnreachableException(),
        };
    }

    private static readonly HashSet<string> InvalidUnidicSurfaces =
    [
        "00",

        // These interfere with semiotic classes:
        "1,2", "1、2", "1千", "2,3", "2、3", "2千", "2百", "3,4", "3、4", "3千", "3百", "4,5", "4、5", "4千", "4百",
        "5,6", "5、6", "5、6千", "5千", "5百", "6,7", "6、7", "6千", "6百", "7,8", "7、8", "7千", "7百", "8,9",
        "8、9", "8千", "8百", "9千", "9百",

        // "*" pron prevents correct segmentation
        "=3",

        // We prefer this as 2 tokens.
        "www.",
        // We have our own entry for www that has 3 parts.
        "www",
        "WWW",

        // surface:801 pron:やおい_0 pos:名詞,普通名詞,一般,*
        "801",

        // まだまだ should always be 2 tokens, so that the correct
        // pitch accents can be assigned: ^ま!だ ^ま!だ
        "まだまだ",

        // We handle these via counter suffix modification.
        // Exclude them from the dictionary so that we have the same
        // segmentation regardless of whether the boundary is forced, as
        // happens when there is a space in between or the number is
        // annotated with markup.
        "1人", "1人1人", "2人", "一塁", "2塁", "二塁", "一、二塁",

        // Excludes arachic word "思い出で"/"おもいいで",
        // note that this word can still be read with "思い"+"出で".
        // Excluding this word improves normalization for "思い出".
        "思い出で", "思い出でれ", "思い出でりゃ", "思い出でよ", "思い出でろ", "思い出でよう", "思い出でよっ",
        "思い出でよふ", "思い出でる", "思い出でん",
    ];

    private static readonly HashSet<(string, string)> InvalidUnidicSurfaceProns =
    [
        // These number prons are handled by semiotics and sandhi.
        // Remove them for segmentation and pron subnode consistency.
        ("1", "いっ"), ("一", "いっ"),
        ("8", "はっ"), ("八", "はっ"),
        ("二十", "にじゅっ"), ("二十", "にじゅー"),
        ("二十", "にじゅう"), ("三十", "さんじゅっ"),
        ("三十", "さんじゅー"), ("三十", "さんじゅう"),
        ("四十", "よんじゅっ"), ("四十", "よんじゅー"),
        ("四十", "よんじゅう"), ("五十", "ごじゅっ"),
        ("五十", "ごじゅー"), ("五十", "ごじゅう"),
        ("六十", "ろくじゅっ"), ("六十", "ろくじゅー"),
        ("六十", "ろくじゅう"), ("七十", "ななじゅっ"),
        ("七十", "ななじゅー"), ("七十", "ななじゅう"),
        ("八十", "はちじゅっ"), ("八十", "はちじゅー"),
        ("八十", "はちじゅう"), ("九十", "きゅーじゅっ"),
        ("九十", "きゅーじゅー"), ("九十", "きゅーじゅう"),

        // We prefer the えぬえちけー pron for NHK
        ("NHK", "えぬえいちけー"),

        // Prefer separate "." and "com" for consistent segmentation.
        (".com", "どっとこむ"),

        // Discriminatory reading.
        ("聾話", "つんぼばなし"),
    ];

    public static void LoadUnidicDictionary(string filename, PronType pronType, TextDictionary textDictionary,
                                            PronAlignerData? pronAlignerData = null)
    {
        if (pronType != PronType.Readings && pronAlignerData == null)
        {
            throw Status.InvalidArgument("PronAlignerData is required when pron_type is not kReadings");
        }
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(filename);

        static bool IsSpace(string[] w) => w[4] == "記号" && w[5] == "空白";

        static bool IsSymbol(string[] w) => w[4] == "補助記号";

        // Removes noisy entries.
        static bool IsInvalid(Token token) =>
            InvalidUnidicSurfaces.Contains(token.Surface) ||
            InvalidUnidicSurfaceProns.Contains((token.Surface, token.PronParts[0].Pron));

        var pronReplacements = new Dictionary<(string, string), string>
        {
            // {{surface, pron}, replacement pron}
            [("あっー", "あっ")] = "あーっ",
            [("ずっーと", "ずっーと")] = "ずーっと",
            [("みゅ", "みゆ")] = "みゅ",
            [("チツエロ", "ちっえろ")] = "ちつえろ",
            [("ふわふわふわっー", "ふわふわふわっー")] = "ふわふわふわーっ",
            [("率いる", "ひきーる")] = "ひきいる",
            [("way", "うえー")] = "うぇー",
            [("いゝ", "いゝ")] = pronType == PronType.Prons ? "いー" : "いい",
            [("ヷティカン", "ヷてぃかん")] = "ばてぃかん",
            [("チェコスロヷキア", "ちぇこすろヷきあ")] = "ちぇこすろばきあ",
            [("キシモト", "いーりー")] = "きしもと",
            // Kana elongation
            [("アクティビティ", "あくてぃびてぃ")] = "あくてぃびてぃー",
            [("アクティヴィティ", "あくてぃびてぃ")] = "あくてぃびてぃー",
            [("アメニティ", "あめにてぃ")] = "あめにてぃー",
            // Not elongated in the dictionary:
            [("むさぼり食う", "むさぼりくう")] = pronType == PronType.Prons ? "むさぼりくー" : "むさぼりくう",
        };

        var imported = new HashSet<ByteString>();
        while (input.ReadLine(out string line))
        {
            line = line.TrimEnd('\r');
            string[] w = CsvParser.ParseLine(line).FieldStrings();
            Status.RetCheck(w.Length >= 33, $"w.size() >= 33 ({w.Length} vs. 33)");

            if (IsSpace(w)) continue;

            string surface = w[0];                              // 東京
            string reading = JapaneseUtil.ToHiragana(w[24]);  // とうきょう
            string pron = JapaneseUtil.ToHiragana(w[13]);     // とーきょー
            string pos = w[4];                                  // 名詞

            // In Japanese Braille, the う verb ending is not elongated.
            // For such verbs, replace the final ー from `precise_pron` with う.
            if (pronType == PronType.Tenji && pos == "動詞" && w[9].EndsWith("-ウ音便", StringComparison.Ordinal) &&
                reading.EndsWith('う') && pron.EndsWith('ー'))
            {
                pron = pron[..^1] + "う";
            }

            var token = new Token();
            if (!InitializeToken(surface, reading, pron, pronType, token, pronAlignerData)) continue;
            NormalizeDictionarySurface(token);
            Token.Types.PronPart pronPart = token.PronParts[0];

            // We keep entries with "*" (unknown) prons as they may help segmentation
            // of other words. Segmentation is important as it affects pitch accent
            // assignment.

            // We skip Japanese surfaces with unknown prons, because most of the time
            // we can pronounce them (perhaps with a different segmentation), so
            // we don't want Mecari to ever choose "*" here.
            //
            // We also remove Japanese "symbol" POS entries, as they are redundant
            // or have invalid prons (e.g. ぁ, ヿ).
            //
            // Single code point "*" entries have no effect on segmentation, so we
            // remove them as well.
            if (IsSymbol(w)) continue;
            if (pronPart.Pron == "*" &&
                (ContainsJapaneseCharacters(token.Surface) || IsSingleCodePoint(token.Surface)))
            {
                continue;
            }

            // Surfaces with both * and non-* prons will have their * prons removed
            // later (in `Dictionary::Build`).

            {
                var atype = new SortedSet<int>();
                int moras = JapaneseMoras.LengthInMora(pronPart.Pron);
                foreach (string v in w[28].Split(','))
                {
                    if (SimpleAtoi(v, out int type)) atype.Add(type);
                }

                foreach (int n in atype)
                {
                    if (n > moras)
                    {
                        // if lex_accent_type already has 'moras', assign both
                        // moras and moras - 1.
                        if (moras >= 2 && atype.Contains(moras)) pronPart.LexAccentType.Add(unchecked((uint)(moras - 1)));
                        pronPart.LexAccentType.Add(unchecked((uint)moras));
                    }
                    else
                    {
                        pronPart.LexAccentType.Add(unchecked((uint)n));
                    }
                }

                ProtoUtil.SortAndUnique(pronPart.LexAccentType);
            }

            Status.RetCheck(InitializeCost(w[1], w[2], w[3], token), "InitializeCost(w[1], w[2], w[3], &token)");

            if (IsInvalid(token)) continue;

            if (token.PronParts.Count == 1)
            {
                if (pronReplacements.TryGetValue((token.Surface, token.PronParts[0].Pron), out string? replacement))
                {
                    token.PronParts[0].Pron = replacement;
                }

                if (token.Surface == "数多く" &&
                    token.PronParts[0].Pron == (pronType == PronType.Prons ? "かずおーく" : "かずおおく"))
                {
                    // Unidic has 3 here but 1 is correct.
                    token.PronParts[0].LexAccentType.Clear();
                    token.PronParts[0].LexAccentType.Add(1);
                }

                // Set the spelling for single digit entries.
                if (token.Surface.Length == 1 && char.IsAsciiDigit(token.Surface[0]))
                {
                    token.PronParts[0].Spelling = GetDigitSpelling(token.PronParts[0].Pron, token.Surface[0] - '0');
                }
            }

            // Save Unidic ID in summary.
            token.Summary = UnidicKey(w);
            token.Pos = w[4] + "," + w[5] + "," + w[6] + "," + w[7] + "," + w[8] + "," + w[9];

            ByteString serializedToken = token.ToByteString();
            if (!imported.Add(serializedToken)) continue;
            textDictionary.Entries.Add(token);
        }

        if (pronType == PronType.Prons)
        {
            ReplaceSayIuWithYuu(textDictionary);
        }
    }

    // C++ `token.surface().size() == FirstUtf8CodePointLen(token.surface())`.
    private static bool IsSingleCodePoint(string surface)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(surface);
        return bytes.Length != 0 && bytes.Length == Utf8Decode.FirstUtf8CodePointLen(bytes);
    }

    public static void LoadNeologdDictionary(string filename, PronType pronType, TextDictionary textDictionary,
                                             PronAlignerData? pronAlignerData = null)
    {
        if (pronType != PronType.Readings && pronAlignerData == null)
        {
            throw Status.InvalidArgument("PronAlignerData is required when pron_type is not kReadings");
        }
        List<string> files = Io.GetFilenames(filename);

        foreach (string fn in files)
        {
            Console.Error.WriteLine("Loading " + fn);
            using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(fn);

            while (input.ReadLine(out string line))
            {
                string[] w = CsvParser.ParseLine(line).FieldStrings();

                string surface = w[0];
                string pron = w[11];

                var token = new Token();
                Status.RetCheck(InitializeToken(surface, pron, "", pronType, token, pronAlignerData),
                                "InitializeToken(surface, pron, \"\", pron_type, &token, pron_aligner_data)");
                NormalizeDictionarySurface(token);
                Token.Types.PronPart pronPart = token.PronParts[0];
                if (!IsValidPron(pronPart.Pron))
                {
                    Console.Error.WriteLine("WARNING: Invalid pron. skipped:\n" + TextprotoPrintToken(token));
                    continue;
                }

                Status.RetCheck(InitializeCost(w[1], w[2], w[3], token), "InitializeCost(w[1], w[2], w[3], &token)");

                // Is it required?
                token.Surface = token.Surface.Replace("・", "");
                pronPart.Pron = pronPart.Pron.Replace("・", "");

                token.Pos = w[4] + "," + w[5] + "," + w[6] + "," + w[7];
                token.Summary = "neologd:" + surface + ":" + pron;

                Status.RetCheck(token.Surface.Length != 0, "!token.surface().empty()");

                textDictionary.Entries.Add(token);
            }
        }
    }

    private static string TextprotoPrintToken(Token token) => Subako.Nlp.Textproto.TextprotoPrint.Utf8TextProto(token);

    public static void LoadBccwjCorpus(string filename, TextDictionary unidicDictionary,
                                       TrainingCorpus trainingCorpus, bool singletonNounOnly = false,
                                       PronType pronType = PronType.Prons, PronAlignerData? pronAlignerData = null)
    {
        if (pronType != PronType.Readings && pronAlignerData == null)
        {
            throw Status.InvalidArgument("PronAlignerData is required when pron_type is not kReadings");
        }
        // C++ btree_map (bytewise key order) of (cost, const Token*) pairs. The
        // pointer tie-break is replaced by the entry index.
        var corpusDic = new SortedDictionary<string, List<(int Cost, int Index)>>(Utf8StringComparer.Instance);
        var id2entry = new Dictionary<string, Token>();

        for (int i = 0; i < unidicDictionary.Entries.Count; ++i)
        {
            Token token = unidicDictionary.Entries[i];
            Status.RetCheck(token.Summary.Length != 0, "!token.summary().empty()");
            Status.RetCheck(token.Pos.Length != 0, "!token.pos().empty()");
            id2entry[token.Summary] = token;
            if (token.Pos.StartsWith("名詞,", StringComparison.Ordinal))
            {
                if (!corpusDic.TryGetValue(token.Surface, out var list)) corpusDic[token.Surface] = list = [];
                list.Add((token.Cost, i));
            }
        }

        var corpus = new List<string[]>();
        Io.ReadTextOrXzFileLines(filename, line =>
        {
            if (line.Length != 0) corpus.Add(line.Split('\t'));
        });

        static bool IsSpace(string[] w) => w[15] == "記号" && w[16] == "空白";

        static bool IsSymbol(string[] w) => w[15] == "補助記号";

        static void Rewrite(Token token)
        {
            Token.Types.PronPart pronPart = token.PronParts[0];
            if (token.Surface == "私" && pronPart.Pron == "わたくし") pronPart.Pron = "わたし";
            if (token.Surface == "日本" && pronPart.Pron == "にっぽん") pronPart.Pron = "にほん";
            if (token.Surface == "kWh" && pronPart.Pron == "きろわっとあわー") pronPart.Pron = "きろわっとじ";
        }

        int begin = 0;
        AnnotatedSentence? sentence = null;
        var foundInCorpus = new HashSet<string>();
        while (begin < corpus.Count)
        {
            bool isBos = corpus[begin][9] == "B";

            if (isBos)
            {
                if (sentence == null || sentence.Tokens.Count > 0)
                {
                    sentence = new AnnotatedSentence();
                    trainingCorpus.Sentences.Add(sentence);
                }
                while (begin < corpus.Count)
                {
                    if (!IsSpace(corpus[begin])) break;
                    ++begin;
                }
            }

            if (IsSpace(corpus[begin]))
            {
                ++begin;
                continue;
            }

            string[] w = corpus[begin];

            Status.RetCheck(SimpleAtoi(w[2], out int cbegin), "absl::SimpleAtoi(w[2], &cbegin)");

            int end = begin;
            while (end + 1 < corpus.Count)
            {
                Status.RetCheck(SimpleAtoi(corpus[end + 1][2], out int cbegin2),
                                "absl::SimpleAtoi(corpus[end + 1][2], &cbegin2)");
                if (cbegin2 != cbegin) break;
                ++end;
            }

            var token = new Token();
            if (begin != end)
            {
                Status.RetCheck(InitializeToken(corpus[begin][23], "*", "", pronType, token, pronAlignerData),
                                "InitializeToken(corpus[begin][23], \"*\", ...)");
            }
            else
            {
                if (id2entry.TryGetValue(BccwjKey(w), out Token? entry))
                {
                    token = entry.Clone();
                }
                else
                {
                    Status.RetCheck(InitializeToken(w[23], w[24], "", pronType, token, pronAlignerData),
                                    "InitializeToken(w[23], w[24], ...)");
                }
            }
            Token.Types.PronPart pronPart = token.PronParts[0];

            if (IsSymbol(w)) pronPart.Pron = "*";

            if (!isBos && begin > 0 && IsSpace(corpus[begin - 1]))
            {
                token.HasPrecedingSpace = true;
            }

            Rewrite(token);
            // C++ dereferences a null `sentence` if the corpus does not start
            // with a BOS line.
            if (token.Surface.Length != 0) sentence!.Tokens.Add(token);

            foundInCorpus.Add(token.Surface);
            begin = end + 1;
        }

        if (singletonNounOnly) trainingCorpus.Sentences.Clear();

        foreach (var (surface, entries) in corpusDic)
        {
            if (foundInCorpus.Contains(surface)) continue;
            entries.Sort();
            Token outToken = unidicDictionary.Entries[entries[0].Index].Clone();
            var outSentence = new AnnotatedSentence();
            outSentence.Tokens.Add(outToken);
            trainingCorpus.Sentences.Add(outSentence);
            Rewrite(outToken);
            outToken.Summary = "UNIDIC_NOUN_SINGLETON";
            outToken.Eos = true;

            // Clear Mecab attributes:
            outToken.Pos = "";
            outToken.Cost = 0;
            outToken.Lid = 0;
            outToken.Rid = 0;
        }
    }
}
