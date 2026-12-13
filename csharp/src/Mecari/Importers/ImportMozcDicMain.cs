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


// C# port of the library logic of mecari/importers/import_mozc_dic_main.cc.
//
// The C++ fiber bundles are Parallel.For loops (results are stored by index,
// so the output does not depend on scheduling). LOG(INFO) goes to
// Console.Error. C++ `absl::flat_hash_map` iteration over the compound
// examples is followed by a sort on the (unique) surface, so the output order
// is deterministic.

using System.Text;
using Google.FlatBuffers;
using Mecari.CounterSuffix;
using Mecari.Deps.Abseil;
using Utf8StringComparer = Mecari.ForeignScript.ForeignToKana.Utf8StringComparer;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.MecabMozc;
using Mecari.Semiotic;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Unicode;
using Fbs = global::mecari;
using FbCounterSuffix = global::mecari.counter_suffix;

namespace Mecari.Importers;

public static class ImportMozcDicMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--base_dictionary</c>: base dictionary file(s). (Unidic)</summary>
        public string BaseDictionary { get; init; } = "";

        /// <summary>
        /// <c>--mozc_dictionary_ltsv</c>: Path to the mozc dictionary in LTSV
        /// format with readings, pronunciations, and lexical accents.
        /// </summary>
        public string MozcDictionaryLtsv { get; init; } = "";

        /// <summary>
        /// <c>--mozc_connection_single_column_txt</c>: Path to the
        /// connection_single_column.txt file with transition costs.
        /// </summary>
        public string MozcConnectionSingleColumnTxt { get; init; } = "";

        /// <summary><c>--output</c>: output mecari text dictionary file.</summary>
        public string Output { get; init; } = "";

        /// <summary><c>--output_corpus</c>: training corpus of singleton mozc dictionary entries.</summary>
        public string OutputCorpus { get; init; } = "";

        /// <summary>
        /// <c>--min_compound_length</c>: The minimum word length to consider it
        /// as a potential compound. Entries below this length are always
        /// imported as single words.
        /// </summary>
        public int MinCompoundLength { get; init; } = 1;

        /// <summary><c>--pron_type</c>: Pronunciation type: prons, readings, or tenji</summary>
        public PronType PronType { get; init; } = PronType.Prons;

        /// <summary><c>--japanese_suffix_word_verbalizer_data_path</c> (japanese_populator_resources_flags).</summary>
        public string JapaneseSuffixWordVerbalizerDataPath { get; init; } =
            JapanesePopulatorResourcesFlags.JapaneseSuffixWordVerbalizerDataPath;

        /// <summary><c>--japanese_monetary_data_path</c> (japanese_populator_resources_flags).</summary>
        public string JapaneseMonetaryDataPath { get; init; } = JapanesePopulatorResourcesFlags.JapaneseMonetaryDataPath;

        /// <summary><c>--japanese_time_zone_data_path</c> (linked flag; unused by this tool).</summary>
        public string JapaneseTimeZoneDataPath { get; init; } = JapanesePopulatorResourcesFlags.JapaneseTimeZoneDataPath;

        /// <summary><c>--foreign_to_kana_model_path</c> (linked flag; unused by this tool).</summary>
        public string ForeignToKanaModelPath { get; init; } = JapanesePopulatorResourcesFlags.ForeignToKanaModelPath;
    }

    // surface length -> token mapping.
    private sealed class DictionaryLengthMap
    {
        private readonly List<List<Token>> _data = [];

        public void Add(int len, Token entry)
        {
            while (_data.Count < len) _data.Add([]);
            _data[len - 1].Add(entry);
        }

        public List<Token> Get(int len) => _data[len - 1];

        public int MaxLength => _data.Count;
    }

    private static JapaneseLexiconSurfaceFilter MaxLengthEntryFilter(int maxSurfaceLen) =>
        surface => surface.Length <= maxSurfaceLen || Utf8Decode.Utf8StrLen(surface) <= maxSurfaceLen;

    // C++ `JapaneseAnalyzerPopulatorOnly<JapaneseLatticeMecab>`: finds a path
    // preferring longer nodes (constant -1 transition score).
    private sealed class PopulatorOnlyMecabAnalyzer(JapaneseLatticePopulatorResources resources)
        : BaseJapaneseAnalyzer<JapaneseLatticeMecab, JapaneseNodeMecab, JapaneseSubNodeMecab>(resources)
    {
        public override List<JapaneseNodeMecab> FindBestPath(JapaneseLatticeMecab lattice) =>
            TextLatticeViterbiDecoder<JapaneseNodeMecab>.Decode(lattice, default(MinusOneScorer));

        private readonly struct MinusOneScorer : ITextLatticeScorer<JapaneseNodeMecab>
        {
            public float Score(JapaneseNodeMecab lnode, JapaneseNodeMecab rnode) => -1;
        }
    }

    // Class to make dummy analyzer from text dictionary.
    // This analyzer is only used to find the aligment.
    private sealed class AnalyzerBuilder
    {
        private int _dictionarySize;
        private readonly JapaneseDictionaryBuilder _dictionaryBuilder = new(populateMecabContextInfo: true);
        private readonly PronType _pronType;

        // Analyzer resources:
        private readonly SuffixWordVerbalizer _suffixWordVerbalizer;
        private readonly JapaneseMonetaryData _monetaryData;

        public AnalyzerBuilder(Options options)
        {
            _pronType = options.PronType;
            byte[] suffixWordVerbalizerData =
                Filesystem.GetBinaryContents(options.JapaneseSuffixWordVerbalizerDataPath);
            _suffixWordVerbalizer = new SuffixWordVerbalizer(
                FbCounterSuffix.SuffixWordVerbalizerData.GetRootAsSuffixWordVerbalizerData(
                    new ByteBuffer(suffixWordVerbalizerData)));
            byte[] monetaryDataBuffer = Filesystem.GetBinaryContents(options.JapaneseMonetaryDataPath);
            _monetaryData = new JapaneseMonetaryData(
                Fbs.JapaneseMonetaryDataBuffer.GetRootAsJapaneseMonetaryDataBuffer(new ByteBuffer(monetaryDataBuffer)));
            _suffixWordVerbalizer.CheckStatus();
        }

        public PopulatorOnlyMecabAnalyzer Build(int maxSurfaceLen)
        {
            Console.Error.WriteLine("Building new Analyzer from " + _dictionarySize + " entries.");
            var fbb = new FlatBufferBuilder(1024);
            fbb.Finish(_dictionaryBuilder.Build(fbb, MaxLengthEntryFilter(maxSurfaceLen)).Value);
            HamlexJapaneseLexicon dictionary = HamlexJapaneseLexicon.From(fbb.SizedByteArray());
            return new PopulatorOnlyMecabAnalyzer(new JapaneseLatticePopulatorResources(
                Dictionary: dictionary, SuffixWordVerbalizer: _suffixWordVerbalizer, MonetaryData: _monetaryData,
                TimeZoneData: null, JapaneseTransliterator: null, PronType: _pronType));
        }

        public void AddDictionaryEntry(Token token)
        {
            ++_dictionarySize;
            _dictionaryBuilder.Add(token);
        }
    }

    private readonly record struct NodeInfo(string Surface, string Pron, bool HasRid, bool HasSemioticType,
                                            bool IsUnk);

    private sealed class Aligner(PopulatorOnlyMecabAnalyzer analyzer, List<Token> entries)
    {
        public (Token Entry, List<NodeInfo> Path)[] AlignAll()
        {
            var results = new (Token, List<NodeInfo>)[entries.Count];
            Parallel.For(0, entries.Count, i => results[i] = (entries[i], Align(entries[i])));
            return results;
        }

        public HamlexJapaneseLexicon Dictionary => analyzer.Dictionary;

        private List<NodeInfo> Align(Token entry)
        {
            var lattice = new JapaneseLatticeMecab();
            lattice.AnnotationInsertedAllowed = false;
            var sentence = new AnnotatedSentence();
            Token added = entry.Clone();
            sentence.Tokens.Add(added);
            added.TokenType = Token.Types.TokenType.Compound;
            added.Eos = true;
            analyzer.PopulateNodes(sentence, lattice, unknownTokens: null, diagnostics: null);
            List<JapaneseNodeMecab> path = analyzer.FindBestPath(lattice);
            var result = new List<NodeInfo>(path.Count);
            foreach (JapaneseNodeMecab node in path) result.Add(ExtractNodeInfo(node));
            return result;
        }

        private static NodeInfo ExtractNodeInfo(JapaneseNodeMecab node) =>
            new(Surface: Encoding.UTF8.GetString(node.Surface.Span),
                Pron: Encoding.UTF8.GetString(node.ConcatPron()),
                HasRid: node.Rid != 0,
                HasSemioticType: node.HasSemioticType,
                IsUnk: node.HasAttribute(JapaneseNodeAttribute.UnkNode));
    }

    // Case-fold ALL CAPS and Capitalized entries.
    // Mozc dictionary contains lots of regular words (not abbreviations or
    // acronyms) as all-caps or capitalized.
    internal static Token? MaybeCaseFold(Token entry)
    {
        byte[] surface = Encoding.UTF8.GetBytes(entry.Surface);
        if (!Util.IsCaseSensitive(surface)) return null;

        byte[]? folded = TryFoldCase(surface);
        if (folded == null) return null;

        if (Util.IsAllCaps(surface))
        {
            Token result = entry.Clone();
            result.Surface = Encoding.UTF8.GetString(folded);
            return result;
        }

        // Capitalized:
        ReadOnlySpan<byte> folded0 = Utf8Decode.UnsafeFirstUtf8CodePointSlice(folded);
        ReadOnlySpan<byte> surface0 = Utf8Decode.UnsafeFirstUtf8CodePointSlice(surface);
        bool isCapitalized = false;
        if (!folded0.SequenceEqual(surface0))
        {
            byte[]? foldedSurface0 = TryFoldCase(surface0);
            isCapitalized = foldedSurface0 != null && folded0.SequenceEqual(foldedSurface0) &&
                            folded.AsSpan(folded0.Length).SequenceEqual(surface.AsSpan(surface0.Length));
        }
        if (isCapitalized)
        {
            Token result = entry.Clone();
            result.Surface = Encoding.UTF8.GetString(folded);
            return result;
        }

        return null;
    }

    private static byte[]? TryFoldCase(ReadOnlySpan<byte> text)
    {
        try
        {
            return Utf8CaseFolding.Utf8FoldCase(text);
        }
        catch (StatusException)
        {
            return null;
        }
    }

    internal static void TweakEntries(TextDictionary outputDictionary)
    {
        var dict = new Dictionary<string, List<Token>>();
        foreach (Token token in outputDictionary.Entries)
        {
            token.Cost = (int)Math.Clamp((long)token.Cost, short.MinValue + 1, short.MaxValue);
            if (!dict.TryGetValue(token.Surface, out var list)) dict[token.Surface] = list = [];
            list.Add(token);
        }

        List<Token> Tokens(string surface) => dict.TryGetValue(surface, out var list) ? list : [];

        // Keep iPad/Pod/etc together.
        foreach (string surface in new[] { "iPad", "iPod", "iOS", "iTunes" })
        {
            foreach (Token token in Tokens(surface)) token.Cost = -32767;
        }

        void ForcePron(string surface, string pron, uint lexAccentType, int cost)
        {
            foreach (Token token in Tokens(surface))
            {
                Token.Types.PronPart firstPart = token.PronParts[0];
                firstPart.Pron = pron;
                firstPart.LexAccentType.Clear();
                firstPart.LexAccentType.Add(lexAccentType);
                token.Cost = cost;
            }
        }

        ForcePron("iPhone", "あいふぉん", 1, -32767);
        ForcePron("iMac", "あいまっく", 3, -32767);
    }

    private static readonly HashSet<(string, string)> Allowed =
    [
        // Foreign script words:
        ("klein", "くらいん"),
        ("maker", "めーかー"),
        ("MARKETS", "まーけっつ"),
        ("penalty", "ぺなるてぃー"),
        ("pump", "ぱんぷ"),  // DA PUMP (band)
        ("reference", "れふぁれんす"),
        ("rush", "らっしゅ"),
        ("salle", "さーる"),
        ("salt", "そると"),

        // Katakana words (for better segmentation):
        ("アリマ", "ありま"),
        ("シャア", "しゃー"),
        ("シャア", "しゃあ"),

        // These words are mostly named entities:
        ("賢", "さとし"),  // 貴源治 賢
        ("匠", "しょー"),
        ("匠", "しょう"),
        ("匠真", "しょーま"),  // for better segmentation
        ("匠真", "しょうま"),
        ("匠馬", "しょーま"),
        ("匠馬", "しょうま"),
        ("直通", "なおみち"),  // 野々村 直通
        ("真珠", "まじゅ"),    // 小沢 真珠
        ("荒井", "まじゅ"),    // 荒井麻珠
        ("余田", "はぐり"),
        ("利倉", "とくら"),
        ("南平", "なんぺー"),
        ("南平", "なんぺい"),
        ("柔整", "じゅーせー"),
        ("柔整", "じゅうせい"),
        ("決斗", "けっとー"),
        ("決斗", "けっとう"),
        ("聖心", "みこころ"),
        ("船隠", "ふなかくし"),
        ("船隠", "ふながくし"),
        ("阿木", "あき"),  // e.g. 阿木 燿子
    ];

    // Whether this entry is explicitly allowed.
    // Explicitly allowed entries are always added to the dictionary,
    // even if they're not in Mozc N-best or do not match other filters.
    //
    // NB: ASCII entries have been de-capitalized by this point when loading the
    // dictionary in `NormalizeDictionarySurface`.
    internal static bool IsExplicitlyAllowed(string surface, string pron) => Allowed.Contains((surface, pron));

    // Tries to split an unalignable compound of length 4 or 5 into 2 parts:
    // a known part and an unknown part.
    //
    // If successful, adds the unknown part to the dictionary, and adds a compound
    // training example.
    //
    // Such compounds are common entries for person names.
    private static bool TrySplitCompound(Token entry, HamlexJapaneseLexicon dictionary, AnalyzerBuilder builder,
                                         TextDictionary outputDictionary, HashSet<string> dupOutToken,
                                         TrainingCorpus outputCorpus)
    {
        if (entry.PronParts.Count != 2) return false;
        // C++ `absl::ascii_isascii(entry->surface()[0])` ('\0' for an empty surface).
        if (entry.Surface.Length == 0 || entry.Surface[0] < 0x80) return false;
        var text = new Text();
        text.Set(Encoding.UTF8.GetBytes(entry.Surface));
        int len = text.Size;
        if (len != 4 && len != 5) return false;

        bool TrySplit(int splitLen)
        {
            var newEntry = new Token();
            string prefix = Encoding.UTF8.GetString(text.Utf8Slice(0, splitLen).Span);
            string suffix = Encoding.UTF8.GetString(text.Utf8Slice(splitLen, len).Span);
            if (dictionary.Contains(prefix, entry.PronParts[0].Pron))
            {
                newEntry.Surface = suffix;
                newEntry.PronParts.Add(entry.PronParts[1].Clone());
                if (entry.ReadingParts.Count != 0) newEntry.ReadingParts.Add(entry.ReadingParts[1].Clone());
            }
            else if (dictionary.Contains(suffix, entry.PronParts[1].Pron))
            {
                newEntry.Surface = prefix;
                newEntry.PronParts.Add(entry.PronParts[0].Clone());
                if (entry.ReadingParts.Count != 0) newEntry.ReadingParts.Add(entry.ReadingParts[0].Clone());
            }
            else
            {
                return false;
            }
            if (dupOutToken.Add(Import.GetTokenKey(newEntry)))
            {
                builder.AddDictionaryEntry(newEntry);
                outputDictionary.Entries.Add(newEntry);
                Console.Error.WriteLine(
                    "Extracted " + newEntry.Surface + "{" +
                    CorpusToLtsv.ToString(newEntry.PronParts, CorpusToLtsv.MCorpusSentenceFlags) + "} from " +
                    entry.Surface + "{" + CorpusToLtsv.ToString(entry.PronParts, CorpusToLtsv.MCorpusSentenceFlags) +
                    "}");
            }
            var token = new Token { Surface = entry.Surface };
            foreach (Token.Types.PronPart part in entry.PronParts) token.PronParts.Add(part.Clone());
            token.TokenType = Token.Types.TokenType.Compound;
            token.Summary = "mozc:autosplit";
            token.Eos = true;
            var sentence = new AnnotatedSentence();
            sentence.Tokens.Add(token);
            outputCorpus.Sentences.Add(sentence);
            return true;
        }

        if (len == 5) return TrySplit(3) || TrySplit(2) || TrySplit(1) || TrySplit(4);
        // len == 4
        return TrySplit(2) || TrySplit(1) || TrySplit(3);
    }

    // NB: ASCII entries have been de-capitalized by this point when loading the
    // dictionary in `NormalizeDictionarySurface`.
    private static readonly HashSet<(string, string)> Excluded =
    [
        // Exclude some archaic/rare forms that would otherwise become
        // training
        // examples without context.
        ("五月五日", "さつきいつか"),
        ("三月十日", "みつきとーか"),
        ("三月十日", "みつきとおか"),
        ("十月九日", "とつきここのか"),
        ("メダル数", "めだるす"),

        // 岩美町 -- いわみちょう is the correct pronunciation
        // https://ja.wikipedia.org/wiki/%E5%B2%A9%E7%BE%8E%E7%94%BA
        ("岩美町", "いわみまち"),

        // まだまだ should always be 2 tokens, so that the correct
        // pitch accents can be assigned: ^ま!だ ^ま!だ
        ("まだまだ", "まだまだ"),

        // This is a correct pronunciation but we prefer じっぱ or じゅっぱ.
        ("十羽", "じゅーわ"),
        ("十羽", "じゅうわ"),

        // We prefer えぬえちけー
        ("NHK", "えぬえいちけー"),
        ("NHK", "えぬえっちけー"),
        ("NHKラジオ", "えぬえいちけーらじお"),

        // Not longvowelized correctly
        ("聖☆おにいさん", "せいんとおにいさん"),
        ("関ジャニ∞", "かんじゃにえいと"),

        // This is a Japanese composer's name:
        // 宮崎道 みやざきみち https://ja.wikipedia.org/wiki/宮崎道_(作曲家)
        //
        // However, without context, this can also be the name of a highway:
        // 宮崎道 みやざきどー https://ja.wikipedia.org/wiki/宮崎自動車道
        //
        // Without context, we prefer the highway name, so we exclude the
        // composer name here.
        ("宮崎道", "みやざきみち"),

        // We prefer えーぽんど
        ("英ポンド", "いぎりすぽんど"),

        // We prefer きろわっとじ over きろわっとあわー
        ("kWとkWh", "きろわっとときろわっとあわー"),

        // Prefer うぇーぶ (from UniDic) over うえーぶ
        ("WAVE", "うえーぶ"),
        ("wave", "うえーぶ"),
        ("J-WAVE", "じぇーうえーぶ"),

        // entry: Prefer えんとりー from UniDic over えんとり
        ("WAVE", "えんとり"),

        // Prefer "SSD" rather than "Solid State Drive".
        ("SSD", "そりっどすてーとどらいぶ"),

        // Prefer unabbreviated えあびーあんどびー
        ("Airbnb", "えあびー"),

        // Prefer こすとこ_0
        ("costco", "かすこ"),
        ("costco", "こすこ"),
        ("COSTCO", "こすとこ"),

        // Date pronunciations                // preferred
        ("四月八日", "しがつはちにち"),          // しがつ よーか
        ("十一月九日", "じゅーいちがつくにち"),  // じゅーいちがつ ここのか
        ("十一月九日", "じゅういちがつくにち"),

        // These are all compounds 菅原 + 町.
        // We prefer the more common すがはらちょー
        ("菅原町", "すがはらまち"),
        ("菅原町", "すがわらまち"),
        ("菅原町", "すがわらちょー"),

        // We prefer あっぷる てぃーびー
        ("AppleTV", "あっぷるてれび"),

        // Exclude some wrong or less common prons.
        ("日", "ひび"),
        ("江田駅", "こーだえき"),        // correct: えだえき
        ("近田雄一", "こんだゆーいち"),  // more common: ちかだゆーいち
        ("佐川町", "さがわまち"),        // correct: さかわちょー
        ("北栄町", "ほくえーまち"),      // correct: ほくえーちょー
        ("その人は昔", "こころのすてれおそのひとはむかしとうきょうのそらのしたで"),
        ("ALEX", "あれく"),
        ("alex", "あれく"),
        ("audacious", "おーでぃしゃす"),
        ("alors", "からーず"),
        ("bag", "ぶらっく"),
        ("bing", "びーいんぐ"),
        ("CASCAVEL", "かすかゔぇう"),  // correct: かすかゔぇる
        ("cascavel", "かすかゔぇう"),
        ("chole", "えこーる"),
        ("debugging", "でばっぐ"),
        ("FFFFF", "えふふぁいぶ"),
        ("files", "ふぁいる"),
        ("giant", "じゃいあんつ"),  // correct: じゃいあんと
        ("GION", "じおん"),
        ("gion", "じおん"),
        ("HAMA", "はんま"),
        ("hama", "はんま"),
        ("ITS", "あいてぃえす"),  // correct: あいてぃーえす
        ("jully", "じゅりー"),    // correct: じゅりー
        ("KLEIN", "くれーん"),
        ("klein", "くれーん"),
        ("Manuals", "まにゅある"),
        ("maker", "まーかー"),
        ("markets", "まーけっと"),
        ("modernization", "もだないぜーしょん"),  // もだにぜーしょん for the en-US spelling.
        ("naver", "ねーばー"),   // https://ja.wikipedia.org/wiki/naver
        ("narcissu", "なるきっそす"),
        ("PCAP", "きゃっぷ"),
        ("REFERENCE", "りふぁれんす"),
        ("reference", "りふぁれんす"),
        ("references", "りふぁれんす"),
        ("RIGHT", "りーる"),
        ("RRR", "あーる"),
        ("right", "りーる"),
        ("rush", "りらっしゅ"),
        ("salle", "さる"),
        ("SALT", "せーる"),
        ("specifications", "さいず"),
        ("TTT", "てぃー"),
        ("ttt", "てぃー"),
        ("tttttan", "たん"),
        ("verbatim", "ばーべーたむ"),
        ("wechat", "うぃちゃっと"),
        ("WeChat", "うぃちゃっと"),
        ("XX", "えっくす"),
        ("yuko", "ゆーこ"),
        ("オスマン朝", "おすまんとも"),
        ("ポルトガル領インド", "または"),
        ("ハレ晴レユカイ", "はれはれれゆかい"),
        ("西11号北", "にしじっいちごーきた"),
        ("西11号北", "にしじっいちごうきた"),
        ("富士山本宮浅間大社", "ぐじさんほんぐせんげんたいしゃ"),
        ("三洋テクノソリューションズ鳥取", "さんよーでんきかぶしきかいしゃ"),
        ("三洋テクノソリューションズ鳥取", "さんようでんきかぶしきかいしゃ"),
        ("鯨偶蹄目", "くじらぐーてーもくげーぐーてーもく"),
        ("鯨偶蹄目", "くじらぐうていもくげいぐうていもく"),
        ("選挙人", "せんきょじん"),
        ("東口順昭", "ひがしぐちじゅんしょー"),
        ("東口順昭", "ひがしぐちじゅんしょう"),
        ("クルマ好き", "くるますき"),
        ("東横店", "ひがしよこてん"),
        ("空が青い", "そらがおい"),
        ("駅前通", "えきまえどー"),  // causes bad tokenization of 駅前通り
        ("駅前通", "えきまえどお"),
        ("松屋町筋", "まっちゃまちすじ"),  // correct: まつやまちすじ
    ];

    internal static bool IsValidEntry(Token entry, HashSet<string> dupToken)
    {
        if (dupToken.Contains(Import.GetTokenKey(entry))) return false;

        string concatenatedPron = Import.ConcatProns(entry);
        if (IsExplicitlyAllowed(entry.Surface, concatenatedPron)) return true;

        // Mozc contains entries with invalid pronunciations. Skip them.
        if (!JapaneseUtil.IsValidPron(concatenatedPron)) return false;

        // Mozc contains lots of foreign word compounds with spaces. Skip them.
        // if (absl::StrContains(entry.surface(), " ")) return false;

        // Mozc contains lots of noisy Kana entries that are not common words.
        if (JapaneseUtil.IsKana(entry.Surface)) return false;

        // Remove potentially noisy candidates.
        // Mozc dic has entries where surface has no "株式会社" while
        // pron has "かぶしき[がか]いしゃ".
        if ((concatenatedPron.Contains("かぶしきがいしゃ", StringComparison.Ordinal) ||
             concatenatedPron.Contains("かぶしきかいしゃ", StringComparison.Ordinal)) &&
            entry.Surface.Contains("株式会社", StringComparison.Ordinal))
        {
            return false;
        }

        if (Excluded.Contains((entry.Surface, concatenatedPron))) return false;

        return true;
    }

    /// <summary>
    /// The import (C++ <c>Run()</c> without the file output): returns the output
    /// dictionary and the training corpus.
    /// </summary>
    public static (TextDictionary Dictionary, TrainingCorpus Corpus) ImportMozcDictionary(Options options)
    {
        TextDictionary baseDictionary = Io.LoadTextDictionaryFromFile(options.BaseDictionary);

        TextDictionary mozcDictionary = Io.LoadTextDictionaryFromFile(options.MozcDictionaryLtsv);

        if (options.PronType == PronType.Prons)
        {
            Import.ReplaceSayIuWithYuu(mozcDictionary);
        }

        TransitionMatrix transitionMatrix;
        {
            var fbb = new FlatBufferBuilder(1024);
            Offset<Fbs.TransitionMatrixData> matrixDataOffset =
                TransitionMatrixBuildFromMecab.BuildTransitionMatrixFromMozcConnectionSingleColumnTxt(
                    options.MozcConnectionSingleColumnTxt, fbb);
            // C++ reads the unfinished builder via GetTemporaryPointer.
            fbb.Finish(matrixDataOffset.Value);
            transitionMatrix = new TransitionMatrix(
                Fbs.TransitionMatrixData.GetRootAsTransitionMatrixData(new ByteBuffer(fbb.SizedByteArray())));
        }
        transitionMatrix.CheckStatus();

        int minCompoundLength = options.MinCompoundLength;

        // We ignore mozc entries that are also present in the base dictionary and
        // have mecab attributes.
        Console.Error.WriteLine("Building token identity set");
        var dupToken = new HashSet<string>(baseDictionary.Entries.Count);
        var dupOutToken = new HashSet<string>();
        foreach (Token entry in baseDictionary.Entries)
        {
            if (entry.Rid != 0)
            {
                string key = Import.GetTokenKey(entry);
                dupToken.Add(key);
                dupOutToken.Add(key);
            }
        }

        var dicLengthMap = new DictionaryLengthMap();
        {
            Console.Error.WriteLine("Selecting from " + mozcDictionary.Entries.Count + " entries");
            var validEntries = new Token?[mozcDictionary.Entries.Count];
            Parallel.For(0, validEntries.Length, i =>
            {
                Token entry = mozcDictionary.Entries[i];
                validEntries[i] = IsValidEntry(entry, dupToken) ? entry : null;
            });
            Console.Error.WriteLine("Populating length => entries map");
            foreach (Token? entry in validEntries)
            {
                if (entry == null) continue;
                dupToken.Add(Import.GetTokenKey(entry));
                dicLengthMap.Add(Utf8Decode.Utf8StrLen(Encoding.UTF8.GetBytes(entry.Surface)), entry);
            }
        }

        Console.Error.WriteLine("Populating initial dictionary");
        var outputCorpus = new TrainingCorpus();
        var outputExamplesMap = new Dictionary<string, Token>();
        var singleTokenCostMap = new Dictionary<string, int>();
        var outputDictionary = new TextDictionary();
        var builder = new AnalyzerBuilder(options);
        int maxMozcEntrySurfaceLen = dicLengthMap.MaxLength;
        {
            JapaneseLexiconSurfaceFilter entryFilter = MaxLengthEntryFilter(maxMozcEntrySurfaceLen);
            foreach (Token entry in baseDictionary.Entries)
            {
                if (entryFilter(Encoding.UTF8.GetBytes(entry.Surface))) builder.AddDictionaryEntry(entry);
            }
        }

        void AddOutputDictionaryEntry(Token entry, bool addToTextDictionary = false)
        {
            if (!dupOutToken.Add(Import.GetTokenKey(entry))) return;
            outputDictionary.Entries.Add(entry.Clone());
            if (addToTextDictionary) builder.AddDictionaryEntry(entry);

            Token? caseFolded = MaybeCaseFold(entry);
            if (caseFolded != null && dupOutToken.Add(Import.GetTokenKey(caseFolded)))
            {
                if (addToTextDictionary) builder.AddDictionaryEntry(caseFolded);
                outputDictionary.Entries.Add(caseFolded);
            }
        }

        // Import dic from shorter candidates in order to prevent from
        // over-importing entries. Longer words can be covered by shorter words.
        for (int surfaceLen = 1; surfaceLen <= dicLengthMap.MaxLength; ++surfaceLen)
        {
            List<Token> entries = dicLengthMap.Get(surfaceLen);
            if (entries.Count == 0) continue;
            using PopulatorOnlyMecabAnalyzer analyzer = builder.Build(surfaceLen);
            Console.Error.WriteLine("Trying to import " + entries.Count + " entries of surface length " + surfaceLen);
            int prevSize = outputDictionary.Entries.Count;
            var aligner = new Aligner(analyzer, entries);
            foreach (var (entry, path) in aligner.AlignAll())
            {
                if (path.Count == 0 || (IsExplicitlyAllowed(entry.Surface, Import.ConcatProns(entry)) && path[0].HasRid))
                {
                    // Special handling for person names: Try to split them
                    if (TrySplitCompound(entry, aligner.Dictionary, builder, outputDictionary, dupOutToken,
                                         outputCorpus))
                    {
                        continue;
                    }

                    // No alignment => add to dictionary
                    AddOutputDictionaryEntry(entry, addToTextDictionary: true);
                }
                else if (path.Count == 1 || surfaceLen < minCompoundLength)
                {
                    // Record the lowest-cost single token surface, so that
                    // we can skip compound examples with higher cost.
                    if (!singleTokenCostMap.TryGetValue(entry.Surface, out int cost) ||
                        cost > transitionMatrix.GetStandaloneEntryCost(entry))
                    {
                        singleTokenCostMap[entry.Surface] = transitionMatrix.GetStandaloneEntryCost(entry);
                    }
                    if (path[0].HasRid) continue;

                    // Matched a node that does not have mecab attributes.
                    // We either skip it or add a dictionary entry.

                    // Skip Japanese semiotics (numbers etc).
                    if (path[0].HasSemioticType) continue;

                    // We do not skip foreign words as there could be multiple prons for a
                    // foreign word, where not all prons can be generated by G2P and LSEQ.
                    //
                    // Surfaces that only have prons that can be generated will be pruned at
                    // training time.

                    // A dictionary entry with the same pron is also present in the Mozc
                    // dictionary. Log it and add to the output dictionary.
                    //
                    // We skip logging for non-dictionary nodes, including G2P and
                    // LSEQ-generated nodes.
                    if (!path[0].IsUnk)
                    {
                        Console.Error.WriteLine("Entry aligns but has mecab attributes: " + entry.Surface);
                    }

                    // Add an entry with mecab attributes to the output dictionary
                    // for better importer segmentation.
                    AddOutputDictionaryEntry(entry, addToTextDictionary: false);
                }
                else if (path.Count > 1 && surfaceLen >= minCompoundLength)
                {
                    // Aligned path longer than 1 node => add training example
                    // Pick the example with the lowest cost.
                    if (outputExamplesMap.TryGetValue(entry.Surface, out Token? existing) &&
                        transitionMatrix.GetStandaloneEntryCost(existing) <
                        transitionMatrix.GetStandaloneEntryCost(entry))
                    {
                        continue;
                    }

                    var token = new Token
                    {
                        Cost = entry.Cost,
                        Lid = entry.Lid,
                        Rid = entry.Rid,
                        Surface = entry.Surface,
                    };
                    for (int i = 0; i < path.Count; ++i)
                    {
                        NodeInfo node = path[i];
                        // Mozc dictionary contains entries for road names,
                        // such as "雨粉・新旭川通", without a pause on the interpunct.
                        // In TTS, we want the pause:
                        if (node.Surface == "・" && node.Pron == SpecialProns.EmptyPron && i > 0 &&
                            JapaneseUtil.IsKanji(LastCodePoint(path[i - 1].Surface)) && i + 1 < path.Count &&
                            JapaneseUtil.IsKanji(FirstCodePoint(path[i + 1].Surface)))
                        {
                            token.PronParts.Add(new Token.Types.PronPart { Pron = "sil-s" });
                        }
                        else
                        {
                            token.PronParts.Add(new Token.Types.PronPart { Pron = node.Pron });
                        }
                    }
                    token.TokenType = Token.Types.TokenType.Compound;
                    token.Summary = "mozc";
                    token.Eos = true;
                    outputExamplesMap[entry.Surface] = token;
                }
            }
            var exampleTokens = new List<Token>(outputExamplesMap.Count);
            foreach (var (surface, token) in outputExamplesMap)
            {
                if (singleTokenCostMap.TryGetValue(surface, out int cost) &&
                    cost < transitionMatrix.GetStandaloneEntryCost(token))
                {
                    continue;
                }
                token.Cost = 0;
                token.Lid = 0;
                token.Rid = 0;
                exampleTokens.Add(token);
            }
            outputExamplesMap.Clear();
            singleTokenCostMap.Clear();
            // Surfaces are unique (map keys), so the order is total.
            exampleTokens.Sort((a, b) => Utf8StringComparer.Instance.Compare(a.Surface, b.Surface));
            foreach (Token token in exampleTokens)
            {
                var sentence = new AnnotatedSentence();
                sentence.Tokens.Add(token);
                outputCorpus.Sentences.Add(sentence);
            }

            Console.Error.WriteLine(outputDictionary.Entries.Count - prevSize + " entries are imported from " +
                                    entries.Count + " entries.");
        }

        TweakEntries(outputDictionary);
        return (outputDictionary, outputCorpus);
    }

    public static void Run(Options options)
    {
        var (outputDictionary, outputCorpus) = ImportMozcDictionary(options);

        Io.SaveTextDictionaryAsLtsv(options.Output, outputDictionary);
        Io.SaveTrainingCorpusAsLtsv(options.OutputCorpus, outputCorpus);

        Console.Error.WriteLine("Produced a dictionary with " + outputDictionary.Entries.Count +
                                " entries and a training corpus with " + outputCorpus.Sentences.Count +
                                " examples.");
    }

    private static int FirstCodePoint(string s) => Utf8Decode.UnsafeFirstUtf8CodePoint(Encoding.UTF8.GetBytes(s));

    private static int LastCodePoint(string s) => Utf8Decode.UnsafeLastUtf8CodePoint(Encoding.UTF8.GetBytes(s));
}
