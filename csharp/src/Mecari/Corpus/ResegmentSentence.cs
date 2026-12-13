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

// C# port of mecari/corpus/resegment_sentence.h/.cc.
//
// The C++ function templates on `AnalyzerT` take a
// `BaseAnalyzer<TLattice, TNode>` (C++ `AnalyzerT::lattice_type` is
// `TLattice`); `TSubNode` cannot be inferred and must be given explicitly,
// e.g. `ResegmentSentenceUtil.ResegmentSentence<JapaneseLatticeMecari,
// JapaneseNodeMecari, JapaneseSubNodeWithAccentLabel>(analyzer, ...)`.

using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.Textproto;

namespace Mecari.Corpus;

public static class ResegmentSentenceInternal
{
    public static void ClearAccents(AnnotatedSentence sentence)
    {
        foreach (Token token in sentence.Tokens)
            foreach (Token.Types.PronPart pronPart in token.PronParts)
                pronPart.Accent = null;
    }

    public static string SentenceForSummary(AnnotatedSentence sentence)
    {
        var output = new StringBuilder();
        output.Append(Detokenizer.Detokenize(sentence)).Append(':');
        bool first = true;
        foreach (Token token in sentence.Tokens)
        {
            if (!first) output.Append(' ');
            first = false;
            try
            {
                CorpusToLtsv.ToString(token.PronParts, output, LtsvOutputFlags.SkipLexicalAccents);
            }
            catch (StatusException e)
            {
                // C++ CHECK_OK.
                Status.Check(false, e.Message + "in sentence:\n" + TextprotoPrint.Utf8TextProto(sentence));
            }
        }
        return output.ToString();
    }

    public static string MakeSummary(string summaryPrefix, string sentenceSummary, string errorMessage = "")
    {
        var result = new StringBuilder();
        result.Append(summaryPrefix);
        if (errorMessage.Length != 0)
        {
            result.Append('!').Append(errorMessage).Append(':');
        }
        else if (result.Length != 0)
        {
            result.Append(':');
        }
        result.Append(sentenceSummary);
        return result.ToString();
    }
}

public static class ResegmentSentenceUtil
{
    private static void AddSentence(AnnotatedSentence sentence, string summary, TrainingCorpus output)
    {
        if (sentence.Tokens.Count == 0) return;
        AnnotatedSentence added = sentence.Clone();
        output.Sentences.Add(added);
        MergeConsecutiveLiteralTokensUtil.MergeConsecutiveLiteralTokens(added);
        if (summary.Length != 0) added.Tokens[0].Summary = summary;
    }

    private static void AddFailedToken(Token token, string summary, TrainingCorpus output)
    {
        var sentence = new AnnotatedSentence();
        Token added = token.Clone();
        sentence.Tokens.Add(added);
        added.Eos = true;
        AddSentence(sentence, summary, output);
    }

    private static string ToLtsvOrTextproto(AnnotatedSentence sentence)
    {
        try
        {
            return CorpusToLtsv.ToLtsv(sentence);
        }
        catch (StatusException)
        {
            return TextprotoPrint.Utf8TextProto(sentence);
        }
    }

