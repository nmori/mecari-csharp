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

// C# port of mecari/foreign_script/foreign_to_kana/tools/analyze_features_main.cc.
//
// Analyzes trained feature weights per category.
//
// For each feature category (everything before '=' in the feature key), counts
// how many times the category fires across all lattice nodes in the input data,
// and how many of those fires have a non-zero model weight.
//
// Usage:
//   analyze_features_main \
//     --model=/path/to/foreign_to_kana.bin \
//     --input=/path/to/foreign_to_kana_train_aligned.tsv
//
// Output (sorted by number of fires):
//   category                     fires    nonzero  kept_%
//   -------------------------------------------------------
//   EM                              ...      ...    ...%
//   R                               ...      ...    ...%
//   R+G                             ...      ...    ...%
//   ...

using System.Globalization;
using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript.ForeignToKana.Vocabulary;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.Unicode;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana.Tools;

public static class AnalyzeFeatures
{
    // Command-line flags (absl flag names in comments).
    public sealed class Options
    {
        // --model: Path to the trained model binary (size-prefixed FlatBuffer).
        public string Model { get; set; } = "";

        // --input: Path to a TSV file whose first column contains the surface
        // words to analyse (e.g. the aligned training TSV).
        public string Input { get; set; } = "";
    }

    private sealed class CategoryStats
    {
        public long TotalFires;
        public long NonzeroFires;
        public double TotalScore;

        public void Add(CategoryStats other)
        {
            TotalFires += other.TotalFires;
            NonzeroFires += other.NonzeroFires;
            TotalScore += other.TotalScore;
        }
    }

