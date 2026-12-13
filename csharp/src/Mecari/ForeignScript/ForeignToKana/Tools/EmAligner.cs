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

// C# port of mecari/foreign_script/foreign_to_kana/tools/em_aligner.h/.cc.
//
// Surfaces, readings and romaji are valid UTF-8 text, so they are handled as
// .NET strings; ordered tables use Utf8StringComparer to match the C++ bytewise
// absl::btree_map order.

using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.Unicode;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public readonly record struct TrainingPair(string Surface, string Hiragana);

public sealed class EMAligner
{
    // A list of (grapheme span, romaji span) pairs.
    public sealed class Alignment : List<(string Grapheme, string Romaji)>
    {
        public Alignment()
        {
        }

        public Alignment(IEnumerable<(string Grapheme, string Romaji)> items)
            : base(items)
        {
        }
    }

    private sealed class EmissionTable() : SortedDictionary<string, SortedDictionary<string, double>>(
        Utf8StringComparer.Instance)
    {
        public void Add(string surface, string reading, double value)
        {
            if (!TryGetValue(surface, out SortedDictionary<string, double>? inner))
            {
                inner = new SortedDictionary<string, double>(Utf8StringComparer.Instance);
                this[surface] = inner;
            }
            inner[reading] = inner.GetValueOrDefault(reading) + value;
        }

        public void Set(string surface, string reading, double value)
        {
            if (!TryGetValue(surface, out SortedDictionary<string, double>? inner))
            {
                inner = new SortedDictionary<string, double>(Utf8StringComparer.Instance);
                this[surface] = inner;
            }
            inner[reading] = value;
        }
    }

    private sealed class Token
    {
        public string Surface = "";
        public string Reading = "";
        public int SurfaceBegin;
        public int SurfaceEnd;
        public Token? Prev;
        public double SumLogprob;
        public double Logprob;
        public double Alpha;
        public double Beta;
    }

    private const double FailedToAlign = -1e37;
    private const double DefaultCost = -11.512925464970229;  // log(1e-5)

    private readonly int _maxGraphemeSpan;
    private readonly int _maxRomajiSpan;
    private readonly int _iterations;
    private readonly double _lengthPenalty;
    private readonly int _diagonalBand;
    private readonly double _supervisedTokenWeight;

    private EmissionTable _softFreq = new();
    private readonly EmissionTable _logprob = new();

    private readonly Dictionary<string, Alignment> _supervisedAlignments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _supervisedTokenReadings = new(StringComparer.Ordinal);

    public EMAligner(int maxGraphemeSpan, int maxRomajiSpan, int iterations, double lengthPenalty = 0.0,
                     int diagonalBand = -1, double supervisedTokenWeight = 50.0)
    {
        _maxGraphemeSpan = maxGraphemeSpan;
        _maxRomajiSpan = maxRomajiSpan;
        _iterations = iterations;
        _lengthPenalty = lengthPenalty;
        _diagonalBand = diagonalBand >= 0 ? diagonalBand : maxGraphemeSpan + maxRomajiSpan;
        _supervisedTokenWeight = supervisedTokenWeight;
    }

    // Return exp(log(x) + log(y))
    // If flag is true, return y.
    private static double LogSumExp(double x, double y, bool flg)
    {
        if (flg) return y;
        double vmin = Math.Min(x, y);
        double vmax = Math.Max(x, y);
        if (vmax > vmin + 50)
        {
            return vmax;
        }
        return vmax + Math.Log(Math.Exp(vmin - vmax) + 1.0);
    }

    private static bool IsAsciiVowel(char c) => c is 'a' or 'i' or 'u' or 'e' or 'o';

    private static List<string> SplitGraphemes(string surface) =>
        GraphemeClusters.SplitGraphemeClusters(Encoding.UTF8.GetBytes(surface))
            .ConvertAll(c => Encoding.UTF8.GetString(c.Span));

