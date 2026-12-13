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


// Not in C++: a small entry point for CLIs, tools and comparison harnesses.
// It loads any released model (`JapaneseAnalyzerFileLoader`) and analyzes
// text exactly like `mecari_analyze_main.cc`'s `ProcessLine`:
// `NormalizeAndRewrite` (optional) -> `Analyze` -> `PredictAccents`
// (optional) -> `PopulateAnalyzerResult`.
//
//   using var mecari = MecariAnalyzer.LoadFromFile("mecari_prons_pitch.bin.xz");
//   AnnotatedSentence s = mecari.Analyze("東京都に行きました。");
//   // s.Tokens[i].Surface, .PronParts[j].Pron, .PronParts[j].Accent
//
// `Analyze` is thread-safe (one lattice per call). For the web demo JSON
// (`oracle.js` shape) use `WebDemo.MecariWebDemoEngine`.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari;

public sealed class MecariAnalyzeOptions
{
    /// <summary>Whether to normalize the input (C++ flag <c>--normalize_input</c>, default true).</summary>
    public bool NormalizeInput { get; init; } = true;

    /// <summary>Whether to predict pitch accents (C++ flag <c>--predict_accents</c>, default true).</summary>
    public bool PredictAccents { get; init; } = true;

    public static readonly MecariAnalyzeOptions Default = new();
}

public sealed class MecariAnalyzer : IDisposable
{
    private MecariAnalyzer(AnyJapaneseAnalyzer analyzer)
    {
        Analyzer = analyzer;
    }

    /// <summary>Loads a model file (<c>.bin</c> or <c>.bin.xz</c>). Throws <see cref="StatusException"/>.</summary>
    public static MecariAnalyzer LoadFromFile(string path) =>
        new(JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(path));

    /// <summary>Loads a model from its bytes (xz-compressed or not). Throws <see cref="StatusException"/>.</summary>
    public static MecariAnalyzer LoadFromBytes(byte[] modelBytes)
    {
        if (modelBytes.AsSpan().StartsWith(XzMagicHeader))
        {
            modelBytes = Xz.XzDecompress(modelBytes);
        }
        return new(JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(modelBytes));
    }

    // "\xFD" "7zXZ\0".
    internal static ReadOnlySpan<byte> XzMagicHeader => [0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00];

    /// <summary>The underlying analyzer (one of the four model types).</summary>
    public AnyJapaneseAnalyzer Analyzer { get; }

    public PronType PronType => Analyzer.PronType;

    /// <summary>Whether the model predicts pitch accents (<c>MJLL</c> models).</summary>
    public bool HasPitchAccent => Analyzer.Analyzer is JapaneseAnalyzerLinear;

    /// <summary>Analyzes one sentence (UTF-8 text). Throws <see cref="StatusException"/>.</summary>
    public AnnotatedSentence Analyze(string text, MecariAnalyzeOptions? options = null) =>
        Analyze(Encoding.UTF8.GetBytes(text), options);

    /// <summary>Analyzes one sentence (UTF-8 bytes). Throws <see cref="StatusException"/>.</summary>
    public AnnotatedSentence Analyze(byte[] utf8Text, MecariAnalyzeOptions? options = null) =>
        Analyzer.Visit(new ProcessLineVisitor(utf8Text, options ?? MecariAnalyzeOptions.Default));

    public void Dispose() => Analyzer.Dispose();

    // C++ `ProcessLine` (mecari_analyze_main.cc).
    private sealed class ProcessLineVisitor(byte[] line, MecariAnalyzeOptions options)
        : IJapaneseAnalyzerVisitor<AnnotatedSentence>
    {
        public AnnotatedSentence Visit<TLattice, TNode, TSubNode>(
            BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
            where TLattice : BaseJapaneseLattice<TNode, TSubNode>
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNodeWithAccent
        {
            TLattice lattice = analyzer.NewLattice();
            byte[] input = line;
            if (options.NormalizeInput)
            {
                input = InputNormalization.NormalizeAndRewrite(input);
            }
            var sentence = new AnnotatedSentence();
            List<TNode> nodes = analyzer.Analyze(input, lattice, diagnostics: null);
            if (options.PredictAccents)
            {
                analyzer.PredictAccents(lattice, nodes, diagnostics: null);
            }
            JapaneseNodesToSentence.PopulateAnalyzerResult(lattice.Text, nodes, sentence);
            return sentence;
        }
    }
}
