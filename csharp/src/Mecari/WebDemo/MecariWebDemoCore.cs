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

// C# port of mecari/web_demo/mecari_web_demo_core.h/.cc.
//
// Deviations:
// - `StreamingXzDecompressor` (a liblzma streaming wrapper for the WASM
//   build) is not ported: `LoadModelBytes` decompresses `.bin.xz` bytes with
//   `Xz.XzDecompress` (decompressed size capped at
//   `MaxDecompressedBytes`), so `LoadModelFromDecompressor` does not exist.
// - Strings are C# strings (decoded from the UTF-8 bytes C++ keeps); all
//   offsets (`OrigByteBegin`, ...) are UTF-8 byte offsets as in C++.
// - Errors throw `StatusException` instead of returning `absl::Status`.
// - Byte buffers need no explicit 8-byte alignment (C# reads FlatBuffers via
//   `ByteBuffer`, which has no alignment requirement).

using System.Collections.Concurrent;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Icu = Mecari.Deps.Icu.Icu;
using Mecari.Internal;
using Mecari.OutputAnnotation;
using Mecari.PitchAccent;
using Mecari.PronConverter;
using Subako.Nlp.Unicode;
using Fbs = global::mecari;

namespace Mecari.WebDemo;

public sealed class WebDemoPronPart
{
    public string Pronunciation { get; set; } = "";
    public bool HasAccent { get; set; }
    public bool PhraseStart { get; set; }
    public byte AccentType { get; set; }
    public bool IsForeignScript { get; set; }
}

public sealed class WebDemoToken
{
    public string LeadingWhitespace { get; set; } = "";
    public string Surface { get; set; } = "";
    public string NormalizedSurface { get; set; } = "";
    public int OrigByteBegin { get; set; }
    public int OrigByteEnd { get; set; }
    public int NormByteBegin { get; set; }
    public int NormByteEnd { get; set; }
    public bool IsSemiotic { get; set; }
    public List<WebDemoPronPart> PronParts { get; } = [];
}

public sealed class WebDemoExtractedTokens
{
    public List<WebDemoToken> Tokens { get; } = [];
    public string TrailingWhitespace { get; set; } = "";
}

public sealed class WebDemoAnalysisResult
{
    public string NormalizedText { get; set; } = "";
    public IcuEdits NormalizationEdits { get; } = new();
    public bool HasNormalizationChanges { get; set; }
    public bool HasPitchAccent { get; set; }
    public List<WebDemoToken> Tokens { get; set; } = [];
    public string TrailingWhitespace { get; set; } = "";
    public string LatticeJson { get; set; } = "";
    public string AccentLatticeJson { get; set; } = "";
}

public enum WebDemoPronCompareMode : byte
{
    Strict = 0,
    Fuzzy = 1,
    Custom = 2,
}

public sealed record WebDemoPronCompareOptions
{
    public WebDemoPronCompareMode Mode { get; init; } = WebDemoPronCompareMode.Strict;
    public bool VowelEqChoonpu { get; init; }
    public bool HaEqWa { get; init; }
    public bool HeEqE { get; init; }
    public bool WoEqO { get; init; }
    public bool FineGrained { get; init; } = true;
    public bool MergeTrivialSpans { get; init; }
    public bool IsSemiotic { get; init; }
}

public sealed class WebDemoAlignedSpan
{
    public string Text { get; set; } = "";
    public string Pronunciation { get; set; } = "";
    public bool IsTrivial { get; set; }
    public bool IsForeignScript { get; set; }

    public override string ToString() =>
        $"{{text={Text}, pron={Pronunciation}, trivial={IsTrivial}, foreign={IsForeignScript}}}";
}

public static class MecariWebDemoCore
{
    /// <summary>
    /// Maps lattice nodes (which reference <paramref name="normalizedText"/>)
    /// back onto <paramref name="rawInput"/> byte spans via
    /// <paramref name="normalizationEdits"/>, merging consecutive lattice nodes
    /// that fall inside a single indivisible <c>icu::Edits</c> change edit and
    /// preserving leading, inter-token, and trailing original slices.
    /// </summary>
    public static WebDemoExtractedTokens ExtractTokensFromMecariLattice(
        ReadOnlySpan<byte> rawInput, ReadOnlySpan<byte> normalizedText, IcuEdits normalizationEdits,
        JapaneseLatticeMecari lattice, IReadOnlyList<JapaneseNodeMecari> nodes) =>
        ExtractTokens<JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>(
            rawInput, normalizedText, normalizationEdits, nodes, includePredictedAccents: true);

    internal readonly record struct ByteSpan(int Begin, int End);

