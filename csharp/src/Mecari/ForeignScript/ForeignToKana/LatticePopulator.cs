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

// C# port of mecari/foreign_script/foreign_to_kana/lattice_populator.h.

using Mecari.Deps.Abseil;
using Mecari.ForeignScript.ForeignToKana.Vocabulary;
using Subako.Nlp.Hamlex;
using Subako.Nlp.Unicode;

namespace Mecari.ForeignScript.ForeignToKana;

public static class LatticePopulator
{
    public static bool IsValidInitialRomajiChar(byte c)
    {
        // Long vowels are not allowed at the beginning of the word.
        return c != '-';
    }

    public static bool IsValidFinalRomajiChar(byte c)
    {
        // A pronunciation has to end with a vowel, ん, or っ.
        // In our representation, the final ん is always represented as "n."
        // `c == '\''` case is handled in the main loop.
        if (c == '-' || c == '.') return true;
        return RomajiMatchers.IsRomajiVowel(c);
    }

    public static bool IsValidInitialRomajiChar(char c) => IsValidInitialRomajiChar((byte)c);

    public static bool IsValidFinalRomajiChar(char c) => IsValidFinalRomajiChar((byte)c);

    // Populates the lattice with the vocabulary entries matching the text at
    // grapheme cluster boundaries. `text` must stay alive while the lattice
    // uses it.
    public static void PopulateLattice<TNode>(BaseG2PLattice<TNode> lattice, ReadOnlyMemory<byte> text,
                                              IReadOnlyList<ReadOnlyMemory<byte>> graphemeClusters,
                                              G2PVocabulary vocabulary)
        where TNode : G2PNode
    {
        Status.RetCheck(!text.IsEmpty, null, "!text.empty()");
        Status.RetCheck(graphemeClusters.Count != 0, null, "!grapheme_clusters.empty()");
        lattice.SetText(text);

        bool[] boundaries = GraphemeClusters.GetGraphemeClusterBoundariesSet(text.Span, graphemeClusters);
        UnicodeString latticeText = lattice.Text;
        int size = lattice.Size;
        for (int beginByte = 0; beginByte < text.Length; ++beginByte)
        {
            if (!boundaries[beginByte]) continue;
            int beginCp = latticeText.Utf8ToCodePointIndex(beginByte);
            ReadOnlyMemory<byte> remaining = text[beginByte..];
            foreach (Trie.Value value in vocabulary.PrefixSearch(remaining))
            {
                int endByte = beginByte + value.Key.Length;
                if (endByte <= text.Length && boundaries[endByte])
                {
                    int endCp = latticeText.Utf8ToCodePointIndex(endByte);
                    uint id = value.Id;
                    foreach (G2PVocabulary.Entry entry in vocabulary.GetRomaji(id))
                    {
                        ReadOnlySpan<byte> romaji = entry.Romaji.Span;
                        if (beginCp == 0 && !IsValidInitialRomajiChar(romaji[0]))
                        {
                            continue;
                        }
                        // Small tsu is only allowed at the end of the word.
                        if (romaji.Contains((byte)'\''))
                        {
                            if (endCp != size) continue;
                            if (romaji[^1] != '\'') continue;
                        }
                        else if (endCp == size && !IsValidFinalRomajiChar(romaji[^1]))
                        {
                            continue;
                        }

                        TNode node = lattice.Insert(beginCp, endCp);
                        node.SetRomaji(romaji);
                        node.GraphemeTrieId = id;
                    }
                }
            }
        }
        uint numGraphemes = vocabulary.NumSpellings;
        lattice.BosNode.GraphemeTrieId = numGraphemes;
        lattice.EosNode.GraphemeTrieId = numGraphemes;
    }
}
