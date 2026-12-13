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

// C# port of mecari/foreign_script/foreign_to_kana/foreign_to_kana.h/.cc.
//
// `absl::StatusOr<std::string> WordResult::hiragana` is represented by
// `Hiragana` (set on success) and `Error` (set on failure; not thrown).

using System.Runtime.InteropServices;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript.ForeignToKana.Vocabulary;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.TextLattice;
using Subako.Nlp.Unicode;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana;

// Result for a single whitespace-delimited token.
public sealed class WordResult : IEquatable<WordResult>
{
    public WordResult(byte[] surface, byte[]? hiragana, StatusException? error)
    {
        Surface = surface;
        Hiragana = hiragana;
        Error = error;
    }

    // The original surface token as it appeared in the input.
    public byte[] Surface { get; }

    // The predicted hiragana pronunciation, e.g. "わーるど".
    // Null (and `Error` is set) if the model has no training coverage for this
    // token (i.e. Viterbi found no complete path from BOS to EOS).
    public byte[]? Hiragana { get; }

    // The error status when `Hiragana` is null.
    public StatusException? Error { get; }

    // C++ `hiragana.ok()`.
    public bool Ok => Error == null;

    public string SurfaceString => Encoding.UTF8.GetString(Surface);

    public string? HiraganaString => Hiragana == null ? null : Encoding.UTF8.GetString(Hiragana);

    public bool Equals(WordResult? other) =>
        other is not null && Surface.AsSpan().SequenceEqual(other.Surface) &&
        (Hiragana == null ? other.Hiragana == null
                          : other.Hiragana != null && Hiragana.AsSpan().SequenceEqual(other.Hiragana)) &&
        Error?.Code == other.Error?.Code && Error?.Message == other.Error?.Message;

    public override bool Equals(object? obj) => obj is WordResult other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(SurfaceString, HiraganaString, Error?.Code);

    public override string ToString() =>
        $"WordResult{{surface = \"{SurfaceString}\", hiragana = " +
        (Ok ? $"\"{HiraganaString}\"" : Error!.ToString()) + "}";
}

// Converts non-Japanese tokens to hiragana using a trained linear model.
//
// Usage:
//   var converter = ForeignToKanaConverter.Create(modelData);
//   List<WordResult> results = converter.Convert("world");
//   // results[0].Hiragana == "わーるど"
//
// Thread-safe: Convert may be called concurrently.
public sealed class ForeignToKanaConverter
{
    private static readonly TextLatticeConstrainedSearchTransition<G2PNode, RomajiPrefix> Transition =
        G2PLatticeUtil.G2PPathConstraintTransition;

    private static readonly Func<RomajiPrefix, bool> Satisfied = G2PLatticeUtil.G2PPathConstraintSatisfied;

    private readonly FeatureIndexer _featureIndexer;
    private readonly G2PFeatureExtractor _featureExtractor = new();
    private readonly G2PVocabulary _vocabulary;
    private readonly Fbs.ForeignToKanaModelData _modelData;  // keeps the buffer alive
    private readonly float[] _graphemeEdgeWeights;

    private ForeignToKanaConverter(FeatureIndexer featureIndexer, G2PVocabulary vocabulary,
                                   Fbs.ForeignToKanaModelData modelData, float[] graphemeEdgeWeights)
    {
        _featureIndexer = featureIndexer;
        _vocabulary = vocabulary;
        _modelData = modelData;
        _graphemeEdgeWeights = graphemeEdgeWeights;
    }

    // Case-folds and NFC-normalizes the string.
    public static byte[] NormalizeSurface(ReadOnlySpan<byte> input)
    {
        byte[] result = Utf8CaseFolding.Utf8FoldCase(input);
        Utf8Normalize.Utf8NormalizeToNFC(ref result);
        return result;
    }

    // Creates a converter from the model file contents.
    // `data` must not be modified while the converter is used.
    public static ForeignToKanaConverter Create(ReadOnlyMemory<byte> data)
    {
        ByteBuffer bb = MemoryMarshal.TryGetArray(data, out ArraySegment<byte> segment)
            ? new ByteBuffer(segment.Array!, segment.Offset)
            : new ByteBuffer(data.ToArray());
        if (data.Length < 8 || !Fbs.ForeignToKanaModelData.ForeignToKanaModelDataBufferHasIdentifier(bb))
        {
            throw Status.InvalidArgument("Model data is missing the correct identifier");
        }
        return Create(Fbs.ForeignToKanaModelData.GetRootAsForeignToKanaModelData(bb));
    }

    // Creates a converter from a loaded ForeignToKanaModelData flatbuffer.
    // Its buffer must not be modified while the converter is used.
    public static ForeignToKanaConverter Create(Fbs.ForeignToKanaModelData? modelData)
    {
        if (modelData == null)
        {
            throw Status.InvalidArgument("model_data must not be null");
        }
        Fbs.ForeignToKanaModelData md = modelData.Value;

        FeatureIndexer featureIndexer = FeatureIndexer.New(md.GetFeatureIndexerAsFeatureIndexerData());
        featureIndexer.CheckStatus();

        ArraySegment<byte>? vocabBytes = md.GetVocabularyBytes();
        if (vocabBytes == null)
        {
            throw Status.Internal("Vocabulary missing in model");
        }
        Fbs.G2PVocabularyFb vocabFb = Fbs.G2PVocabularyFb.GetRootAsG2PVocabularyFb(
            new ByteBuffer(vocabBytes.Value.Array!, vocabBytes.Value.Offset));
        G2PVocabulary lexicon = G2PVocabulary.From(vocabFb);

        uint numGraphemes = lexicon.NumSpellings;

        G2PLatticeUtil.PrecomputeGraphemeEdgeFeatureIds(featureIndexer, numGraphemes, out uint[] graphemeEdgeIds);

        var graphemeEdgeWeights = new float[graphemeEdgeIds.Length];
        for (int i = 0; i < graphemeEdgeIds.Length; ++i)
        {
            uint id = graphemeEdgeIds[i];
            graphemeEdgeWeights[i] = id != IndexedFloatFeature.InvalidIndex ? featureIndexer.GetWeight(id) : 0.0f;
        }

        return new ForeignToKanaConverter(featureIndexer, lexicon, md, graphemeEdgeWeights);
    }