    // Maps a normalized byte span `[normBegin, normEnd)` back to
    // `[origBegin, origEnd)` in the raw input via `edits`.
    //
    // Right endpoints `normEnd > normBegin` are resolved via
    // `FindDestinationIndex` on `normEnd - 1` rather than
    // `SourceIndexFromDestinationIndex(normEnd)` so zero-length deletion edits
    // (`NewLength == 0`) immediately following `normEnd` (such as stripped
    // trailing spaces) are not absorbed into the span.
    internal static ByteSpan MapNormalizedSpanToOriginalSpan(IcuEdits edits, int normBegin, int normEnd)
    {
        if (!edits.HasChanges)
        {
            return new ByteSpan(normBegin, normEnd);
        }
        UErrorCode err = UErrorCode.ZeroError;
        if (normBegin >= normEnd)
        {
            IcuEdits.Iterator it0 = edits.GetFineIterator();
            int src = it0.SourceIndexFromDestinationIndex(normBegin, ref err);
            if (Icu.Failure(err))
            {
                throw Status.Internal($"icu::Edits lookup failed: {Icu.ErrorName(err)}");
            }
            return new ByteSpan(src, src);
        }

        IcuEdits.Iterator it = edits.GetFineIterator();
        if (!it.FindDestinationIndex(normBegin, ref err) || Icu.Failure(err))
        {
            throw Status.Internal($"findDestinationIndex(norm_begin) failed: {Icu.ErrorName(err)}");
        }
        int origBegin = it.HasChange ? it.SourceIndex : it.SourceIndex + (normBegin - it.DestinationIndex);

        int lastNorm = normEnd - 1;
        if (!it.FindDestinationIndex(lastNorm, ref err) || Icu.Failure(err))
        {
            throw Status.Internal($"findDestinationIndex(norm_end - 1) failed: {Icu.ErrorName(err)}");
        }
        int origEnd = it.HasChange ? it.SourceIndex + it.OldLength
                                   : it.SourceIndex + (normEnd - it.DestinationIndex);
        return new ByteSpan(origBegin, origEnd);
    }

    private static string Utf8(ReadOnlySpan<byte> bytes) => Encoding.UTF8.GetString(bytes);

