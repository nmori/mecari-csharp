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


// C# port of mecari/pron_converter/pron_exceptions.h/.cc.

using System.Text;
using Mecari.Deps.Marisa;
using Mecari.FuzzyPron;

namespace Mecari.PronConverter;

public static class PronExceptions
{
    private readonly record struct Rule(string Surface, string[] Prons);

    private sealed class RuleTrie
    {
        private readonly Trie _surfaces = new();
        private readonly byte[][][] _prons;

        public RuleTrie()
        {
            var keyset = new Keyset();
            Rule[] rules =
            [
            new("/m3", ["まいりっぽーめーとる"]),
            new("2", ["にー"]),
            new("5", ["ごー"]),
            new("9", ["きゅー"]),
            new("N/A2", ["にゅーとんまいあんぺあまいあんぺあ"]),
            new("NM3", ["のるまるりっぽーめーとる"]),
            new("N・m2/Wb2", ["にゅーとんへーほーめーとるまいうぇーばーまいうぇーばー"]),
            new("W/m2", ["わっとまいへーほーめーとる"]),
            new("Wb/m2", ["うぇーばーまいへーほーめーとる"]),
            new("cm2", ["へーほーせんちめーとる"]),
            new("cm3", ["りっぽーせんちめーとる"]),
            new("g/cm3", ["ぐらむまいりっぽーせんちめーとる"]),
            new("g/m3", ["ぐらむまいりっぽーめーとる"]),
            new("kW/m2", ["きろわっとまいへーほーめーとる"]),
            new("kg/m3", ["きろぐらむまいりっぽーめーとる"]),
            new("km2", ["へーほーきろめーとる"]),
            new("m/s2", ["めーとるまいびょーまいびょー"]),
            new("m2", ["へーほーめーとる"]),
            new("m3", ["りっぽーめーとる"]),
            new("mm2", ["へーほーみりめーとる"]),
            new("mm3", ["りっぽーみりめーとる"]),
            new("m・kg/s2", ["めーとるきろぐらむまいびょーまいびょー"]),
            // ASCII letters
            new("H", ["えいち"]),
            new("h", ["えいち"]),
            // Latin script named entities
            new("ebay", ["いーべい"]),
            new("naver", ["ねいばー"]),
            // A subset of Jukujikun where the alignment between the kanji and
            // pronunciation is not defined (e.g. 今日 きょー).
            new("20", ["はたち"]),
            new("20日", ["はつか"]),
            new("20歳", ["はたち"]),
            new("一日", ["ついたち"]),
            new("七夕", ["たなばた"]),
            new("上手", ["じょーず"]),
            new("下手", ["へた"]),
            new("乳母", ["うば"]),
            new("二十", ["はたち", "はつ"]),
            new("二十歳", ["はたち"]),
            new("五月雨", ["さみだれ"]),
            new("今日", ["きょー"]),
            new("今朝", ["けさ"]),
            new("仮名", ["かな"]),
            new("仲人", ["なこーど"]),
            new("伝馬", ["てんま"]),
            new("伯母", ["おば"]),
            new("伯父", ["おじ"]),
            new("八百長", ["やおちょー"]),
            new("凸凹", ["でこぼこ"]),
            new("十重二十重", ["とえはたえ"]),
            new("博士", ["はかせ"]),
            new("友達", ["ともだち"]),
            new("叔母", ["おば"]),
            new("叔父", ["おじ"]),
            new("名残", ["なごり"]),
            new("吹雪", ["ふぶき"]),
            new("固唾", ["かたず"]),
            new("土産", ["みやげ"]),
            new("大人", ["おとな"]),
            new("大和", ["やまと"]),
            new("太刀", ["たち"]),
            new("寄席", ["よせ"]),
            new("小豆", ["あずき"]),
            new("尻尾", ["しっぽ"]),
            new("居士", ["こじ"]),
            new("山車", ["だし"]),
            new("川原", ["かわら"]),
            new("師走", ["しわす"]),
            new("弥生", ["やよい"]),
            new("息吹", ["いぶき"]),
            new("意気地", ["いくじ"]),
            new("手伝", ["てつだい", "てつだ"]),
            new("投網", ["とあみ"]),
            new("数珠", ["じゅず"]),
            new("日和", ["ひより"]),
            new("早乙", ["さおと"]),
            new("早苗", ["さなえ"]),
            new("明日", ["あす"]),
            new("昨日", ["きのー"]),
            new("時雨", ["しぐれ"]),
            new("景色", ["けしき"]),
            new("最寄", ["もより", "もよ"]),
            new("木綿", ["もめん"]),
            new("梅雨", ["つゆ"]),
            new("河原", ["かわら"]),
            new("浴衣", ["ゆかた"]),
            new("海原", ["うなばら"]),
            new("海士", ["あま"]),
            new("海女", ["あま"]),
            new("為替", ["かわせ"]),
            new("煙草", ["たばこ"]),
            new("猛者", ["もさ"]),
            new("田舎", ["いなか"]),
            new("相撲", ["すもー", "ずもー"]),
            new("砂利", ["じゃり"]),
            new("硫黄", ["いおー"]),
            new("祝詞", ["のりと"]),
            new("神楽", ["かぐら"]),
            new("神酒", ["みき"]),
            new("稚児", ["ちご"]),
            new("竹刀", ["しない"]),
            new("笑顔", ["えがお"]),
            new("紅葉", ["もみじ"]),
            new("老舗", ["しにせ"]),
            new("芝生", ["しばふ"]),
            new("若人", ["わこーど"]),
            new("草履", ["ぞーり"]),
            new("行方", ["ゆくえ"]),
            new("読経", ["どきょー"]),
            new("足袋", ["たび"]),
            new("野良", ["のら"]),
            new("鍛冶", ["かじ"]),
            new("雑魚", ["ざこ"]),
            new("雪崩", ["なだれ"]),
            new("風邪", ["かぜ"]),            ];
            foreach (Rule rule in rules)
            {
                keyset.PushBack(Encoding.UTF8.GetBytes(rule.Surface));
            }
            _surfaces.Build(keyset);
            _prons = new byte[keyset.NumKeys][][];
            for (int i = 0; i < keyset.NumKeys; ++i)
            {
                _prons[keyset[i].Id] = Array.ConvertAll(rules[i].Prons, Encoding.UTF8.GetBytes);
            }
        }

