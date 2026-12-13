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


// C# port of mecari/corpus_to_ltsv.h/.cc.

using System.Text;
using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using Subako.Nlp.Textproto;

namespace Mecari;

[Flags]
public enum LtsvOutputFlags
{
    None = 0,

    /// <summary>Do not output <c>eos:true</c> for tokens that have the <c>eos</c> attribute.</summary>
    SkipEos = 1,

    /// <summary>Do not output lexical accents.</summary>
    SkipLexicalAccents = 1 << 1,

    /// <summary>Do not output actual accents.</summary>
    SkipAccents = 1 << 2,

    /// <summary>Do not output token.summary.</summary>
    SkipSummary = 1 << 3,

    /// <summary>Do not output pos, cost, lid, and rid.</summary>
    SkipMecabAttributes = 1 << 4,

    /// <summary>Do not output accent continuation markers (&gt;).</summary>
    NoAccentContinuationMarkers = 1 << 5,

    /// <summary>Populate spelling on pron and reading parts, e.g. じゅー_0/十.</summary>
    Spelling = 1 << 6,
}

public static class CorpusToLtsv
{
    /// <summary>Flags for corpus sentence output in LTSV format.</summary>
    public const LtsvOutputFlags LtsvCorpusSentenceFlags = LtsvOutputFlags.SkipLexicalAccents;

    /// <summary>Flags for dictionary output in LTSV format.</summary>
    public const LtsvOutputFlags LtsvDictionaryFlags = LtsvOutputFlags.Spelling;

    /// <summary>Flags for corpus sentence output in mcorpus format.</summary>
    public const LtsvOutputFlags MCorpusSentenceFlags =
        LtsvOutputFlags.SkipLexicalAccents | LtsvOutputFlags.NoAccentContinuationMarkers;

    /// <summary>
    /// Emit a single pron part in the same format as LTSV values. On error the
    /// pron is still appended to <paramref name="output"/> before throwing.
    /// </summary>
    public static void ToString(Token.Types.PronPart part, StringBuilder output, LtsvOutputFlags flags = 0)
    {
        if ((flags & LtsvOutputFlags.SkipAccents) == 0 && part.Accent != null)
        {
            if (part.Accent.BeginGroup)
            {
                output.Append('^');
            }
            else if ((flags & LtsvOutputFlags.NoAccentContinuationMarkers) == 0)
            {
                output.Append('>');
            }
            if (part.Accent.Type != 0)
            {
                List<string> moras = JapaneseMoras.SplitIntoMoras(part.Pron);
                if (part.Accent.Type > moras.Count)
                {
                    output.Append(part.Pron);
                    throw Status.InvalidArgument(
                        $"Invalid accent type {part.Accent.Type} for a pron with {moras.Count} moras " +
                        $"[{string.Join(" ", moras)}] in [{part.Pron}]");
                }
                int type = (int)part.Accent.Type;
                for (int i = 0; i < type; ++i) output.Append(moras[i]);
                output.Append('!');
                for (int i = type; i < moras.Count; ++i) output.Append(moras[i]);
            }
            else
            {
                output.Append(part.Pron);
            }
        }
        else
        {
            output.Append(part.Pron);
        }
        if ((flags & LtsvOutputFlags.SkipLexicalAccents) == 0 && part.LexAccentType.Count != 0)
        {
            output.Append('_').Append(string.Join(",", part.LexAccentType));
        }
        if ((flags & LtsvOutputFlags.Spelling) != 0 && part.Spelling.Length != 0)
        {
            output.Append('/').Append(part.Spelling);
        }
    }

    /// <summary>Emit pron parts in the same format as LTSV values.</summary>
    public static void ToString(RepeatedField<Token.Types.PronPart> pronParts, StringBuilder output,
                                LtsvOutputFlags flags = 0)
    {
        var errors = new List<string>();
        bool first = true;
        foreach (Token.Types.PronPart part in pronParts)
        {
            if (!first) output.Append(' ');
            first = false;
            try
            {
                ToString(part, output, flags);
            }
            catch (StatusException e)
            {
                errors.Add(e.Message);
            }
        }
        if (errors.Count != 0) throw Status.InvalidArgument(string.Join("\n", errors));
    }

    public static string ToString(RepeatedField<Token.Types.PronPart> pronParts, LtsvOutputFlags flags = 0)
    {
        var result = new StringBuilder();
        ToString(pronParts, result, flags);
        return result.ToString();
    }

    public static string ToLtsv(Token token, LtsvOutputFlags flags = 0)
    {
        var result = new StringBuilder();
        ToLtsv(token, result, flags);
        return result.ToString();
    }

