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


// C# port of subako_nlp/text_matchers/text_matchers_emoji.h.

using Mecari.Deps.Icu;

namespace Subako.Nlp.TextMatchers;

using MultiCodePointEmojiMatcher = AnyOfT<
    SeqT<CodePointIsChar32T<BinaryPropertyPredicate>, CodePointIsChar32T<BinaryPropertyPredicate>>,
    SeqT<CodePointIsChar32T<BinaryPropertyPredicate>,
         AnyOfT<SeqT<OptT<CodePointIsChar32T<BinaryPropertyPredicate>>,
                     PlusT<AnyOfT<CodePointIsChar32T<InclusiveRangePredicate>,
                                  CodePointIsChar32T<InclusiveRangePredicate>>>,
                     EqCodePoint>,
                SeqT<OptT<CodePointIsChar32T<BinaryPropertyPredicate>>, CodePointIsChar32T<BlockPredicate>>,
                SeqT<OptT<CodePointIsChar32T<BinaryPropertyPredicate>>,
                     OptT<CodePointIsChar32T<BinaryPropertyPredicate>>,
                     StarT<SeqT<EqCodePoint,
                                CodePointIsChar32T<BinaryPropertyPredicate>,
                                OptT<CodePointIsChar32T<BinaryPropertyPredicate>>,
                                OptT<CodePointIsChar32T<BinaryPropertyPredicate>>>>>>>>;

public static partial class TextMatcher
{
    // Emoji sequences:
    // http://www.unicode.org/reports/tr51/tr51-10.html#Emoji_Sequences
    private static readonly MultiCodePointEmojiMatcher s_multiCodePointEmoji = AnyOf(
        // Emoji flag sequence, e.g. 🇯🇵.
        Seq(HasBinaryProperty(UProperty.RegionalIndicator),
            HasBinaryProperty(UProperty.RegionalIndicator)),

        // Emoji modifiers and combinators:
        Seq(HasBinaryProperty(UProperty.Emoji),
            AnyOf(
                // Emoji tag sequence, e.g. 🏴󠁧󠁢󠁥󠁮󠁧󠁿:
                Seq(
                    // U+1F3FB..U+1F3FF
                    Opt(HasBinaryProperty(UProperty.EmojiModifier)),

                    // tag_spec:
                    Plus(AnyOf(InclusiveRange(0xE0020, 0xE0040),
                               InclusiveRange(0xE005B, 0xE007E))),
                    // tag_term:
                    Eq(0xE007F)),

                // Combining marks, e.g. 🚬⃠:
                Seq(Opt(HasBinaryProperty(UProperty.VariationSelector)),
                    IsInBlock(UBlockCode.CombiningMarksForSymbols)),

                // 1. Emoji with presentation selector and/or modifier, e.g.
                // 👱🏻:
                // 2. Emoji ZWJ sequence, e.g. 👱🏻‍♀️:
                Seq(Opt(HasBinaryProperty(UProperty.VariationSelector)),
                    Opt(HasBinaryProperty(UProperty.EmojiModifier)),
                    Star(Seq(Eq(0x200D),  // Zero-width joiner
                             HasBinaryProperty(UProperty.Emoji),
                             Opt(HasBinaryProperty(UProperty.VariationSelector)),
                             Opt(HasBinaryProperty(UProperty.EmojiModifier))))))));

    /// <summary>
    /// Matches multi-code point emoji sequences (C++ <c>kMultiCodePointEmoji</c>).
    /// Emoji sequences: http://www.unicode.org/reports/tr51/tr51-10.html#Emoji_Sequences
    /// </summary>
    public static MultiCodePointEmojiMatcher MultiCodePointEmoji => s_multiCodePointEmoji;
}