    private static void AppendSubnodePronParts<TNode, TSubNode>(TNode node, bool includePredictedAccents,
                                                                List<WebDemoPronPart> outParts)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        bool nodeIsForeignScript = !node.HasSemioticType && MecariWebDemoEngine.IsForeignScript(node.Surface.Span);
        for (int i = 0; i < node.SubNodes.Count; ++i)
        {
            ref TSubNode subnode = ref node.SubNodes[i];
            var part = new WebDemoPronPart
            {
                Pronunciation = Utf8(subnode.Pron.Span),
                IsForeignScript = nodeIsForeignScript,
            };
            if (includePredictedAccents)
            {
                JapaneseAccentLabel? accent = subnode.Accent;
                if (accent.HasValue)
                {
                    part.HasAccent = true;
                    part.PhraseStart = accent.Value.PhraseStart;
                    part.AccentType = accent.Value.Type;
                }
            }
            outParts.Add(part);
        }
    }

    // C++ `ExtractTokens<NodeT, kIncludePredictedAccents>`. Node surfaces are
    // located in the lattice text (a prefix of `normalizedText`) through
    // `SurfaceUtf8Offset`.
    internal static WebDemoExtractedTokens ExtractTokens<TNode, TSubNode>(
        ReadOnlySpan<byte> rawInput, ReadOnlySpan<byte> normalizedText, IcuEdits normalizationEdits,
        IReadOnlyList<TNode> nodes, bool includePredictedAccents)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        var extracted = new WebDemoExtractedTokens();
        int prevOrigEnd = 0;
        int prevOrigBegin = 0;
        int prevNormBegin = 0;

        foreach (TNode node in nodes)
        {
            int normBegin = node.SurfaceUtf8Offset;
            int normEnd = normBegin + node.SurfaceSize;
            if (normBegin == normEnd && node.SubNodes.Count == 0)
            {
                continue;
            }
            ByteSpan origSpan = MapNormalizedSpanToOriginalSpan(normalizationEdits, normBegin, normEnd);
            int spanBegin = Math.Min(origSpan.Begin, rawInput.Length);
            int spanEnd = Math.Clamp(origSpan.End, spanBegin, rawInput.Length);

            if (extracted.Tokens.Count != 0 && (spanBegin < prevOrigEnd || spanBegin == spanEnd))
            {
                // Consecutive lattice nodes fall inside the same indivisible
                // icu::Edits change edit (e.g., "㈱" -> "株式会社" or "½" -> "1/2"):
                // merge onto the full original edit slice with combined
                // pronunciation parts.
                WebDemoToken prev = extracted.Tokens[^1];
                prevOrigEnd = Math.Max(prevOrigEnd, spanEnd);
                prev.OrigByteEnd = prevOrigEnd;
                prev.Surface = Utf8(rawInput[prevOrigBegin..prevOrigEnd]);
                prev.NormByteEnd = normEnd;
                prev.NormalizedSurface = Utf8(normalizedText[prevNormBegin..normEnd]);
                prev.IsSemiotic = prev.IsSemiotic || node.HasSemioticType;
                AppendSubnodePronParts<TNode, TSubNode>(node, includePredictedAccents, prev.PronParts);
                continue;
            }

            int tokenOrigBegin = Math.Max(prevOrigEnd, spanBegin);
            int tokenOrigEnd = Math.Max(tokenOrigBegin, spanEnd);

            var token = new WebDemoToken
            {
                LeadingWhitespace = Utf8(rawInput[prevOrigEnd..tokenOrigBegin]),
                Surface = Utf8(rawInput[tokenOrigBegin..tokenOrigEnd]),
                NormalizedSurface = Utf8(normalizedText[normBegin..normEnd]),
                OrigByteBegin = tokenOrigBegin,
                OrigByteEnd = tokenOrigEnd,
                NormByteBegin = normBegin,
                NormByteEnd = normEnd,
                IsSemiotic = node.HasSemioticType,
            };
            AppendSubnodePronParts<TNode, TSubNode>(node, includePredictedAccents, token.PronParts);

            prevOrigEnd = tokenOrigEnd;
            prevOrigBegin = tokenOrigBegin;
            prevNormBegin = normBegin;
            extracted.Tokens.Add(token);
        }

        extracted.TrailingWhitespace = Utf8(rawInput[prevOrigEnd..]);
        return extracted;
    }

    internal static KanaToPronunciationComparisonConfig ToComparisonConfig(WebDemoPronCompareOptions options) =>
        options.Mode switch
        {
            WebDemoPronCompareMode.Fuzzy => new FuzzyKanaToPronunciationComparison(),
            WebDemoPronCompareMode.Custom => new CustomKanaToPronunciationComparison
            {
                VowelEqChoonpu = options.VowelEqChoonpu,
                HaEqWa = options.HaEqWa,
                HeEqE = options.HeEqE,
                WoEqO = options.WoEqO,
            },
            _ => new ExactKanaToPronunciationComparison(),
        };

    internal static List<AlignedPronunciationSpan> AlignNormalizedSpans(
        ArraySegment<byte> surface, ArraySegment<byte> pronunciation, WebDemoPronCompareOptions options,
        PronAlignerData pronAlignerData) =>
        NonTrivialSpans.AlignPronunciationAndDetectTrivialSpans(
            surface, pronunciation,
            new AlignPronunciationAndOmitTrivialSpansConfig
            {
                PronComparisonConfig = ToComparisonConfig(options),
                MergeTrivialSpans = options.MergeTrivialSpans,
                MergeTrivialKatakanaWithHiragana = false,
                MergeNonTrivialSpans = false,
            },
            pronAlignerData);

    internal static bool ShouldMergeAdjacentNonTrivialSpans(bool lhsIsTrivial, bool lhsIsForeignScript,
                                                            bool rhsIsTrivial, bool rhsIsForeignScript,
                                                            WebDemoPronCompareOptions options)
    {
        if (lhsIsTrivial || rhsIsTrivial)
        {
            return false;
        }
        if (lhsIsForeignScript != rhsIsForeignScript)
        {
            return false;
        }
        return options.FineGrained ? lhsIsForeignScript : true;
    }
}

/// <summary>
/// Stateful engine for the Mecari web demo. Caches loaded Mecari models by ID
/// and holds pronunciation alignment data.
/// <para>
/// <see cref="Analyze"/> and the alignment methods are thread-safe; loading a
/// model under an ID that is concurrently analyzed is not (the replaced model
/// is disposed).
/// </para>
/// </summary>
public sealed class MecariWebDemoEngine : IDisposable
{
    /// <summary>C++ <c>StreamingXzDecompressor::kDefaultMaxDecompressedBytes</c>.</summary>
    public const int MaxDecompressedBytes = 256 * 1024 * 1024;

    private readonly ConcurrentDictionary<string, IDisposable> _models = new(StringComparer.Ordinal);
    private PronAlignerData? _pronAligner;

