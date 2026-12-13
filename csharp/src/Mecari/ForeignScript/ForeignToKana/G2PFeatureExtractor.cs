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

// C# port of mecari/foreign_script/foreign_to_kana/g2p_feature_extractor.h/.cc.
//
// Feature keys are built as UTF-8 byte strings (exactly as the C++ code builds
// its std::string keys) and hashed by the feature indexer.

using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Unicode;

namespace Mecari.ForeignScript.ForeignToKana;

// Populates G2PNode.FeatureVector for each node in the lattice.
//
// Features are keyed by string tags and hashed via the feature indexer's
// fingerprint function at training time (MutableFeatureIndexer) or at
// inference time (FeatureIndexer). The extractor itself is stateless.
public sealed class G2PFeatureExtractor
{
    private const int LeftContextSize = 4;
    private const int RightContextSize = 5;
    private const int MaxWindowSize = (LeftContextSize > RightContextSize ? LeftContextSize : RightContextSize) + 1;

    // Phonological class features.
    private const int MaxLeftPhonContext = 2;
    private const int MaxRightPhonContext = 4;
    private const int MaxPhonWindowSize = 5;

    // A growable byte string (C++ std::string used as a scratch buffer).
    private sealed class ByteBuf
    {
        private byte[] _data = new byte[64];

        public int Length { get; private set; }

        public ReadOnlySpan<byte> Span => _data.AsSpan(0, Length);

        public void Clear() => Length = 0;

        public ByteBuf Append(ReadOnlySpan<byte> s)
        {
            Reserve(Length + s.Length);
            s.CopyTo(_data.AsSpan(Length));
            Length += s.Length;
            return this;
        }

        public ByteBuf Append(byte c)
        {
            Reserve(Length + 1);
            _data[Length++] = c;
            return this;
        }

        public ByteBuf Append(char c) => Append((byte)c);

        private void Reserve(int size)
        {
            if (size > _data.Length)
            {
                Array.Resize(ref _data, Math.Max(size, _data.Length * 2));
            }
        }
    }

    private static byte Lowercase(byte c) => (byte)(c | 0x20);

    // Returns a boundary grapheme cluster or "" if the index is out of range.
    private static ReadOnlySpan<byte> ClusterAt(IReadOnlyList<ReadOnlyMemory<byte>> clusters, int index)
    {
        if (index < 0 || index >= clusters.Count) return [];
        return clusters[index].Span;
    }

    private static bool IsLowercaseLatinVowel(byte c) => c is (byte)'a' or (byte)'i' or (byte)'u' or (byte)'e' or (byte)'o';

    // Returns true if the first byte of `cluster` is a Latin vowel (a/e/i/o/u,
    // case-insensitive). Returns false for consonants, digits, and non-ASCII.
    private static bool IsLatinVowel(ReadOnlySpan<byte> cluster)
    {
        if (cluster.IsEmpty) return false;
        return IsLowercaseLatinVowel(Lowercase(cluster[0]));
    }

    // Returns true if the first byte of `cluster` is an ASCII letter that is not
    // a Latin vowel (i.e. a consonant).
    private static bool IsLatinConsonant(ReadOnlySpan<byte> cluster)
    {
        if (cluster.IsEmpty) return false;
        byte c = Lowercase(cluster[0]);
        if (c < 'a' || c > 'z') return false;
        return !IsLowercaseLatinVowel(c);
    }

    private static ReadOnlySpan<byte> PhonClass(ReadOnlySpan<byte> c)
    {
        if (c.IsEmpty) return [];
        return IsLatinVowel(c) ? "V"u8 : IsLatinConsonant(c) ? "C"u8 : "X"u8;
    }

    private sealed class FeatureAdder
    {
        private const byte NameDelimiter = (byte)'=';
        private const byte ValuePartDelimiter = (byte)'/';

        private readonly ByteBuf _buf;
        private readonly SparseIndexedFloatFeatureVector _fv;
        private readonly List<DebugFeature>? _dfv;
        private readonly BaseFeatureIndexer _fi;
        private readonly bool _includeAllInDebug;

        public FeatureAdder(ByteBuf faBuf, SparseIndexedFloatFeatureVector fv, List<DebugFeature>? dfv,
                            BaseFeatureIndexer fi, bool includeAllInDebug = false)
        {
            _buf = faBuf;
            _fv = fv;
            _dfv = dfv;
            _fi = fi;
            _includeAllInDebug = includeAllInDebug;
            _fv.Clear();
            _dfv?.Clear();
        }

