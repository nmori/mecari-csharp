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

// C# port of mecari/lexicon/japanese_pronunciation_list_data.h/.cc.
//
// The C++ iterator ranges become struct views over the encoded bytes:
//
//   * `Pronunciations` (C++ `PronunciationsIteratorRange`): the
//     pronunciations of all entries of a spelling; enumerates
//     `PronunciationParts`.
//   * `PronunciationParts` (C++ `PronunciationPartsIteratorRange`): the parts
//     of one pronunciation; enumerates `PronunciationPart`.
//   * `PronunciationPart` (C++ struct `PronunciationPart`): a non-allocating
//     view of one encoded part. The pron is decoded on demand
//     (`CopyPronTo`, `Pron`), the accents are read in place (`GetAccent`)
//     and the spelling is a slice of the encoded data.
//
// C++ copies the encoded pronunciation list out of the trie into a
// `std::string`. `this[spellingIndex]` does the same (one allocation);
// `Get(spellingIndex, agent)` is allocation-free and returns a view of the
// key buffer of `agent`, valid until `agent` is used again.

using System.Text;
using Mecari.Internal;
using Subako.Nlp.Hamlex.Decoders;
using MarisaAgent = Mecari.Deps.Marisa.Agent;
using MarisaTrie = Mecari.Deps.Marisa.Trie;
using JapanesePronunciationListDataFb = global::mecari.JapanesePronunciationListDataFb;

namespace Mecari.Lexicon;

// A list of pronunciations for entries of a given spelling in the Japanese
// lexicon.
public sealed class JapanesePronunciationListData
{
    private readonly MarisaTrie _pronunciationListsTrie;
    private readonly ShrunkArrayElementDecoder _spellingToTrieIndex;

    private JapanesePronunciationListData(MarisaTrie pronunciationListsTrie,
                                          ShrunkArrayElementDecoder spellingToTrieIndex)
    {
        _pronunciationListsTrie = pronunciationListsTrie;
        _spellingToTrieIndex = spellingToTrieIndex;
    }

    // The buffer of `data` must outlive the result.
    public static JapanesePronunciationListData From(JapanesePronunciationListDataFb data)
    {
        var trie = new MarisaTrie();
        trie.Map(data.GetTrieBytes() is { } bytes ? bytes.AsMemory() : ReadOnlyMemory<byte>.Empty);
        return new JapanesePronunciationListData(
            trie, new ShrunkArrayElementDecoder(data.SpellingToTrieIndex!.Value));
    }

    // Returns the pronunciations of the given spelling (copied out of the
    // trie, like C++).
    public Pronunciations this[uint spellingIndex] =>
        new(GetEncoded(spellingIndex, new MarisaAgent()).ToArray());

    // Returns the pronunciations of the given spelling without allocating.
    // The result is a view of the key buffer of `agent`, valid until `agent`
    // is used again.
    public Pronunciations Get(uint spellingIndex, MarisaAgent agent) => new(GetEncoded(spellingIndex, agent));

    // Returns the encoded pronunciation list of the given spelling (a view of
    // the key buffer of `agent`).
    public ReadOnlyMemory<byte> GetEncoded(uint spellingIndex, MarisaAgent agent)
    {
        ulong trieIndex = _spellingToTrieIndex[spellingIndex];
        // Spellings without entries are mapped to the (invalid) trie size.
        if (trieIndex >= (ulong)_pronunciationListsTrie.Size) return ReadOnlyMemory<byte>.Empty;
        agent.SetQuery((int)trieIndex);
        _pronunciationListsTrie.ReverseLookup(agent);
        return agent.Key.Memory;
    }

    // Pronunciations of all entries of a given spelling (C++
    // `PronunciationsIteratorRange`).
    //
    // `default` is the empty range.
    public readonly struct Pronunciations
    {
        public Pronunciations(ReadOnlyMemory<byte> encoded)
        {
            Encoded = encoded;
        }

        public ReadOnlyMemory<byte> Encoded { get; }

        public int Count =>
            Encoded.IsEmpty ? 0 : Encoded.Span.Count(JapanesePronunciationCodebook.EntrySeparator) + 1;

        public bool IsEmpty => Encoded.IsEmpty;

        public Enumerator GetEnumerator() => new(Encoded);

        // Returns an independent copy (not referencing a reusable buffer).
        public Pronunciations Copy() => new(Encoded.ToArray());

        // Iterates over pronunciations of a spelling (C++
        // `PronunciationsIterator`).
        public struct Enumerator
        {
            private SeparatedEnumerator _inner;

            internal Enumerator(ReadOnlyMemory<byte> encoded)
            {
                _inner = new SeparatedEnumerator(encoded, JapanesePronunciationCodebook.EntrySeparator);
            }

            public bool MoveNext() => _inner.MoveNext();

            public readonly PronunciationParts Current => new(_inner.Current);

            // Whether the enumerator is past the last element.
            public readonly bool AtEnd => _inner.AtEnd;
        }
    }

