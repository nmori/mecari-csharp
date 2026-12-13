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

// C# port of mecari/evaluator.h/.cc (C++ namespace `mecari::evaluation`):
// the free functions are statics of `Evaluator`; `EvaluationType` and
// `AllMetricAggregator` are top-level types of namespace `Mecari`.

using System.Buffers.Binary;
using System.Text;
using Mecari.Corpus;
using Mecari.Deps.Abseil;
using Mecari.Deps.Farmhash;
using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Subako.Nlp.Textproto;
using Subako.Nlp.Unicode;
using SubakoNlp.Evaluation;

namespace Mecari;

public enum EvaluationType
{
    Segmentation = 0,  // word segmentation
    SegmentationPron = 1,  // word segmentation and per segmentation pron.
    SegmentationPronAccent = 2,  // +pitch and accent labeling
    Pron1Gram = 3,  // Pron (character unigram precision/recall)
    Pron2Gram = 4,  // Pron (character bi-gram precision/recall)
    Pron3Gram = 5,  // Pron (character tri-gram precision/recall)
    Pron4Gram = 6,  // Pron (character four-gram precision/recall)
    EvaluationTypeSize = 7,
}

public sealed class AllMetricAggregator
{
    private static readonly string[] Names =
    [
        "segmentation",
        "segmentation_pron",
        "segmentation_pron_accent",
        "pron_1gram",
        "pron_2gram",
        "pron_3gram",
        "pron_4gram",
    ];

    private readonly bool _ignoreAccents;
    private readonly MetricAggregator[] _aggregators;

    public AllMetricAggregator(bool ignoreAccents = false)
    {
        _ignoreAccents = ignoreAccents;
        _aggregators = new MetricAggregator[(int)EvaluationType.EvaluationTypeSize];
        for (int i = 0; i < _aggregators.Length; ++i) _aggregators[i] = new MetricAggregator();
    }

    public void Add(AnnotatedSentence oracle, AnnotatedSentence predicted)
    {
        for (int type = 0; type < (int)EvaluationType.EvaluationTypeSize; ++type)
        {
            ConfusionMatrix cmatrix = Evaluator.Evaluate(oracle, predicted, (EvaluationType)type);
            _aggregators[type].Add(cmatrix);
        }
    }

    public void Merge(AllMetricAggregator other)
    {
        for (int i = 0; i < _aggregators.Length; ++i)
        {
            _aggregators[i].Merge(other._aggregators[i]);
        }
    }

    public Metrics Save(string prefix)
    {
        var metrics = new Metrics();
        for (int type = 0; type < (int)EvaluationType.EvaluationTypeSize; ++type)
        {
            if (_ignoreAccents && type == (int)EvaluationType.SegmentationPronAccent) continue;
            _aggregators[type].Save(prefix + "/" + Names[type], metrics);
        }
        return metrics;
    }
}

