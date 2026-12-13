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

// C# port of mecari/foreign_script/foreign_to_kana/short_string_prefix_map_test.cc.
//
// The C++ test embeds testdata/prefix_map_test.tsv compiled by the
// build_short_string_prefix_map_data genrule; here the data is built at test time
// with the ported builder.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Testing;
using Mecari.ForeignScript.ForeignToKana;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

internal static class ForeignToKanaTestData
{
    // Reads a repository test data file with LF line endings (a Windows checkout
    // may have CRLF).
    public static byte[] ReadLf(string repoRelativePath)
    {
        byte[] data = File.ReadAllBytes(RepoPaths.Resolve(repoRelativePath));
        var result = new List<byte>(data.Length);
        for (int i = 0; i < data.Length; ++i)
        {
            if (data[i] == '\r' && i + 1 < data.Length && data[i + 1] == '\n') continue;
            result.Add(data[i]);
        }
        return [.. result];
    }
}

public sealed class ShortStringPrefixMapTest
{
    private readonly ShortStringPrefixMap _map;

    public ShortStringPrefixMapTest()
    {
        byte[] tsv = ForeignToKanaTestData.ReadLf("mecari/foreign_script/foreign_to_kana/testdata/prefix_map_test.tsv");
        byte[] data = BuildShortStringPrefixMapData.Build(tsv, inverse: false);
        _map = ShortStringPrefixMap.Create(
            Fbs.ShortStringPrefixMapDataFb.GetRootAsShortStringPrefixMapDataFb(new ByteBuffer(data)));
    }

    private string Lpm(string input) =>
        Encoding.UTF8.GetString(_map.LongestPrefixMatch(Encoding.UTF8.GetBytes(input)).Value.Span);

    private bool IsKeyPrefix(string s) => _map.IsKeyPrefix(Encoding.UTF8.GetBytes(s));

    [Fact]
    public void LongestPrefixMatch()
    {
        Assert.Equal("1", Lpm("abc"));
        Assert.Equal("1", Lpm("abcd"));
        Assert.Equal("2", Lpm("bc"));
        Assert.Equal("", Lpm("b"));
        Assert.Equal("", Lpm(""));
    }

    [Fact]
    public void IsKeyPrefixTest()
    {
        // TSV content (keys):  "abc", "bc", "cde", "de", "e"

        // Exact keys are valid key prefixes.
        Assert.True(IsKeyPrefix("e"));
        Assert.True(IsKeyPrefix("bc"));
        Assert.True(IsKeyPrefix("de"));
        Assert.True(IsKeyPrefix("abc"));
        Assert.True(IsKeyPrefix("cde"));

        // Genuine proper prefixes: strings that are strict prefixes of some key.
        Assert.True(IsKeyPrefix("a"));
        Assert.True(IsKeyPrefix("ab"));
        Assert.True(IsKeyPrefix("b"));
        Assert.True(IsKeyPrefix("c"));
        Assert.True(IsKeyPrefix("cd"));
        Assert.True(IsKeyPrefix("d"));

        // Strings that share no prefix with any key.
        Assert.False(IsKeyPrefix("x"));
        Assert.False(IsKeyPrefix("xy"));
        // "b" is a prefix of "bc", but "ba" is not
        Assert.False(IsKeyPrefix("ba"));

        // Empty string is never a valid prefix.
        Assert.False(IsKeyPrefix(""));

        // A string longer than the longest key cannot be a valid prefix.
        Assert.False(IsKeyPrefix("abcd"));
        Assert.False(IsKeyPrefix("cdex"));
    }

    // Not in C++: the builder output is deterministic.
    [Fact]
    public void BuilderIsDeterministic()
    {
        byte[] tsv = ForeignToKanaTestData.ReadLf("mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.tsv");
        Assert.Equal(BuildShortStringPrefixMapData.Build(tsv, inverse: true),
                     BuildShortStringPrefixMapData.Build(tsv, inverse: true));
        Assert.Equal(BuildShortStringPrefixMapData.Build(tsv, inverse: false),
                     BuildShortStringPrefixMapData.Build(tsv, inverse: false));
    }
}
