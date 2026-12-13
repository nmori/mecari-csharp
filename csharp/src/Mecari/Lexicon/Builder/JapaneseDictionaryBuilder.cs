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


// C# port of mecari/lexicon/builder/japanese_dictionary_builder.h/.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.Textproto;
using Subako.Nlp.Unicode;
using HamlexJapaneseLexiconDataFb = global::mecari.HamlexJapaneseLexiconDataFb;

namespace Mecari.Lexicon.Builder;

public sealed class JapaneseDictionaryBuilder
{
    private readonly bool _populateMecabContextInfo;
    private readonly TextDictionary _textDictionary = new();

    public JapaneseDictionaryBuilder(bool populateMecabContextInfo = false)
    {
        _populateMecabContextInfo = populateMecabContextInfo;
    }

    // static utility function to compile `text_dictionary` into
    // `dictionary_data`
    // When `populate_mecab_context_info` is true, lid, rid and cost are
    // populated. `populate_mecab_context_info` is used only when making the model
    // from MeCab-unidic.
    public static Offset<HamlexJapaneseLexiconDataFb> Build(TextDictionary textDictionary, FlatBufferBuilder fbb,
                                                            bool populateMecabContextInfo = false,
                                                            CompileJapaneseLexiconStats? stats = null)
    {
        var builder = new JapaneseDictionaryBuilder(populateMecabContextInfo);
        foreach (Token entry in textDictionary.Entries)
        {
            builder.Add(entry);
        }
        return builder.Build(fbb, JapaneseLexiconNormalizer.SurfaceNoFilter, stats);
    }

    private static bool IsStructurallyValidUtf8(string s) =>
        Utf8Decode.IsStructurallyValidUtf8(Encoding.UTF8.GetBytes(s));

    // Adds one token to the dictionary.
    public void Add(Token token)
    {
        Status.RetCheck(IsStructurallyValidUtf8(token.Surface), TextprotoPrint.SingleLineUtf8TextProto(token));
        Status.RetCheck(token.Surface.Length != 0, TextprotoPrint.SingleLineUtf8TextProto(token));
        Status.RetCheck(token.PronParts.Count != 0, TextprotoPrint.SingleLineUtf8TextProto(token));
        Status.RetCheck(token.PronParts[0].Pron.Length != 0, TextprotoPrint.SingleLineUtf8TextProto(token));

        // Populate surface, pron, lex_accent_type, cost, lid and rid.
        var normalized = new Token { Surface = token.Surface };
        foreach (Token.Types.PronPart pronPart in token.PronParts)
        {
            Status.RetCheck(IsStructurallyValidUtf8(pronPart.Pron));
            var normalizedPronPart = new Token.Types.PronPart { Pron = pronPart.Pron };
            normalizedPronPart.LexAccentType.AddRange(pronPart.LexAccentType);
            if (pronPart.Spelling.Length != 0)
            {
                Status.RetCheck(IsStructurallyValidUtf8(pronPart.Spelling));
                normalizedPronPart.Spelling = pronPart.Spelling;
            }
            normalized.PronParts.Add(normalizedPronPart);
        }

        if (token.Tags.Count != 0) normalized.Tags.AddRange(token.Tags);

        if (_populateMecabContextInfo)
        {
            normalized.Cost = token.Cost;
            normalized.Lid = token.Lid;
            normalized.Rid = token.Rid;
        }

        _textDictionary.Entries.Add(normalized);
    }

    // Adds `surface` and `pron` to the dictionary.
    public void Add(string surface, string pron, params ReadOnlySpan<byte> accentType)
    {
        var token = new Token { Surface = surface };
        var pronPart = new Token.Types.PronPart { Pron = pron };
        foreach (byte accent in accentType) pronPart.LexAccentType.Add(accent);
        token.PronParts.Add(pronPart);
        Add(token);
    }

    public void AddWithTags(string surface, string pron, params ReadOnlySpan<Token.Types.DictionaryTag> tags)
    {
        var token = new Token { Surface = surface };
        token.PronParts.Add(new Token.Types.PronPart { Pron = pron });
        foreach (Token.Types.DictionaryTag tag in tags) token.Tags.Add(tag);
        Add(token);
    }

    // Serializes the dictionary
    public Offset<HamlexJapaneseLexiconDataFb> Build(FlatBufferBuilder fbb, JapaneseLexiconSurfaceFilter? filter = null,
                                                     CompileJapaneseLexiconStats? stats = null)
    {
        Status.RetCheck(fbb is not null);
        return JapaneseLexiconBuilder.CompileJapaneseLexicon(
            fbb, _textDictionary, useReadingInsteadOfPron: false,
            populateMecabContextInfo: _populateMecabContextInfo, filter, stats);
    }
}
