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

// C# port of mecari/foreign_script/foreign_to_kana/foreign_to_kana_test.cc.

using Mecari.ForeignScript.ForeignToKana;
using Xunit;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

public sealed class ForeignToKanaConverterTest
{
    private readonly ForeignToKanaConverter _converter =
        ForeignToKanaConverter.Create(ForeignToKanaTestModels.BuildTestModelBuffer());

    [Fact]
    public void SingleWordWithFullCoverage()
    {
        List<WordResult> results = _converter.Convert("world");
        Assert.Single(results);
        Assert.Equal("world", results[0].SurfaceString);
        Assert.True(results[0].Ok, results[0].Error?.ToString());
    }

    [Fact]
    public void UnknownWordReturnsError()
    {
        List<WordResult> results = _converter.Convert("xyz");
        Assert.Single(results);
        Assert.Equal("xyz", results[0].SurfaceString);
        Assert.False(results[0].Ok);
    }

    [Fact]
    public void MultipleWhitespaceDelimitedTokens()
    {
        List<WordResult> results = _converter.Convert("world lord");
        Assert.Equal(2, results.Count);
        Assert.Equal("world", results[0].SurfaceString);
        Assert.Equal("lord", results[1].SurfaceString);
        Assert.True(results[0].Ok, results[0].Error?.ToString());
        Assert.True(results[1].Ok, results[1].Error?.ToString());
    }

    [Fact]
    public void EmptyStringReturnsEmpty()
    {
        Assert.Empty(_converter.Convert(""));
    }

    [Fact]
    public void MixedCoverageTokens()
    {
        // "word" has coverage; "xyz" does not.
        List<WordResult> results = _converter.Convert("word xyz");
        Assert.Equal(2, results.Count);
        Assert.True(results[0].Ok, results[0].Error?.ToString());
        Assert.False(results[1].Ok);
    }

    [Fact]
    public void UnconvertibleTokenWithManyPathsFails()
    {
        // "a" and "aa" split the run of a's in exponentially many ways, and every
        // path is only found to be invalid at the leading "bh".
        string token = "b" + new string('a', 60);
        List<WordResult> results = _converter.Convert(token);
        Assert.Single(results);
        Assert.False(results[0].Ok);
    }
}

// Not in the C++ test: exercises the released model (skipped when absent).
public sealed class ForeignToKanaReleasedModelTest(ITestOutputHelper output)
{
    [Theory]
    [InlineData("google")]
    [InlineData("mecari")]
    [InlineData("computer")]
    [InlineData("Zürich")]
    [InlineData("hello world")]
    public void ConvertsWords(string word)
    {
        var converter = ForeignToKanaConverter.Create(ForeignToKanaTestModels.LoadReleasedModelOrSkip());
        List<WordResult> results = converter.Convert(word);
        foreach (WordResult r in results) output.WriteLine($"{r.SurfaceString} -> {r.HiraganaString} {r.Error}");
        Assert.NotEmpty(results);
        Assert.All(results, r => Assert.True(r.Ok, r.Error?.ToString()));
    }
}
