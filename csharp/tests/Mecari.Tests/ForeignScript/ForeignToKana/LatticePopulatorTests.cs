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

// C# port of mecari/foreign_script/foreign_to_kana/lattice_populator_test.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript.ForeignToKana;
using Mecari.ForeignScript.ForeignToKana.Tools;
using Mecari.ForeignScript.ForeignToKana.Vocabulary;
using Subako.Nlp.Unicode;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

public sealed class LatticePopulatorHelperTest
{
    [Fact]
    public void IsValidInitialRomajiCharTest()
    {
        Assert.True(LatticePopulator.IsValidInitialRomajiChar('a'));
        Assert.True(LatticePopulator.IsValidInitialRomajiChar('k'));
        Assert.True(LatticePopulator.IsValidInitialRomajiChar('s'));
        Assert.False(LatticePopulator.IsValidInitialRomajiChar('-'));
    }

    [Fact]
    public void IsValidFinalRomajiCharTest()
    {
        // Vowels
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('a'));
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('i'));
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('u'));
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('e'));
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('o'));
        // Special allowed finals
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('-'));
        Assert.True(LatticePopulator.IsValidFinalRomajiChar('.'));
        // Consonants
        Assert.False(LatticePopulator.IsValidFinalRomajiChar('k'));
        Assert.False(LatticePopulator.IsValidFinalRomajiChar('s'));
        Assert.False(LatticePopulator.IsValidFinalRomajiChar('t'));
        Assert.False(LatticePopulator.IsValidFinalRomajiChar('n'));
    }
}

public sealed class LatticePopulatorTest
{
    private G2PVocabulary _vocabulary = null!;
    private readonly G2PLattice _lattice = new();

    private void SetUpVocab(Dictionary<string, HashSet<(string, float)>> vocabMap)
    {
        var vocabFbb = new FlatBufferBuilder(1024);
        var offset = G2PVocabularyBuilder.BuildG2PVocabularyFb(vocabFbb, vocabMap);
        vocabFbb.Finish(offset.Value);
        _vocabulary = G2PVocabulary.From(
            Fbs.G2PVocabularyFb.GetRootAsG2PVocabularyFb(new ByteBuffer(vocabFbb.SizedByteArray())));
    }

    private List<string> GetNodeSummaries()
    {
        var summaries = new List<string>();
        foreach (G2PNode node in _lattice.EachBeginNode())
        {
            summaries.Add($"[{node.Begin},{node.End}):{Encoding.UTF8.GetString(node.Romaji)}");
        }
        return summaries;
    }

    private static void AssertUnordered(IEnumerable<string> expected, List<string> actual) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));

    private void Populate(string text) =>
        Populate(text, GraphemeClusters.SplitGraphemeClusters(Encoding.UTF8.GetBytes(text)));

    private void Populate(string text, List<ReadOnlyMemory<byte>> clusters) =>
        LatticePopulator.PopulateLattice(_lattice, Encoding.UTF8.GetBytes(text), clusters, _vocabulary);

    [Fact]
    public void InvalidArguments()
    {
        SetUpVocab(new() { ["a"] = [("a", 1.0f)] });
        // Empty text
        Assert.Throws<StatusException>(void () => Populate("", []));
        // Empty grapheme clusters
        Assert.Throws<StatusException>(void () => Populate("a", []));
    }

    [Fact]
    public void BasicPopulation()
    {
        SetUpVocab(new()
        {
            ["c"] = [("k", 1.0f)],
            ["ca"] = [("ka", 1.0f)],
            ["t"] = [("to", 1.0f)],
        });
        Populate("cat");

        // Verify BOS/EOS trie id is set to num_spellings
        uint numSpellings = _vocabulary.NumSpellings;
        Assert.Equal(numSpellings, _lattice.BosNode.GraphemeTrieId);
        Assert.Equal(numSpellings, _lattice.EosNode.GraphemeTrieId);

        // Verify inserted nodes
        AssertUnordered(["[0,1):k", "[0,2):ka", "[2,3):to"], GetNodeSummaries());
    }

    [Fact]
    public void InitialRomajiFiltering()
    {
        // "-" is invalid at the beginning of a word.
        SetUpVocab(new() { ["a"] = [("-", 1.0f), ("a", 1.0f)] });
        Populate("a");

        // "-" should be filtered out because begin_cp == 0.
        Assert.Equal(["[0,1):a"], GetNodeSummaries());
    }

    [Fact]
    public void FinalRomajiFiltering()
    {
        // "k" is invalid at the end of a word, but "ka" and "n." are valid.
        SetUpVocab(new() { ["a"] = [("k", 1.0f), ("ka", 1.0f), ("n.", 1.0f)] });
        Populate("a");

        // "k" should be filtered out because end_cp == lattice_.size().
        AssertUnordered(["[0,1):ka", "[0,1):n."], GetNodeSummaries());
    }

    [Fact]
    public void SmallTsuFiltering()
    {
        SetUpVocab(new()
        {
            // For "a" (beginning/middle of word "ab"):
            // "a'" has small tsu at the end but it's not at the end of the word
            // (end_cp != lattice_.size()).
            ["a"] = [("a'", 1.0f), ("a", 1.0f)],
            // For "b" (end of word "ab"):
            // "b'b" has small tsu but not at the back of romaji.
            // "b'" has small tsu at the back of romaji and at the end of the word.
            ["b"] = [("b'b", 1.0f), ("b'", 1.0f), ("bu", 1.0f)],
        });
        Populate("ab");

        // "a'" should be filtered out (middle of word).
        // "b'b" should be filtered out (small tsu not at the end of romaji).
        // 'b'' and 'bu' are valid at the end of the word. 'a' is valid at the start.
        AssertUnordered(["[0,1):a", "[1,2):b'", "[1,2):bu"], GetNodeSummaries());
    }

    [Fact]
    public void GraphemeClusterBoundaryFiltering()
    {
        SetUpVocab(new()
        {
            ["a"] = [("a", 1.0f)],
            ["ab"] = [("abu", 1.0f)],
        });
        // We define "ab" as a single grapheme cluster, so there is no boundary at
        // byte 1 (between a and b).
        Populate("ab", [Encoding.UTF8.GetBytes("ab")]);

        // "a" (spanning [0,1)) should be filtered out because byte 1 is not a cluster
        // boundary. "ab" (spanning [0,2)) is kept.
        Assert.Equal(["[0,2):abu"], GetNodeSummaries());
    }
}
