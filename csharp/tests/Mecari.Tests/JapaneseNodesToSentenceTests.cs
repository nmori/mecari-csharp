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

// C# port of mecari/japanese_nodes_to_sentence_test.cc.
//
// The C++ typed test suite becomes an abstract generic test class with one
// derived class per instantiation (PopulatorOnlyNode, MecabNode, MecariNode,
// MecariPronOnlyNode).

using Mecari.MecabMozc;
using Subako.Nlp.Testing;

namespace Mecari.Tests;

public abstract class PopulateAnalyzerResultTest<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNodeWithAccent
{
    // C++ `Node(text.utf8_slice(surfaceBegin, surfaceEnd), begin, end)`.
    protected abstract TNode NewNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin, int end);

    private TNode NewNode(Text text, int surfaceBegin, int surfaceEnd, int begin, int end) =>
        NewNode(text.Utf8Slice(surfaceBegin, surfaceEnd), text.CodePointToUtf8Index(surfaceBegin), begin, end);

    [Fact]
    public void Basic()
    {
        Text text = Text.FromUTF8("京都大学 大学院.");

        TNode node1 = NewNode(text, 0, 2, 0, 2);  // 京都
        node1.SetPron("きょーと", 2);

        TNode node2 = NewNode(text, 2, 4, 2, 4);  // 大学
        node2.AddPron("だい", 3, 0);
        node2.AddPron("がく");

        TNode node3 = NewNode(text, 5, 8, 4, 8);  // 大学院
        node3.SetPron("だいがくいん", 2);
        node3.AddAttribute(JapaneseNodeAttribute.CompoundNode);

        TNode node4 = NewNode(text, 8, 9, 8, 9);  // .
        node4.SetPron("sil-m");
        node4.AddAttribute(JapaneseNodeAttribute.LiteralNode);

        List<TNode> nodes = [node1, node2, node3, node4];

        var sentence = new AnnotatedSentence();
        JapaneseNodesToSentence.PopulateAnalyzerResult(text, nodes, sentence);

        ProtoAssert.EqualsProto("""
            tokens {
              surface: "京都" pron_parts { pron: "きょーと" lex_accent_type: 2 }
            }
            tokens {
              surface: "大学"
              pron_parts { pron: "だい" lex_accent_type: [0, 3] }
              pron_parts { pron: "がく" }
            }
            tokens {
              surface: "大学院"
              pron_parts { pron: "だいがくいん" lex_accent_type:2 }
              token_type: COMPOUND
              has_preceding_space: true
            }
            tokens {
              surface: "."
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            """, sentence);
    }

    [Fact]
    public void Sil()
    {
        Text text = Text.FromUTF8(".(");

        TNode node1 = NewNode(text, 0, 1, 0, 1);
        node1.SetPron("sil-m");
        node1.AddAttribute(JapaneseNodeAttribute.AnySilNode);

        TNode node2 = NewNode(text, 1, 2, 1, 2);
        node2.SetPron("sil-s");
        node2.AddAttribute(JapaneseNodeAttribute.AnySilNode);

        List<TNode> nodes = [node1, node2];

        var sentence = new AnnotatedSentence();
        JapaneseNodesToSentence.PopulateAnalyzerResult(text, nodes, sentence);

        ProtoAssert.EqualsProto("""
            tokens {
              surface: ".("
              pron_parts { pron: "sil" }
              token_type: COMPOUND
            }
            """, sentence);
    }
}

public class PopulateAnalyzerResultTest_PopulatorOnlyNode
    : PopulateAnalyzerResultTest<JapaneseNodePopulatorOnly, JapaneseSubNodePopulatorOnly>
{
    protected override JapaneseNodePopulatorOnly NewNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset,
                                                         int begin, int end) =>
        new(surface, surfaceUtf8Offset, begin, end);
}

public class PopulateAnalyzerResultTest_MecabNode : PopulateAnalyzerResultTest<JapaneseNodeMecab, JapaneseSubNodeMecab>
{
    protected override JapaneseNodeMecab NewNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin,
                                                 int end) =>
        new(surface, surfaceUtf8Offset, begin, end);
}

public class PopulateAnalyzerResultTest_MecariNode
    : PopulateAnalyzerResultTest<JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>
{
    protected override JapaneseNodeMecari NewNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin,
                                                  int end) =>
        new(surface, surfaceUtf8Offset, begin, end);
}

public class PopulateAnalyzerResultTest_MecariPronOnlyNode
    : PopulateAnalyzerResultTest<JapaneseNodeMecariPronOnly, JapaneseSubNodeMecariPronOnly>
{
    protected override JapaneseNodeMecariPronOnly NewNode(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset,
                                                          int begin, int end) =>
        new(surface, surfaceUtf8Offset, begin, end);
}
