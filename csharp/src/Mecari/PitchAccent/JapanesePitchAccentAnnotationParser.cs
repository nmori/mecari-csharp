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

// C# port of mecari/pitch_accent/japanese_pitch_accent_annotation_parser.h/.cc.
//
// Errors are thrown as StatusException. As in C++, parts parsed before an
// error stay in the output container.
//
// Proto-based functions take `string` (proto string fields); the
// `PronAndLexAccents` variants take UTF-8 bytes and slice them without copying.
// All markers are ASCII, so char and byte offsets delimit the same substrings.

using System.Text;
using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using Mecari.Internal;

namespace Mecari.PitchAccent;

public static class JapanesePitchAccentAnnotationParser
{
    private static bool IsAsciiDigit(int c) => c is >= '0' and <= '9';

    private static bool IsAsciiAlpha(int c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    private static int ConsumeAccentNumber(ref ReadOnlySpan<byte> str)
    {
        int result = 0;
        while (!str.IsEmpty && IsAsciiDigit(str[0]))
        {
            result = unchecked(result * 10 + (str[0] - '0'));
            str = str[1..];
        }
        return result;
    }

    private static void ParseLexicalAccentTypes(ref ReadOnlySpan<byte> str, List<int> output)
    {
        str = str[1..];
        while (true)
        {
            if (str.IsEmpty || !IsAsciiDigit(str[0]))
            {
                throw Status.InvalidArgument("Expected comma-separated lexical accent types after _");
            }
            output.Add(ConsumeAccentNumber(ref str));
            if (str.IsEmpty || str[0] == '/') break;
            if (str[0] != ',')
            {
                throw Status.InvalidArgument(
                    "Invalid lexical accent format: expected a [,], got [" +
                    AbslStrings.Utf8SafeCHexEscape(str) + "]");
            }
            str = str[1..];
        }
    }

    private static int FindNextPronStartMarker(string str)
    {
        bool prevAsciiLetter = false;
        for (int i = 0; i < str.Length; ++i)
        {
            char c = str[i];
            // The ASCII letter check is to avoid parsing paralinguistic end
            // tags (e.g. > in <laugh>) as pitch accent markers.
            if ((c == '^') || (c == '>' && !prevAsciiLetter)) return i;
            prevAsciiLetter = IsAsciiAlpha(c);
        }
        return -1;
    }

    private static void ParsePronPartWithInlineAccent(string pronPartStr, RepeatedField<Token.Types.PronPart> pronParts)
    {
        var outPart = new Token.Types.PronPart();
        pronParts.Add(outPart);
        if (pronPartStr[0] == '^')
        {
            outPart.Accent ??= new Token.Types.PronPart.Types.Accent();
            outPart.Accent.BeginGroup = true;
            pronPartStr = pronPartStr[1..];
        }
        else if (pronPartStr[0] == '>')
        {
            outPart.Accent ??= new Token.Types.PronPart.Types.Accent();
            outPart.Accent.BeginGroup = false;
            pronPartStr = pronPartStr[1..];
        }

        // -1 is npos.
        int spellingSeparator = pronPartStr.IndexOf('/');

        // If there is another ^ or >, consider it a start of a new part.
        {
            int nextMarker = FindNextPronStartMarker(pronPartStr);
            if (nextMarker >= 0 && (spellingSeparator < 0 || nextMarker < spellingSeparator))
            {
                ParsePronPartWithInlineAccent(pronPartStr[nextMarker..], pronParts);
                pronPartStr = pronPartStr[..nextMarker];
            }
        }

        if (spellingSeparator >= 0)
        {
            outPart.Spelling = pronPartStr[(spellingSeparator + 1)..];
            pronPartStr = pronPartStr[..spellingSeparator];
        }

        int inlineDownPitchPos = pronPartStr.IndexOf('!');
        if (inlineDownPitchPos >= 0)
        {
            if (inlineDownPitchPos == 0)
            {
                throw Status.InvalidArgument($"Down-pitch indicator [!] without preceding pron: [{pronPartStr}]");
            }
            if (pronPartStr.IndexOf('!', inlineDownPitchPos + 1) >= 0)
            {
                throw Status.InvalidArgument($"Multiple ! in the same part: [{pronPartStr}]");
            }
            outPart.Accent ??= new Token.Types.PronPart.Types.Accent();
            outPart.Accent.Type = (uint)JapaneseMoras.LengthInMora(pronPartStr[..inlineDownPitchPos]);
            outPart.Pron += pronPartStr[..inlineDownPitchPos] + pronPartStr[(inlineDownPitchPos + 1)..];
        }
        else
        {
            outPart.Pron = pronPartStr;
        }

        if (outPart.Pron.Length == 0 && outPart.Accent != null)
        {
            throw Status.InvalidArgument("Accent annotation on an empty pron part");
        }
    }

    private static int CountSpaces(ReadOnlySpan<byte> input) => input.Count((byte)' ');

    // absl::StrSplit(input, ' ', absl::SkipEmpty()) over bytes; returns
    // (offset, length) pairs.
    private static List<(int Offset, int Length)> SplitBySpaceSkipEmpty(ReadOnlySpan<byte> input)
    {
        var result = new List<(int, int)>();
        int start = 0;
        for (int i = 0; i <= input.Length; ++i)
        {
            if (i == input.Length || input[i] == ' ')
            {
                if (i > start) result.Add((start, i - start));
                start = i + 1;
            }
        }
        return result;
    }

    // Parses a pronunciation part with dictionary accents.
    //
    // Lexical accent types may be specified at the end of the pron.
    // They are indicated by  an underscore (_) followed by a comma-separated
    // list of integers indicating lexical accent mora indices.
    // Example input: わり_0 ばし_1,2
    //
    // Does not validate the accents.
    public static void ParsePronPartWithLexicalAccents(ReadOnlyMemory<byte> pronPartStr, PronAndLexAccents outPart)
    {
        int pronEnd = pronPartStr.Span.IndexOfAny((byte)'_', (byte)'/');
        if (pronEnd == 0)
        {
            throw Status.InvalidArgument("Unexpected _ or / at the start of the pron part");
        }
        outPart.Pron = pronEnd < 0 ? pronPartStr : pronPartStr[..pronEnd];
        if (pronEnd < 0) return;
        ReadOnlySpan<byte> remaining = pronPartStr.Span[pronEnd..];
        if (!remaining.IsEmpty && remaining[0] == '_')
        {
            var accents = new List<int>();
            try
            {
                ParseLexicalAccentTypes(ref remaining, accents);
            }
            finally
            {
                // C++ appends through a back inserter, also on error.
                foreach (int a in accents) outPart.Accents.Add(unchecked((byte)a));
            }
        }
        if (!remaining.IsEmpty && remaining[0] == '/')
        {
            outPart.Spelling = pronPartStr[(pronPartStr.Length - remaining.Length + 1)..];
        }
    }

    /// <inheritdoc cref="ParsePronPartWithLexicalAccents(ReadOnlyMemory{byte}, PronAndLexAccents)"/>
    public static void ParsePronPartWithLexicalAccents(string pronPartStr, PronAndLexAccents outPart) =>
        ParsePronPartWithLexicalAccents(Encoding.UTF8.GetBytes(pronPartStr), outPart);

    // Parses a pronunciation with dictionary accents.
    //
    // Pronunciation may contain multiple parts separated by spaces.
    public static void ParsePronWithLexicalAccents(string input, RepeatedField<Token.Types.PronPart> pronParts)
    {
        if (input.Length == 0) return;
        if (input.Contains('!')) throw Status.InvalidArgument("Unexpected ! in lexicon pron");
        if (input.Contains('^')) throw Status.InvalidArgument("Unexpected ^ in lexicon pron");

        byte[] bytes = Encoding.UTF8.GetBytes(input);
        pronParts.Capacity = Math.Max(pronParts.Capacity, pronParts.Count + CountSpaces(bytes) + 1);
        foreach ((int offset, int length) in SplitBySpaceSkipEmpty(bytes))
        {
            ReadOnlySpan<byte> pronPartStr = bytes.AsSpan(offset, length);
            var outPart = new Token.Types.PronPart();
            pronParts.Add(outPart);
            int pronEnd = pronPartStr.IndexOfAny((byte)'_', (byte)'/');
            if (pronEnd == 0)
            {
                throw Status.InvalidArgument("Unexpected _ or / at the start of the pron part");
            }
            outPart.Pron = Encoding.UTF8.GetString(pronEnd < 0 ? pronPartStr : pronPartStr[..pronEnd]);
            if (pronEnd < 0) continue;
            ReadOnlySpan<byte> remaining = pronPartStr[pronEnd..];
            if (!remaining.IsEmpty && remaining[0] == '_')
            {
                var accents = new List<int>();
                try
                {
                    ParseLexicalAccentTypes(ref remaining, accents);
                }
                finally
                {
                    foreach (int a in accents) outPart.LexAccentType.Add(unchecked((uint)a));
                }
            }
            if (!remaining.IsEmpty && remaining[0] == '/')
            {
                outPart.Spelling = Encoding.UTF8.GetString(remaining[1..]);
            }
        }
    }

    // Same as above, but output to a list of `PronAndLexAccents`. The parts
    // slice `input` (no copies).
    public static void ParsePronWithLexicalAccents(ReadOnlyMemory<byte> input, List<PronAndLexAccents> pronParts)
    {
        ReadOnlySpan<byte> span = input.Span;
        if (span.IsEmpty) return;
        if (span.Contains((byte)'!')) throw Status.InvalidArgument("Unexpected ! in lexicon pron");
        if (span.Contains((byte)'^')) throw Status.InvalidArgument("Unexpected ^ in lexicon pron");
        pronParts.Capacity = Math.Max(pronParts.Capacity, pronParts.Count + CountSpaces(span) + 1);
        foreach ((int offset, int length) in SplitBySpaceSkipEmpty(span))
        {
            var part = new PronAndLexAccents();
            pronParts.Add(part);
            ParsePronPartWithLexicalAccents(input.Slice(offset, length), part);
        }
    }

    /// <inheritdoc cref="ParsePronWithLexicalAccents(ReadOnlyMemory{byte}, List{PronAndLexAccents})"/>
    public static void ParsePronWithLexicalAccents(string input, List<PronAndLexAccents> pronParts) =>
        ParsePronWithLexicalAccents(Encoding.UTF8.GetBytes(input), pronParts);

    // Parses a pronunciation with subscript-style inline accents.
    //
    // Pronunciation may contain multiple parts separated by spaces.
    //
    // Each part consists of the pron, pitch accent information, and optional
    // lexical accent types. Pitch accent phrase start is indicated by a leading
    // "^". The down pitch position is indicated by "!" after the accent position.
    //
    // Does not create the accent field on a part if it has the flat non-start
    // accent. Call `PopulateFlatAccentsInPronParts` if this is needed.
    //
    // Example input: ^さ!ん てん ^ごー はち
    public static void ParsePronWithInlineAccents(string input, RepeatedField<Token.Types.PronPart> pronParts)
    {
        if (input.Length == 0) return;
        foreach (char c in input)
        {
            if (IsAsciiDigit(c)) throw Status.InvalidArgument("Unexpected digit in pron with accents");
        }
        if (input.Contains('_')) throw Status.InvalidArgument("Unexpected _ in pron with accents");

        pronParts.Capacity = Math.Max(pronParts.Capacity, pronParts.Count + input.Count(c => c == ' ') + 1);
        foreach (string pronPartStr in input.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            ParsePronPartWithInlineAccent(pronPartStr, pronParts);
        }
    }

    private static void AppendPartForMessage(StringBuilder output, Token.Types.PronPart part)
    {
        try
        {
            CorpusToLtsv.ToString(part, output, CorpusToLtsv.MCorpusSentenceFlags);
        }
        catch (StatusException)
        {
            output.Append(part.Pron);
        }
    }

    // Checks that there is at most one down-pitch mora (!) between each pair of
    // phrase starts (^).
    public static void ValidateSingleDownPitchPerAccentPhrase(IReadOnlyList<Token.Types.PronPart> pronParts)
    {
        const int kNone = -1;
        int prevBoundary = kNone;
        int prevDownPitch = kNone;
        for (int i = 0; i < pronParts.Count; ++i)
        {
            Token.Types.PronPart part = pronParts[i];
            if (part.Accent == null) continue;
            if (part.Accent.BeginGroup)
            {
                prevBoundary = i;
                prevDownPitch = kNone;
            }
            if (part.Accent.Type != 0)
            {
                if (prevDownPitch != kNone)
                {
                    // C++ throws std::out_of_range from Span::subspan when there
                    // was no phrase start.
                    ArgumentOutOfRangeException.ThrowIfNegative(prevBoundary);
                    var joined = new StringBuilder();
                    for (int j = prevBoundary; j <= i; ++j)
                    {
                        if (j != prevBoundary) joined.Append(' ');
                        AppendPartForMessage(joined, pronParts[j]);
                    }
                    throw Status.InvalidArgument("Multiple down-pitch in " + joined);
                }
                prevDownPitch = (int)part.Accent.Type;
            }
        }
    }

    // Checks that the down-pitch (!) is not placed on ん, ー, or っ.
    public static void ValidateDownPitchMoras(IReadOnlyList<Token.Types.PronPart> pronParts)
    {
        foreach (Token.Types.PronPart part in pronParts)
        {
            if (part.Accent == null || part.Accent.Type == 0) continue;
            List<string> moras = JapaneseMoras.SplitIntoMoras(part.Pron);
            string downPitchMora = moras[(int)part.Accent.Type - 1];
            if (downPitchMora == "ん" || downPitchMora == "ー" || downPitchMora == "っ")
            {
                var partStr = new StringBuilder();
                AppendPartForMessage(partStr, part);
                throw Status.InvalidArgument($"Invalid down-pitch on {downPitchMora} in {partStr}");
            }
        }
    }

    // Validates that lexical accents are in-bounds
    public static void ValidateLexicalAccentBounds(PronAndLexAccents part)
    {
        if (part.Accents.Count == 0) return;
        int numMoras = JapaneseMoras.LengthInMora(part.Pron.Span);
        foreach (byte accent in part.Accents)
        {
            if (accent > numMoras) throw Status.InvalidArgument("Lexical accent out-of-bounds");
        }
    }
}
