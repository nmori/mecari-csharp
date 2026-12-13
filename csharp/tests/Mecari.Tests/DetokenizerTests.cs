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


// C# port of mecari/detokenizer_test.cc.

namespace Mecari.Tests;

public class DetokenizerTest
{
    [Fact]
    public void HasPrecedingSpaceTest()
    {
        Assert.False(Detokenizer.HasPrecedingSpace("", ""));
        Assert.False(Detokenizer.HasPrecedingSpace("", "ab"));
        Assert.False(Detokenizer.HasPrecedingSpace("ab", ""));

        Assert.True(Detokenizer.HasPrecedingSpace("ab", "cd"));
        Assert.True(Detokenizer.HasPrecedingSpace("ab", "01"));
        Assert.True(Detokenizer.HasPrecedingSpace("ab", "01"));
        Assert.True(Detokenizer.HasPrecedingSpace(",", "a"));
        Assert.False(Detokenizer.HasPrecedingSpace("@", "&"));

        Assert.False(Detokenizer.HasPrecedingSpace("東京", "東京"));
        Assert.False(Detokenizer.HasPrecedingSpace("東京", "あい"));
        Assert.False(Detokenizer.HasPrecedingSpace("東京", "アイ"));
        Assert.False(Detokenizer.HasPrecedingSpace("東京", "ab"));
        Assert.False(Detokenizer.HasPrecedingSpace("あい", "東京"));
        Assert.False(Detokenizer.HasPrecedingSpace("あい", "あい"));
        Assert.False(Detokenizer.HasPrecedingSpace("あい", "アイ"));
        Assert.False(Detokenizer.HasPrecedingSpace("あい", "ab"));
        Assert.False(Detokenizer.HasPrecedingSpace("アイ", "東京"));
        Assert.False(Detokenizer.HasPrecedingSpace("アイ", "あい"));
        Assert.False(Detokenizer.HasPrecedingSpace("アイ", "アイ"));
        Assert.False(Detokenizer.HasPrecedingSpace("アイ", "ab"));
        Assert.False(Detokenizer.HasPrecedingSpace("ab", "東京"));
        Assert.False(Detokenizer.HasPrecedingSpace("ab", "あい"));
        Assert.False(Detokenizer.HasPrecedingSpace("ab", "アイ"));
    }

    [Fact]
    public void DetokenizeTest()
    {
        var input = new AnnotatedSentence();
        var t1 = new Token();
        var t2 = new Token();
        var t3 = new Token();
        input.Tokens.Add(t1);
        input.Tokens.Add(t2);
        input.Tokens.Add(t3);

        t1.Surface = "a";
        t2.Surface = "b";
        t3.Surface = "c";
        Assert.Equal("abc", Detokenizer.Detokenize(input));

        t2.HasPrecedingSpace = true;
        t3.HasPrecedingSpace = true;
        Assert.Equal("a b c", Detokenizer.Detokenize(input));

        t3.HasPrecedingSpace = false;
        Assert.Equal("a bc", Detokenizer.Detokenize(input));
    }

    [Fact]
    public void DetokenizeInitialSpaceTest()
    {
        var input = new AnnotatedSentence();
        var t = new Token { Surface = "a", HasPrecedingSpace = true };
        input.Tokens.Add(t);
        Assert.Equal(" a", Detokenizer.Detokenize(input));
    }
}