        public void Add(ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0)
        {
            _buf.Clear();
            _buf.Append(name).Append(NameDelimiter).Append(arg0);
            AddKey(1.0f, _buf.Span);
        }

        public void Add(ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1)
        {
            _buf.Clear();
            _buf.Append(name).Append(NameDelimiter).Append(arg0).Append(ValuePartDelimiter).Append(arg1);
            AddKey(1.0f, _buf.Span);
        }

        public void Add(ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1,
                        ReadOnlySpan<byte> arg2)
        {
            _buf.Clear();
            _buf.Append(name).Append(NameDelimiter).Append(arg0).Append(ValuePartDelimiter).Append(arg1)
                .Append(ValuePartDelimiter).Append(arg2);
            AddKey(1.0f, _buf.Span);
        }

        public void AddKey(float value, ReadOnlySpan<byte> key)
        {
            uint idx = _fi.Id(key);
            if (idx != IndexedFloatFeature.InvalidIndex)
            {
                _fv.Add(idx, value);
                _dfv?.Add(new DebugFeature
                {
                    Key = key.ToArray(),
                    Value = value,
                    Index = idx,
                    Score = _fi.GetWeight(idx) * value,
                });
            }
            else if (_dfv != null && _includeAllInDebug)
            {
                _dfv.Add(new DebugFeature { Key = key.ToArray(), Value = value, Index = idx, Score = 0.0f });
            }
        }
    }

    internal static int EstimateSyllableCount(ReadOnlySpan<byte> text)
    {
        int syllableCount = 0;
        bool inVowel = false;
        for (int i = 0; i < text.Length; ++i)
        {
            byte c = Lowercase(text[i]);
            if (IsLowercaseLatinVowel(c) || c == 'y')
            {
                if (!inVowel)
                {
                    ++syllableCount;
                    inVowel = true;
                }
            }
            else
            {
                inVowel = false;
            }
        }
        if (text.EndsWith("e"u8)) --syllableCount;
        if (text.EndsWith("le"u8) && text.Length >= 3 && !IsLowercaseLatinVowel(text[^3]) && text[^3] != 'y')
        {
            ++syllableCount;
        }
        return Math.Max(syllableCount, 0);
    }

    // Decomposes a romaji label into an abstract phonotactic shape (CV
    // skeleton).
    private static void GetRomajiShape(ReadOnlySpan<byte> romaji, ByteBuf output)
    {
        foreach (byte c in romaji)
        {
            if (c == '-' || c == '\'' || c == '.')
            {
                output.Append(c);
            }
            else if (IsLowercaseLatinVowel(c))
            {
                output.Append('V');
            }
            else
            {
                output.Append('C');
            }
        }
    }

    private static void AppendPos(ByteBuf output, int pos)
    {
        if (pos < 0)
        {
            output.Append('-');
            output.Append((byte)('0' + (-pos)));
        }
        else
        {
            output.Append((byte)('0' + pos));
        }
    }

    private static void SetFeatureNameForPos(ByteBuf output, char nameChar, int pos)
    {
        output.Clear();
        output.Append(nameChar);
        output.Append('(');
        AppendPos(output, pos);
        output.Append(')');
    }

    private static void SetFeatureNameForSlice(ByteBuf output, char nameChar, int from, int to)
    {
        output.Clear();
        output.Append(nameChar);
        output.Append('(');
        AppendPos(output, from);
        output.Append(',');
        AppendPos(output, to);
        output.Append(')');
    }

