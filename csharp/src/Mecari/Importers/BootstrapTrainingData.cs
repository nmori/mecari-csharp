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


// C# port of mecari/importers/bootstrap_training_data.h/.cc (C++ namespace
// mecari::import).

using System.Text;
using Mecari.Corpus;
using Mecari.Deps.Re2;
using Mecari.Semiotic;
using Subako.Nlp.Unicode;

namespace Mecari.Importers;

public static class BootstrapTrainingData
{
    private static void SetUnkLiteral(Token token)
    {
        token.PronParts.Clear();
        token.PronParts.Add(new Token.Types.PronPart { Pron = SpecialProns.UnkPron });
        token.TokenType = Token.Types.TokenType.Literal;
    }

    public static void MarkInvalidBoundaryTokensAsLiteral(AnnotatedSentence sentence)
    {
        Token? prev = null;
        // If the analyzer would not have a boundary here, make the whole thing
        // literal.
        foreach (Token token in sentence.Tokens)
        {
            if (prev != null && !token.HasPrecedingSpace &&
                !JapaneseLatticePopulator.IsJapaneseLatticeBoundaryAllowed(
                    Utf8Decode.UnsafeLastUtf8CodePoint(Encoding.UTF8.GetBytes(prev.Surface)),
                    Utf8Decode.UnsafeFirstUtf8CodePoint(Encoding.UTF8.GetBytes(token.Surface))))
            {
                SetUnkLiteral(prev);
                SetUnkLiteral(token);
            }
            prev = token;
        }
    }

    private static readonly Lazy<Re2Regex> TimePeriodRe = new(() => new Re2Regex(@"(?i)[ap]\.?[m]\.?"));

    /// <summary>
    /// Merge numbers that are over-split by mozc, such as 1,000 and 8億4,000万.
    /// The resulting merged tokens have token type LITERAL and the "*" pron.
    ///
    /// Also marks time period tokens, such as "am" in "am3:00".
    /// </summary>
    public static void MarkNumberTokensAsLiteral(AnnotatedSentence sentence)
    {
        var sentenceString = new List<byte>();
        var tokenSpans = new List<Span>(sentence.Tokens.Count);
        {
            uint begin = 0;
            foreach (Token token in sentence.Tokens)
            {
                var tokenSpan = new Span { BeginWs = begin, Begin = begin, End = 0 };
                if (token.HasPrecedingSpace)
                {
                    sentenceString.Add((byte)' ');
                    ++tokenSpan.Begin;
                }
                byte[] surface = Encoding.UTF8.GetBytes(token.Surface);
                sentenceString.AddRange(surface);
                int len = Utf8Decode.Utf8StrLen(surface);
                tokenSpan.End = tokenSpan.Begin + (uint)len;
                tokenSpans.Add(tokenSpan);
                begin = tokenSpan.End;
            }
        }
        var text = new Text();
        text.Set(sentenceString.ToArray());

        int curToken = 0;
        var rangesToDelete = new List<(int Begin, int End)>();
        List<NumericSpan> numSpans = JapaneseNumericSpans.FindNumericSpans(text);
        for (int curSpan = 0; curSpan < numSpans.Count; ++curSpan)
        {
            // Find the first token that overlaps with this number.
            while (curToken < tokenSpans.Count && tokenSpans[curToken].BeginWs < numSpans[curSpan].Span.BeginWs &&
                   tokenSpans[curToken].End < numSpans[curSpan].Span.End)
            {
                ++curToken;
            }
            if (curToken == tokenSpans.Count) break;

            // Decimal integer part is followed by a fractional part.
            // Expand the span to cover both.
            if (numSpans[curSpan].IsDecimalInt) ++curSpan;

            // Find the last token that covers this number.
            int endToken = curToken;
            while (tokenSpans[endToken].End < numSpans[curSpan].Span.End) ++endToken;

            if (tokenSpans[endToken].End != numSpans[curSpan].Span.End) continue;

            // Recognize some time intervals and mark them as literal.
            if (numSpans[curSpan].Digits.Count <= 2)
            {
                if (curToken != 0 && numSpans[curSpan].AsInt() <= JapaneseTimeVerbalization.MaxTimeHour &&
                    Re2Regex.FullMatch(sentence.Tokens[curToken - 1].Surface, TimePeriodRe.Value))
                {
                    --curToken;
                }
                else if (endToken != sentence.Tokens.Count - 1 && numSpans[curSpan].AsInt() <= 60 &&
                         Re2Regex.FullMatch(sentence.Tokens[endToken + 1].Surface, TimePeriodRe.Value))
                {
                    ++endToken;
                }
            }

            Token token = sentence.Tokens[curToken];
            ReadOnlyMemory<byte> surface =
                text.Utf8Slice((int)tokenSpans[curToken].Begin, (int)tokenSpans[endToken].End);
            token.Surface = Encoding.UTF8.GetString(surface.Span);
            token.TokenType = Token.Types.TokenType.Literal;
            token.PronParts.Clear();
            token.PronParts.Add(new Token.Types.PronPart { Pron = SpecialProns.UnkPron });

            rangesToDelete.Add((curToken + 1, endToken + 1));
            curToken = endToken + 1;
        }
        ProtoUtil.RemoveSubranges(sentence.Tokens, rangesToDelete);
    }

