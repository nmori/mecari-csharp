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

// C# port of mecari/foreign_script/foreign_to_kana/tools/g2p_vocabulary_builder.h/.cc.
//
// The C++ `absl::flat_hash_map<std::string,
// absl::flat_hash_set<std::pair<std::string, float>>>` vocabulary is a
// `Dictionary<string, HashSet<(string Romaji, float Probability)>>`; strings
// are sorted by their UTF-8 bytes as in C++.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Hamlex.Builder;
using Subako.Nlp.IntEncoding;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public static class G2PVocabularyBuilder
{
    public static Offset<Fbs.G2PVocabularyFb> BuildG2PVocabularyFb(
        FlatBufferBuilder fbb, IReadOnlyDictionary<string, HashSet<(string Romaji, float Probability)>> vocab)
    {
        var sortedKeys = new List<string>(vocab.Count);
        foreach (string token in vocab.Keys)
        {
            sortedKeys.Add(token);
        }
        sortedKeys.Sort(Utf8StringComparer.Instance);

        var trieBuilder = new TrieBuilder();
        foreach (string key in sortedKeys)
        {
            trieBuilder.Add(key);
        }
        TrieBuilderResult trieResult = trieBuilder.Build();

        // Collect unique Romaji strings.
        var uniqueRomaji = new HashSet<string>(StringComparer.Ordinal);
        foreach (HashSet<(string Romaji, float Probability)> entries in vocab.Values)
        {
            foreach ((string value, float _) in entries)
            {
                uniqueRomaji.Add(value);
            }
        }
        var sortedRomaji = new List<string>(uniqueRomaji);
        sortedRomaji.Sort(Utf8StringComparer.Instance);
        var romajiToId = new Dictionary<string, uint>(StringComparer.Ordinal);
        for (uint id = 0; id < sortedRomaji.Count; ++id)
        {
            romajiToId[sortedRomaji[(int)id]] = id;
        }

        var encodedData = new List<byte>();
        var offsets = new ulong[trieResult.Size + 1];

        var trie = new Trie(trieResult.Data);
        for (uint id = 0; id < trie.Size; ++id)
        {
            offsets[id] = (ulong)encodedData.Count;
            string key = Encoding.UTF8.GetString(trie[id]);
            if (!vocab.TryGetValue(key, out HashSet<(string Romaji, float Probability)>? entries))
            {
                throw Status.Internal("Key not found in vocab: " + key);
            }
            var sortedEntries = new List<(string Romaji, float Probability)>(entries);
            sortedEntries.Sort(static (a, b) =>
            {
                int c = Utf8StringComparer.Instance.Compare(a.Romaji, b.Romaji);
                return c != 0 ? c : a.Probability.CompareTo(b.Probability);
            });
            foreach ((string value, float probability) in sortedEntries)
            {
                if (probability <= 0.0001)
                {
                    Console.Error.WriteLine(
                        $"Low probability entry: {key}|{value} ({FormatUtil.SixDigits(probability)})");
                }
                uint rId = romajiToId[value];
                IntEncode.EncodeVarint32(encodedData, rId);
            }
        }
        offsets[trieResult.Size] = (ulong)encodedData.Count;

        VectorOffset trieOffset = trieResult.ToFlatBuffer(fbb);
        VectorOffset dataOffset = Fbs.G2PVocabularyFb.CreateEncodedRomajiDataVectorBlock(fbb, encodedData.ToArray());

        ListOffsetsBuilderResult offsetsResult = ListOffsetsBuilder.BuildListOffsets(offsets);
        VectorOffset offsetsOffset = offsetsResult.ToFlatBuffer(fbb);

        var romajiStrings = new StringOffset[sortedRomaji.Count];
        for (int i = 0; i < sortedRomaji.Count; ++i)
        {
            romajiStrings[i] = fbb.CreateString(sortedRomaji[i]);
        }
        VectorOffset romajiTableOffset = Fbs.G2PVocabularyFb.CreateRomajiTableVector(fbb, romajiStrings);

        return Fbs.G2PVocabularyFb.CreateG2PVocabularyFb(fbb, trieOffset, dataOffset, offsetsOffset,
                                                        romajiTableOffset);
    }
}