    public static void ResegmentSentence<TLattice, TNode, TSubNode>(
        BaseAnalyzer<TLattice, TNode> analyzer, TLattice lattice, bool hasAccents,
        AnnotatedSentence sentenceForAnalysis, AnnotatedSentence originalSentence, string summaryPrefix,
        TrainingCorpus outputCorpus, TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        string originalSentenceSummary = ResegmentSentenceInternal.SentenceForSummary(originalSentence);

        List<TNode> nodes = analyzer.Analyze(sentenceForAnalysis, lattice, diagnostics: null);
        if (nodes.Count == 0)
        {
            Console.Error.WriteLine("ERROR: Failed to analyze sentence:\n" + ToLtsvOrTextproto(sentenceForAnalysis) +
                                    "\nProduced from:\n" + ToLtsvOrTextproto(originalSentence));
            AddSentence(sentenceForAnalysis,
                        ResegmentSentenceInternal.MakeSummary(summaryPrefix, originalSentenceSummary,
                                                              "error_analyze"),
                        failedOutputCorpus);
            return;
        }

        var fullSentence = new AnnotatedSentence();

        JapaneseNodesToSentence.PopulateAnalyzerResult(lattice.Text, nodes, fullSentence, useOracleAccent: true);

        // Post analysis, we have a sentence that is a sequence of non-COMPOUND and
        // non-consecutive COMPOUND tokens, e.g.:
        //
        //   TOKEN TOKEN COMPOUND TOKEN TOKEN LITERAL TOKEN ANY_SIL TOKEN
        //
        // The non-"sil" COMPOUND tokens represent tokens that could not be matched to
        // the lattice.
        //
        // Now we split the output into successful and failed sentence, breaking on
        // COMPOUND tokens (i.e. tokens that we were unable to match), e.g.:
        //
        //   successful_sentence: TOKEN TOKEN
        //   failed_sentence: COMPOUND
        //   successful_sentence: TOKEN TOKEN LITERAL TOKEN ANY_SIL TOKEN
        var outputSentence = new AnnotatedSentence();
        foreach (Token token in fullSentence.Tokens)
        {
            bool isAnySil = token.PronParts.Count == 1 && token.PronParts[0].Pron == SpecialProns.AnySil;
            if (token.TokenType == Token.Types.TokenType.Compound && !isAnySil)
            {
                // in order to utilize the partially annotated part as much as possible.
                AddSentence(outputSentence,
                            ResegmentSentenceInternal.MakeSummary(summaryPrefix, originalSentenceSummary),
                            outputCorpus);
                AddFailedToken(token,
                               ResegmentSentenceInternal.MakeSummary(
                                   summaryPrefix, originalSentenceSummary,
                                   hasAccents ? "error_compound_accent_node" : "error_compound_node"),
                               failedOutputCorpus);
                outputSentence.Tokens.Clear();
            }
            else
            {
                outputSentence.Tokens.Add(token.Clone());
            }
        }

        AddSentence(outputSentence, ResegmentSentenceInternal.MakeSummary(summaryPrefix, originalSentenceSummary),
                    outputCorpus);
    }

    // Merges all COMPOUND and LITERAL tokens while ensuring sil and unk tokens
    // remain separate.
    //
    // Example input token types:
    //   TOKEN TOKEN LITERAL LITERAL TOKEN SIL-TOKEN TOKEN
    // Output token types:
    //   COMPOUND LITERAL COMPOUND SIL-TOKEN TOKEN
    public static void PopulateSentenceForResegmentation(AnnotatedSentence input, AnnotatedSentence output)
    {
        output.Tokens.Clear();
        Token? curToken = null;
        foreach (Token token in input.Tokens)
        {
            // Start a new token for the first token or around sil & unk tokens.
            if (curToken == null || SpecialProns.IsSilToken(curToken) || SpecialProns.IsUnkToken(curToken) ||
                SpecialProns.IsSilToken(token) || SpecialProns.IsUnkToken(token) ||
                curToken.SemioticTypes.Count != 0 || token.SemioticTypes.Count != 0)
            {
                curToken = token.Clone();
                output.Tokens.Add(curToken);
                if (SpecialProns.IsSilToken(token) && token.PronParts[0].Pron != SpecialProns.AnySil)
                {
                    // Exact sil, e.g. sil-s, does not need to be a COMPOUND.
                    curToken.TokenType = Token.Types.TokenType.Token;
                }
                else if (SpecialProns.IsUnkToken(curToken) || token.TokenType == Token.Types.TokenType.Literal)
                {
                    curToken.TokenType = Token.Types.TokenType.Literal;
                }
                else if (curToken.SemioticTypes.Count == 0)
                {
                    curToken.TokenType = Token.Types.TokenType.Compound;
                }
            }
            else
            {
                if (token.HasPrecedingSpace) curToken.Surface += ' ';
                curToken.Surface += token.Surface;
                foreach (Token.Types.PronPart part in token.PronParts) curToken.PronParts.Add(part.Clone());
            }
        }
    }

