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

// C# port of mecari/foreign_script/foreign_to_kana/g2p_lattice_test.cc.

using System.Text;
using Mecari.ForeignScript.ForeignToKana;
using Subako.Nlp.TextLattice;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

public sealed class G2PLatticeTest
{
    [Fact]
    public void IsValidEdgeTest()
    {
        // "br" is invalid in Romaji.
        Assert.False(G2PLatticeUtil.IsValidEdge("b", "ru"));

        // Valid transitions
        Assert.True(G2PLatticeUtil.IsValidEdge("s", "u"));
        Assert.True(G2PLatticeUtil.IsValidEdge("n", "d"));
    }
}

public sealed class G2PPathConstraintTransitionTest
{
    private sealed class TestG2PNode(string romaji, int begin) : IG2PRomajiNode
    {
        private readonly byte[] _romaji = Encoding.UTF8.GetBytes(romaji);

        public ReadOnlySpan<byte> Romaji => _romaji;

        public int Begin { get; } = begin;

        public override string ToString() => $"(node romaji: \"{romaji}\", begin: {Begin})";
    }

    // MATCHER(PathIsValid): returns null when valid, else the failure description.
    private static string? PathFailure(TestG2PNode[] path)
    {
        var prefix = new RomajiPrefix();
        for (int i = path.Length - 1; i >= 0; --i)
        {
            var link = new TextLatticeViterbiPathLink<TestG2PNode, RomajiPrefix> { ConstraintState = prefix };
            if (!G2PLatticeUtil.G2PPathConstraintTransition(
                    path[i], new TextLatticeViterbiPathToEnd<TestG2PNode, RomajiPrefix>(link),
                    out RomajiPrefix nextPrefix))
            {
                return $"transition failed at index {i} {path[i]} with accumulated prefix: \"{prefix}\"";
            }
            prefix = nextPrefix;
        }
        return null;
    }

    private static void AssertValid(TestG2PNode[] path)
    {
        string? failure = PathFailure(path);
        Assert.True(failure == null, failure);
    }

    private static void AssertInvalid(TestG2PNode[] path)
    {
        Assert.NotNull(PathFailure(path));
    }

    [Fact]
    public void ValidSimplePath()
    {
        AssertValid([new("s", 0), new("u", 1)]);
    }

    [Fact]
    public void InvalidSimplePath()
    {
        AssertInvalid([new("b", 0), new("r", 1), new("u", 2)]);
    }

    [Fact]
    public void ValidLongerPathPruning()
    {
        AssertValid([new("saku", 0), new("rani", 4), new("ha", 8)]);
    }

    [Fact]
    public void ValidPathWithMaxBufSize()
    {
        AssertValid([new("k", 0), new("akasata", 1)]);
    }

    [Fact]
    public void InvalidLongPathPruningFailure()
    {
        AssertInvalid([new("saku", 0), new("rani", 4), new("bha", 8)]);
    }

    [Fact]
    public void ValidFunyu()
    {
        AssertValid([new("fu", 0), new("nyu", 2)]);
    }

    [Fact]
    public void ValidKikiFunyu()
    {
        AssertValid([new("kiki", 0), new("fu", 4), new("nyu", 6)]);
    }

    [Fact]
    public void ValidFunyuFunyu()
    {
        AssertValid([new("fu", 0), new("nyu", 2), new("fu", 5), new("nyu", 7)]);
    }

    [Fact]
    public void ValidRyaRya()
    {
        AssertValid([new("rya", 0), new("rya", 3)]);
    }

    [Fact]
    public void ValidAshikka()
    {
        AssertValid([new("a", 0), new("shi", 1), new("k", 4), new("ka", 5)]);
    }

    [Fact]
    public void ValidAtTaTa()
    {
        AssertValid([new("at", 0), new("ta-ta", 2)]);
    }

    [Fact]
    public void ValidKikiAtTaTa()
    {
        AssertValid([new("kiki", 0), new("at", 4), new("ta-ta", 6)]);
    }

    [Fact]
    public void ValidKaNDotA()
    {
        AssertValid([new("ka", 0), new("n", 2), new(".", 3), new("a", 4)]);
    }

    [Fact]
    public void ValidFisshumanDot()
    {
        AssertValid([new("f", 0), new("i", 1), new("ss", 2), new("hu", 3), new("m", 4), new("a", 5), new("n.", 6)]);
    }

    [Fact]
    public void ValidSshuSshu()
    {
        AssertValid([new("ss", 0), new("hu", 3), new("ss", 4), new("hu", 6), new("ss", 8), new("hu", 10)]);
    }

    [Fact]
    public void ValidEkkusuWanEkkusu()
    {
        AssertValid([new("ekkusu", 0), new("wan.", 1), new("ekkusu", 4)]);
    }
}