    // Parts of a pronunciation (C++ `PronunciationPartsIteratorRange`).
    //
    // `default` is the empty range.
    public readonly struct PronunciationParts
    {
        public PronunciationParts(ReadOnlyMemory<byte> encoded)
        {
            Encoded = encoded;
        }

        public ReadOnlyMemory<byte> Encoded { get; }

        public int Count =>
            Encoded.IsEmpty ? 0 : Encoded.Span.Count(JapanesePronunciationCodebook.PartSeparator) + 1;

        public bool IsEmpty => Encoded.IsEmpty;

        public Enumerator GetEnumerator() => new(Encoded);

        // Returns the decoded parts (allocates).
        public PronunciationPart[] ToArray()
        {
            var result = new PronunciationPart[Count];
            int i = 0;
            foreach (PronunciationPart part in this) result[i++] = part;
            return i == result.Length ? result : result[..i];
        }

        // C++ `operator<<`.
        public override string ToString()
        {
            int size = Count;
            var os = new StringBuilder();
            if (size == 1)
            {
                Enumerator it = GetEnumerator();
                it.MoveNext();
                os.Append("{ ").Append(it.Current.ToString()).Append(" }");
            }
            else if (size > 1)
            {
                os.Append('[');
                foreach (PronunciationPart part in this) os.Append(" { ").Append(part.ToString()).Append(" }");
                os.Append(" ]");
            }
            return os.ToString();
        }

        // Iterates over parts of a pronunciation (C++
        // `PronunciationPartsIterator`).
        public struct Enumerator
        {
            private SeparatedEnumerator _inner;

            internal Enumerator(ReadOnlyMemory<byte> encoded)
            {
                _inner = new SeparatedEnumerator(encoded, JapanesePronunciationCodebook.PartSeparator);
            }

            public bool MoveNext() => _inner.MoveNext();

            public readonly PronunciationPart Current => new(_inner.Current);

            // Whether the enumerator is past the last element.
            public readonly bool AtEnd => _inner.AtEnd;
        }
    }