    /// <summary>
    /// Loads a model under <paramref name="modelId"/> from either
    /// XZ-compressed (<c>.bin.xz</c>) or uncompressed (<c>.bin</c>) FlatBuffer
    /// bytes.
    /// </summary>
    public void LoadModelBytes(string modelId, ReadOnlySpan<byte> bytes)
    {
        if (string.IsNullOrEmpty(modelId))
        {
            throw Status.InvalidArgument("model_id must not be empty.");
        }
        if (bytes.IsEmpty)
        {
            throw Status.InvalidArgument("Model buffer is empty.");
        }
        if (bytes.StartsWith(MecariAnalyzer.XzMagicHeader))
        {
            byte[] decompressed;
            try
            {
                decompressed = Xz.XzDecompress(bytes);
            }
            catch (StatusException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw Status.InvalidArgument($"XZ decompression failed: {e.Message}");
            }
            if (decompressed.Length > MaxDecompressedBytes)
            {
                throw Status.ResourceExhausted("Decompressed XZ model exceeds maximum allowed size.");
            }
            LoadUncompressedModelBytes(modelId, decompressed);
            return;
        }
        LoadUncompressedModelBytes(modelId, bytes.ToArray());
    }

    /// <summary>Reads a <c>.bin</c> / <c>.bin.xz</c> model file and loads it under <paramref name="modelId"/>.</summary>
    public void LoadModelFile(string modelId, string path) => LoadModelBytes(modelId, File.ReadAllBytes(path));

    private const int FileIdentifierLength = 4;

    private static readonly Options VerifierOptions = new(64, 10_000_000, true, true);

    // C++ runs the generated FlatBuffers verifier over the whole model,
    // including nested FlatBuffers. Google.FlatBuffers 25.2.10's C#
    // `Verifier.VerifyNestedBuffer` rejects (or throws on) valid nested
    // buffers, so it cannot verify released models. Instead this verifies the
    // outer table (identifier, offsets, nested `[ubyte]` vectors) and each
    // nested buffer's root table; deeper corruption surfaces as exceptions
    // while building the resources, which `LoadUncompressedModelBytes` maps to
    // the same InvalidArgument error. (C# reads are bounds-checked, so this
    // cannot cause undefined behavior.)
    private static bool VerifyModelBuffer(byte[] buf, string identifier, int nestedFieldCount)
    {
        try
        {
            var verifier = new Verifier(new ByteBuffer(buf), VerifierOptions);
            bool ok = verifier.VerifyBuffer(identifier, false, (v, tablePos) =>
            {
                if (!v.VerifyTableStart(tablePos)) return false;
                for (int i = 0; i < nestedFieldCount; ++i)
                {
                    if (!v.VerifyVectorOfData(tablePos, (short)(4 + 2 * i), 1, false)) return false;
                }
                return v.VerifyTableEnd(tablePos);
            });
            if (!ok) return false;
            var table = new Table(new ByteBuffer(buf).GetInt(0), new ByteBuffer(buf));
            for (int i = 0; i < nestedFieldCount; ++i)
            {
                if (table.__vector_as_arraysegment(4 + 2 * i) is not { } nested) continue;
                var nestedVerifier = new Verifier(new ByteBuffer(nested.ToArray()), VerifierOptions);
                if (!nestedVerifier.VerifyBuffer(null, false,
                                                 (v, tablePos) => v.VerifyTableStart(tablePos) &&
                                                                  v.VerifyTableEnd(tablePos)))
                {
                    return false;
                }
            }
            return true;
        }
        catch (Exception)
        {
            // The C# verifier may throw on malformed input instead of failing.
            return false;
        }
    }

    private static void ValidateLatticePopulatorData(Fbs.JapaneseLatticePopulatorData? populator)
    {
        if (populator is not { } p || p.GetDictionaryAsHamlexJapaneseLexiconDataFb() is null ||
            p.GetSuffixWordVerbalizerAsSuffixWordVerbalizerData() is null)
        {
            throw Status.InvalidArgument("Model FlatBuffer is missing required lattice populator tables.");
        }
    }

    private static void ValidateNodeScorerData(Fbs.JapaneseFeatureExtractorData? nodeScorer)
    {
        if (nodeScorer is not { } n || n.Config is null || n.Indexer is null)
        {
            throw Status.InvalidArgument("Model FlatBuffer is missing required node scorer tables.");
        }
    }

    private static void ValidateAccentScorerData(Fbs.JapaneseAccentFeatureExtractorData? accentScorer)
    {
        if (accentScorer is not { } a || a.Config is null || a.Indexer is null)
        {
            throw Status.InvalidArgument("Model FlatBuffer is missing required accent scorer tables.");
        }
    }

    // Maps exceptions from reading corrupted data (other than our own status
    // errors) to InvalidArgument(`message`).
    private static IDisposable MapCorruption(string message, Func<IDisposable> load)
    {
        try
        {
            return load();
        }
        catch (StatusException)
        {
            throw;
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidOperationException
                                      or OverflowException or NullReferenceException)
        {
            throw new StatusException(StatusCode.InvalidArgument, message, e);
        }
    }