    private static StatusException WithContext(StatusException e, string context) =>
        new(e.Code, $"{e.Message}; {context}", e);

    /// <summary>Emits <paramref name="token"/> as single-line string.</summary>
    public static void ToLtsv(Token token, StringBuilder output, LtsvOutputFlags flags = 0)
    {
        output.Append("surface:").Append(token.Surface);
        if (token.PronParts.Count != 0)
        {
            output.Append("\tpron:");
            try
            {
                ToString(token.PronParts, output, flags);
            }
            catch (StatusException e)
            {
                throw WithContext(e, "in:\n" + TextprotoPrint.Utf8TextProto(token));
            }
        }
        if (token.ReadingParts.Count != 0)
        {
            output.Append("\treading:");
            try
            {
                ToString(token.ReadingParts, output, flags);
            }
            catch (StatusException e)
            {
                throw WithContext(e, "in:\n" + TextprotoPrint.Utf8TextProto(token));
            }
        }
        void Add(string key, string value) => output.Append('\t').Append(key).Append(':').Append(value);

        if (token.HasPrecedingSpace) Add("has_preceding_space", "true");
        switch (token.TokenType)
        {
            case Token.Types.TokenType.Compound:
                Add("token_type", "COMPOUND");
                break;
            case Token.Types.TokenType.CompoundPreferTags:
                Add("token_type", "COMPOUND_PREFER_TAGS");
                break;
            case Token.Types.TokenType.Literal:
                Add("token_type", "LITERAL");
                break;
            case Token.Types.TokenType.Passthrough:
                Add("token_type", "PASSTHROUGH");
                break;
            case Token.Types.TokenType.Token:
            default:
                break;
        }

        if (token.Eos && (flags & LtsvOutputFlags.SkipEos) == 0) Add("eos", "true");
        if ((flags & LtsvOutputFlags.SkipMecabAttributes) == 0)
        {
            if (token.Pos.Length != 0) Add("pos", token.Pos);
            if (token.Cost != 0) Add("cost", token.Cost.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (token.Lid != 0) Add("lid", token.Lid.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (token.Rid != 0) Add("rid", token.Rid.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (token.SemioticTypes.Count != 0)
        {
            Add("semiotic_types", string.Join(",", token.SemioticTypes.Select(t => SemioticTypeName((int)t))));
        }

        if (token.Tags.Count != 0)
        {
            Add("tags", string.Join(",", token.Tags.Select(t =>
            {
                string name = DictionaryTagName((int)t);
                return name.StartsWith("TAG_", StringComparison.Ordinal) ? name[4..] : name;
            })));
        }

        if (token.Keep) Add("keep", "true");

        if ((flags & LtsvOutputFlags.SkipSummary) == 0 && token.Summary.Length != 0) Add("summary", token.Summary);
    }

    /// <summary>Proto enum value name (C++ <c>Token::SemioticType_Name</c>); "" for unknown values.</summary>
    public static string SemioticTypeName(int value) =>
        Token.Descriptor.FindFieldByName("semiotic_types").EnumType.FindValueByNumber(value)?.Name ?? "";

    /// <summary>Proto enum value name (C++ <c>Token::DictionaryTag_Name</c>); "" for unknown values.</summary>
    public static string DictionaryTagName(int value) =>
        Token.Descriptor.FindFieldByName("tags").EnumType.FindValueByNumber(value)?.Name ?? "";

    public static void ToLtsv(AnnotatedSentence sentence, StringBuilder output, LtsvOutputFlags flags = 0)
    {
        foreach (Token token in sentence.Tokens)
        {
            try
            {
                ToLtsv(token, output, flags);
            }
            catch (StatusException e)
            {
                throw WithContext(e, "in:\n" + TextprotoPrint.Utf8TextProto(sentence));
            }
            output.Append('\n');
        }
    }

    public static string ToLtsv(AnnotatedSentence sentence, LtsvOutputFlags flags = 0)
    {
        var result = new StringBuilder();
        ToLtsv(sentence, result, flags);
        return result.ToString();
    }

    public static string ToLtsv(TrainingCorpus corpus, LtsvOutputFlags flags = 0)
    {
        var result = new StringBuilder();
        bool prevEos = false;
        foreach (AnnotatedSentence sentence in corpus.Sentences)
        {
            if (sentence.Tokens.Count == 0) continue;
            bool eos = (flags & LtsvOutputFlags.SkipEos) == 0 && sentence.Tokens[^1].Eos;
            if (prevEos && !sentence.Tokens[0].Eos) result.Append('\n');
            ToLtsv(sentence, result, flags);
            if (!eos) result.Append('\n');
            prevEos = eos;
        }
        return result.ToString();
    }
}