public static class Evaluator
{
    // We use this instead of `List.Shuffle`/`std::shuffle` because the output
    // of `std::shuffle` is stdlib implementation-defined.
    private static void Shuffle<T>(IList<T> list, Mt19937_64 rnd)
    {
        int size = list.Count;
        for (int i = 1; i < size; ++i)
        {
            int j = StdRandom.AbslUniformInt(0, i, rnd);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static string GetPron(AnnotatedSentence sentence)
    {
        if (sentence.Tokens.Count == 0) return "";

        static string JoinProns(Token token)
        {
            var output = new StringBuilder();
            foreach (var part in token.PronParts)
            {
                if (part.Pron != SpecialProns.EmptyPron) output.Append(part.Pron);
            }
            return output.ToString();
        }

        string prev = "";
        var result = new StringBuilder();
        foreach (Token token in sentence.Tokens)
        {
            string pron = JoinProns(token);
            if (Detokenizer.HasPrecedingSpace(prev, pron)) result.Append(' ');
            result.Append(pron);
            prev = pron;
        }

        return RemoveExtraAsciiWhitespace(result.ToString());
    }

    private static bool IsAsciiSpace(char c) => c is ' ' or '\t' or '\n' or '\v' or '\f' or '\r';

    // absl::RemoveExtraAsciiWhitespace: strips leading and trailing whitespace
    // and keeps only the last of consecutive internal whitespace characters.
    private static string RemoveExtraAsciiWhitespace(string str)
    {
        int begin = 0;
        int end = str.Length;
        while (begin < end && IsAsciiSpace(str[begin])) ++begin;
        while (end > begin && IsAsciiSpace(str[end - 1])) --end;
        if (begin == end) return "";
        var output = new StringBuilder(end - begin);
        bool isWs = false;
        for (int i = begin; i < end; ++i)
        {
            if (isWs)
            {
                // Consecutive whitespace?  Keep only the last.
                isWs = IsAsciiSpace(str[i]);
                if (isWs) output.Length--;
            }
            else
            {
                isWs = IsAsciiSpace(str[i]);
            }
            output.Append(str[i]);
        }
        return output.ToString();
    }

    private static List<ulong> GetNGramSequence(string textStr, int ngram)
    {
        ReadOnlySpan<byte> text = Encoding.UTF8.GetBytes(textStr);
        var uc = new List<int>();
        while (!text.IsEmpty) uc.Add(Utf8Decode.UnsafeConsumeFirstUtf8CodePoint(ref text));
        var result = new List<ulong>();
        int size = uc.Count - ngram + 1;
        // C++ hashes the raw bytes of a `std::vector<char32_t>` (little-endian).
        var chunk = new byte[sizeof(uint) * ngram];
        for (int i = 0; i < size; ++i)
        {
            Array.Clear(chunk);
            for (int n = 0; n < ngram; ++n)
            {
                if (i + n < uc.Count)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(chunk.AsSpan(sizeof(uint) * n), (uint)uc[i + n]);
                }
            }
            result.Add(FarmhashNa.Hash64(chunk));
        }
        return result;
    }

    private static int SurfaceLen(Token token) =>
        Encoding.UTF8.GetByteCount(token.Surface) + (token.HasPrecedingSpace ? 1 : 0);

    private static int TotalSurfaceLen(IReadOnlyList<Token> tokens)
    {
        int result = 0;
        foreach (Token token in tokens) result += SurfaceLen(token);
        return result;
    }

    // Returns all tokens from `fromIndex` with `pos <= maxPos`.
    private static List<Token> TokensFromIndexUntilPos(AnnotatedSentence sentence, int fromIndex, int curPos,
                                                       int maxPos)
    {
        int endIndex = fromIndex;
        while (endIndex < sentence.Tokens.Count && curPos + SurfaceLen(sentence.Tokens[endIndex]) <= maxPos)
        {
            curPos += SurfaceLen(sentence.Tokens[endIndex]);
            ++endIndex;
        }
        var result = new List<Token>(endIndex - fromIndex);
        for (int i = fromIndex; i < endIndex; ++i) result.Add(sentence.Tokens[i]);
        return result;
    }

    // Returns true if the given oracle token is a COMPOUND sil token,
    // and the given predicted tokens are a sequence of sil or empty pron tokens
    // with at least one sil.
    private static bool IsSilMatch(Token oracleToken, List<Token> predictedSpan)
    {
        if (!(oracleToken.TokenType == Token.Types.TokenType.Compound && oracleToken.PronParts.Count == 1 &&
              oracleToken.PronParts[0].Pron == SpecialProns.AnySil))
            return false;

        // Oracle COMPOUND sil token can span several sil or empty pron tokens,
        // as long as at least one of them is a sil token.
        return predictedSpan.Any(SpecialProns.IsSilToken) &&
               predictedSpan.All(token => SpecialProns.IsSilToken(token) || SpecialProns.IsEmptyPronToken(token));
    }

    private static ConfusionMatrix EvaluateTokensInternal(AnnotatedSentence oracle, AnnotatedSentence predicted,
                                                          Func<Token, Token, bool> comp)
    {
        var cmatrix = new ConfusionMatrix();

        int oracleIndex = 0;
        int oraclePos = 0;
        int predictedIndex = 0;
        int predictedPos = 0;

        int numSkippedOracle = 0;
        int numSkippedPredicted = 0;

        while (oracleIndex < oracle.Tokens.Count && predictedIndex < predicted.Tokens.Count)
        {
            if (oraclePos == predictedPos)
            {
                Token oracleToken = oracle.Tokens[oracleIndex];
                int nextOraclePos = oraclePos + SurfaceLen(oracleToken);
                List<Token> predictedSpan =
                    TokensFromIndexUntilPos(predicted, predictedIndex, predictedPos, nextOraclePos);

                if (oracleToken.TokenType == Token.Types.TokenType.Literal && predictedSpan.Count != 0)
                {
                    // Oracle LITERAL token can span several predicted tokens:
                    predictedPos += TotalSurfaceLen(predictedSpan);
                    predictedIndex += predictedSpan.Count;
                    numSkippedPredicted += predictedSpan.Count;
                    ++numSkippedOracle;
                }
                else if (IsSilMatch(oracleToken, predictedSpan))
                {
                    predictedPos += TotalSurfaceLen(predictedSpan);
                    predictedIndex += predictedSpan.Count;
                    cmatrix.TruePositive = cmatrix.TruePositive + 1;
                    numSkippedPredicted += predictedSpan.Count - 1;
                }
                else
                {
                    if (comp(oracleToken, predicted.Tokens[predictedIndex]))
                    {
                        cmatrix.TruePositive = cmatrix.TruePositive + 1;
                    }
                    predictedPos += SurfaceLen(predicted.Tokens[predictedIndex]);
                    ++predictedIndex;
                }
                oraclePos = nextOraclePos;
                ++oracleIndex;
            }
            else if (predictedPos < oraclePos)
            {
                predictedPos += SurfaceLen(predicted.Tokens[predictedIndex]);
                ++predictedIndex;
            }
            else
            {
                oraclePos += SurfaceLen(oracle.Tokens[oracleIndex]);
                ++oracleIndex;
            }
        }

        cmatrix.FalsePositive = unchecked(predicted.Tokens.Count - cmatrix.TruePositive - numSkippedPredicted);
        cmatrix.FalseNegative = unchecked(oracle.Tokens.Count - cmatrix.TruePositive - numSkippedOracle);

        if (cmatrix.FalsePositive == 0 && cmatrix.FalseNegative == 0) cmatrix.Exact = 1;

        return cmatrix;
    }

    private static int LcsLength(List<ulong> a, List<ulong> b)
    {
        if (a.Count < b.Count) (a, b) = (b, a);
        if (b.Count == 0) return 0;
        var dp = new int[b.Count];
        foreach (ulong x in a)
        {
            int prev = 0;
            for (int j = 0; j < b.Count; ++j)
            {
                int temp = dp[j];
                if (x == b[j])
                {
                    dp[j] = prev + 1;
                }
                else if (j > 0 && dp[j - 1] > dp[j])
                {
                    dp[j] = dp[j - 1];
                }
                prev = temp;
            }
        }
        return dp[^1];
    }

    private static ConfusionMatrix EvaluatePronInternal(string oraclePron, string predictedPron, int ngram)
    {
        // TODO: Add support for LITERAL and COMPOUND sil tokens.
        Status.RetCheck(ngram >= 1, $"{ngram} >= 1");
        List<ulong> oracleChars = GetNGramSequence(oraclePron, ngram);
        List<ulong> predictedChars = GetNGramSequence(predictedPron, ngram);

        int tp = LcsLength(oracleChars, predictedChars);

        var cmatrix = new ConfusionMatrix
        {
            TrueNegative = 0,
            TruePositive = tp,
            FalsePositive = predictedChars.Count - tp,
            FalseNegative = oracleChars.Count - tp,
        };

        if (oracleChars.SequenceEqual(predictedChars)) cmatrix.Exact = 1;

        return cmatrix;
    }

    private static bool CompareSurface(Token oracle, Token predicted) => oracle.Surface == predicted.Surface;

    private static bool ComparePron(Token oracle, Token predicted)
    {
        // If the oracle has no known pron, any predicted token matches it.
        if (oracle.PronParts.Count == 0 || SpecialProns.IsUnkToken(oracle)) return true;

        // If the oracle is "sil", any specific predicted sil mathes it.
        if (oracle.TokenType == Token.Types.TokenType.Compound && oracle.PronParts.Count == 1 &&
            oracle.PronParts[0].Pron == SpecialProns.AnySil && SpecialProns.IsSilToken(predicted))
            return true;

        if (oracle.PronParts.Count != predicted.PronParts.Count) return false;
        for (int i = 0; i < oracle.PronParts.Count; ++i)
        {
            if (oracle.PronParts[i].Pron != predicted.PronParts[i].Pron) return false;
        }
        return true;
    }

    private static bool CompareAccent(Token oracle, Token predicted)
    {
        static bool HasAccent(Token.Types.PronPart pronPart) => pronPart.Accent != null;
        if (!oracle.PronParts.All(HasAccent) || !predicted.PronParts.All(HasAccent)) return true;
        if (oracle.PronParts.Count != predicted.PronParts.Count) return false;
        for (int i = 0; i < oracle.PronParts.Count; ++i)
        {
            var oracleAccent = oracle.PronParts[i].Accent;
            var predictedAccent = predicted.PronParts[i].Accent;
            if (oracleAccent.BeginGroup != predictedAccent.BeginGroup || oracleAccent.Type != predictedAccent.Type)
                return false;
        }
        return true;
    }

    private static bool IsSameSegmentationPron(AnnotatedSentence oracle, AnnotatedSentence predicted)
    {
        if (oracle.Tokens.Count != predicted.Tokens.Count) return false;
        for (int i = 0; i < oracle.Tokens.Count; ++i)
        {
            Token oracleToken = oracle.Tokens[i];
            Token predictedToken = predicted.Tokens[i];
            if (!CompareSurface(oracleToken, predictedToken) || !ComparePron(oracleToken, predictedToken))
                return false;
        }
        return true;
    }

    private static bool IsSameAccent(AnnotatedSentence oracle, AnnotatedSentence predicted)
    {
        if (oracle.Tokens.Count != predicted.Tokens.Count) return false;
        for (int i = 0; i < oracle.Tokens.Count; ++i)
        {
            if (!CompareAccent(oracle.Tokens[i], predicted.Tokens[i])) return false;
        }
        return true;
    }

    // Evaluates `predicted` and `oracle` sentences and returns
    // per-instance ConfusionMatrix. Specify the evaluation type as `type`.
    public static ConfusionMatrix Evaluate(AnnotatedSentence oracle, AnnotatedSentence predicted,
                                           EvaluationType type = EvaluationType.SegmentationPron)
    {
        // Assumes that accent-labels are fully annotated. Makes evaluation
        // there is at least one token with accent,.
        // TODO: Support partial annotation.
        if (type == EvaluationType.SegmentationPronAccent &&
            !JapaneseCorpusPitchAccent.IsPronAccentAnnotationAllowed(oracle))
        {
            return new ConfusionMatrix();
        }

        switch (type)
        {
            case EvaluationType.Segmentation:
                return EvaluateTokensInternal(oracle, predicted, CompareSurface);
            case EvaluationType.SegmentationPron:
                return EvaluateTokensInternal(oracle, predicted,
                                              (n1, n2) => CompareSurface(n1, n2) && ComparePron(n1, n2));
            case EvaluationType.SegmentationPronAccent:
                return EvaluateTokensInternal(
                    oracle, predicted,
                    (n1, n2) => CompareSurface(n1, n2) && ComparePron(n1, n2) && CompareAccent(n1, n2));
            case EvaluationType.Pron1Gram:
                return EvaluatePronInternal(GetPron(oracle), GetPron(predicted), 1);
            case EvaluationType.Pron2Gram:
                return EvaluatePronInternal(GetPron(oracle), GetPron(predicted), 2);
            case EvaluationType.Pron3Gram:
                return EvaluatePronInternal(GetPron(oracle), GetPron(predicted), 3);
            case EvaluationType.Pron4Gram:
                return EvaluatePronInternal(GetPron(oracle), GetPron(predicted), 4);
            default:
                Console.Error.WriteLine("ERROR: Unknown type: " + (int)type);
                break;
        }

        return new ConfusionMatrix();
    }

    // Aggregates and report all types of metrics between
    // oracle and predicted corpra. The number of sentences in these corpus
    // must be the same. `prefix` is added to all names in the metric.
    public static Metrics Evaluate(TrainingCorpus oracle, TrainingCorpus predicted, bool ignoreAccents = false,
                                   string prefix = "")
    {
        Status.RetCheck(oracle.Sentences.Count == predicted.Sentences.Count,
                        $"{oracle.Sentences.Count} vs. {predicted.Sentences.Count}");
        var all = new AllMetricAggregator(ignoreAccents);

        for (int i = 0; i < oracle.Sentences.Count; ++i) all.Add(oracle.Sentences[i], predicted.Sentences[i]);

        return all.Save(prefix);
    }

    private static string ToEvalLine(Token token, bool ignoreAccents)
    {
        LtsvOutputFlags flags = LtsvOutputFlags.SkipEos | LtsvOutputFlags.SkipLexicalAccents |
                                LtsvOutputFlags.SkipSummary | LtsvOutputFlags.SkipMecabAttributes;
        if (ignoreAccents) flags |= LtsvOutputFlags.SkipAccents;
        return CorpusToLtsv.ToLtsv(token, flags);
    }

    private static string[] SerializeEvalLines(AnnotatedSentence sentence, bool ignoreAccents)
    {
        int size = sentence.Tokens.Count;
        var output = new string[size];
        for (int i = 0; i < size; ++i)
        {
            try
            {
                output[i] = ToEvalLine(sentence.Tokens[i], ignoreAccents);
            }
            catch (StatusException e)
            {
                throw Annotate(e, TextprotoPrint.Utf8TextProto(sentence));
            }
        }
        return output;
    }

    private readonly record struct AlignedTokenRange(int OBegin, int OEnd, int PBegin, int PEnd, bool IsSame);

    // Returns Unix diff-ish representation.
    public static string Diff(AnnotatedSentence oracle, AnnotatedSentence predicted, bool ignoreAccents = false)
    {
        string[] oracleLines;
        string[] predictedLines;
        try
        {
            oracleLines = SerializeEvalLines(oracle, ignoreAccents);
        }
        catch (StatusException e)
        {
            throw Annotate(e, "(oracle)");
        }
        try
        {
            predictedLines = SerializeEvalLines(predicted, ignoreAccents);
        }
        catch (StatusException e)
        {
            throw Annotate(e, "(predicted)");
        }

        if (oracleLines.AsSpan().SequenceEqual(predictedLines)) return "";

        int oSize = oracle.Tokens.Count;
        int pSize = predicted.Tokens.Count;
        var spans = new List<AlignedTokenRange>();
        int oI = 0;
        int pI = 0;
        while (oI < oSize || pI < pSize)
        {
            int oStart = oI;
            int pStart = pI;
            if (oI < oSize && pI < pSize)
            {
                int oLen = SurfaceLen(oracle.Tokens[oI++]);
                int pLen = SurfaceLen(predicted.Tokens[pI++]);
                while (oLen != pLen && (oI < oSize || pI < pSize))
                {
                    if (oLen < pLen && oI < oSize)
                    {
                        oLen += SurfaceLen(oracle.Tokens[oI++]);
                    }
                    else if (pLen < oLen && pI < pSize)
                    {
                        pLen += SurfaceLen(predicted.Tokens[pI++]);
                    }
                    else
                    {
                        oI = oSize;
                        pI = pSize;
                        break;
                    }
                }
                if (oLen != pLen)
                {
                    oI = oSize;
                    pI = pSize;
                }
            }
            else
            {
                oI = oSize;
                pI = pSize;
            }

            bool isSame = oI - oStart == pI - pStart &&
                          oracleLines.AsSpan(oStart, oI - oStart)
                              .SequenceEqual(predictedLines.AsSpan(pStart, oI - oStart));
            spans.Add(new AlignedTokenRange(oStart, oI, pStart, pI, isSame));
        }

        const int kContextTokens = 4;
        var output = new StringBuilder();
        int i = 0;
        while (i < spans.Count)
        {
            if (spans[i].IsSame)
            {
                ++i;
                continue;
            }
            int firstDiff = i;
            int lastDiff = i;
            while (true)
            {
                int nextDiff = lastDiff + 1;
                while (nextDiff < spans.Count && spans[nextDiff].IsSame)
                {
                    ++nextDiff;
                }
                if (nextDiff < spans.Count && nextDiff - lastDiff - 1 <= kContextTokens * 2)
                {
                    lastDiff = nextDiff;
                }
                else
                {
                    break;
                }
            }

            int ctxStart = firstDiff > kContextTokens ? firstDiff - kContextTokens : 0;
            int ctxEnd = Math.Min(spans.Count, lastDiff + 1 + kContextTokens);

            if (output.Length != 0)
            {
                output.Append("...\n");
            }
            for (int k = ctxStart; k < ctxEnd; ++k)
            {
                AlignedTokenRange span = spans[k];
                if (span.IsSame)
                {
                    for (int j = span.OBegin; j < span.OEnd; ++j)
                    {
                        output.Append(' ').Append(oracleLines[j]).Append('\n');
                    }
                }
                else
                {
                    for (int j = span.OBegin; j < span.OEnd; ++j)
                    {
                        output.Append('-').Append(oracleLines[j]).Append('\n');
                    }
                    for (int j = span.PBegin; j < span.PEnd; ++j)
                    {
                        output.Append('+').Append(predictedLines[j]).Append('\n');
                    }
                }
            }
            i = lastDiff + 1;
        }
        return output.ToString();
    }

    // Returns Unix diff-ish representation.
    public static string Diff(TrainingCorpus oracle, TrainingCorpus predicted, bool ignoreAccents = false,
                              bool shuffleDiffs = false)
    {
        Status.RetCheck(oracle.Sentences.Count == predicted.Sentences.Count,
                        $"{oracle.Sentences.Count} vs. {predicted.Sentences.Count}");
        var result = new StringBuilder();
        int numSentences = oracle.Sentences.Count;
        void ProcessSentence(int i)
        {
            bool ignoreSentenceAccents =
                ignoreAccents || !SentenceHasAccentsUtil.SentenceHasAccents(oracle.Sentences[i]);
            string diff = Diff(oracle.Sentences[i], predicted.Sentences[i], ignoreSentenceAccents);
            if (diff.Length != 0)
            {
                result.Append("@ Sentence ").Append(i + 1).Append(':');
                string summary = oracle.Sentences[i].Tokens[0].Summary;
                if (summary.Length != 0) result.Append(' ').Append(summary);
                result.Append('\n').Append(diff).Append('\n');
            }
        }
        if (shuffleDiffs)
        {
            var order = new List<int>(numSentences);
            for (int i = 0; i < numSentences; ++i) order.Add(i);
            var randGen = new Mt19937_64(Mt19937_64.DefaultSeed);
            Shuffle(order, randGen);
            for (int i = 0; i < numSentences; ++i) ProcessSentence(order[i]);
        }
        else
        {
            for (int i = 0; i < numSentences; ++i) ProcessSentence(i);
        }
        if (result.Length != 0) result.Length--;  // Remove last newline.
        return result.ToString();
    }

    // Returns a corpus consisting of oracle sentences that differ from the
    // predicted sentences.
    public static TrainingCorpus MispredictedOracleSentences(TrainingCorpus oracle, TrainingCorpus predicted,
                                                             bool ignoreAccents = false)
    {
        Status.RetCheck(oracle.Sentences.Count == predicted.Sentences.Count,
                        $"{oracle.Sentences.Count} vs. {predicted.Sentences.Count}");
        var result = new TrainingCorpus();
        for (int i = 0; i < oracle.Sentences.Count; ++i)
        {
            AnnotatedSentence oracleSentence = oracle.Sentences[i];
            AnnotatedSentence predictedSentence = predicted.Sentences[i];
            if (!IsSameSegmentationPron(oracleSentence, predictedSentence) ||
                (!ignoreAccents && !IsSameAccent(oracleSentence, predictedSentence)))
                result.Sentences.Add(oracleSentence.Clone());
        }
        return result;
    }

    // absl StatusBuilder `<<` annotation.
    private static StatusException Annotate(StatusException e, string message) =>
        new(e.Code, e.Message + "; " + message, e);
}