    // Pronunciations consist of multiple part.
    // Each part indicates a potential pitch accent phrase boundary.
    // A pitch accent phrase can only begin at a pronunciation part.
    //
    // A view of one encoded part. Like C++, a part that fails to decode is
    // treated as empty (no pron, no accents, no spelling).
    public readonly struct PronunciationPart
    {
        private readonly ReadOnlyMemory<byte> _encoded;

        // End of the pron codes.
        private readonly int _pronEnd;

        // End of the accents (the position of the spelling separator, or the
        // end of the data).
        private readonly int _accentsEnd;

        public PronunciationPart(ReadOnlyMemory<byte> encoded)
        {
            // C++ `DecodePart`.
            ReadOnlySpan<byte> span = encoded.Span;
            int i = 0;
            bool ok = true;
            while (i < span.Length && span[i] <= JapanesePronunciationCodebook.MaxCode &&
                   span[i] != JapanesePronunciationCodebook.SpellingSeparator)
            {
                if (!JapanesePronunciationCodebook.TryFromJapanesePronunciationSymbolCode(span[i], out _))
                {
                    ok = false;
                    break;
                }
                ++i;
            }
            _pronEnd = i;
            if (ok)
            {
                while (i < span.Length && span[i] != JapanesePronunciationCodebook.SpellingSeparator)
                {
                    // RET_CHECK_GT(c, kJapanesePronunciationMaxCode): always
                    // true here, as the first loop stops at the first code
                    // <= MaxCode that is not a symbol code.
                    ++i;
                }
            }
            _accentsEnd = i;
            _encoded = ok ? encoded : ReadOnlyMemory<byte>.Empty;
            if (!ok)
            {
                _pronEnd = 0;
                _accentsEnd = 0;
            }
        }

        // Whether this part is empty (no pron, accents or spelling).
        public bool IsEmpty => _encoded.IsEmpty;

        // The encoded pron (one code per symbol).
        public ReadOnlySpan<byte> EncodedPron => _encoded.Span[.._pronEnd];

        // The length of the pron in UTF-8 bytes.
        public int PronLength
        {
            get
            {
                int length = 0;
                foreach (byte code in EncodedPron)
                {
                    JapanesePronunciationCodebook.TryFromJapanesePronunciationSymbolCode(code, out var symbol);
                    length += symbol.Length;
                }
                return length;
            }
        }

        // Writes the pron in Hiragana (UTF-8) to `destination` and returns the
        // number of bytes written. `destination` must be at least
        // `PronLength` bytes long.
        public int CopyPronTo(Span<byte> destination)
        {
            int length = 0;
            foreach (byte code in EncodedPron)
            {
                JapanesePronunciationCodebook.TryFromJapanesePronunciationSymbolCode(code, out var symbol);
                symbol.CopyTo(destination[length..]);
                length += symbol.Length;
            }
            return length;
        }

        // Pronunciation in Hiragana (UTF-8; allocates).
        public byte[] Pron
        {
            get
            {
                var result = new byte[PronLength];
                CopyPronTo(result);
                return result;
            }
        }

        // The number of lexical pitch accents.
        public int AccentCount => _accentsEnd - _pronEnd;

        // Returns the i-th lexical pitch accent.
        public byte GetAccent(int i) =>
            (byte)(_encoded.Span[_pronEnd + i] - (JapanesePronunciationCodebook.MaxCode + 1));

        // A set of lexical pitch accents (usually only one or two elements).
        // The final (predicted) accent may be different from any of these.
        // These accents provide a hint to the accent prediction module.
        // (allocates)
        public byte[] Accents
        {
            get
            {
                var result = new byte[AccentCount];
                for (int i = 0; i < result.Length; ++i) result[i] = GetAccent(i);
                return result;
            }
        }

        // An optional spelling for this pronunciation (UTF-8).
        // For example, for the word is "10" the spelling may be "十".
        public ReadOnlyMemory<byte> Spelling =>
            _accentsEnd < _encoded.Length ? _encoded[(_accentsEnd + 1)..] : ReadOnlyMemory<byte>.Empty;

        // C++ `operator<<`.
        public override string ToString()
        {
            var os = new StringBuilder();
            os.Append("pron: \"").Append(AbslStrings.Utf8SafeCHexEscape(Pron)).Append('"');
            int numAccents = AccentCount;
            if (numAccents == 1)
            {
                os.Append(" lex_accent_type: ").Append(GetAccent(0));
            }
            else if (numAccents > 1)
            {
                os.Append(" lex_accent_type: [");
                for (int i = 0; i < numAccents; ++i)
                {
                    if (i > 0) os.Append(", ");
                    os.Append(GetAccent(i));
                }
                os.Append(']');
            }
            if (!Spelling.IsEmpty)
            {
                os.Append(" spelling: \"").Append(AbslStrings.Utf8SafeCHexEscape(Spelling.Span)).Append('"');
            }
            return os.ToString();
        }
    }

    // Iterates over the `separator`-separated elements of `encoded`, with the
    // semantics of the C++ iterators: an empty input has no elements, and the
    // iteration ends as soon as the remaining input is empty (so that a
    // trailing empty element is not visited).
    private struct SeparatedEnumerator
    {
        private ReadOnlyMemory<byte> _encoded;
        private readonly byte _separator;
        private int _end;  // -1 for npos
        private bool _started;

        public SeparatedEnumerator(ReadOnlyMemory<byte> encoded, byte separator)
        {
            _encoded = encoded;
            _separator = separator;
            _end = encoded.Span.IndexOf(separator);
            _started = false;
        }

        public readonly bool AtEnd => _encoded.IsEmpty;

        public readonly ReadOnlyMemory<byte> Current => _end < 0 ? _encoded : _encoded[.._end];

        public bool MoveNext()
        {
            if (!_started)
            {
                _started = true;
                return !AtEnd;
            }
            if (AtEnd) return false;
            if (_end < 0)
            {
                _encoded = ReadOnlyMemory<byte>.Empty;
            }
            else
            {
                _encoded = _encoded[(_end + 1)..];
                _end = _encoded.Span.IndexOf(_separator);
            }
            return !AtEnd;
        }
    }
}
