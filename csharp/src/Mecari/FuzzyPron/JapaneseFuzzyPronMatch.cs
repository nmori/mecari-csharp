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


// C# port of mecari/fuzzy_pron/japanese_fuzzy_pron_match.h/.cc.

using System.Text;
using Mecari.Deps.Collections;
using Mecari.Deps.Marisa;
using Subako.Nlp.Unicode;

namespace Mecari.FuzzyPron;

/// <summary>
/// Pron/Reading insensitive string match.
/// Alignments (<c>MatchedAlignments</c> in C++) are byte level alignments:
/// a list of (text offset, prefix offset) pairs.
/// </summary>
public static class JapaneseFuzzyPronMatch
{
    /// <summary>
    /// Returns a match score. Higher score means a better match.
    /// When there is no match, the score is 0.
    /// <paramref name="alignments"/> stores byte level alignments.
    /// </summary>
    public static int FuzzyPronMatch(ReadOnlySpan<byte> pron1, ReadOnlySpan<byte> pron2,
                                     List<(int, int)>? alignments = null)
    {
        int result = FuzzyPronStartsWith(pron1, pron2, out int consumed, alignments);
        if (consumed == pron1.Length) return result;
        return 0;
    }

    /// <inheritdoc cref="FuzzyPronMatch(ReadOnlySpan{byte}, ReadOnlySpan{byte}, List{ValueTuple{int, int}}?)"/>
    public static int FuzzyPronMatch(string pron1, string pron2, List<(int, int)>? alignments = null) =>
        FuzzyPronMatch(Encoding.UTF8.GetBytes(pron1), Encoding.UTF8.GetBytes(pron2), alignments);

    /// <summary>Pron/Reading insensitive string equality.</summary>
    public static bool FuzzyPronEq(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) => FuzzyPronMatch(a, b) != 0;

    /// <inheritdoc cref="FuzzyPronEq(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public static bool FuzzyPronEq(string a, string b) => FuzzyPronMatch(a, b) != 0;

    /// <summary>
    /// Pron/Reading insensitive string match.
    /// <paramref name="consumed"/> stores the consumed byte length in <paramref name="text"/>.
    ///
    /// Returns the match score, or 0 when there is no match.
    /// </summary>
    public static int FuzzyPronStartsWith(ReadOnlySpan<byte> text, ReadOnlySpan<byte> prefix, out int consumed,
                                          List<(int, int)>? alignments = null)
    {
        CharMatcher matcher = Matcher.Value;

        int totalScore = 0;
        int originalTextSize = text.Length;
        int originalPrefixSize = prefix.Length;

        alignments?.Clear();
        while (!prefix.IsEmpty && !text.IsEmpty)
        {
            alignments?.Add((originalTextSize - text.Length, originalPrefixSize - prefix.Length));
            int score = matcher.Match(ref prefix, ref text);
            if (score == 0) break;
            totalScore += score;
        }

        alignments?.Add((originalTextSize - text.Length, originalPrefixSize - prefix.Length));

        consumed = originalTextSize - text.Length;
        if (!prefix.IsEmpty) return 0;

        return totalScore;
    }

    /// <inheritdoc cref="FuzzyPronStartsWith(ReadOnlySpan{byte}, ReadOnlySpan{byte}, out int, List{ValueTuple{int, int}}?)"/>
    public static int FuzzyPronStartsWith(ReadOnlySpan<byte> text, ReadOnlySpan<byte> prefix) =>
        FuzzyPronStartsWith(text, prefix, out _);

    /// <inheritdoc cref="FuzzyPronStartsWith(ReadOnlySpan{byte}, ReadOnlySpan{byte}, out int, List{ValueTuple{int, int}}?)"/>
    public static int FuzzyPronStartsWith(string text, string prefix, out int consumed,
                                          List<(int, int)>? alignments = null) =>
        FuzzyPronStartsWith(Encoding.UTF8.GetBytes(text), Encoding.UTF8.GetBytes(prefix), out consumed, alignments);

    public static bool IsFuzzyPronPrefix(ReadOnlySpan<byte> text, ReadOnlySpan<byte> prefix) =>
        FuzzyPronStartsWith(text, prefix, out _) > 0;

    public static bool IsFuzzyPronPrefix(string text, string prefix) =>
        FuzzyPronStartsWith(text, prefix, out _) > 0;

    private static readonly Lazy<CharMatcher> Matcher = new(() => new CharMatcher());

