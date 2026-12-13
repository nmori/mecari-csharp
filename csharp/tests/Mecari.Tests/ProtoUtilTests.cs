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


// C# port of mecari/proto_util_test.cc.

using Google.Protobuf.Collections;

namespace Mecari.Tests;

public class ProtoUtilTest
{
    private static AnnotatedSentence MakeSentence(params string[] surfaces)
    {
        var sentence = new AnnotatedSentence();
        foreach (string s in surfaces) sentence.Tokens.Add(new Token { Surface = s });
        return sentence;
    }

    [Fact]
    public void ExtractAndAppendElements()
    {
        AnnotatedSentence src = MakeSentence("a", "b");
        AnnotatedSentence dst = MakeSentence("x");

        ProtoUtil.ExtractAndAppendElements(src.Tokens, dst.Tokens);

        Assert.Empty(src.Tokens);
        Assert.Equal(3, dst.Tokens.Count);
        Assert.Equal("x", dst.Tokens[0].Surface);
        Assert.Equal("a", dst.Tokens[1].Surface);
        Assert.Equal("b", dst.Tokens[2].Surface);
    }

    [Fact]
    public void RemoveAtPreservesOrderAndHandlesUnsortedSet()
    {
        AnnotatedSentence sentence = MakeSentence("a", "b", "c", "d", "e");

        var toRemove = new HashSet<int> { 3, 1 };
        Assert.Equal(2, ProtoUtil.RemoveAt(sentence.Tokens, toRemove));

        Assert.Equal(["a", "c", "e"], sentence.Tokens.Select(t => t.Surface));
    }

    [Fact]
    public void RemoveAtEmptyAndAll()
    {
        AnnotatedSentence sentence = MakeSentence("a", "b");

        Assert.Equal(0, ProtoUtil.RemoveAt(sentence.Tokens, new List<int>()));
        Assert.Equal(2, sentence.Tokens.Count);

        Assert.Equal(2, ProtoUtil.RemoveAt(sentence.Tokens, new List<int> { 1, 0, 1 }));
        Assert.Empty(sentence.Tokens);
    }

    [Fact]
    public void RemoveSubranges()
    {
        AnnotatedSentence sentence = MakeSentence("a", "b", "c", "d", "e", "f");

        var subranges = new List<(int, int)> { (1, 3), (2, 2), (4, 6) };
        Assert.Equal(4, ProtoUtil.RemoveSubranges(sentence.Tokens, subranges));

        Assert.Equal(["a", "d"], sentence.Tokens.Select(t => t.Surface));
    }

    [Fact]
    public void SortAndUnique()
    {
        var values = new RepeatedField<int>();
        foreach (int v in new[] { 3, 1, 2, 3, 1, 4 }) values.Add(v);
        ProtoUtil.SortAndUnique(values);
        Assert.Equal([1, 2, 3, 4], values);
    }
}