        public delegate void Callback(int surfaceLength, byte[][] prons);

        public void CommonPrefixSearch(ReadOnlySpan<byte> prefix, Callback fn)
        {
            var agent = new Agent();
            agent.SetQuery(prefix);
            while (_surfaces.CommonPrefixSearch(agent))
            {
                fn(agent.Key.Length, _prons[agent.Key.Id]);
            }
        }
    }

    private static readonly Lazy<RuleTrie> KRuleTrie = new(() => new RuleTrie());

    /// <summary>
    /// Rewrites <paramref name="alignments"/> with exception rules.
    /// <c>keepAsIs[i]</c> set true if the pron of alignment[i] should be kept.
    /// </summary>
    public static void RewriteAlignmentWithExceptions(PronAlignment alignments, List<bool>? keepAsIs = null)
    {
        if (alignments.Count == 0) return;

        if (keepAsIs is not null)
        {
            // resize(size, false) + fill(false).
            if (keepAsIs.Count > alignments.Count) keepAsIs.RemoveRange(alignments.Count, keepAsIs.Count - alignments.Count);
            for (int i = 0; i < keepAsIs.Count; ++i) keepAsIs[i] = false;
            while (keepAsIs.Count < alignments.Count) keepAsIs.Add(false);
        }

        int GetEndIndex(int beginIndex, int surfaceSize)
        {
            for (int i = beginIndex; i < alignments.Count; ++i)
            {
                int size = alignments[i].Surface.Offset + alignments[i].Surface.Count -
                           alignments[beginIndex].Surface.Offset;
                if (surfaceSize == size) return i;
                if (surfaceSize < size) return -1;
            }
            return -1;
        }

        ArraySegment<byte> GetSurfaceSlice(int beginIndex, int endIndex)
        {
            ArraySegment<byte> b = alignments[beginIndex].Surface;
            ArraySegment<byte> e = alignments[endIndex].Surface;
            return new ArraySegment<byte>(b.Array!, b.Offset, e.Offset + e.Count - b.Offset);
        }

        ArraySegment<byte> GetPronSlice(int beginIndex, int endIndex)
        {
            ArraySegment<byte> b = alignments[beginIndex].Pron;
            ArraySegment<byte> e = alignments[endIndex].Pron;
            return new ArraySegment<byte>(b.Array!, b.Offset, e.Offset + e.Count - b.Offset);
        }

        RuleTrie ruleTrie = KRuleTrie.Value;

        ArraySegment<byte> last = alignments[^1].Surface;
        int end = last.Offset + last.Count;

        for (int beginIndex = 0; beginIndex < alignments.Count;)
        {
            ArraySegment<byte> first = alignments[beginIndex].Surface;
            var prefix = new ArraySegment<byte>(first.Array!, first.Offset, end - first.Offset);
            int bestEndIndex = -1;
            byte[]? bestPron = null;
            int capturedBeginIndex = beginIndex;
            ruleTrie.CommonPrefixSearch(prefix, (surfaceLength, prons) =>
            {
                int endIndex = GetEndIndex(capturedBeginIndex, surfaceLength);
                if (endIndex == -1) return;
                ArraySegment<byte> pron = GetPronSlice(capturedBeginIndex, endIndex);
                foreach (byte[] rulePron in prons)
                {
                    if (JapaneseFuzzyPronMatch.FuzzyPronMatch(pron, rulePron) != 0 && endIndex > bestEndIndex)
                    {
                        bestEndIndex = endIndex;
                        bestPron = rulePron;
                        break;
                    }
                }
            });

            if (bestPron is null || bestPron.Length == 0)
            {
                ++beginIndex;
            }
            else
            {
                alignments[beginIndex] = (GetSurfaceSlice(beginIndex, bestEndIndex), bestPron);
                if (keepAsIs is not null) keepAsIs[beginIndex] = true;
                for (int i = beginIndex + 1; i <= bestEndIndex; ++i)
                {
                    if (keepAsIs is not null) keepAsIs[i] = true;
                    alignments[i] = (GetSurfaceSlice(bestEndIndex, bestEndIndex).Slice(0, 0),
                                     GetPronSlice(bestEndIndex, bestEndIndex).Slice(0, 0));
                }
                beginIndex = bestEndIndex + 1;
            }
        }
    }
}
