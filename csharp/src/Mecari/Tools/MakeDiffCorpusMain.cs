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


// C# port of the library logic of mecari/tools/make_diff_corpus_main.cc.
// absl `StatusBuilder <<` annotations are rendered as "<message>; <annotation>";
// the C++ QCHECKs become InvalidArgument errors with the same messages.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.Tools;

public static class MakeDiffCorpusMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--input_a</c>: Path to corpus A</summary>
        public string InputA { get; init; } = "";

        /// <summary><c>--input_b</c>: Path to corpus B</summary>
        public string InputB { get; init; } = "";

        /// <summary>
        /// <c>--max_diffs</c>: Maximum number of non-consecutive diffs allowed per
        /// sentence. If there are more than this many diffs, the sentence is skipped.
        /// </summary>
        public int MaxDiffs { get; init; } = 1;

        /// <summary>
        /// <c>--output</c>: Produces an mcorpus with only the diffs between A and B,
        /// annotated with pron from B.
        /// </summary>
        public string Output { get; init; } = "/dev/stdout";
    }

    private readonly record struct Spans(ArraySegment<Token> ATokens, ArraySegment<Token> BTokens);

    private static string ConcatTokenProns(ArraySegment<Token> tokens)
    {
        var result = new StringBuilder();
        foreach (Token token in tokens)
        {
            foreach (Token.Types.PronPart part in token.PronParts) result.Append(part.Pron);
        }
        return result.ToString();
    }

    private static bool SpanPronsEq(Spans spans) =>
        ConcatTokenProns(spans.ATokens) == ConcatTokenProns(spans.BTokens);

    // Find the next token spans that cover the same surface span and align on token
    // boundaries in a and b.
    private static Spans FindNextSpans(Token[] sentenceA, int fromATokenIndex, Token[] sentenceB,
                                       int fromBTokenIndex)
    {
        static int SurfaceLen(Token token) =>
            Encoding.UTF8.GetByteCount(token.Surface) + (token.HasPrecedingSpace ? 1 : 0);
        int numATokens = 1, numBTokens = 1;
        int aLen = SurfaceLen(sentenceA[fromATokenIndex]), bLen = SurfaceLen(sentenceB[fromBTokenIndex]);
        while (aLen != bLen)
        {
            while (aLen < bLen)
            {
                aLen += SurfaceLen(sentenceA[fromATokenIndex + numATokens]);
                ++numATokens;
            }
            while (bLen < aLen)
            {
                bLen += SurfaceLen(sentenceB[fromBTokenIndex + numBTokens]);
                ++numBTokens;
            }
        }
        return new Spans(new ArraySegment<Token>(sentenceA, fromATokenIndex, numATokens),
                         new ArraySegment<Token>(sentenceB, fromBTokenIndex, numBTokens));
    }

    private static void CheckSurfacesEq(AnnotatedSentence sentenceA, AnnotatedSentence sentenceB)
    {
        string surfaceA = Detokenizer.Detokenize(sentenceA);
        string surfaceB = Detokenizer.Detokenize(sentenceB);
        if (surfaceA != surfaceB)
        {
            throw Status.InvalidArgument("Surfaces do not match.\nSurface A: [" + surfaceA + "]\nSurface B: [" +
                                         surfaceB + "]");
        }
    }

    internal static void GetDiff(AnnotatedSentence sentenceA, AnnotatedSentence sentenceB, AnnotatedSentence output,
                                 out int numDiffsOut)
    {
        CheckSurfacesEq(sentenceA, sentenceB);
        numDiffsOut = 0;
        Token[] tokensA = sentenceA.Tokens.ToArray();
        Token[] tokensB = sentenceB.Tokens.ToArray();
        int aI = 0, bI = 0;
        while (aI < tokensA.Length)
        {
            Spans spans = FindNextSpans(tokensA, aI, tokensB, bI);
            aI += spans.ATokens.Count;
            bI += spans.BTokens.Count;
            if (SpanPronsEq(spans))
            {
                foreach (Token token in spans.BTokens)
                {
                    output.Tokens.Add(new Token { Surface = token.Surface, HasPrecedingSpace = token.HasPrecedingSpace });
                }
            }
            else
            {
                foreach (Token token in spans.BTokens)
                {
                    var outToken = new Token { Surface = token.Surface, HasPrecedingSpace = token.HasPrecedingSpace };
                    foreach (Token.Types.PronPart pronPart in token.PronParts)
                    {
                        outToken.PronParts.Add(new Token.Types.PronPart { Pron = pronPart.Pron });
                    }
                    output.Tokens.Add(outToken);
                }
                ++numDiffsOut;
            }
        }
    }

    /// <summary>Computes the diff corpus (C++ <c>Run</c> without the file output).</summary>
    public static TrainingCorpus MakeDiffCorpus(TrainingCorpus corpusA, TrainingCorpus corpusB, int maxDiffs)
    {
        var outputCorpus = new TrainingCorpus();
        int noDiffCount = 0, tooManyDiffsCount = 0;
        Status.Check(corpusA.Sentences.Count == corpusB.Sentences.Count,
                     $"corpus_a.sentences_size() == corpus_b.sentences_size() ({corpusA.Sentences.Count} vs. " +
                     $"{corpusB.Sentences.Count})");
        int numSentences = corpusA.Sentences.Count;
        for (int i = 0; i < numSentences; ++i)
        {
            var outSentence = new AnnotatedSentence();
            int numDiffs;
            try
            {
                GetDiff(corpusA.Sentences[i], corpusB.Sentences[i], outSentence, out numDiffs);
            }
            catch (StatusException e)
            {
                throw Status.Error(e.Code, e.Message + "; \nwhere i=" + i);
            }
            if (numDiffs == 0)
            {
                ++noDiffCount;
                continue;
            }
            else if (numDiffs > maxDiffs)
            {
                ++tooManyDiffsCount;
                continue;
            }
            outputCorpus.Sentences.Add(outSentence);
        }

        if (noDiffCount > 0)
        {
            Console.Error.WriteLine("Sentences without diffs: " + noDiffCount);
        }
        if (tooManyDiffsCount > 0)
        {
            Console.Error.WriteLine("Sentences with more than " + maxDiffs + " diffs: " + tooManyDiffsCount);
        }
        Console.Error.WriteLine("Saving " + outputCorpus.Sentences.Count + " sentences");
        return outputCorpus;
    }

    public static void Run(Options options)
    {
        string inputPathA = options.InputA;
        if (inputPathA.Length == 0) throw Status.InvalidArgument("--input_a is required");
        string inputPathB = options.InputB;
        if (inputPathB.Length == 0) throw Status.InvalidArgument("--input_b is required");
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");

        int maxDiffs = options.MaxDiffs;
        if (maxDiffs <= 0) throw Status.InvalidArgument("--max_diffs must be positive");

        var corpusA = new TrainingCorpus();
        var corpusB = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(inputPathA, corpusA);
        Io.LoadTrainingCorpusFromFile(inputPathB, corpusB);

        Io.SaveMcorpus(MakeDiffCorpus(corpusA, corpusB, maxDiffs), outputPath);
    }
}
