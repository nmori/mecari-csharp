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

// C# port of subako_nlp/hamlex/trie_map_test.cc. The C++ test suite is also
// named `TrieTest`; it is `TrieMapTest` here to avoid a clash with the port of
// trie_test.cc.

using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Testing;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;
using SquareTrieMap = Subako.Nlp.Hamlex.TrieMap<Subako.Nlp.Tests.Hamlex.SquareIdDecoder, int>;

namespace Subako.Nlp.Tests.Hamlex;

// "Decodes" the ID by returning ID².
public readonly struct SquareIdDecoder : ITrieValueDecoder<int>
{
    public int Decode(uint id) => (int)(id * id);
}

public class TrieMapTest
{
    // An owned trie map element.
    private readonly record struct TrieValue(string Key, int Value)
    {
        public TrieValue(SquareTrieMap.Value value) : this(Str(value.Key), value.MappedValue)
        {
        }
    }

    private static TrieValue TrieMapValueFor(TrieDataWithIdMapping trieData, string key) =>
        new(key, new SquareIdDecoder().Decode(trieData.Id(key)));

    private static List<TrieValue> SearchResultsToVector(SquareTrieMap.SearchResults results)
    {
        var result = new List<TrieValue>();
        foreach (SquareTrieMap.Value value in results) result.Add(new TrieValue(value));
        return result;
    }

    private static SquareTrieMap MakeTrieMap(TrieDataWithIdMapping trieData) =>
        new(new Trie(trieData.Data), new SquareIdDecoder());

    [Fact]
    public void GetAllTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab", "b", "bc");
        var trie = MakeTrieMap(trieData);
        var values = new List<TrieValue>();
        foreach (SquareTrieMap.Value value in trie) values.Add(new TrieValue(value));
        Assert.Equal(
            [
                TrieMapValueFor(trieData, "a"), TrieMapValueFor(trieData, "ab"), TrieMapValueFor(trieData, "b"),
                TrieMapValueFor(trieData, "bc"),
            ],
            values);
    }

    [Fact]
    public void GetTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab", "b", "bc");
        var trie = MakeTrieMap(trieData);

        int id = (int)trieData.Id("ab");
        Assert.True(trie.TryGetValue("ab", out int value));
        Assert.Equal(id * id, value);
        Assert.False(trie.TryGetValue("c", out _));
    }

    [Fact]
    public void ContainsTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab");
        var trie = MakeTrieMap(trieData);
        Assert.True(trie.Contains("a"));
        Assert.True(trie.Contains("ab"));
        Assert.False(trie.Contains("abc"));
        Assert.False(trie.Contains("b"));
    }

    [Fact]
    public void SizeTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab");
        var trie = MakeTrieMap(trieData);
        Assert.False(trie.Empty);
        Assert.Equal(2, trie.Size);
    }

    [Fact]
    public void SearchSizeTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab");
        var trie = MakeTrieMap(trieData);

        var search = trie.PrefixSearch("abc");
        Assert.Equal(2, search.Count());
    }

    [Fact]
    public void SearchEmptyTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab");
        var trie = MakeTrieMap(trieData);

        var search = trie.PrefixSearch("c");
        Assert.Equal(0, search.Count());
        Assert.True(search.Empty);
    }

    [Fact]
    public void PrefixSearchTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab", "b", "bc");
        var trie = MakeTrieMap(trieData);
        Assert.Equal(
            [TrieMapValueFor(trieData, "a"), TrieMapValueFor(trieData, "ab")],
            SearchResultsToVector(trie.PrefixSearch("abc")));
        Assert.Empty(SearchResultsToVector(trie.PrefixSearch("c")));
    }

    [Fact]
    public void PredictiveSearchTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "ab", "b", "bc");
        var trie = MakeTrieMap(trieData);
        Assert.Equal(
            [TrieMapValueFor(trieData, "a"), TrieMapValueFor(trieData, "ab")],
            SearchResultsToVector(trie.PredictiveSearch("a")));
        Assert.Equal(
            [
                TrieMapValueFor(trieData, "a"), TrieMapValueFor(trieData, "ab"), TrieMapValueFor(trieData, "b"),
                TrieMapValueFor(trieData, "bc"),
            ],
            SearchResultsToVector(trie.PredictiveSearch("")));
        Assert.Empty(SearchResultsToVector(trie.PrefixSearch("c")));
    }

    [Fact]
    public void PostfixIncrementTest()
    {
        var trieData = TrieDataBuilder.BuildTrieDataWithIdMapping("a", "b");
        var trie = MakeTrieMap(trieData);

        var it = trie.GetEnumerator();
        Assert.True(it.MoveNext());
        var result = it.Clone();  // result = it++
        Assert.True(it.MoveNext());
        Assert.Equal("a", Str(result.Current.Key));
        Assert.Equal(new SquareIdDecoder().Decode(trieData.Id("a")), result.Current.MappedValue);
        Assert.Equal("b", Str(it.Current.Key));
        Assert.Equal(new SquareIdDecoder().Decode(trieData.Id("b")), it.Current.MappedValue);
    }
}
