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


// C# port of the library logic of
// mecari/importers/make_mozc_compound_counterexamples_main.cc.
//
// Produces a corpus of single tokens with the most likely mozc prons
// where they are different from pron of these tokens in the given corpus.

using System.Text;
using Mecari.Deps.Abseil;
using static Mecari.FuzzyPron.JapaneseFuzzyPronMatch;

namespace Mecari.Importers;

public static class MakeMozcCompoundCounterexamplesMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--model</c>: base model file.</summary>
        public string Model { get; init; } = "";

        /// <summary><c>--input</c>: input corpus</summary>
        public string Input { get; init; } = "";

        /// <summary><c>--output</c>: output corpus</summary>
        public string Output { get; init; } = "";
    }

    private static string ConcatTokenProns(Token token)
    {
        var result = new StringBuilder();
        foreach (Token.Types.PronPart part in token.PronParts) result.Append(part.Pron);
        return result.ToString();
    }

    private static readonly Dictionary<string, string> Overrides = new()
    {
        ["0"] = "ぜろ",
        ["〇"] = "ぜろ",
        ["Forbes"] = "ふぉーぶす",
    };

    private static string? GetOverride(string surface) => Overrides.GetValueOrDefault(surface);

    // Get the best mozc pron for each surface (C++ fills the map values in
    // place; here the keys are processed in parallel and stored by index).
    private static void PopulateMozcProns<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, Dictionary<string, string> surfaceMozcProns)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        string[] surfaces = surfaceMozcProns.Keys.ToArray();
        var results = new string?[surfaces.Length];
        Parallel.For(0, surfaces.Length, i =>
        {
            string surface = surfaces[i];
            if (JapaneseLatticePopulator.IsJapaneseLseqCandidate(surface)) return;
            if (GetOverride(surface) is { } overrideValue)
            {
                results[i] = overrideValue;
                return;
            }
            var input = new AnnotatedSentence();
            input.Tokens.Add(new Token { Surface = surface, TokenType = Token.Types.TokenType.Token });
            TLattice lattice = analyzer.NewLattice();
            List<TNode> bestPath = analyzer.Analyze(input, lattice, diagnostics: null);
            if (bestPath.Count == 0) return;
            Status.Check(bestPath.Count == 1, $"best_path.size() == 1 ({bestPath.Count} vs. 1)");
            var pronBytes = new List<byte>();
            for (int k = 0; k < bestPath[0].SubNodes.Count; ++k)
            {
                pronBytes.AddRange(bestPath[0].SubNodes[k].Pron.Span);
            }
            string pron = Encoding.UTF8.GetString(pronBytes.ToArray());
            if (pron.Length != 0 && JapaneseUtil.IsValidPron(pron)) results[i] = pron;
        });
        for (int i = 0; i < surfaces.Length; ++i)
        {
            if (results[i] is { } result) surfaceMozcProns[surfaces[i]] = result;
        }
    }

    public static void Run<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer,
                                                      Options options)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        string inputPath = options.Input;
        if (inputPath.Length == 0) throw Status.InvalidArgument("--input is required");
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");

        TrainingCorpus inputCorpus = Io.LoadTrainingCorpusFromFile(inputPath);

        var mozcProns = new Dictionary<string, string>();
        foreach (AnnotatedSentence sentence in inputCorpus.Sentences)
        {
            if (sentence.Tokens.Count == 1) continue;
            foreach (Token token in sentence.Tokens) mozcProns.TryAdd(token.Surface, "");
        }
        PopulateMozcProns(analyzer, mozcProns);

        var outputCorpus = new TrainingCorpus();
        foreach (AnnotatedSentence sentence in inputCorpus.Sentences)
        {
            if (sentence.Tokens.Count == 1) continue;
            foreach (Token token in sentence.Tokens)
            {
                string mozcPron = mozcProns[token.Surface];
                if (mozcPron.Length == 0) continue;  // invalid or already added
                if (FuzzyPronMatch(ConcatTokenProns(token), mozcPron) != 0) continue;
                var outToken = new Token { Surface = token.Surface };
                outToken.PronParts.Add(new Token.Types.PronPart { Pron = mozcPron });
                outToken.Eos = true;
                var outSentence = new AnnotatedSentence();
                outSentence.Tokens.Add(outToken);
                outputCorpus.Sentences.Add(outSentence);
                mozcProns[token.Surface] = "";  // prevents duplicate examples
            }
        }

        Console.Error.WriteLine(Filesystem.Basename(inputPath) + ": added " + outputCorpus.Sentences.Count +
                                " compound counterexamples");

        Io.SaveTrainingCorpusAsLtsv(outputPath, outputCorpus);
    }

    /// <summary>Loads <see cref="Options.Model"/> (any analyzer type) and runs the tool.</summary>
    public static void Run(Options options) =>
        JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(options.Model, new Visitor(options));

    private sealed class Visitor(Options options) : IJapaneseAnalyzerVisitor<bool>
    {
        public bool Visit<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
            where TLattice : BaseJapaneseLattice<TNode, TSubNode>
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNodeWithAccent
        {
            Run(analyzer, options);
            return true;
        }
    }
}