    private void LoadUncompressedModelBytes(string modelId, byte[] buf)
    {
        if (buf.Length < FileIdentifierLength + 4)
        {
            throw Status.InvalidArgument("Model FlatBuffer is too small.");
        }
        ReadOnlySpan<byte> identifier = buf.AsSpan(4, FileIdentifierLength);

        IDisposable analyzer;
        if (identifier.SequenceEqual("MJLL"u8))
        {
            const string Corrupted = "Corrupted or invalid Mecari linear+accent model FlatBuffer.";
            if (!VerifyModelBuffer(buf, "MJLL", nestedFieldCount: 3))
            {
                throw Status.InvalidArgument(Corrupted);
            }
            analyzer = MapCorruption(Corrupted, () =>
            {
                var modelData = Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                    .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(new ByteBuffer(buf));
                ValidateLatticePopulatorData(modelData.GetLatticePopulatorAsJapaneseLatticePopulatorData());
                ValidateNodeScorerData(modelData.GetNodeScorerAsJapaneseFeatureExtractorData());
                ValidateAccentScorerData(modelData.GetAccentScorerAsJapaneseAccentFeatureExtractorData());
                return new JapaneseAnalyzerLinear(OwnedJapaneseAnalyzerLinearResources.BuildFromRoot(buf));
            });
        }
        else if (identifier.SequenceEqual("MJL0"u8))
        {
            const string Corrupted = "Corrupted or invalid Mecari linear model FlatBuffer.";
            if (!VerifyModelBuffer(buf, "MJL0", nestedFieldCount: 2))
            {
                throw Status.InvalidArgument(Corrupted);
            }
            analyzer = MapCorruption(Corrupted, () =>
            {
                var modelData = Fbs.JapaneseAnalyzerWithLinearNodeScorerData
                    .GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(new ByteBuffer(buf));
                ValidateLatticePopulatorData(modelData.GetLatticePopulatorAsJapaneseLatticePopulatorData());
                ValidateNodeScorerData(modelData.GetNodeScorerAsJapaneseFeatureExtractorData());
                return new JapaneseAnalyzerLinearPronOnly(OwnedJapaneseAnalyzerLinearPronOnlyResources.BuildFromRoot(buf));
            });
        }
        else
        {
            throw Status.InvalidArgument(
                $"Unsupported Mecari model FlatBuffer identifier: {AbslStrings.CHexEscape(identifier)}");
        }

        IDisposable? old = null;
        _models.AddOrUpdate(modelId, analyzer, (_, prev) =>
        {
            old = prev;
            return analyzer;
        });
        old?.Dispose();
    }

    /// <summary>
    /// Loads uncompressed <c>mecari_pron_aligner.bin</c> FlatBuffer bytes and
    /// validates the FlatBuffer + Elias-Fano structures.
    /// </summary>
    public void LoadPronAlignerBytes(ReadOnlySpan<byte> bytes)
    {
        // PronAlignerData references the array: always copy.
        _pronAligner = PronAlignerData.FromFlatBuffer(new ArraySegment<byte>(bytes.ToArray()));
    }

    public bool HasModel(string modelId) => _models.ContainsKey(modelId);

    public bool HasPronAligner => _pronAligner is not null;

    /// <summary>
    /// Normalizes <paramref name="rawInput"/>, analyzes it with
    /// <paramref name="modelId"/>, and returns tokens, normalization edits,
    /// Mecari lattice JSON, and (when supported by the model) pitch-accent
    /// trellis JSON.
    /// </summary>
    public WebDemoAnalysisResult Analyze(string modelId, string rawInput) =>
        Analyze(modelId, Encoding.UTF8.GetBytes(rawInput));

