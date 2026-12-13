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


// C# port of mecari/importers/resegment_corpus.h (C++ namespace
// mecari::import). The C++ fiber bundle is a Parallel.For over the sentences.

using Mecari.Corpus;
using Mecari.Deps.Abseil;

namespace Mecari.Importers;

public static class ResegmentCorpusUtil
{
    /// <summary>
    /// Re-segments the given corpus using the given <paramref name="analyzer"/>.
    ///
    /// This method may also canonicalize prons if a fuzzy match is present
    /// in the lattice.
    ///
    /// <paramref name="summaryPrefix"/> is added to the summary field for debugging purpose.
    /// </summary>
    public static void ResegmentCorpus<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, TrainingCorpus inputCorpus, string summaryPrefix,
        TrainingCorpus outputCorpus, TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        int numInputs = inputCorpus.Sentences.Count;
        var outputs = new (TrainingCorpus? Value, StatusException? Error)[numInputs];
        var failedOutputs = new TrainingCorpus[numInputs];
        Parallel.For(0, numInputs, i =>
        {
            var output = new TrainingCorpus();
            var failedOutput = new TrainingCorpus();
            try
            {
                ResegmentSentenceUtil.ResegmentSentence(analyzer, inputCorpus.Sentences[i], summaryPrefix,
                                                        fallbackWithoutAccents: true, output, failedOutput);
                outputs[i] = (output, null);
                failedOutputs[i] = failedOutput;
            }
            catch (StatusException e)
            {
                outputs[i] = (null, e);
                failedOutputs[i] = new TrainingCorpus();
            }
        });
        ConcatenateCorporaUtil.ConcatenateCorpora(outputs, outputCorpus);
        ConcatenateCorporaUtil.ConcatenateCorpora(failedOutputs, failedOutputCorpus);
    }

    /// <summary>Re-segments the corpus using an Analyzer constructed from <paramref name="modelData"/>.</summary>
    public static void ResegmentCorpus(byte[] modelData, TrainingCorpus inputCorpus, string summaryPrefix,
                                       TrainingCorpus outputCorpus, TrainingCorpus failedOutputCorpus) =>
        JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(
            modelData, new Visitor(inputCorpus, summaryPrefix, outputCorpus, failedOutputCorpus));

    /// <summary>Re-segments the corpus using <paramref name="analyzer"/> (any analyzer type).</summary>
    public static void ResegmentCorpus(AnyJapaneseAnalyzer analyzer, TrainingCorpus inputCorpus, string summaryPrefix,
                                       TrainingCorpus outputCorpus, TrainingCorpus failedOutputCorpus) =>
        analyzer.Visit(new Visitor(inputCorpus, summaryPrefix, outputCorpus, failedOutputCorpus));

    public static void NormalizeCorpus(TrainingCorpus corpus)
    {
        foreach (AnnotatedSentence sentence in corpus.Sentences)
        {
            foreach (Token token in sentence.Tokens)
            {
                token.Surface = InputNormalization.NormalizeAndRewrite(token.Surface);
            }
        }
    }

    private sealed class Visitor(TrainingCorpus inputCorpus, string summaryPrefix, TrainingCorpus outputCorpus,
                                 TrainingCorpus failedOutputCorpus) : IJapaneseAnalyzerVisitor<bool>
    {
        public bool Visit<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
            where TLattice : BaseJapaneseLattice<TNode, TSubNode>
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNodeWithAccent
        {
            ResegmentCorpus(analyzer, inputCorpus, summaryPrefix, outputCorpus, failedOutputCorpus);
            return true;
        }
    }
}