    /// <summary>
    /// Marks foreign affixes such as "z'haus" and "L'Anniversary" as literal.
    /// This is because Mozc splits them into 2 tokens ([z'][haus]) and the first
    /// token is literal.
    /// </summary>
    public static void MarkForeignAffixAsLiteral(AnnotatedSentence sentence)
    {
        Token? prev = null;
        foreach (Token token in sentence.Tokens)
        {
            if (prev != null && prev.TokenType == Token.Types.TokenType.Literal &&
                Encoding.UTF8.GetByteCount(prev.Surface) > 1 && prev.Surface.EndsWith('\'') &&
                !token.HasPrecedingSpace && token.Surface.Any(char.IsAsciiLetter))
            {
                SetUnkLiteral(token);
            }
            prev = token;
        }
    }

    private static readonly Dictionary<string, string> Days = new()
    {
        ["月"] = "げつよーび", ["火"] = "かよーび", ["水"] = "すいよーび", ["木"] = "もくよーび",
        ["金"] = "きんよーび", ["土"] = "どよーび", ["日"] = "にちよーび",
    };

    private static readonly Dictionary<string, string> DaysReadings = new()
    {
        ["月"] = "げつようび", ["火"] = "かようび", ["水"] = "すいようび", ["木"] = "もくようび",
        ["金"] = "きんようび", ["土"] = "どようび", ["日"] = "にちようび",
    };

    /// <summary>
    /// Fixes the pron of parenthesized day of the week.
    /// For example, in "2016年4月1日 (月)", the reading of 月 is changed from つき
    /// to げつよーび.
    /// </summary>
    public static void FixParenthesizedDayOfTheWeek(PronType pronType, AnnotatedSentence sentence)
    {
        string Surface(int i) => sentence.Tokens[i].Surface;
        Dictionary<string, string> days = pronType != PronType.Readings ? Days : DaysReadings;
        for (int i = 3; i < sentence.Tokens.Count - 1; ++i)
        {
            Token token = sentence.Tokens[i];
            if (!days.TryGetValue(token.Surface, out string? pron)) continue;
            if (Surface(i - 2) == "日" && Surface(i - 1) == "(" && Surface(i + 1) == ")")
            {
                token.PronParts.Clear();
                token.PronParts.Add(new Token.Types.PronPart { Pron = pron });
            }
        }
    }

    /// <summary>Fixes some 降り instances that mozc is not good at disambiguating.</summary>
    public static void FixOriFuriHomograph(AnnotatedSentence sentence)
    {
        for (int i = 2; i < sentence.Tokens.Count; ++i)
        {
            Token token = sentence.Tokens[i];
            if (!(token.Surface.StartsWith("降り", StringComparison.Ordinal) &&
                  token.PronParts[0].Pron.StartsWith("おり", StringComparison.Ordinal)))
            {
                continue;
            }

            Token prevToken = sentence.Tokens[i - 1];
            if (prevToken.Surface != "が" && prevToken.Surface != "は") continue;

            Token prevPrevToken = sentence.Tokens[i - 2];
            string prevPrevTokenSurface = prevPrevToken.Surface;
            string prevPrevTokenLastPron = prevPrevToken.PronParts[prevPrevToken.PronParts.Count - 1].Pron;
            if (!((prevPrevTokenSurface.EndsWith('雨') &&
                   (prevPrevTokenLastPron.EndsWith("あめ", StringComparison.Ordinal) ||
                    // e.g. 小雨{こさめ}
                    prevPrevTokenLastPron.EndsWith("さめ", StringComparison.Ordinal))) ||
                  (prevPrevTokenSurface.EndsWith('雪') &&
                   prevPrevTokenLastPron.EndsWith("ゆき", StringComparison.Ordinal))))
            {
                continue;
            }

            token.PronParts[0].Pron = "ふり" + token.PronParts[0].Pron["おり".Length..];
        }
    }

    /// <summary>[後]{ご}から → [後]{あと}から</summary>
    public static void FixAtoKaraHomograph(AnnotatedSentence sentence)
    {
        if (sentence.Tokens.Count < 2) return;
        for (int i = 0; i < sentence.Tokens.Count - 1; ++i)
        {
            Token token = sentence.Tokens[i];
            Token nextToken = sentence.Tokens[i + 1];
            if (token.Surface == "後" && token.PronParts.Count == 1 && token.PronParts[0].Pron == "ご" &&
                nextToken.Surface == "から")
            {
                token.PronParts[0].Pron = "あと";
            }
        }
    }

