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
// mecari/tools/split_ltsv_corpus_train_test_main.cc.
// Splits the given Mecari LTSV corpus into train and test sets.
// The split is bit-exact with C++ (std::mt19937_64 + absl::uniform_int_distribution).

using Mecari.Deps.Abseil;
using Subako.Nlp.StructuredPerceptron.Trainer;

namespace Mecari.Tools;

public static class SplitLtsvCorpusTrainTestMain
{
    public const string Usage = """
        Example usage:

        split_ltsv_corpus_train_test_main \
          --input_path=/tmp/corpus.ltsv \
          --test_ratio=0.1 \
          --train_output_path=/tmp/corpus_train.ltsv \
          --test_output_path=/tmp/corpus_test.ltsv

        """;

    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--input_path</c>: Mecari LTSV corpus input path.</summary>
        public string InputPath { get; init; } = "/dev/stdin";

        /// <summary><c>--train_output_path</c>: Mecari LTSV corpus training examples output path.</summary>
        public string TrainOutputPath { get; init; } = "";

        /// <summary><c>--test_output_path</c>: Mecari LTSV corpus test examples output path.</summary>
        public string TestOutputPath { get; init; } = "";

        /// <summary><c>--test_ratio</c>: The ratio of test examples / total examples.</summary>
        public float TestRatio { get; init; } = 0.1f;

        /// <summary><c>--random_seed</c>: Random seed.</summary>
        public int RandomSeed { get; init; } = 1337;
    }

    // We use this instead of `std::shuffle` because the output of `std::shuffle` is
    // stdlib implementation-defined.
    internal static void Shuffle<T>(IList<T> list, Mt19937_64 rnd)
    {
        int size = list.Count;
        for (int i = 1; i < size; ++i)
        {
            int j = StdRandom.AbslUniformInt(0, i, rnd);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>
    /// Splits <paramref name="corpus"/> in place: returns the test corpus and
    /// leaves the training sentences in <paramref name="corpus"/>.
    /// </summary>
    public static TrainingCorpus Split(TrainingCorpus corpus, float testRatio, int randomSeed)
    {
        var indices = new List<int>(corpus.Sentences.Count);
        for (int i = 0; i < corpus.Sentences.Count; ++i) indices.Add(i);
        var randGen = new Mt19937_64(unchecked((ulong)(long)randomSeed));
        Shuffle(indices, randGen);

        var testCorpus = new TrainingCorpus();
        // C++ `indices.size() * test_ratio` (size_t * float -> float, truncated).
        int numTest = (int)((float)indices.Count * testRatio);
        List<int> testIndices = indices.GetRange(0, numTest);

        foreach (int i in testIndices) testCorpus.Sentences.Add(corpus.Sentences[i]);
        var toRemove = new List<int>(testIndices);
        toRemove.Sort();
        ProtoUtil.RemoveAt(corpus.Sentences, toRemove);
        return testCorpus;
    }

    public static void Run(Options options)
    {
        if (options.InputPath.Length == 0) throw Status.InvalidArgument("--input_path not specified");
        if (options.TrainOutputPath.Length == 0) throw Status.InvalidArgument("--train_output_path not specified");
        if (options.TestOutputPath.Length == 0) throw Status.InvalidArgument("--test_output_path not specified");

        TrainingCorpus corpus = Io.LoadTrainingCorpusFromFile(options.InputPath);
        TrainingCorpus testCorpus = Split(corpus, options.TestRatio, options.RandomSeed);

        Io.SaveTrainingCorpusAsLtsv(options.TrainOutputPath, corpus);
        Io.SaveTrainingCorpusAsLtsv(options.TestOutputPath, testCorpus);
    }
}
