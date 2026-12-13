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


// C# port of mecari/lexicon/builder/japanese_pronunciation_list_data_builder.h/.cc.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Marisa;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.Textproto;
using JapanesePronunciationListDataFb = global::mecari.JapanesePronunciationListDataFb;
using MarisaTrie = Mecari.Deps.Marisa.Trie;

namespace Mecari.Lexicon.Builder;

public sealed class JapanesePronunciationListDataBuilderResult
{
    private readonly TrieBuilderResult _trieData;
    private readonly ulong[] _spellingToTrieIndex;
    private readonly int _numSpellings;

    internal JapanesePronunciationListDataBuilderResult(TrieBuilderResult trieData, ulong[] spellingToTrieIndex,
                                                        int numSpellings)
    {
        _trieData = trieData;
        _spellingToTrieIndex = spellingToTrieIndex;
        _numSpellings = numSpellings;
    }

    public Offset<JapanesePronunciationListDataFb> ToFlatBuffer(FlatBufferBuilder fbb)
    {
        VectorOffset trie = _trieData.ToFlatBuffer(fbb);
        var spellingToTrieIndex = ShrunkArrayBuilder.BuildShrunkArrayFlatBuffer(
            fbb, _spellingToTrieIndex.AsSpan(0, _numSpellings));
        return JapanesePronunciationListDataFb.CreateJapanesePronunciationListDataFb(fbb, trie, spellingToTrieIndex);
    }

    public int UniqueSize() => _trieData.UniqueSize();
}

public sealed class JapanesePronunciationListDataBuilder
{
    private readonly TrieBuilderResult _spellingsTrieResult;
    private readonly List<Token[]> _entryLists = [];

    public JapanesePronunciationListDataBuilder(TrieBuilderResult spellingsTrieResult)
    {
        _spellingsTrieResult = spellingsTrieResult;
    }

    // Adds a list of entries with the same spelling.
    // Entries must outlive the builder.
    public void Add(IEnumerable<Token> entries) => _entryLists.Add([.. entries]);

    public JapanesePronunciationListDataBuilderResult Build()
    {
        var keys = new List<byte[]>(_entryLists.Count);
        foreach (Token[] entries in _entryLists)
        {
            if (entries.Length != 0) keys.Add(EncodePronuciationEntriesValue(entries));
        }
        const int options = (int)NodeOrder.Label | (int)CacheLevel.Tiny;
        TrieBuilderResult trieBuilderResult = TrieBuilder.BuildWithSmallestsOptions(keys, [options | 4, options | 5]);

        var pronTrie = new MarisaTrie();
        pronTrie.Map(trieBuilderResult.Data);
        int numProns = pronTrie.Size;

        var spellingToTrieIndex = new ulong[_entryLists.Count];
        int pronTrieIndex = 0;
        int numSpellings = _spellingsTrieResult.Size;
        for (int i = 0; i < numSpellings; ++i)
        {
            spellingToTrieIndex[_spellingsTrieResult.Id(i)] =
                _entryLists[i].Length != 0 ? trieBuilderResult.Id(pronTrieIndex++) : (ulong)numProns;
        }

        return new JapanesePronunciationListDataBuilderResult(trieBuilderResult, spellingToTrieIndex, numSpellings);
    }

    private static void EncodePronPart(Token.Types.PronPart part, List<byte> @out)
    {
        ReadOnlySpan<byte> input = Encoding.UTF8.GetBytes(part.Pron);
        while (!input.IsEmpty)
        {
            byte encoded;
            try
            {
                encoded = JapanesePronunciationCodebook.ToJapanesePronunciationSymbolCode(ref input);
            }
            catch (StatusException e)
            {
                throw new StatusException(e.Code, e.Message + "; " + part.Pron);
            }
            @out.Add(encoded);
        }
        foreach (uint lexAccent in part.LexAccentType)
        {
            Status.RetCheck((ulong)lexAccent + JapanesePronunciationCodebook.MaxCode + 1 <= 255);
            byte encoded = (byte)(lexAccent + JapanesePronunciationCodebook.MaxCode + 1);
            @out.Add(encoded);
        }
        if (part.Spelling.Length != 0)
        {
            @out.Add(JapanesePronunciationCodebook.SpellingSeparator);
            @out.AddRange(Encoding.UTF8.GetBytes(part.Spelling));
        }
    }

    private static byte[] EncodePronuciationEntriesValue(Token[] entries)
    {
        var @out = new List<byte>();
        foreach (Token entry in entries)
        {
            var pronParts = entry.PronParts;
            if (pronParts.Count != 0)
            {
                for (int i = 0; i < pronParts.Count - 1; ++i)
                {
                    try
                    {
                        EncodePronPart(pronParts[i], @out);
                    }
                    catch (StatusException e)
                    {
                        throw new StatusException(e.Code,
                                                  e.Message + "; " + TextprotoPrint.SingleLineUtf8TextProto(entry));
                    }
                    @out.Add(JapanesePronunciationCodebook.PartSeparator);
                }
                EncodePronPart(pronParts[^1], @out);
            }
            @out.Add(JapanesePronunciationCodebook.EntrySeparator);
        }
        if (@out.Count != 0) @out.RemoveAt(@out.Count - 1);
        return [.. @out];
    }
}
