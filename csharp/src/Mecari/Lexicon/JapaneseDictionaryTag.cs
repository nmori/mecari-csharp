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

// C# port of mecari/lexicon/japanese_dictionary_tag.h/.cc.
//
// `JapaneseDictionaryTagMaskType` (C++ `std::uint8_t`) is `byte`.

using System.Text;
using Mecari.Deps.Abseil;
using DictionaryTag = Mecari.Token.Types.DictionaryTag;

namespace Mecari.Lexicon;

public enum JapaneseDictionaryTag : byte
{
    Unknown = 0,            // for forward-compatibility
    Verbatim = 1,           // e.g. !{かんたんふ}
    Emoji = 1 << 1,         // e.g. ✅{しろぬき の ちぇっく}
    EmojiConcise = 1 << 2,  // e.g. ✅{ちぇっく}
}

public static class JapaneseDictionaryTags
{
    // C++ `JapaneseDictionaryTagsMask`.
    public static byte Mask(params ReadOnlySpan<JapaneseDictionaryTag> tags)
    {
        byte result = 0;
        foreach (JapaneseDictionaryTag tag in tags) result |= (byte)tag;
        return result;
    }

    // C++ `JapaneseDictionaryTagsString`.
    public static string TagsString(byte tags)
    {
        var @out = new StringBuilder();
        if (tags != 0)
        {
            while (true)
            {
                byte tag = (byte)(tags & ~(tags - 1));
                @out.Append(TagString((JapaneseDictionaryTag)tag));
                tags = (byte)(tags & ~tag);
                if (tags == 0) break;
                @out.Append(", ");
            }
        }
        return @out.ToString();
    }

    // C++ `JapaneseDictionaryTagString` (also `operator<<`).
    public static string TagString(JapaneseDictionaryTag tag) => tag switch
    {
        JapaneseDictionaryTag.Unknown => "TAG_UNKNOWN",
        JapaneseDictionaryTag.Verbatim => "VERBATIM",
        JapaneseDictionaryTag.Emoji => "EMOJI",
        JapaneseDictionaryTag.EmojiConcise => "EMOJI_CONCISE",
        _ => "TAG_UNKNOWN",
    };

    // C++ `JapaneseDictionaryTagFromProto`. Throws an InvalidArgument
    // `StatusException` for an invalid tag.
    public static JapaneseDictionaryTag FromProto(int protoDictionaryTag) => protoDictionaryTag switch
    {
        (int)DictionaryTag.TagVerbatim => JapaneseDictionaryTag.Verbatim,
        (int)DictionaryTag.TagEmoji => JapaneseDictionaryTag.Emoji,
        (int)DictionaryTag.TagEmojiConcise => JapaneseDictionaryTag.EmojiConcise,
        _ => throw Status.InvalidArgument("Invalid dictionary tag: " + protoDictionaryTag),
    };

    // C++ `JapaneseDictionaryTagToProto`.
    public static DictionaryTag ToProto(JapaneseDictionaryTag tag) => tag switch
    {
        JapaneseDictionaryTag.Verbatim => DictionaryTag.TagVerbatim,
        JapaneseDictionaryTag.Emoji => DictionaryTag.TagEmoji,
        JapaneseDictionaryTag.EmojiConcise => DictionaryTag.TagEmojiConcise,
        _ => DictionaryTag.TagUnknown,
    };
}