    // Not in the C++ header (file-level function in bootstrap_training_data.cc).
    public static void FixFloorKaiSandhi(AnnotatedSentence sentence)
    {
        for (int i = 2; i < sentence.Tokens.Count; ++i)
        {
            Token token = sentence.Tokens[i];
            if (!((token.Surface == "階" || token.Surface == "F") && token.PronParts[0].Pron == "かい"))
            {
                continue;
            }

            Token prevToken = sentence.Tokens[i - 1];
            if (prevToken.Surface == "3")
            {
                prevToken.PronParts[0].Pron = "さん";
                prevToken.TokenType = default;
            }
            else if (prevToken.Surface == "何")
            {
                prevToken.PronParts[0].Pron = "なん";
            }
            else
            {
                continue;
            }
            token.PronParts[0].Pron = "がい";
        }
    }

    /// <summary>
    /// 米ドル{あめりかどる} => 米ドル{べーどる}
    /// 英ポンド{いぎりす ぽんど} => 英ドル{えー ぽんど}
    /// </summary>
    public static void CanonicalizeCurrencyProns(PronType pronType, AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            if (token.Surface == "米ドル" && token.PronParts[0].Pron == "あめりかどる")
            {
                Token.Types.PronPart part = token.PronParts[0];
                part.LexAccentType.Clear();
                part.Pron = pronType == PronType.Prons ? "べーどる" : "べいどる";
            }
            else if (token.Surface == "英ポンド" && token.PronParts[0].Pron == "いぎりすぽんど")
            {
                Token.Types.PronPart part = token.PronParts[0];
                part.LexAccentType.Clear();
                part.Pron = pronType == PronType.Prons ? "えーぽんど" : "えいぽんど";
            }
        }
    }

    /// <summary>NHK: えぬえいちけー => えぬえちけー</summary>
    public static void FixNhkPron(PronType pronType, AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            if (AsciiStrToUpper(token.Surface).StartsWith("NHK", StringComparison.Ordinal) &&
                (token.PronParts[0].Pron.StartsWith("えぬえいちけー", StringComparison.Ordinal) ||
                 token.PronParts[0].Pron.StartsWith("えぬえいちけい", StringComparison.Ordinal) ||
                 token.PronParts[0].Pron.StartsWith("えぬえーちけー", StringComparison.Ordinal) ||
                 token.PronParts[0].Pron.StartsWith("えぬえいちけい", StringComparison.Ordinal)))
            {
                Token.Types.PronPart part = token.PronParts[0];
                part.LexAccentType.Clear();
                part.Pron = (pronType == PronType.Prons ? "えぬえちけー" : "えぬえちけい") +
                            part.Pron["えぬえいちけー".Length..];
            }
        }
    }

    // absl::AsciiStrToUpper: only ASCII letters are changed.
    private static string AsciiStrToUpper(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length; ++i)
        {
            if (char.IsAsciiLetterLower(chars[i])) chars[i] = (char)(chars[i] - 'a' + 'A');
        }
        return new string(chars);
    }

    /// <summary>
    /// Marks prons of ASCII surfaces as "*" because Mozc isn't that good
    /// at predicting them.
    /// </summary>
    public static void MarkAsciiAsLiteral(AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            if (token.Surface.All(char.IsAsciiLetter)) SetUnkLiteral(token);
        }
    }

    /// <summary>Applies all the fixes above in the correct order.</summary>
    public static void ApplyBootstrapDataFixes(PronType pronType, AnnotatedSentence sentence)
    {
        MarkInvalidBoundaryTokensAsLiteral(sentence);
        MarkNumberTokensAsLiteral(sentence);
        MarkForeignAffixAsLiteral(sentence);
        FixParenthesizedDayOfTheWeek(pronType, sentence);
        FixOriFuriHomograph(sentence);
        FixAtoKaraHomograph(sentence);
        FixFloorKaiSandhi(sentence);
        CanonicalizeCurrencyProns(pronType, sentence);
        FixNhkPron(pronType, sentence);
        MarkAsciiAsLiteral(sentence);
        MergeConsecutiveLiteralTokensUtil.MergeConsecutiveLiteralTokens(sentence);
    }

    /// <summary>Removes tokens with empty surfaces. This should be done after normalization.</summary>
    public static void RemoveTokensWithEmptySurface(AnnotatedSentence sentence)
    {
        var toRemove = new List<int>();
        for (int i = 0; i < sentence.Tokens.Count; ++i)
        {
            Token token = sentence.Tokens[i];
            if (token.Surface.Length == 0)
            {
                toRemove.Add(i);
                if (token.HasPrecedingSpace && i + 1 < sentence.Tokens.Count)
                {
                    sentence.Tokens[i + 1].HasPrecedingSpace = true;
                }
            }
        }
        ProtoUtil.RemoveAt(sentence.Tokens, toRemove);
    }
}
