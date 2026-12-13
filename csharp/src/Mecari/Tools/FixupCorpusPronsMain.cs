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


// C# port of the library logic of mecari/tools/fixup_corpus_prons_main.cc.
//
// 1. Fixes elongated prons tokenization in a corpus, e.g.:
//    ちゅ{ちゅ}うに{ーに} -> ちゅうに{ちゅーに}
//
// 2. Replaces visually similar non-Hiragana with Hiragana, e.g.:
//    ベ -> べ   (left is katakana)
//
// absl `StatusBuilder <<` annotations are rendered as "<message>; <annotation>".

using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using Subako.Nlp.Textproto;

namespace Mecari.Tools;

public static class FixupCorpusPronsMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--input</c>: Input path.</summary>
        public string Input { get; init; } = "/dev/stdin";

        /// <summary><c>--input_format</c>: Input format: ltsv or mcorpus.</summary>
        public string InputFormat { get; init; } = "detect";

        /// <summary><c>--output</c>: Output path.</summary>
        public string Output { get; init; } = "/dev/stdout";

        /// <summary><c>--output_format</c>: Output format: ltsv or mcorpus.</summary>
        public string OutputFormat { get; init; } = "detect";

        /// <summary>
        /// <c>--insert_spaces</c>: If true, heuristically insert spaces between
        /// tokens. Use for corpora without whitespace information
        /// </summary>
        public bool InsertSpaces { get; init; }

        /// <summary>
        /// <c>--add_line_summary</c>: If true, will add annotate each sentence
        /// with the source file and line number.
        /// </summary>
        public bool AddLineSummary { get; init; }
    }

    internal static void FixNonHiraganInProns(Token token)
    {
        foreach (Token.Types.PronPart part in token.PronParts)
        {
            // absl::StrReplaceAll with single-character, non-overlapping patterns.
            part.Pron = part.Pron.Replace("ベ", "べ").Replace("ペ", "ぺ").Replace("－", "ー").Replace("―", "ー");
        }
    }

    internal static void FixNonHiraganInProns(TrainingCorpus corpus)
    {
        foreach (AnnotatedSentence sentence in corpus.Sentences)
        {
            foreach (Token token in sentence.Tokens) FixNonHiraganInProns(token);
        }
    }

    internal static void MergeAppendPronPart(Token.Types.PronPart pronPart,
                                             RepeatedField<Token.Types.PronPart> newPronParts)
    {
        Token.Types.PronPart prevPart = newPronParts[newPronParts.Count - 1];
        if (pronPart.Accent != null)
        {
            if (pronPart.Accent.BeginGroup)
            {
                throw Status.InvalidArgument("Invalid annotation ^ー");
            }
            if (pronPart.Accent.Type != 0)
            {
                if ((prevPart.Accent?.Type ?? 0) != 0)
                {
                    throw Status.InvalidArgument("Multiple !");
                }
                else if (prevPart.Accent == null)
                {
                    throw Status.InvalidArgument(
                        "Invalid accent annotation: Down-pitch without " +
                        "phrase start");
                }
                prevPart.Accent.Type = (uint)JapaneseMoras.LengthInMora(prevPart.Pron) + pronPart.Accent.Type;
            }
        }
        prevPart.Pron += pronPart.Pron;
    }

    internal static void MergePronsStartingWithElongation(TrainingCorpus corpus)
    {
        var toDelete = new List<int>();
        foreach (AnnotatedSentence sentence in corpus.Sentences)
        {
            bool modified = false;
            AnnotatedSentence originalSentence = sentence.Clone();
            Token? prev = null;
            for (int i = 0; i < sentence.Tokens.Count; ++i)
            {
                Token token = sentence.Tokens[i];
                if (token.PronParts.Count == 0 || !token.PronParts[0].Pron.StartsWith('ー'))
                {
                    prev = token;
                    continue;
                }
                if (prev == null)
                {
                    prev = token;
                    Console.Error.WriteLine("WARNING: First sentence token starts with ー:\n" +
                                            JapaneseMcorpusFormat.SerializeMcorpusLine(sentence));
                    continue;
                }
                modified = true;
                if (token.HasPrecedingSpace) prev.Surface += ' ';
                prev.Surface += token.Surface;

                var newPronParts = new RepeatedField<Token.Types.PronPart>();
                void Add(Token.Types.PronPart pronPart)
                {
                    if (newPronParts.Count == 0 || SpecialProns.IsSpecialPron(pronPart.Pron) ||
                        SpecialProns.IsSpecialPron(newPronParts[newPronParts.Count - 1].Pron))
                    {
                        newPronParts.Add(pronPart.Clone());
                    }
                    else
                    {
                        try
                        {
                            MergeAppendPronPart(pronPart, newPronParts);
                        }
                        catch (StatusException e)
                        {
                            string partsString;
                            try
                            {
                                partsString = CorpusToLtsv.ToString(newPronParts, CorpusToLtsv.MCorpusSentenceFlags);
                            }
                            catch (StatusException)
                            {
                                partsString = TextprotoPrint.Utf8TextProto(newPronParts[0]);
                            }
                            throw Status.Error(e.Code,
                                               e.Message + "; " + " after " + partsString + " in:\n" +
                                               JapaneseMcorpusFormat.SerializeMcorpusLine(originalSentence));
                        }
                    }
                }
                foreach (Token.Types.PronPart pronPart in prev.PronParts) Add(pronPart);
                foreach (Token.Types.PronPart pronPart in token.PronParts) Add(pronPart);
                prev.PronParts.Clear();
                prev.PronParts.Add(newPronParts);
                toDelete.Add(i);
            }
            ProtoUtil.RemoveAt(sentence.Tokens, toDelete);
            toDelete.Clear();

            if (modified)
            {
                Console.Error.WriteLine("Modified sentence:\n" +
                                        JapaneseMcorpusFormat.SerializeMcorpusLine(originalSentence) + "\n" +
                                        JapaneseMcorpusFormat.SerializeMcorpusLine(sentence));
            }
        }
    }

    internal static void InsertSpaces(TrainingCorpus corpus)
    {
        foreach (AnnotatedSentence sentence in corpus.Sentences)
        {
            Token prev = sentence.Tokens[0];
            for (int i = 1; i < sentence.Tokens.Count; ++i)
            {
                Token token = sentence.Tokens[i];
                if (Detokenizer.HasPrecedingSpace(prev.Surface, token.Surface)) token.HasPrecedingSpace = true;
                prev = token;
            }
        }
    }

    internal static void Convert(string inputGlob, CorpusFormat inputFormat, string outputPath,
                                 CorpusFormat outputFormat, bool addLineSummary, bool insertSpaces)
    {
        var corpus = new TrainingCorpus();
        List<string> inputPaths = Io.GetFilenames(inputGlob);
        foreach (string inputPath in inputPaths)
        {
            switch (inputFormat)
            {
                case CorpusFormat.Ltsv:
                    Io.LoadTrainingCorpusFromLtsv(inputPath, corpus);
                    break;
                case CorpusFormat.Mcorpus:
                    Io.LoadMcorpus(inputPath, corpus, addLineSummary);
                    break;
            }
        }

        MergePronsStartingWithElongation(corpus);
        FixNonHiraganInProns(corpus);

        if (insertSpaces) InsertSpaces(corpus);

        switch (outputFormat)
        {
            case CorpusFormat.Ltsv:
                Io.SaveTrainingCorpusAsLtsv(outputPath, corpus);
                break;
            case CorpusFormat.Mcorpus:
                Io.SaveMcorpus(corpus, outputPath);
                break;
        }
    }

    public static void Run(Options options)
    {
        string inputPath = options.Input;
        if (inputPath.Length == 0) throw Status.InvalidArgument("--input is required");
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");
        Convert(inputPath, CorpusFormatFlag.GetCorpusFormatFromFlagsOrDie("input", inputPath, options.InputFormat),
                outputPath, CorpusFormatFlag.GetCorpusFormatFromFlagsOrDie("output", outputPath, options.OutputFormat),
                options.AddLineSummary, options.InsertSpaces);
    }
}
