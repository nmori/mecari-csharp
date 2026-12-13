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


// C# port of mecari/mecari_analyze_main.cc (library form; the command-line
// front end is `mecari-cli mecari_analyze`).
//
// The C++ fiber bundle + results channel (sentences analyzed concurrently,
// written in input order) is `OrderedParallel.Process`.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari;

public static class MecariAnalyzeMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--model</c>: model file.</summary>
        public string Model { get; init; } = "";

        /// <summary><c>--input</c>: Input corpus.</summary>
        public string Input { get; init; } = Filesystem.StdinPath;

        /// <summary>
        /// <c>--input_format</c>: "plain" or "corpus". Plain format is 1 sentence
        /// per line. For corpus, only the surface is used (pron annotations are
        /// ignored).
        /// </summary>
        public string InputFormat { get; init; } = "detect";

        /// <summary><c>--output</c>: Analysis output.</summary>
        public string Output { get; init; } = Filesystem.StdoutPath;

        /// <summary><c>--output_format</c>: Output format: ltsv or mcorpus.</summary>
        public string OutputFormat { get; init; } = "";

        /// <summary><c>--normalize_input</c>: Whether to normalize the input (mecari::NormalizeText).</summary>
        public bool NormalizeInput { get; init; } = true;

        /// <summary><c>--predict_accents</c>: Whether to predict pitch accents.</summary>
        public bool PredictAccents { get; init; } = true;

        /// <summary>
        /// <c>--apply_markup_constraints</c>: Whether to apply the constraints
        /// specified in the markup. For use with --input_format=corpus
        /// </summary>
        public bool ApplyMarkupConstraints { get; init; }

        /// <summary>
        /// <c>--ignore_markup_pitch_accent</c>: Ignores pitch accents provided in
        /// the markup. For use with --apply_markup_constraints=true.
        /// </summary>
        public bool IgnoreMarkupPitchAccent { get; init; }
    }

    private sealed record Config(
        string InputPath,
        string OutputPath,
        bool NormalizeInput,
        bool PredictAccents,
        bool ApplyMarkupConstraints,
        bool IgnoreMarkupPitchAccent,
        CorpusFormat OutputFormat);

    private const int ChannelCapacity = 1000;

    private static AnnotatedSentence ProcessLine<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, Config config, byte[] line)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        TLattice lattice = analyzer.NewLattice();
        if (config.NormalizeInput)
        {
            line = InputNormalization.NormalizeAndRewrite(line);
        }
        var sentence = new AnnotatedSentence();
        List<TNode> nodes = analyzer.Analyze(line, lattice, diagnostics: null);
        if (config.PredictAccents)
        {
            analyzer.PredictAccents(lattice, nodes, diagnostics: null);
        }
        JapaneseNodesToSentence.PopulateAnalyzerResult(lattice.Text, nodes, sentence);
        return sentence;
    }

    private static AnnotatedSentence NormalizeSentence(AnnotatedSentence sentence)
    {
        var result = new AnnotatedSentence();
        foreach (Token originalToken in sentence.Tokens)
        {
            Token token = originalToken.Clone();
            token.Surface = InputNormalization.NormalizeAndRewrite(token.Surface);
            result.Tokens.Add(token);
        }
        return result;
    }

    private static void RemoveAccentMarkup(AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
        {
            foreach (Token.Types.PronPart pronPart in token.PronParts)
            {
                pronPart.Accent = null;
            }
        }
    }

    private static AnnotatedSentence ProcessLineWithMarkupConstraints<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, Config config, AnnotatedSentence input)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        TLattice lattice = analyzer.NewLattice();
        List<TNode> nodes;
        if (!config.NormalizeInput && !config.IgnoreMarkupPitchAccent)
        {
            nodes = analyzer.Analyze(input, lattice, diagnostics: null);
        }
        else
        {
            AnnotatedSentence transformedInput = NormalizeSentence(input);
            if (config.IgnoreMarkupPitchAccent) RemoveAccentMarkup(transformedInput);
            nodes = analyzer.Analyze(transformedInput, lattice, diagnostics: null);
        }
        if (config.PredictAccents)
        {
            analyzer.PredictAccents(lattice, nodes, diagnostics: null);
        }
        var output = new AnnotatedSentence();
        JapaneseNodesToSentence.PopulateAnalyzerResult(lattice.Text, nodes, output,
                                                       useOracleAccent: !config.IgnoreMarkupPitchAccent);
        return output;
    }

    private static void WriteSentence(AnnotatedSentence sentence, Config config, WritableFile output)
    {
        switch (config.OutputFormat)
        {
            case CorpusFormat.Ltsv:
                foreach (Token token in sentence.Tokens)
                {
                    output.WriteLine(CorpusToLtsv.ToLtsv(token, CorpusToLtsv.LtsvCorpusSentenceFlags));
                }
                output.WriteString("\n");
                break;
            case CorpusFormat.Mcorpus:
                output.WriteString(JapaneseMcorpusFormat.SerializeMcorpusLine(sentence));
                break;
        }
    }

    // Lines of a plain text input (C++ `ReadLine`, empty lines skipped). A
    // trailing CR is removed (not in C++: Windows text input).
    private static IEnumerable<byte[]> ReadPlainLines(ReadableFile input)
    {
        while (input.ReadLine(out byte[] line))
        {
            if (line.Length > 0 && line[^1] == '\r') line = line[..^1];
            if (line.Length == 0) continue;
            yield return line;
        }
    }

    private static void ProcessPlainText<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, Config config)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        using ReadableFile input = Filesystem.NewReadableFile(config.InputPath);
        using WritableFile output = Filesystem.NewWritableFile(config.OutputPath);
        input.CheckOk();
        output.CheckOk();
        OrderedParallel.Process(ReadPlainLines(input), line => ProcessLine(analyzer, config, line),
                                sentence => WriteSentence(sentence, config, output), ChannelCapacity);
    }

    private static void ProcessCorpus<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, Config config)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        // TODO: The input file(s) should be streamed in.
        var corpus = new TrainingCorpus();
        Io.LoadTrainingCorpusFromFile(config.InputPath, corpus);
        using WritableFile output = Filesystem.NewWritableFile(config.OutputPath);
        output.CheckOk();
        OrderedParallel.Process(
            corpus.Sentences,
            inputSentence => config.ApplyMarkupConstraints
                ? ProcessLineWithMarkupConstraints(analyzer, config, inputSentence)
                : ProcessLine(analyzer, config, Encoding.UTF8.GetBytes(Detokenizer.Detokenize(inputSentence))),
            sentence => WriteSentence(sentence, config, output), ChannelCapacity);
    }

    /// <summary>
    /// C++ <c>main</c>: checks the flags, loads the model (any analyzer type)
    /// and analyzes the input. Throws <see cref="StatusException"/>.
    /// </summary>
    public static void Run(Options options)
    {
        string inputPath = options.Input;
        if (inputPath.Length == 0) throw Status.InvalidArgument("--input is required");
        string outputPath = options.Output;
        if (outputPath.Length == 0) throw Status.InvalidArgument("--output is required");

        string inputFormatFlag = options.InputFormat;
        bool inputIsPlain;
        if (inputFormatFlag == "plain")
        {
            inputIsPlain = true;
        }
        else if (inputFormatFlag == "corpus")
        {
            inputIsPlain = false;
        }
        else if (inputFormatFlag == "detect")
        {
            try
            {
                CorpusFormatFlag.CorpusFormatFromFlags("input", inputPath, inputFormatFlag);
                inputIsPlain = false;
            }
            catch (StatusException)
            {
                inputIsPlain = true;
            }
        }
        else
        {
            throw Status.InvalidArgument("Invalid --input_format " + inputFormatFlag);
        }

        string outputFormatFlag = options.OutputFormat;
        if (outputFormatFlag.Length == 0)
        {
            outputFormatFlag = outputPath.StartsWith("/dev/", StringComparison.Ordinal) ? "mcorpus" : "detect";
        }
        CorpusFormat outputFormat = CorpusFormatFlag.GetCorpusFormatFromFlagsOrDie("output", outputPath,
                                                                                   outputFormatFlag);

        var config = new Config(inputPath, outputPath, options.NormalizeInput, options.PredictAccents,
                                options.ApplyMarkupConstraints, options.IgnoreMarkupPitchAccent, outputFormat);
        JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(options.Model, new Visitor(config, inputIsPlain));
    }

    private sealed class Visitor(Config config, bool inputIsPlain) : IJapaneseAnalyzerVisitor<bool>
    {
        public bool Visit<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
            where TLattice : BaseJapaneseLattice<TNode, TSubNode>
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNodeWithAccent
        {
            if (inputIsPlain)
            {
                ProcessPlainText(analyzer, config);
            }
            else
            {
                ProcessCorpus(analyzer, config);
            }
            return true;
        }
    }
}