    public static void ResegmentSentence<TLattice, TNode, TSubNode>(
        BaseAnalyzer<TLattice, TNode> analyzer, AnnotatedSentence inputSentence, string summaryPrefix,
        bool fallbackWithoutAccents, TrainingCorpus outputCorpus, TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>, new()
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent =>
        ResegmentSentenceWithLattice<TLattice, TNode, TSubNode>(analyzer, new TLattice(), inputSentence, summaryPrefix,
                                                                fallbackWithoutAccents, outputCorpus,
                                                                failedOutputCorpus);

    /// <summary>
    /// Not in C++: the same as the overload above for analyzers whose lattice
    /// type has no public parameterless constructor (the lattice comes from
    /// <see cref="BaseJapaneseAnalyzer{TLattice, TNode, TSubNode}.NewLattice"/>),
    /// e.g. inside an <see cref="IJapaneseAnalyzerVisitor{TResult}"/>.
    /// </summary>
    public static void ResegmentSentence<TLattice, TNode, TSubNode>(
        BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer, AnnotatedSentence inputSentence,
        string summaryPrefix, bool fallbackWithoutAccents, TrainingCorpus outputCorpus,
        TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent =>
        ResegmentSentenceWithLattice<TLattice, TNode, TSubNode>(analyzer, analyzer.NewLattice(), inputSentence,
                                                                summaryPrefix, fallbackWithoutAccents, outputCorpus,
                                                                failedOutputCorpus);

    private static void ResegmentSentenceWithLattice<TLattice, TNode, TSubNode>(
        BaseAnalyzer<TLattice, TNode> analyzer, TLattice lattice, AnnotatedSentence inputSentence,
        string summaryPrefix, bool fallbackWithoutAccents, TrainingCorpus outputCorpus,
        TrainingCorpus failedOutputCorpus)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        var sentenceForAnalysis = new AnnotatedSentence();

        AnnotatedSentence sentence = inputSentence.Clone();
        FixJaSentenceAccents.FixOutOfBoundsAccents(sentence);

        Status.RetCheck(sentence.Tokens.Count >= 1, $"{sentence.Tokens.Count} >= 1");
        PopulateSentenceForResegmentation(sentence, sentenceForAnalysis);

        bool hasAccents = SentenceHasAccentsUtil.SentenceHasAccents(sentenceForAnalysis);
        if (hasAccents) FixJaSentenceAccents.FixupAccents(sentenceForAnalysis);

        int originalSuccessSize = outputCorpus.Sentences.Count;
        int originalFailedSize = failedOutputCorpus.Sentences.Count;
        ResegmentSentence<TLattice, TNode, TSubNode>(analyzer, lattice, hasAccents, sentenceForAnalysis, sentence,
                                                     summaryPrefix, outputCorpus, failedOutputCorpus);
        bool success = originalFailedSize == failedOutputCorpus.Sentences.Count;

        if (hasAccents)
        {
            // We fix-up the accents (on ん and ー) after re-segmentation, because
            // re-segmentation might change some "ー" to vowels, making the previously
            // invalid accents valid.
            for (int i = originalSuccessSize; i < outputCorpus.Sentences.Count; ++i)
            {
                FixJaSentenceAccents.FixAccentsOnInvalidMora(outputCorpus.Sentences[i]);
            }
        }

        if (!success && hasAccents && fallbackWithoutAccents)
        {
            // Try again without accents.
            ResegmentSentenceInternal.ClearAccents(sentenceForAnalysis);
            ResegmentSentence<TLattice, TNode, TSubNode>(analyzer, lattice, hasAccents: false, sentenceForAnalysis,
                                                         sentence, summaryPrefix, outputCorpus, failedOutputCorpus);
        }
    }
}
