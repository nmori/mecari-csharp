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


// C# port of the library logic of mecari/tools/find_annotation_inserted_main.cc.
// A binary to find annotation-inserted nodes in a corpus.

using System.Text;
using Google.Protobuf;
using Mecari.Deps.Abseil;
using Mecari.Importers;
using Subako.Nlp.Textproto;

namespace Mecari.Tools;

public static class FindAnnotationInsertedMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--model</c>: model file</summary>
        public string Model { get; init; } = "";

        /// <summary><c>--input</c>: Input sentences (1 per line)</summary>
        public string Input { get; init; } = "/dev/stdin";

        /// <summary><c>--output</c>: Analysis output</summary>
        public string Output { get; init; } = "/dev/stdout";

        /// <summary>
        /// <c>--normalize_input</c>: Whether to normalize the input
        /// (mecari::japanese_util::NormalizeInput). Unused, as in C++.
        /// </summary>
        public bool NormalizeInput { get; init; }

        /// <summary><c>--resegment_input</c>: Whether to re-segment the input.</summary>
        public bool ResegmentInput { get; init; } = true;
    }

    private static Token NodeToToken<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new Token { Surface = Encoding.UTF8.GetString(node.Surface.Span) };
        for (int k = 0; k < node.SubNodes.Count; ++k)
        {
            ref TSubNode subnode = ref node.SubNodes[k];
            var part = new Token.Types.PronPart { Pron = Encoding.UTF8.GetString(subnode.Pron.Span) };
            foreach (byte lexAccent in subnode.LexAccentType) part.LexAccentType.Add(lexAccent);
            result.PronParts.Add(part);
        }
        return result;
    }

    // C++ iterates over an `absl::flat_hash_map` (unspecified order; its
    // attempt to sort by count is a no-op). Here: first-occurrence order.
    internal static TextDictionary CountAndRemoveDuplicates(IReadOnlyList<Token> tokens)
    {
        var result = new TextDictionary();
        if (tokens.Count == 0) return result;
        var tokenCountsMap = new Dictionary<ByteString, int>();
        foreach (Token token in tokens)
        {
            ByteString key = token.ToByteString();
            tokenCountsMap[key] = tokenCountsMap.GetValueOrDefault(key) + 1;
        }

        foreach (var (serializedToken, count) in tokenCountsMap)
        {
            Token token = Token.Parser.ParseFrom(serializedToken);
            if (count > 1) token.Summary = "count=" + count;
            result.Entries.Add(token);
        }
        return result;
    }

    private static string ToLtsvOrTextproto(IMessage message, Func<string> toLtsv)
    {
        try
        {
            return toLtsv();
        }
        catch (StatusException)
        {
            return TextprotoPrint.Utf8TextProto(message);
        }
    }

    public static void Run<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer,
                                                      Options config)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        TrainingCorpus inputCorpus = Io.LoadTrainingCorpusFromFile(config.Input);
        if (config.ResegmentInput)
        {
            var resegmentedCorpus = new TrainingCorpus();
            var resegmentErrors = new TrainingCorpus();
            ResegmentCorpusUtil.ResegmentCorpus(analyzer, inputCorpus, "", resegmentedCorpus, resegmentErrors);
            if (resegmentErrors.Sentences.Count != 0)
            {
                throw Status.InvalidArgument(
                    "Failed to re-segment " + resegmentErrors.Sentences.Count + " sentences:\n" +
                    ToLtsvOrTextproto(resegmentErrors, () => CorpusToLtsv.ToLtsv(resegmentErrors)));
            }
            inputCorpus = resegmentedCorpus;
        }
        var tokens = new List<Token>();
        TLattice lattice = analyzer.NewLattice();
        lattice.AnnotationMismatchAllowed = false;
        foreach (AnnotatedSentence sentence in inputCorpus.Sentences)
        {
            List<TNode> path = analyzer.Analyze(sentence, lattice, diagnostics: null);
            if (path.Count == 0)
            {
                throw Status.InvalidArgument(
                    "Failed to analyze sentence:\n" +
                    ToLtsvOrTextproto(sentence, () => CorpusToLtsv.ToLtsv(sentence)));
            }
            foreach (TNode node in path)
            {
                if (node.HasAttribute(JapaneseNodeAttribute.AnnotationInserted)) tokens.Add(NodeToToken(node));
            }
        }

        Io.SaveTextDictionaryAsLtsv(config.Output, CountAndRemoveDuplicates(tokens));
    }

    /// <summary>
    /// C++ <c>main</c>: checks the flags (QCHECK → InvalidArgument), loads
    /// <see cref="Options.Model"/> (any analyzer type) and runs the tool.
    /// </summary>
    public static void Run(Options options)
    {
        if (options.Input.Length == 0) throw Status.InvalidArgument("--input is required");
        if (options.Output.Length == 0) throw Status.InvalidArgument("--output is required");
        JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(options.Model, new Visitor(options));
    }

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