    public void Train(IReadOnlyList<TrainingPair> input)
    {
        var inputRomaji = new List<string>(input.Count);
        foreach (TrainingPair pair in input)
        {
            inputRomaji.Add(HiraganaToRomajiUtil.HiraganaToRomaji(pair.Hiragana));
        }

        var parsedInputs = new List<(List<string> Graphemes, string Romaji)>(input.Count);
        for (int i = 0; i < input.Count; ++i)
        {
            parsedInputs.Add((SplitGraphemes(input[i].Surface), inputRomaji[i]));
        }

        // Warm-start logprob_ from supervised token pairs as a Bayesian prior.
        // For each surface span seen in supervised alignments, emission probabilities
        // are initialized uniformly over the known readings, while all other readings
        // fall back to kDefaultCost. This guides the first E-step toward correct
        // (typically shorter) alignments without requiring the length penalty to
        // discover them from a flat prior.
        foreach ((string g, HashSet<string> readings) in _supervisedTokenReadings)
        {
            double logP = Math.Log(1.0 / readings.Count);
            foreach (string m in readings)
            {
                _logprob.Set(g, m, logP);
            }
        }

        double oldGain = 1.0;
        for (int iter = 0; iter < _iterations; ++iter)
        {
            // We use a fixed number of partitions to ensure determinism.
            const int numThreads = 64;
            var softFreq = new EmissionTable[numThreads];
            var gains = new double[numThreads];
            int currentIter = iter;

            Parallel.For(0, numThreads, n =>
            {
                softFreq[n] = new EmissionTable();
                for (int i = n; i < parsedInputs.Count; i += numThreads)
                {
                    (List<string> graphemes, string romaji) = parsedInputs[i];
                    var viterbi = new Alignment();
                    double g = RunEStep(graphemes, romaji, viterbi, softFreq[n]);
                    if (g == FailedToAlign)
                    {
                        if (currentIter == 0)
                        {
                            Console.Error.WriteLine(
                                $"WARNING: Failed to align [{string.Concat(graphemes)}] to [{romaji}]");
                        }
                    }
                    else
                    {
                        gains[n] += g;
                    }
                }
            });

            _softFreq = new EmissionTable();
            double gain = 0.0;
            for (int n = 0; n < numThreads; ++n)
            {
                gain += gains[n];
                foreach ((string surface, SortedDictionary<string, double> readings) in softFreq[n])
                {
                    foreach ((string reading, double value) in readings)
                    {
                        _softFreq.Add(surface, reading, value);
                    }
                }
            }

            Console.Error.WriteLine($"Iteration: {iter} Gain: {FormatUtil.SixDigits(gain)}");

            const double eps = 0.0001;
            if (iter > 0 && Math.Abs((gain - oldGain) / oldGain) <= eps) break;
            oldGain = gain;

            RunMStep();
            long numLogprobEntries = 0;
            foreach (SortedDictionary<string, double> it in _logprob.Values) numLogprobEntries += it.Count;
            Console.Error.WriteLine($"  logprob_ entries: {numLogprobEntries}");
        }
    }

    private static StatusException InvalidAlignment(string alignmentStr) =>
        Status.InvalidArgument($"Invalid alignment: {alignmentStr}");

    public void LoadSupervisedAlignments(string path)
    {
        var uniqueTokens = new HashSet<string>(StringComparer.Ordinal);
        using ReadableFile file = Filesystem.NewReadableFileAsStatusOr(path);
        while (file.ReadLine(out string line))
        {
            string[] parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != 3) continue;
            string surface = StripAsciiWhitespace(parts[0]);
            string targetReading = StripAsciiWhitespace(parts[1]);
            string alignmentStr = StripAsciiWhitespace(parts[2]);

            var alignment = new Alignment();
            var reconstructedReading = new StringBuilder();
            var reconstructedSurface = new StringBuilder();
            foreach (string token in alignmentStr.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] gm = token.Split('|');
                if (gm.Length != 2) throw InvalidAlignment(alignmentStr);
                string g = gm[0];
                string m = gm[1];
                alignment.Add((g, m));
                reconstructedReading.Append(m);
                reconstructedSurface.Append(g);
            }
            string reconstructedHiragana;
            try
            {
                reconstructedHiragana = RomajiToKana.RomajiToHiragana(reconstructedReading.ToString());
            }
            catch (StatusException e)
            {
                throw Status.InvalidArgument(
                    $"Failed to convert Romaji '{reconstructedReading}' to Hiragana for word '{surface}': {e.Message}");
            }

