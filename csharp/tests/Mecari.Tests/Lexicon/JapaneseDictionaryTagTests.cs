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


// C# port of mecari/lexicon/japanese_dictionary_tag_test.cc.

using Mecari.Lexicon;

namespace Mecari.Tests.Lexicon;

public class JapaneseDictionaryTagsStringTest
{
    private static string ToString(params JapaneseDictionaryTag[] tags) =>
        JapaneseDictionaryTags.TagsString(JapaneseDictionaryTags.Mask(tags));

    [Fact]
    public void ZeroTags()
    {
        Assert.Equal("", ToString());
    }

    [Fact]
    public void OneTag()
    {
        Assert.Equal("VERBATIM", ToString(JapaneseDictionaryTag.Verbatim));
        Assert.Equal("EMOJI", ToString(JapaneseDictionaryTag.Emoji));
        Assert.Equal("EMOJI_CONCISE", ToString(JapaneseDictionaryTag.EmojiConcise));
    }

    [Fact]
    public void TwoTags()
    {
        Assert.Equal("VERBATIM, EMOJI", ToString(JapaneseDictionaryTag.Verbatim, JapaneseDictionaryTag.Emoji));
        Assert.Equal("VERBATIM, EMOJI_CONCISE",
                     ToString(JapaneseDictionaryTag.Verbatim, JapaneseDictionaryTag.EmojiConcise));
        Assert.Equal("EMOJI, EMOJI_CONCISE", ToString(JapaneseDictionaryTag.Emoji, JapaneseDictionaryTag.EmojiConcise));
    }
}