    /// <inheritdoc cref="Analyze(string, string)"/>
    public WebDemoAnalysisResult Analyze(string modelId, byte[] rawInput)
    {
        if (!_models.TryGetValue(modelId, out IDisposable? loaded))
        {
            throw Status.NotFound($"Model is not loaded: {modelId}");
        }

        var result = new WebDemoAnalysisResult { HasPitchAccent = loaded is JapaneseAnalyzerLinear };
        PronType pronType = loaded switch
        {
            JapaneseAnalyzerLinear a => a.PronType,
            JapaneseAnalyzerLinearPronOnly p => p.PronType,
            _ => throw Status.Internal("unexpected analyzer type"),
        };
        byte[] normalized = InputNormalization.NormalizeAndRewrite(
            new NormalizeTextOptions { ForBraille = pronType == PronType.Tenji }, rawInput,
            result.NormalizationEdits);
        result.NormalizedText = Encoding.UTF8.GetString(normalized);
        result.HasNormalizationChanges = result.NormalizationEdits.HasChanges;

        // `NormalizeAndRewrite` preserves trailing whitespace when `ForBraille`
        // is true, whereas `BaseJapaneseLattice.SetText` requires trailing
        // whitespace to be stripped (`ExtractTokens` reattaches it via
        // `TrailingWhitespace`).
        int latticeInputLength = Util.StripTrailingWhitespace(normalized).Length;
        if (latticeInputLength == 0)
        {
            result.TrailingWhitespace = Encoding.UTF8.GetString(rawInput);
            return result;
        }
        var latticeInput = new ReadOnlyMemory<byte>(normalized, 0, latticeInputLength);

        var diagnostics = new AnalyzerDiagnostics();
        WebDemoExtractedTokens extracted;
        if (loaded is JapaneseAnalyzerLinear linear)
        {
            JapaneseLatticeMecari lattice = linear.NewLattice(debug: true);
            List<JapaneseNodeMecari> bestPath = linear.Analyze(latticeInput, lattice, diagnostics);
            linear.PredictAccents(lattice, bestPath, diagnostics);
            extracted = MecariWebDemoCore.ExtractTokens<JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>(
                rawInput, normalized, result.NormalizationEdits, bestPath, includePredictedAccents: true);
            result.LatticeJson = JapaneseLatticeViz.LatticeToVizJson(lattice, bestPath);
            result.AccentLatticeJson = AccentTrellisViz.AccentTrellisToVizJson(bestPath, linear.AccentFeatureExtractor);
        }
        else
        {
            var pronOnly = (JapaneseAnalyzerLinearPronOnly)loaded;
            JapaneseLatticeMecariPronOnly lattice = pronOnly.NewLattice(debug: true);
            List<JapaneseNodeMecariPronOnly> bestPath = pronOnly.Analyze(latticeInput, lattice, diagnostics);
            extracted = MecariWebDemoCore.ExtractTokens<JapaneseNodeMecariPronOnly, JapaneseSubNodeMecariPronOnly>(
                rawInput, normalized, result.NormalizationEdits, bestPath, includePredictedAccents: false);
            result.LatticeJson = JapaneseLatticeViz.LatticeToVizJson(lattice, bestPath);
        }
        result.Tokens = extracted.Tokens;
        result.TrailingWhitespace = extracted.TrailingWhitespace;
        return result;
    }

    private PronAlignerData RequirePronAligner() =>
        _pronAligner ?? throw Status.FailedPrecondition("PronAlignerData is not loaded.");

    /// <summary>
    /// Aligns <paramref name="surface"/> and <paramref name="pronunciation"/>
    /// and detects trivial kana spans using the loaded <c>PronAlignerData</c>.
    /// </summary>
    public List<WebDemoAlignedSpan> AlignPronunciation(string surface, string pronunciation,
                                                       WebDemoPronCompareOptions options) =>
        AlignPronunciation(Encoding.UTF8.GetBytes(surface), Encoding.UTF8.GetBytes(pronunciation), options);

    private List<WebDemoAlignedSpan> AlignPronunciation(ArraySegment<byte> surface, ArraySegment<byte> pronunciation,
                                                        WebDemoPronCompareOptions options)
    {
        PronAlignerData aligner = RequirePronAligner();
        List<AlignedPronunciationSpan> spans =
            MecariWebDemoCore.AlignNormalizedSpans(surface, pronunciation, options, aligner);
        var outSpans = new List<(List<byte> Text, List<byte> Pron, bool Trivial, bool Foreign)>(spans.Count);
        foreach (AlignedPronunciationSpan span in spans)
        {
            bool isTrivial = span.IsTrivial();
            bool isForeign = !options.IsSemiotic && !isTrivial && IsForeignScript(span.Text);
            if (outSpans.Count != 0 &&
                MecariWebDemoCore.ShouldMergeAdjacentNonTrivialSpans(outSpans[^1].Trivial, outSpans[^1].Foreign,
                                                                     isTrivial, isForeign, options))
            {
                outSpans[^1].Text.AddRange(span.Text);
                outSpans[^1].Pron.AddRange(span.Pronunciation);
            }
            else
            {
                outSpans.Add(([.. span.Text], [.. span.Pronunciation], isTrivial, isForeign));
            }
        }
        return outSpans.ConvertAll(s => new WebDemoAlignedSpan
        {
            Text = Encoding.UTF8.GetString([.. s.Text]),
            Pronunciation = Encoding.UTF8.GetString([.. s.Pron]),
            IsTrivial = s.Trivial,
            IsForeignScript = s.Foreign,
        });
    }

