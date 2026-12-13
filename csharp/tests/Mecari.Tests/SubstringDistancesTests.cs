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


// C# port of mecari/substring_distances_test.cc.

using System.Text;
using Mecari.Deps.Marisa;

namespace Mecari.Tests;

public class SubstringDistancesTest
{
    private static Trie BuildTrie(params string[] strings)
    {
        var trie = new Trie();
        var keyset = new Keyset();
        foreach (string str in strings) keyset.PushBack(str);
        trie.Build(keyset, NumTries.Min);
        return trie;
    }

    private static int FindCodePointIndex(Text text, string needle) =>
        text.Utf8ToCodePointIndex(text.Str.Span.IndexOf(Encoding.UTF8.GetBytes(needle)));

    [Fact]
    public void Basic()
    {
        Trie trie = BuildTrie("市", "丁目", "ファクス");
        Text text = Text.FromUTF8("a市丁目市4-5丁目ファクスb");
        SubstringDistances analysis = SubstringDistances.Find(trie, text);
        var substrings = analysis.Substrings;

        Assert.Equal(["市", "丁目", "ファクス"], substrings.Select(s => Encoding.UTF8.GetString(s.Str)));

        Assert.Null(substrings[0].PrecedingDistance(0));
        Assert.Equal(1, substrings[0].SignedDistance(0));
        Assert.Equal(1, substrings[0].FollowingDistance(0));

        uint shiIndex = (uint)FindCodePointIndex(text, "市");
        Assert.Equal(0, substrings[0].PrecedingDistance(shiIndex));
        Assert.Equal(0, substrings[0].SignedDistance(shiIndex));
        Assert.Equal(0, substrings[0].FollowingDistance(shiIndex));

        uint dashIndex = (uint)FindCodePointIndex(text, "-");

        // 市
        Assert.Equal(2, substrings[0].PrecedingDistance(dashIndex));
        Assert.Equal(-2, substrings[0].SignedDistance(dashIndex));
        Assert.Null(substrings[0].FollowingDistance(dashIndex));

        // 丁目
        Assert.Equal(4, substrings[1].PrecedingDistance(dashIndex));
        Assert.Equal(2, substrings[1].SignedDistance(dashIndex));
        Assert.Equal(2, substrings[1].FollowingDistance(dashIndex));

        // ファクス
        Assert.Null(substrings[2].PrecedingDistance(dashIndex));
        Assert.Equal(4, substrings[2].SignedDistance(dashIndex));
        Assert.Equal(4, substrings[2].FollowingDistance(dashIndex));
    }
}