    private sealed class CharMatcher
    {
        // Set of strings that have the same prons.
        private static readonly string[][] Rules =
        [
            ["ああ", "あぁ", "あー"],
            ["かあ", "かぁ", "かー"],
            ["さあ", "さぁ", "さー"],
            ["たあ", "たぁ", "たー"],
            ["なあ", "なぁ", "なー"],
            ["はあ", "はぁ", "はー"],
            ["まあ", "まぁ", "まー"],
            ["やあ", "やぁ", "やー"],
            ["らあ", "らぁ", "らー"],
            ["わあ", "わぁ", "わー"],
            ["があ", "がぁ", "がー"],
            ["ざあ", "ざぁ", "ざー"],
            ["だあ", "だぁ", "だー"],
            ["ばあ", "ばぁ", "ばー", "ゔぁあ", "ゔぁぁ", "ゔぁー"],
            ["ぱあ", "ぱぁ", "ぱー"],

            ["いい", "いぃ", "いー", "いひ"],
            ["きい", "きぃ", "きー"],
            ["しい", "しぃ", "しー"],
            ["ちい", "ちぃ", "ちー"],
            ["にい", "にぃ", "にー"],
            ["ひい", "ひぃ", "ひー"],
            ["みい", "みぃ", "みー"],
            ["りい", "りぃ", "りー"],
            ["ぎい", "ぎぃ", "ぎー"],
            ["じい", "じぃ", "じー", "ぢい", "ぢぃ", "ぢー"],
            ["びい", "びぃ", "びー", "ゔぃい", "ゔぃぃ", "ゔぃー"],
            ["ぴい", "ぴぃ", "ぴー"],

            ["うう", "うぅ", "うー", "うふ"],
            ["くう", "くぅ", "くー", "くふ"],
            ["すう", "すぅ", "すー", "すふ"],
            ["つう", "つぅ", "つー", "つふ"],
            ["ぬう", "ぬぅ", "ぬー", "ぬふ"],
            ["ふう", "ふぅ", "ふー"],
            ["むう", "むぅ", "むー", "むふ"],
            ["ゆう", "ゆぅ", "ゆー", "ゆふ"],
            ["るう", "るぅ", "るー", "るふ"],
            ["ゔう", "ゔぅ", "ゔー"],
            ["ぐう", "ぐぅ", "ぐー", "ぐふ"],
            ["ずう", "ずぅ", "ずー", "づう", "づぅ", "づー", "ずふ", "づふ"],
            ["ぶう", "ぶぅ", "ぶー", "ぶふ"],
            ["ぷう", "ぷぅ", "ぷー", "ぷふ"],
            ["ぅう", "ぅぅ", "ぅー"],
            ["ゅう", "ゅぅ", "ゅー"],

            ["えい", "えぃ", "ええ", "えぇ", "えー"],
            ["けい", "けぃ", "けえ", "けぇ", "けー"],
            ["せい", "せぃ", "せえ", "せぇ", "せー"],
            ["てい", "てぃ", "てえ", "てぇ", "てー"],
            ["ねい", "ねぃ", "ねえ", "ねぇ", "ねー"],
            ["へい", "へぃ", "へえ", "へぇ", "へー"],
            ["めい", "めぃ", "めえ", "めぇ", "めー"],
            ["れい", "れぃ", "れえ", "れぇ", "れー"],
            ["げい", "げぃ", "げえ", "げぇ", "げー"],
            ["ぜい", "ぜぃ", "ぜえ", "ぜぇ", "ぜー"],
            ["でい", "でぃ", "でえ", "でぇ", "でー"],
            ["べい", "べぃ", "べえ", "べぇ", "べー", "ゔぇい", "ゔぇぃ", "ゔぇー",
             "ゔぇえ", "ゔぇぇ", "ゔぇー"],
            ["ぺい", "ぺぃ", "ぺえ", "ぺぇ", "ぺー"],
            ["ぇい", "ぇぃ", "ぇえ", "ぇぇ", "ぇー"],

            ["おう", "おぅ", "おお", "おぉ", "おー", "あう", "あふ", "おふ",
             "わう", "わふ", "をう", "をふ", "をう", "をぅ", "をお", "をぉ",
             "はう"],
            ["こう", "こぅ", "こお", "こぉ", "こー", "かう", "かふ", "くわう",
             "こふ"],
            ["そう", "そぅ", "そお", "そぉ", "そー", "さう", "さふ", "そふ"],
            ["とう", "とぅ", "とお", "とぉ", "とー", "たう", "たふ", "とふ"],
            ["のう", "のぅ", "のお", "のぉ", "のー", "なう", "なふ", "のふ"],
            ["ほう", "ほぅ", "ほお", "ほぉ", "ほー", "はう", "はふ", "ほふ"],
            ["もう", "もぅ", "もお", "もぉ", "もー", "まう", "まふ", "もふ"],
            ["よう", "よぅ", "よお", "よぉ", "よー", "やう", "やふ", "よふ",
             "えう", "えふ"],
            ["ろう", "ろぅ", "ろお", "ろぉ", "ろー", "らう", "らふ", "ろふ"],
            ["ごう", "ごぅ", "ごお", "ごぉ", "ごー", "がう", "がふ", "ぐわう",
             "ごふ"],
            ["ぞう", "ぞぅ", "ぞお", "ぞぉ", "ぞー", "ざう", "ざふ", "ぞふ"],
            ["どう", "どぅ", "どお", "どぉ", "どー", "だう", "だふ", "どふ"],
            ["ぼう", "ぼぅ", "ぼお", "ぼぉ", "ぼー", "ばう", "ばふ", "ぼふ",
             "ゔぉう", "ゔぉぅ", "ゔぉー", "ゔぉお", "ゔぉぉ", "ゔぉー"],
            ["ぽう", "ぽぅ", "ぽお", "ぽぉ", "ぽー", "ぱう", "ぱふ", "ぽふ"],
            ["ぉう", "ぉぅ", "ぉお", "ぉぉ", "ぉー"],
            ["ょう", "ょぅ", "ょお", "ょぉ", "ょー"],

            ["ゔ", "ぶ"],
            ["ゔぁ", "ば"],
            ["ゔぃ", "び"],
            ["ゔぇ", "べ"],
            ["ゔぉ", "ぼ"],

            ["は", "わ"],
            ["ひ", "い"],
            ["ふ", "う"],
            ["へ", "え"],
            ["ほ", "お"],
            ["じ", "ぢ"],
            ["ず", "づ"],
            ["お", "を"],
            ["い", "ゐ"],
            ["え", "ゑ"],
            ["か", "くわ", "くゎ"],
            ["が", "ぐわ", "ぐゎ"],
            ["ん", "む"],
            ["うぁ", "わ"],

            // Disallowed due to many false positives.
            // e.g. 三叉 みつまた != みっまた.
            // ["つ", "っ"],

            ["きゃ", "きや"],
            ["ぎゃ", "ぎや"],
            ["しゃ", "しや"],
            ["じゃ", "じや", "ぢや", "ぢゃ"],
            ["ちゃ", "ちや"],
            ["にゃ", "にや"],
            ["ひゃ", "ひや"],
            ["びゃ", "びや"],
            ["ぴゃ", "ぴや"],
            ["みゃ", "みや"],
            ["りゃ", "りや"],

            ["きゃあ", "きゃー"],
            ["ぎゃあ", "ぎゃー"],
            ["しゃあ", "しゃー"],
            ["じゃあ", "じゃー", "ぢゃあ", "ぢゃー"],
            ["ちゃあ", "ちゃー"],
            ["にゃあ", "にゃー"],
            ["ひゃあ", "ひゃー"],
            ["びゃあ", "びゃー"],
            ["ぴゃあ", "ぴゃー"],
            ["みゃあ", "みゃー"],
            ["りゃあ", "りゃー"],

            ["きゅ", "きゆ"],
            ["ぎゅ", "ぎゆ"],
            ["しゅ", "しゆ"],
            ["じゅ", "じゆ", "ぢゆ", "ぢゅ"],
            ["ちゅ", "ちゆ"],
            ["にゅ", "にゆ"],
            ["ひゅ", "ひゆ"],
            ["びゅ", "びゆ"],
            ["ぴゅ", "ぴゆ"],
            ["みゅ", "みゆ"],
            ["りゅ", "りゆ"],

            ["きょ", "きよ"],
            ["ぎょ", "ぎよ"],
            ["しょ", "しよ"],
            ["じょ", "じよ", "ぢよ", "ぢょ"],
            ["ちょ", "ちよ"],
            ["にょ", "によ"],
            ["ひょ", "ひよ"],
            ["びょ", "びよ"],
            ["ぴょ", "ぴよ"],
            ["みょ", "みよ"],
            ["りょ", "りよ"],

            // グアバ https://ja.wikipedia.org/wiki/%E3%82%B0%E3%82%A2%E3%83%90
            ["ぐぁ", "ぐあ", "ぐゎ"],

            ["きゅう", "きう", "きふ", "きゆう", "きゅー"],
            ["ぎゅう", "ぎう", "ぎふ", "ぎゆう", "ぎゅー"],
            ["しゅう", "しう", "しふ", "しゆう", "しゅー"],
            ["じゅう", "じう", "じふ", "じゆう", "ぢう", "ぢふ", "ぢゆう",
             "じゅー", "ぢゅー", "ぢゅう", "ぢゅー"],
            ["ちゅう", "ちう", "ちふ", "ちゆう", "ちゅー"],
            ["にゅう", "にう", "にふ", "にゆう", "にゅー"],
            ["ひゅう", "ひう", "ひふ", "ひゆう", "ひゅー"],
            ["びゅう", "びう", "びふ", "びゆう", "びゅー"],
            ["ぴゅう", "ぴう", "ぴふ", "ぴゆう", "ぴゅー"],
            ["みゅう", "みう", "みふ", "みゆう", "みゅー"],
            ["ゆう", "いう", "いふ", "ゆう", "ゆふ", "ゆー"],
            ["りゅう", "りう", "りふ", "りゆう", "りゅー"],
            ["きょう", "けう", "けふ", "きやう", "きよう", "きょー", "きよー",
             "きやふ", "きよふ"],
            ["ぎょう", "げう", "げふ", "ぎやう", "ぎよう", "ぎょー", "ぎよー",
             "ぎやふ", "ぎよふ"],
            ["しょう", "せう", "せふ", "しやう", "しよう", "しょー", "しよー",
             "しよふ", "しやふ"],
            ["じょう", "ぜう", "ぜふ", "じやう", "じよう", "ぢやう", "ぢよう",
             "でう", "でふ", "ぢょう", "でう", "でふ", "じょー", "ぢょー",
             "じよふ", "じやふ", "ぢよふ", "ぢやふ", "じよー", "ぢよー"],
            ["ちょう", "てう", "てふ", "ちやう", "ちよう", "ちょー", "ちよー",
             "ちよふ", "ちやふ"],
            ["にょう", "ねう", "ねふ", "にやう", "によう", "にょー", "によー",
             "にやふ", "によふ"],
            ["ひょう", "へう", "へふ", "ひやう", "ひよう", "ひょー", "ひよー",
             "ひやふ", "ひよふ"],
            ["びょう", "べう", "べふ", "びやう", "びよう", "びょー", "びよー",
             "びやふ", "びよふ"],
            ["ぴょう", "ぺう", "ぺふ", "ぴやう", "ぴよう", "ぴょー", "ぴよー",
             "ぴやふ", "ぴよふ"],
            ["みょう", "めう", "めふ", "みやう", "みよう", "みょー", "みよー",
             "みやふ", "みよふ"],
            ["りょう", "れう", "れふ", "りやう", "りよう", "りょー", "りよー",
             "りやふ", "りよふ"],
        ];

