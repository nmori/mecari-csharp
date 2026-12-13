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

// C# port of subako_nlp/hamlex/trie_test.cc.

using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Testing;
using static Subako.Nlp.Tests.Hamlex.HamlexTestUtil;

namespace Subako.Nlp.Tests.Hamlex;

public class TrieTest
{
    // An owned trie value, used because `Trie.Value` cannot outlive the
    // enumerator step.
    private readonly record struct TrieValue(string Key, uint Id)
    {
        public TrieValue(Trie.Value value) : this(Str(value.Key), value.Id)
        {
        }
    }

    private static List<string> SearchResultsToKeys(Trie.SearchResults results)
    {
        var result = new List<string>();
        foreach (Trie.Value value in results) result.Add(new TrieValue(value).Key);
        return result;
    }

    [Fact]
    public void GetAllTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab", "b", "bc");
        var trie = new Trie(trieData.Data);
        var values = new List<string>();
        foreach (Trie.Value value in trie) values.Add(new TrieValue(value).Key);
        Assert.Equal(["a", "ab", "b", "bc"], values);
    }

    [Fact]
    public void GetTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab", "b", "bc");
        var trie = new Trie(trieData.Data);

        uint aId = trie[U8("a")];
        Assert.NotEqual(Trie.InvalidId, aId);
        Assert.Equal("a", Str(trie[aId]));

        Assert.Equal(Trie.InvalidId, trie[U8("c")]);
    }

    [Fact]
    public void ContainsTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab");
        var trie = new Trie(trieData.Data);
        Assert.True(trie.Contains("a"));
        Assert.True(trie.Contains("ab"));
        Assert.False(trie.Contains("abc"));
        Assert.False(trie.Contains("b"));
    }

    [Fact]
    public void SizeTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab");
        var trie = new Trie(trieData.Data);
        Assert.False(trie.Empty);
        Assert.Equal(2, trie.Size);
    }

    [Fact]
    public void SearchSizeTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab");
        var trie = new Trie(trieData.Data);

        var search = trie.PrefixSearch("abc");
        Assert.Equal(2, search.Count());
    }

    [Fact]
    public void SearchEmptyTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab");
        var trie = new Trie(trieData.Data);

        var search = trie.PrefixSearch("c");
        Assert.Equal(0, search.Count());
        Assert.True(search.Empty);
    }

    [Fact]
    public void PrefixSearchTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab", "b", "bc");
        var trie = new Trie(trieData.Data);
        Assert.Equal(["a", "ab"], SearchResultsToKeys(trie.PrefixSearch("abc")));
        Assert.Empty(SearchResultsToKeys(trie.PrefixSearch("c")));
    }

    [Fact]
    public void PredictiveSearchTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab", "b", "bc");
        var trie = new Trie(trieData.Data);
        Assert.Equal(["a", "ab"], SearchResultsToKeys(trie.PredictiveSearch("a")));
        Assert.Equal(["a", "ab", "b", "bc"], SearchResultsToKeys(trie.PredictiveSearch("")));
        Assert.Empty(SearchResultsToKeys(trie.PrefixSearch("c")));
    }

    [Fact]
    public void PostfixIncrementBeginTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "b");
        var trie = new Trie(trieData.Data);

        var it = trie.GetEnumerator();
        Assert.True(it.MoveNext());
        var result = it.Clone();  // result = it++
        Assert.True(it.MoveNext());
        Assert.Equal("a", Str(result.Current.Key));
        Assert.Equal("b", Str(it.Current.Key));
    }

    [Fact]
    public void PostfixIncrementPrefixSearchTest()
    {
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab");
        var trie = new Trie(trieData.Data);

        Trie.SearchResults searchResults = trie.PrefixSearch("abc");
        var it = searchResults.GetEnumerator();
        Assert.True(it.MoveNext());
        Assert.Equal("a", Str(it.Current.Key));
        var result = it.Clone();  // result = it++
        Assert.True(it.MoveNext());
        Assert.Equal("a", Str(result.Current.Key));
        Assert.Equal("ab", Str(it.Current.Key));
    }

    [Fact]
    public void LookupWithAgentAndSpanSearchTest()
    {
        // Not in C++: the allocation-free overloads.
        TrieData trieData = TrieDataBuilder.BuildTrieData("a", "ab", "b", "bc");
        var trie = new Trie(trieData.Data);
        var agent = new Mecari.Deps.Marisa.Agent();
        uint abId = trie.Lookup(U8("ab"), agent);
        Assert.Equal("ab", Str(trie.Key(abId, agent)));
        var keys = new List<string>();
        foreach (Trie.Value value in trie.PrefixSearch(U8("abc").AsSpan(), agent))
        {
            keys.Add(Str(value.Key));
            Assert.Equal(trie[value.Key.Span], value.Id);
        }
        Assert.Equal(["a", "ab"], keys);
    }
}