    private sealed class MappedAlignedSpan
    {
        public int OrigBegin;
        public int OrigEnd;
        public List<byte> Pronunciation = [];
        public bool IsTrivial;
        public bool IsForeignScript;
    }

    /// <summary>
    /// Aligns a token's <paramref name="normalizedSurface"/>
    /// (<c>[normByteBegin, normByteBegin + len)</c> within the normalized text)
    /// against <paramref name="pronunciation"/> and detects trivial kana spans
    /// on the normalized text, then maps the resulting spans back to
    /// <c>[origByteBegin, origByteEnd)</c> in <paramref name="rawInput"/> via
    /// <paramref name="normalizationEdits"/>, merging spans that fall inside an
    /// indivisible replacement edit
    /// (<c>IsTrivial = lhs.IsTrivial &amp;&amp; rhs.IsTrivial</c>).
    /// </summary>
    public List<WebDemoAlignedSpan> AlignTokenPronunciation(
        string rawInput, IcuEdits normalizationEdits, int origByteBegin, int origByteEnd, string normalizedSurface,
        int normByteBegin, string pronunciation, WebDemoPronCompareOptions options) =>
        AlignTokenPronunciation(Encoding.UTF8.GetBytes(rawInput), normalizationEdits, origByteBegin, origByteEnd,
                                Encoding.UTF8.GetBytes(normalizedSurface), normByteBegin,
                                Encoding.UTF8.GetBytes(pronunciation), options);

    /// <inheritdoc cref="AlignTokenPronunciation(string, IcuEdits, int, int, string, int, string, WebDemoPronCompareOptions)"/>
    public List<WebDemoAlignedSpan> AlignTokenPronunciation(
        byte[] rawInput, IcuEdits normalizationEdits, int origByteBegin, int origByteEnd, byte[] normalizedSurface,
        int normByteBegin, byte[] pronunciation, WebDemoPronCompareOptions options)
    {
        PronAlignerData aligner = RequirePronAligner();
        if (origByteBegin < 0 || origByteBegin > origByteEnd || origByteEnd > rawInput.Length)
        {
            throw Status.InvalidArgument("Token original byte range is out of bounds.");
        }
        var origSurface = new ArraySegment<byte>(rawInput, origByteBegin, origByteEnd - origByteBegin);
        if (!normalizationEdits.HasChanges)
        {
            return AlignPronunciation(origSurface, pronunciation, options);
        }
        if (normalizedSurface.Length == 0 || pronunciation.Length == 0 || origSurface.Count == 0)
        {
            return [];
        }

        var normSurfaceSeg = new ArraySegment<byte>(normalizedSurface);
        List<AlignedPronunciationSpan> normSpans =
            MecariWebDemoCore.AlignNormalizedSpans(normSurfaceSeg, pronunciation, options, aligner);
        if (normSpans.Count == 0)
        {
            return [];
        }

        var mappedSpans = new List<MappedAlignedSpan>(normSpans.Count);
        foreach (AlignedPronunciationSpan span in normSpans)
        {
            bool spanIsTrivial = span.IsTrivial();
            bool spanIsForeign = !options.IsSemiotic && !spanIsTrivial && IsForeignScript(span.Text);
            int subNormBegin = normByteBegin + (span.Text.Offset - normSurfaceSeg.Offset);
            int subNormEnd = subNormBegin + span.Text.Count;

            MecariWebDemoCore.ByteSpan sub =
                MecariWebDemoCore.MapNormalizedSpanToOriginalSpan(normalizationEdits, subNormBegin, subNormEnd);
            int subBegin = Math.Clamp(sub.Begin, origByteBegin, origByteEnd);
            int subEnd = Math.Clamp(sub.End, subBegin, origByteEnd);

            if (mappedSpans.Count != 0 && (subBegin < mappedSpans[^1].OrigEnd || subBegin == subEnd))
            {
                MappedAlignedSpan prev = mappedSpans[^1];
                prev.OrigEnd = Math.Max(prev.OrigEnd, subEnd);
                prev.Pronunciation.AddRange(span.Pronunciation);
                prev.IsTrivial = prev.IsTrivial && spanIsTrivial;
                prev.IsForeignScript = prev.IsForeignScript && spanIsForeign;
            }
            else
            {
                if (mappedSpans.Count == 0)
                {
                    subBegin = origByteBegin;
                }
                else if (subBegin > mappedSpans[^1].OrigEnd)
                {
                    mappedSpans[^1].OrigEnd = subBegin;
                }
                mappedSpans.Add(new MappedAlignedSpan
                {
                    OrigBegin = subBegin,
                    OrigEnd = subEnd,
                    Pronunciation = [.. span.Pronunciation],
                    IsTrivial = spanIsTrivial,
                    IsForeignScript = spanIsForeign,
                });
            }
        }

        mappedSpans[^1].OrigEnd = origByteEnd;

        var outSpans = new List<(List<byte> Text, List<byte> Pron, bool Trivial, bool Foreign)>(mappedSpans.Count);
        foreach (MappedAlignedSpan mapped in mappedSpans)
        {
            var origSlice = new ArraySegment<byte>(rawInput, mapped.OrigBegin, mapped.OrigEnd - mapped.OrigBegin);
            if (outSpans.Count != 0 &&
                MecariWebDemoCore.ShouldMergeAdjacentNonTrivialSpans(outSpans[^1].Trivial, outSpans[^1].Foreign,
                                                                     mapped.IsTrivial, mapped.IsForeignScript,
                                                                     options))
            {
                outSpans[^1].Text.AddRange(origSlice);
                outSpans[^1].Pron.AddRange(mapped.Pronunciation);
            }
            else
            {
                outSpans.Add(([.. origSlice], mapped.Pronunciation, mapped.IsTrivial, mapped.IsForeignScript));
            }
        }
        return outSpans.ConvertAll(s => new WebDemoAlignedSpan
        {
            Text = Encoding.UTF8.GetString([.. s.Text]),
            Pronunciation = Encoding.UTF8.GetString([.. s.Pron]),
            IsTrivial = s.Trivial,
            IsForeignScript = s.Foreign,
        });
    }