        private readonly int[][] _data;
        private readonly Trie _trie = new();

        public CharMatcher()
        {
            // absl::btree_map<string_view, ...>: ordered bytewise.
            var dataMap = new SortedDictionary<byte[], List<int>>(ByteArrayComparer.Instance);
            for (int i = 0; i < Rules.Length; ++i)
            {
                foreach (string p in Rules[i])
                {
                    byte[] key = Encoding.UTF8.GetBytes(p);
                    if (!dataMap.TryGetValue(key, out List<int>? list))
                    {
                        list = [];
                        dataMap.Add(key, list);
                    }
                    list.Add(i);
                }
            }

            var keyset = new Keyset();
            foreach (byte[] key in dataMap.Keys) keyset.PushBack(key);
            _trie.Build(keyset);

            _data = new int[keyset.NumKeys][];
            int k = 0;
            foreach (List<int> v in dataMap.Values)
            {
                v.Sort();  // dedup
                _data[keyset[k].Id] = v.Distinct().ToArray();
                ++k;
            }
        }

        public int Match(ref ReadOnlySpan<byte> prefix1, ref ReadOnlySpan<byte> prefix2)
        {
            int mblen1 = 0, mblen2 = 0;
            int maxMatchedLen = 0;
            var agent1 = new Agent();
            agent1.SetQuery(prefix1);
            while (_trie.CommonPrefixSearch(agent1))
            {
                int len1 = agent1.Key.Length;
                int id1 = agent1.Key.Id;

                var agent2 = new Agent();
                agent2.SetQuery(prefix2);
                while (_trie.CommonPrefixSearch(agent2))
                {
                    int len2 = agent2.Key.Length;
                    // Skip when seeing the same prefix.
                    if (prefix1[..len1].SequenceEqual(prefix2[..len2])) continue;

                    int totalLen = len1 + len2;
                    if (totalLen <= maxMatchedLen) continue;

                    int[] v2s = _data[agent2.Key.Id];
                    foreach (int v1 in _data[id1])
                    {
                        foreach (int v2 in v2s)
                        {
                            if (v1 == v2)
                            {
                                maxMatchedLen = totalLen;
                                mblen1 = len1;
                                mblen2 = len2;
                            }
                        }
                    }
                }
            }

            if (maxMatchedLen > 0)
            {
                prefix1 = prefix1[mblen1..];
                prefix2 = prefix2[mblen2..];
                return 1;
            }

            if (Utf8Decode.DecodeUtf8(prefix1, out mblen1) == Utf8Decode.DecodeUtf8(prefix2, out mblen2))
            {
                prefix1 = prefix1[mblen1..];
                prefix2 = prefix2[mblen2..];
                return 2;
            }

            return 0;
        }
    }
}