    // Populates and scores the lattice for a single token.
    // `normalizedToken` must stay alive while the lattice is used.
    public void PopulateAndScoreLattice(G2PLattice lattice, ReadOnlyMemory<byte> normalizedToken,
                                        IReadOnlyList<ReadOnlyMemory<byte>> graphemeClusters, bool debug = false,
                                        bool includeAllInDebug = false)
    {
        LatticePopulator.PopulateLattice(lattice, normalizedToken, graphemeClusters, _vocabulary);
        lattice.AllocateFeatureVectors(debug);
        _featureExtractor.PopulateFeatures(graphemeClusters, _featureIndexer, lattice, debug, includeAllInDebug);
        foreach (G2PNode node in lattice.EachBeginNode())
        {
            node.Score = _featureIndexer.Dot(node.FeatureVector!);
        }
    }

    internal DirectEdgeScorer<G2PNode> EdgeScorer => new(_graphemeEdgeWeights, _vocabulary.NumSpellings);

    // Decodes the lattice using Viterbi with edge scores.
    // Visible for debugging tools.
    public List<G2PNode> Decode(G2PLattice lattice) =>
        TextLatticeViterbiDecoder<G2PNode>.DecodeWithConstrainedSearch(
            lattice, EdgeScorer, new RomajiPrefix(), Transition, Satisfied);

    // Converts each whitespace-delimited token in `text`.
    // Returns one WordResult per token (same count and order as tokens in
    // text). WordResult.Hiragana is null when Viterbi finds no complete path,
    // meaning the training vocabulary has no coverage for that token.
    public List<WordResult> Convert(ReadOnlySpan<byte> text)
    {
        var results = new List<WordResult>();
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == ' ' || text[i] == '\t')
            {
                ++i;
                continue;
            }
            int end = i;
            while (end < text.Length && text[end] != ' ' && text[end] != '\t') ++end;
            ReadOnlySpan<byte> token = text[i..end];
            byte[]? hiragana = ConvertToken(token, out StatusException? error);
            results.Add(new WordResult(token.ToArray(), hiragana, error));
            i = end;
        }
        return results;
    }

    public List<WordResult> Convert(string text) => Convert(Encoding.UTF8.GetBytes(text));

    public float[] GraphemeEdgeWeights => _graphemeEdgeWeights;

    public G2PVocabulary Vocabulary => _vocabulary;

    // The model data flatbuffer.
    public Fbs.ForeignToKanaModelData ModelData => _modelData;

    // Converts a single token. Returns null and sets `error` if no complete
    // Viterbi path is found, or if tokenization or feature extraction fails.
    private byte[]? ConvertToken(ReadOnlySpan<byte> token, out StatusException? error)
    {
        try
        {
            return ConvertTokenOrThrow(token, out error);
        }
        catch (StatusException e)
        {
            error = e;
            return null;
        }
    }

    private byte[]? ConvertTokenOrThrow(ReadOnlySpan<byte> token, out StatusException? error)
    {
        error = null;
        byte[] normalizedToken = NormalizeSurface(token);
        List<ReadOnlyMemory<byte>> graphemeClusters = GraphemeClusters.SplitGraphemeClusters(normalizedToken);

        if (graphemeClusters.Count == 0)
        {
            error = Status.InvalidArgument("Empty grapheme clusters");
            return null;
        }

        var lattice = new G2PLattice();
        PopulateAndScoreLattice(lattice, normalizedToken, graphemeClusters, debug: false);

        // Unconstrained decoding is much faster and produces a valid romaji
        // sequence the vast majority of the time, so we try it first, and only
        // try constrained decoding if the unconstrained decoding produced an
        // invalid romaji sequence.
        List<G2PNode> path = TextLatticeViterbiDecoder<G2PNode>.Decode(lattice, EdgeScorer);
        if (path.Count == 0)
        {
            error = Status.NotFound("No path found for " + Encoding.UTF8.GetString(token));
            return null;
        }
        byte[]? result = RomajiToKana.TryRomajiToHiragana(G2PLatticeUtil.GetRomajiFromPath(path));
        if (result != null)
        {
            return result;
        }

        // Unconstrained decoding failed to produce a valid romaji sequence, so
        // we try constrained decoding.
        path = Decode(lattice);
        if (path.Count == 0)
        {
            error = Status.NotFound("No path found for " + Encoding.UTF8.GetString(token));
            return null;
        }

        // Concatenate morae from the winning path (skip BOS/EOS).
        return RomajiToKana.RomajiToHiragana(G2PLatticeUtil.GetRomajiFromPath(path));
    }
}