    /// <summary>
    /// Splits <paramref name="pron"/> into moras (yielding non-mora characters
    /// as individual code points), matching <c>MecariResultToRubyHtml</c>'s
    /// pitch-accent renderer.
    /// </summary>
    public static List<string> SplitIntoMorasForRuby(string pron)
    {
        var moras = new List<string>();
        byte[] bytes = Encoding.UTF8.GetBytes(pron);
        foreach (ReadOnlySpan<byte> mora in new MoraIterator(bytes, NonMoraHandling.YieldNonMoraAsIndividualCodePoints))
        {
            moras.Add(Encoding.UTF8.GetString(mora));
        }
        return moras;
    }

    /// <summary>Returns the number of moras in <paramref name="pron"/> (<c>LengthInMora</c>).</summary>
    public static int CountMoras(string pron) => JapaneseMoras.LengthInMora(pron);

    /// <summary>
    /// Returns whether <paramref name="pron"/> is a special Mecari
    /// pronunciation (<c>∅</c>, <c>*</c>, or <c>sil*</c>).
    /// </summary>
    public static bool IsSpecialPronunciation(string pron) => SpecialProns.IsSpecialPron(pron);

    /// <inheritdoc cref="IsForeignScript(ReadOnlySpan{byte})"/>
    public static bool IsForeignScript(string text) => IsForeignScript(Encoding.UTF8.GetBytes(text));

    /// <summary>
    /// Returns whether <paramref name="text"/> is a foreign-script word or span
    /// (contains at least one letter from a non-Japanese script such as Latin,
    /// Cyrillic, Greek, or Hangul, and zero native Japanese kana/kanji
    /// characters).
    /// </summary>
    public static bool IsForeignScript(ReadOnlySpan<byte> text)
    {
        bool hasForeignLetter = false;
        while (!text.IsEmpty)
        {
            int cp = Utf8Decode.DecodeUtf8(text, out int mblen);
            text = text[mblen..];
            if (JapaneseUtil.IsKana(cp) || cp == 'ｰ' || JapaneseUtil.IsKanji(cp))
            {
                return false;
            }
            UErrorCode err = UErrorCode.ZeroError;
            UScriptCode script = UScript.GetScript(cp, ref err);
            if (Icu.Failure(err))
            {
                continue;
            }
            if (script is UScriptCode.Han or UScriptCode.Hiragana or UScriptCode.Japanese or UScriptCode.Katakana
                or UScriptCode.KatakanaOrHiragana)
            {
                return false;
            }
            if (script != UScriptCode.Common && script != UScriptCode.Inherited && script != UScriptCode.Unknown &&
                script != UScriptCode.InvalidCode && (UChar.GetCategoryMask(cp) & UGcMask.L) != 0)
            {
                hasForeignLetter = true;
            }
        }
        return hasForeignLetter;
    }

    /// <summary>Converts Hiragana characters in <paramref name="pron"/> to Katakana (<c>ToKatakana</c>).</summary>
    public static string ToKatakana(string pron) => JapaneseUtil.ToKatakana(pron);

    public void Dispose()
    {
        foreach (IDisposable model in _models.Values)
        {
            model.Dispose();
        }
        _models.Clear();
    }
}