    // Populates node.FeatureVector for all non-BOS/EOS nodes in `lattice`.
    // `graphemeClusters` is the list of grapheme cluster strings that make up
    // the source word (same ordering as the lattice positions).
    //
    // Uses `featureIndexer` to map feature keys → feature indices.
    // Works with both MutableFeatureIndexer (training) and FeatureIndexer
    // (inference) via the BaseFeatureIndexer interface.
    public void PopulateFeatures<TNode>(IReadOnlyList<ReadOnlyMemory<byte>> graphemeClusters,
                                        BaseFeatureIndexer featureIndexer, ReadOnlyTextLattice<TNode> lattice,
                                        bool debug = false, bool includeAllInDebug = false)
        where TNode : G2PNode
    {
        UnicodeString text = lattice.Text;
        int numGraphemes = graphemeClusters.Count;

        // Build mapping from code point index to grapheme cluster index.
        var cpToGrapheme = new int[text.Size + 1];
        var graphemeToCp = new int[numGraphemes + 1];
        {
            int cpIdx = 0;
            int utf8Len = 0;
            for (int gIdx = 0; gIdx < numGraphemes; ++gIdx)
            {
                graphemeToCp[gIdx] = cpIdx;
                utf8Len += graphemeClusters[gIdx].Length;
                int nextCpIdx = text.Utf8ToCodePointIndex(utf8Len);
                cpToGrapheme.AsSpan(cpIdx, nextCpIdx - cpIdx).Fill(gIdx);
                cpIdx = nextCpIdx;
            }
        }
        graphemeToCp[numGraphemes] = text.Size;
        cpToGrapheme[text.Size] = numGraphemes;

        var phonClassesBuf = new ByteBuf();
        foreach (ReadOnlyMemory<byte> cluster in graphemeClusters)
        {
            phonClassesBuf.Append(PhonClass(cluster.Span));
        }
        byte[] phonClasses = phonClassesBuf.Span.ToArray();

        // Temporary strings for building features.
        var faBuf = new ByteBuf();
        var name = new ByteBuf();
        var name2 = new ByteBuf();
        var val = new ByteBuf();
        var gr = new ByteBuf();
        var rShape = new ByteBuf();
        var env = new ByteBuf();

        // Left/right context graphemes.
        var leftGraphemes = new ReadOnlyMemory<byte>[LeftContextSize + 1];
        var rightGraphemes = new ReadOnlyMemory<byte>[RightContextSize + 1];

        ReadOnlySpan<byte> textStr = text.Str.Span;

        for (int beginCp = 0; beginCp < lattice.Size; ++beginCp)
        {
            int beginG = cpToGrapheme[beginCp];
            foreach (TNode node in lattice.BeginNodes(beginCp))
            {
                if (!lattice.IsNodeAllowed(node)) continue;
                int endCp = node.End;
                int endG = cpToGrapheme[endCp];

                var fa = new FeatureAdder(faBuf, node.FeatureVector!, debug ? node.DebugFeatureVector : null,
                                          featureIndexer, includeAllInDebug);

                ReadOnlySpan<byte> romaji = node.Romaji;

                // Grapheme surface for this span.
                ReadOnlySpan<byte> g = text.Utf8Slice(graphemeToCp[beginG], graphemeToCp[endG]).Span;

                gr.Clear();
                gr.Append(g).Append('|').Append(romaji);
                name.Clear();
                int syllableCount = EstimateSyllableCount(textStr);
                if (syllableCount >= 6)
                {
                    name.Append("GR+SYL_LEN[6+]"u8);
                }
                else
                {
                    byte sylCountChar = (byte)('0' + syllableCount);
                    name.Append("GR+SYL_LEN["u8).Append(sylCountChar).Append(']');
                }
                fa.Add(name.Span, gr.Span);

                Array.Clear(leftGraphemes);
                int leftGraphemesSize = Math.Min(LeftContextSize, beginG);
                for (int i = 1; i <= leftGraphemesSize; ++i)
                {
                    int begin = graphemeToCp[beginG - i];
                    leftGraphemes[i] = text.Utf8Slice(begin, beginCp);
                }
                Array.Clear(rightGraphemes);
                int rightGraphemesSize = Math.Min(RightContextSize, numGraphemes - endG);
                for (int i = 1; i <= rightGraphemesSize; ++i)
                {
                    int end = graphemeToCp[endG + i];
                    rightGraphemes[i] = text.Utf8Slice(endCp, end);
                }

                for (int i = 0; i <= leftGraphemesSize; ++i)
                {
                    for (int j = 0; j <= rightGraphemesSize; ++j)
                    {
                        if (i + j > MaxWindowSize) break;
                        bool isBegin = i == leftGraphemesSize;
                        bool isEnd = j == rightGraphemesSize;
                        if ((isBegin || isEnd) && (i + j > 4)) break;
                        if (i == 2 && j == 2) continue;
                        SetFeatureNameForSlice(name, 'G', -i, j);
                        val.Clear();
                        val.Append(leftGraphemes[i].Span).Append('[').Append(gr.Span).Append(']')
                           .Append(rightGraphemes[j].Span);
                        fa.Add(name.Span, val.Span);

                        if (isBegin)
                        {
                            name2.Clear();
                            name2.Append('^').Append(name.Span);
                            fa.Add(name2.Span, val.Span);
                        }
                        if (isEnd)
                        {
                            name.Append('$');
                            fa.Add(name.Span, val.Span);
                        }
                    }
                }
                {
                    const int i = 2;
                    if (!(endG + i > numGraphemes))
                    {
                        SetFeatureNameForPos(name, 'G', i);
                        val.Clear();
                        val.Append(ClusterAt(graphemeClusters, endG + (i - 1))).Append('/').Append(gr.Span);
                        fa.Add(name.Span, val.Span);
                    }
                }

                // Phonological class features.
                // Each grapheme cluster is classified as vowel (V), consonant
                // (C), or other (X). These capture onset/nucleus/coda context.
                ReadOnlySpan<byte> phonClassesBefore = phonClasses.AsSpan(0, beginG);
                ReadOnlySpan<byte> phonClassesAfter = phonClasses.AsSpan(endG);
                for (int i = 0; i <= Math.Min(leftGraphemesSize, MaxLeftPhonContext); ++i)
                {
                    for (int j = 0; j <= Math.Min(rightGraphemesSize, MaxRightPhonContext); ++j)
                    {
                        if (i + j > MaxPhonWindowSize) break;
                        bool isBegin = i == leftGraphemesSize;
                        bool isEnd = j == rightGraphemesSize;
                        if ((isBegin || isEnd) && (i + j > 4)) break;
                        if (i == 0 && j == 0) continue;
                        SetFeatureNameForSlice(name, 'C', -i, j);
                        val.Clear();
                        val.Append(phonClassesBefore[Math.Max(0, beginG - i)..]).Append('[').Append(gr.Span)
                           .Append(']').Append(phonClassesAfter[..Math.Min(phonClassesAfter.Length, j)]);
                        fa.Add(name.Span, val.Span);

                        if (isBegin)
                        {
                            name2.Clear();
                            name2.Append('^').Append(name.Span);
                            fa.Add(name2.Span, val.Span);
                        }
                        if (isEnd)
                        {
                            name.Append('$');
                            fa.Add(name.Span, val.Span);
                        }
                    }
                }
                {
                    const int i = -2;
                    if (!(beginG + i < 0))
                    {
                        SetFeatureNameForPos(name, 'C', i);
                        val.Clear();
                        val.Append(phonClassesBefore.Slice(beginG + i, 1)).Append('/').Append(gr.Span);
                        fa.Add(name.Span, val.Span);
                    }
                }

                // Context grapheme clusters.
                ReadOnlySpan<byte> gr1 = ClusterAt(graphemeClusters, endG);
                ReadOnlySpan<byte> gr2 = ClusterAt(graphemeClusters, endG + 1);
                if (IsLatinVowel(g) && !gr1.IsEmpty && gr1.SequenceEqual(gr2) && IsLatinConsonant(gr1))
                {
                    fa.Add("GR+V_DBL_C"u8, gr.Span);
                }

                // Non-adjacent Vowel Context
                ReadOnlySpan<byte> currentV = [];
                for (int i = beginG; i < endG; ++i)
                {
                    if (!IsLatinVowel(graphemeClusters[i].Span)) continue;
                    currentV = graphemeClusters[i].Span;
                    break;  // Take first vowel in span
                }

                if (!currentV.IsEmpty)
                {
                    ReadOnlySpan<byte> prevV = [];
                    for (int i = beginG - 1; i >= Math.Max(0, beginG - 5); --i)
                    {
                        if (!IsLatinVowel(graphemeClusters[i].Span)) continue;
                        prevV = graphemeClusters[i].Span;
                        break;
                    }
                    fa.Add("V_L"u8, prevV, currentV);

                    ReadOnlySpan<byte> nextV = [];
                    for (int i = endG; i < Math.Min(endG + 5, numGraphemes); ++i)
                    {
                        if (!IsLatinVowel(graphemeClusters[i].Span)) continue;
                        nextV = graphemeClusters[i].Span;
                        break;
                    }

                    fa.Add("V_R"u8, currentV, nextV);
                    fa.Add("V_LR"u8, prevV, currentV, nextV);
                }

                rShape.Clear();
                GetRomajiShape(romaji, rShape);
                fa.Add("R_SHAPE"u8, rShape.Span);

                env.Clear();
                env.Append(phonClassesBefore[Math.Max(0, beginG - 1)..]).Append('[').Append(PhonClass(g))
                   .Append(']').Append(phonClassesAfter[..Math.Min(phonClassesAfter.Length, 2)]);
                // Romaji-structure features crossed with source environment.
                fa.Add("R_SHAPE+ENV"u8, rShape.Span, env.Span);
            }
        }
    }
}
