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

// C# port of mecari/base_japanese_node_test.cc.

using System.Text;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests;

public class BaseJapaneseNodeTest
{
    [Fact]
    public void PronsSize()
    {
        var node = new Node();
        node.AddPron("あ");
        node.AddPron("い");
        Assert.Equal(6, node.PronsSize());
    }

    [Fact]
    public void ConcatPron()
    {
        var node = new Node();
        node.AddPron("あ");
        node.AddPron("い");
        Assert.Equal("あい", Encoding.UTF8.GetString(node.ConcatPron()));
    }

    [Fact]
    public void FindProns()
    {
        ReadOnlySpan<byte> haystack = "あいたい"u8;
        var node = new Node();

        node.SetPron("あ");
        Assert.Equal(0, BaseJapaneseNodes.FindProns(haystack, node));

        node.SetPron("い");
        Assert.Equal(3, BaseJapaneseNodes.FindProns(haystack, node));

        node.SetPron("た");
        Assert.Equal(6, BaseJapaneseNodes.FindProns(haystack, node));

        node.SetPron("い");
        Assert.Equal(9, BaseJapaneseNodes.FindProns(haystack, node, 6));

        node.SetPron("たい");
        Assert.Equal(6, BaseJapaneseNodes.FindProns(haystack, node));

        node.SetPron("あ");
        node.AddPron("い");
        node.AddPron("たい");
        Assert.Equal(0, BaseJapaneseNodes.FindProns(haystack, node));

        node.SetPron("あ");
        node.AddPron("う");
        Assert.Equal(BaseJapaneseNodes.NPos, BaseJapaneseNodes.FindProns(haystack, node));

        node.SetPron("あい");
        node.AddPron("たい");
        node.AddPron("$");
        Assert.Equal(BaseJapaneseNodes.NPos, BaseJapaneseNodes.FindProns(haystack, node));
    }

    [Fact]
    public void LexicalAccents()
    {
        var node = new Node();
        node.SetPron("くりすます");
        ref BaseJapaneseSubNode subnode = ref node.SubNodes[0];
        Assert.True(subnode.LexAccentType.IsEmpty);
        Assert.Equal(0, subnode.LexAccentType.Count);
        subnode.SetLexAccentType([0, 3]);
        Assert.False(subnode.LexAccentType.IsEmpty);
        Assert.Equal(2, subnode.LexAccentType.Count);
        Assert.Equal<byte>([0, 3], [.. subnode.LexAccentType]);
    }
}