    // Writes the report to `output` (stdout by default).
    public static void Run(Options options, TextWriter? output = null)
    {
        output ??= Console.Out;
        string modelPath = options.Model;
        string inputPath = options.Input;
        Status.Check(modelPath.Length != 0, "--model is required");
        Status.Check(inputPath.Length != 0, "--input is required");

        // Load model.
        byte[] modelData = Filesystem.GetBinaryContents(modelPath);
        var bb = new ByteBuffer(modelData);
        Status.Check(modelData.Length >= 8 && Fbs.ForeignToKanaModelData.ForeignToKanaModelDataBufferHasIdentifier(bb),
                     "Model file is not a valid ForeignToKanaModelData FlatBuffer.");
        Fbs.ForeignToKanaModelData modelFb = Fbs.ForeignToKanaModelData.GetRootAsForeignToKanaModelData(bb);

        // Reconstruct feature indexer (carries the trained weights).
        FeatureIndexer featureIndexer = FeatureIndexer.New(modelFb.GetFeatureIndexerAsFeatureIndexerData());
        featureIndexer.CheckStatus();

        // Reconstruct vocabulary.
        ArraySegment<byte>? vocabBytes = modelFb.GetVocabularyBytes();
        Status.Check(vocabBytes != null, "Vocabulary missing in model");
        Fbs.G2PVocabularyFb vocabFb = Fbs.G2PVocabularyFb.GetRootAsG2PVocabularyFb(
            new ByteBuffer(vocabBytes!.Value.Array!, vocabBytes.Value.Offset));
        G2PVocabulary vocabulary = G2PVocabulary.From(vocabFb);
        var featureExtractor = new G2PFeatureExtractor();

        var surfaces = new List<byte[]>();
        using (ReadableFile inputFile = Filesystem.NewReadableFileAsStatusOr(inputPath))
        {
            while (inputFile.ReadLine(out byte[] line))
            {
                // Take the first tab-separated column (surface word).
                int tab = Array.IndexOf(line, (byte)'\t');
                byte[] surface = tab < 0 ? line : line[..tab];
                if (surface.Length == 0) continue;
                surfaces.Add(surface);
            }
            inputFile.CheckOk();
        }

        int numWords = 0;
        int numSkipped = 0;
        var stats = new SortedDictionary<string, CategoryStats>(Utf8StringComparer.Instance);
        var statsLock = new Lock();
        Parallel.ForEach(
            surfaces, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            () => new Dictionary<string, CategoryStats>(StringComparer.Ordinal),
            (surface, _, workerStats) =>
            {
                // Normalize (fold case + NFC), as done during training/inference.
                byte[] normalized;
                List<ReadOnlyMemory<byte>> clusters;
                try
                {
                    normalized = ForeignToKanaConverter.NormalizeSurface(surface);
                    clusters = GraphemeClusters.SplitGraphemeClusters(normalized);
                }
                catch (Exception e) when (e is StatusException or ArgumentException)
                {
                    Interlocked.Increment(ref numSkipped);
                    return workerStats;
                }
                if (clusters.Count == 0)
                {
                    Interlocked.Increment(ref numSkipped);
                    return workerStats;
                }

                var lattice = new G2PLattice();
                try
                {
                    LatticePopulator.PopulateLattice(lattice, normalized, clusters, vocabulary);
                }
                catch (StatusException)
                {
                    Interlocked.Increment(ref numSkipped);
                    return workerStats;
                }

                lattice.AllocateFeatureVectors(debug: true);
                featureExtractor.PopulateFeatures(clusters, featureIndexer, lattice, debug: true,
                                                  includeAllInDebug: true);

                foreach (G2PNode node in lattice.EachBeginNode())
                {
                    if (node.DebugFeatureVector == null) continue;
                    foreach (DebugFeature feat in node.DebugFeatureVector)
                    {
                        // Category = everything before the first '=' in the key.
                        int eqPos = Array.IndexOf(feat.Key, (byte)'=');
                        string category = Encoding.UTF8.GetString(eqPos < 0 ? feat.Key : feat.Key[..eqPos]);
                        if (!workerStats.TryGetValue(category, out CategoryStats? s))
                        {
                            s = new CategoryStats();
                            workerStats[category] = s;
                        }
                        ++s.TotalFires;
                        if (feat.Score != 0.0f)
                        {
                            ++s.NonzeroFires;
                            s.TotalScore += Math.Abs(feat.Score);
                        }
                    }
                }
                Interlocked.Increment(ref numWords);
                return workerStats;
            },
            workerStats =>
            {
                // Combine stats from all workers.
                lock (statsLock)
                {
                    foreach ((string cat, CategoryStats s) in workerStats)
                    {
                        if (!stats.TryGetValue(cat, out CategoryStats? total))
                        {
                            total = new CategoryStats();
                            stats[cat] = total;
                        }
                        total.Add(s);
                    }
                }
            });

        Console.Error.WriteLine($"Processed {numWords} words, skipped {numSkipped}.");

        List<KeyValuePair<string, CategoryStats>> sortedStats =
            [.. stats.OrderByDescending(kv => kv.Value.TotalFires)];
        output.Write(
            $"{PadRight("category", 36)} {PadLeft("fires", 10)} {PadLeft("nonzero", 10)} {PadLeft("kept_%", 8)} " +
            $"{PadLeft("μ(|score!=0|)", 12)}\n");
        output.Write(new string('-', 80) + "\n");
        foreach ((string cat, CategoryStats s) in sortedStats)
        {
            double keptPct = s.TotalFires > 0 ? 100.0 * s.NonzeroFires / s.TotalFires : 0.0;
            double meanScore = s.NonzeroFires > 0 ? s.TotalScore / s.NonzeroFires : 0;
            output.Write(
                $"{PadRight(cat, 36)} {PadLeft(s.TotalFires.ToString(CultureInfo.InvariantCulture), 10)} " +
                $"{PadLeft(s.NonzeroFires.ToString(CultureInfo.InvariantCulture), 10)} " +
                $"{PadLeft(keptPct.ToString("F2", CultureInfo.InvariantCulture), 7)}% " +
                $"{PadLeft(meanScore.ToString("F4", CultureInfo.InvariantCulture), 10)}\n");
        }
    }

    // printf("%-Ns") / printf("%Ns"): the width counts UTF-8 bytes.
    private static string PadRight(string s, int width) =>
        s + new string(' ', Math.Max(0, width - Encoding.UTF8.GetByteCount(s)));

    private static string PadLeft(string s, int width) =>
        new string(' ', Math.Max(0, width - Encoding.UTF8.GetByteCount(s))) + s;
}