            if (reconstructedHiragana != targetReading)
            {
                throw Status.InvalidArgument(
                    $"Reconstructed reading '{reconstructedHiragana}' does not match target reading " +
                    $"'{targetReading}' for word '{surface}'");
            }
            if (reconstructedSurface.ToString() != surface)
            {
                throw Status.InvalidArgument(
                    $"Reconstructed surface '{reconstructedSurface}' does not match target surface '{surface}'");
            }
            foreach ((string g, string r) in alignment)
            {
                if (!_supervisedTokenReadings.TryGetValue(g, out HashSet<string>? readings))
                {
                    readings = new HashSet<string>(StringComparer.Ordinal);
                    _supervisedTokenReadings[g] = readings;
                }
                readings.Add(r);
                uniqueTokens.Add(g + "|" + r);
            }
            _supervisedAlignments[surface] = alignment;
        }
        file.CheckOk();
        Console.Error.WriteLine(
            $"Loaded {_supervisedAlignments.Count} supervised alignments ({uniqueTokens.Count} unique " +
            "grapheme-romaji token pairs)");
    }

    // absl::StripAsciiWhitespace.
    internal static string StripAsciiWhitespace(string s) => s.Trim(' ', '\t', '\n', '\v', '\f', '\r');

    public Alignment Align(string surface, string hiragana)
    {
        List<string> inputGraphemes = SplitGraphemes(surface);
        string romaji = HiraganaToRomajiUtil.HiraganaToRomaji(hiragana);
        var viterbi = new Alignment();
        RunEStep(inputGraphemes, romaji, viterbi, new EmissionTable());
        return viterbi;
    }

    private double RunEStep(List<string> graphemes, string romaji, Alignment viterbiAlignment,
                            EmissionTable softFreq)
    {
        int n = graphemes.Count;
        int m = romaji.Length;

        // Check if we have a supervised alignment for this word.
        string surfaceAll = string.Concat(graphemes);
        if (_supervisedAlignments.TryGetValue(surfaceAll, out Alignment? supervised))
        {
            viterbiAlignment.Clear();
            viterbiAlignment.AddRange(supervised);
            foreach ((string g, string r) in supervised)
            {
                softFreq.Add(g, r, 10.0);
            }
            return 0.0;
        }

        var beginTokensList = new List<Token>[m + 1];
        var endTokensList = new List<Token>[m + 1];
        for (int i = 0; i <= m; ++i)
        {
            beginTokensList[i] = [];
            endTokensList[i] = [];
        }

        // add BOS
        endTokensList[0].Add(new Token { Surface = "BOS", Reading = "", SurfaceBegin = -1, SurfaceEnd = 0 });

        // add EOS
        beginTokensList[m].Add(new Token { Surface = "EOS", Reading = "", SurfaceBegin = n, SurfaceEnd = n + 1 });

        // Lattice construction.
        void AddToken(string surface, int graphemeBegin, int graphemeLen, int romajiBegin, int romajiLen,
                      bool isSupervised)
        {
            var token = new Token
            {
                Surface = surface,
                Reading = romaji.Substring(romajiBegin, romajiLen),
                SurfaceBegin = graphemeBegin,
                SurfaceEnd = graphemeBegin + graphemeLen,
            };
            double span = graphemeLen + romajiLen;
            token.Logprob = GetLogProb(token.Surface, token.Reading) -
                            (isSupervised ? 0.0 : _lengthPenalty) * span * span;

            beginTokensList[romajiBegin].Add(token);
            endTokensList[romajiBegin + romajiLen].Add(token);
        }

        const int maxSupervisedGraphemeSpan = 5;
        const int maxSupervisedRomajiSpan = 6;
        var surfaceBuilder = new StringBuilder();
        for (int gI = 0; gI < n; ++gI)
        {
            for (int gLen = 1; gLen <= Math.Max(maxSupervisedGraphemeSpan, _maxGraphemeSpan) && gI + gLen <= n;
                 ++gLen)
            {
                // Diagonal band constraint: only consider romaji positions near the
                // expected position on the diagonal, to enforce monotone alignment.
                int jExpected = n > 0 ? (int)Math.Round((double)gI / n * m, MidpointRounding.AwayFromZero) : 0;
                int jMin = Math.Max(0, jExpected - _diagonalBand);
                int jMax = Math.Min(m - 1, jExpected + _diagonalBand);
                for (int rI = jMin; rI <= jMax; ++rI)
                {
                    for (int rLen = 1; rLen <= Math.Max(maxSupervisedRomajiSpan, _maxRomajiSpan) && rI + rLen <= m;
                         ++rLen)
                    {
                        surfaceBuilder.Clear();
                        for (int i = gI; i < gI + gLen; ++i)
                        {
                            surfaceBuilder.Append(graphemes[i]);
                        }
                        string surface = surfaceBuilder.ToString();
                        bool isSupervised =
                            _supervisedTokenReadings.TryGetValue(surface, out HashSet<string>? supReadings) &&
                            supReadings.Contains(romaji.Substring(rI, rLen));
                        if (!isSupervised && (gLen > _maxGraphemeSpan || rLen > _maxRomajiSpan))
                        {
                            continue;
                        }

                        // Can't start at in the middle of "n."
                        if (romaji[rI] == '.') continue;

                        // A single ASCII vowel cannot be aligned to a span that
                        // starts or ends with a consonant
                        if (gLen == 1 && IsAsciiVowel(graphemes[gI][0]) &&
                            (!IsAsciiVowel(romaji[rI]) ||
                             (!IsAsciiVowel(romaji[rI + rLen - 1]) && romaji[rI + rLen - 1] != '-')))
                        {
                            continue;
                        }

                        AddToken(surface, gI, gLen, rI, rLen, isSupervised);
                    }
                }
            }
        }

        // Viterbi
        for (int pos = 0; pos <= m; ++pos)
        {
            foreach (Token rightToken in beginTokensList[pos])
            {
                Token? bestToken = null;
                double bestLogprob = FailedToAlign;
                foreach (Token leftToken in endTokensList[pos])
                {
                    if (leftToken.SurfaceEnd == rightToken.SurfaceBegin)
                    {
                        double logprob = leftToken.SumLogprob + rightToken.Logprob;
                        if (bestLogprob < logprob)
                        {
                            bestToken = leftToken;
                            bestLogprob = logprob;
                        }
                    }
                }
                rightToken.Prev = bestToken;
                rightToken.SumLogprob = bestLogprob;
            }
        }

        // Extract Viterbi path
        viterbiAlignment.Clear();
        if (beginTokensList[m].Count == 0 || beginTokensList[m][0].Prev == null)
        {
            return FailedToAlign;
        }

        for (Token? token = beginTokensList[m][0].Prev; token!.Prev != null; token = token.Prev)
        {
            viterbiAlignment.Add((token.Surface, token.Reading));
        }
        viterbiAlignment.Reverse();

        // Forward pass. Initialize alpha to -inf so tokens with no valid
        // predecessor produce exp(-inf) = 0 marginals instead of exp(0) = 1.
        const double negInf = double.NegativeInfinity;
        for (int pos = 0; pos <= m; ++pos)
        {
            foreach (Token rightToken in beginTokensList[pos])
            {
                rightToken.Alpha = negInf;
                int numAdded = 0;
                foreach (Token leftToken in endTokensList[pos])
                {
                    if (leftToken.SurfaceEnd == rightToken.SurfaceBegin)
                    {
                        if (double.IsInfinity(leftToken.Alpha)) continue;  // left is unreachable
                        rightToken.Alpha = LogSumExp(rightToken.Alpha, rightToken.Logprob + leftToken.Alpha,
                                                     numAdded == 0);
                        ++numAdded;
                    }
                }
            }
        }

        // Backward pass. Initialize beta to -inf symmetrically.
        for (int pos = m; pos >= 0; --pos)
        {
            foreach (Token leftToken in endTokensList[pos])
            {
                leftToken.Beta = negInf;
                int numAdded = 0;
                foreach (Token rightToken in beginTokensList[pos])
                {
                    if (leftToken.SurfaceEnd == rightToken.SurfaceBegin)
                    {
                        if (double.IsInfinity(rightToken.Beta)) continue;  // right is unreachable
                        leftToken.Beta = LogSumExp(leftToken.Beta, leftToken.Logprob + rightToken.Beta,
                                                   numAdded == 0);
                        ++numAdded;
                    }
                }
            }
        }

        double z = beginTokensList[m][0].Alpha;

        // Collect soft frequencies. Skip tokens that are unreachable from either
        // end (alpha=-inf or beta=-inf): they produce a 0 marginal and should not
        // contribute noise to soft_freq.
        for (int pos = 0; pos < m; ++pos)
        {
            foreach (Token token in beginTokensList[pos])
            {
                if (token.SurfaceBegin >= 0 && token.SurfaceEnd <= n &&
                    !double.IsInfinity(token.Alpha) && !double.IsInfinity(token.Beta))
                {
                    double marginalProb = Math.Exp(token.Alpha + token.Beta - token.Logprob - z);
                    softFreq.Add(token.Surface, token.Reading, marginalProb);
                }
            }
        }

        return z;
    }

    private void RunMStep()
    {
        // Inject virtual counts for supervised token pairs (Constrained EM).
        // This acts as a Dirichlet prior concentrated on supervised (surface,
        // reading) pairs, preventing them from being pruned out of the model when
        // they are outvoted by EM soft-counts from unsupervised words.
        foreach ((string g, HashSet<string> readings) in _supervisedTokenReadings)
        {
            foreach (string m in readings)
            {
                _softFreq.Add(g, m, _supervisedTokenWeight);
            }
        }

        _logprob.Clear();
        const double smoothingFreq = 0.00001;
        foreach ((string surface, SortedDictionary<string, double> readings) in _softFreq)
        {
            double sum = 0.0;
            foreach (double value in readings.Values)
            {
                sum += value + smoothingFreq;
            }
            double logsum = Math.Log(sum);
            foreach ((string reading, double value) in readings)
            {
                // Store all pairs that appeared in soft_freq_, including those whose
                // learned probability is below kDefaultCost. Rare seen pairs should be
                // penalized more in the E-step than truly unseen pairs (for which
                // GetLogProb returns kDefaultCost).
                _logprob.Set(surface, reading, Math.Log(value + smoothingFreq) - logsum);
            }
        }
    }

    public double GetLogProb(string surface, string reading)
    {
        if (!_logprob.TryGetValue(surface, out SortedDictionary<string, double>? readings)) return DefaultCost;
        return readings.TryGetValue(reading, out double value) ? value : DefaultCost;
    }
}
