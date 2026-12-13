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


// C# port of mecari/tools/split_ltsv_corpus_train_test_main.cc (logic: Mecari.Tools.SplitLtsvCorpusTrainTestMain).

using Mecari.Tools;

namespace Mecari.Cli.Commands;

public static class SplitLtsvCorpusTrainTestCommand
{
    public static Command Create() => new(
        "split_ltsv_corpus_train_test", "mecari/tools/split_ltsv_corpus_train_test_main.cc",
        "Randomly splits an LTSV corpus into training and test corpora.",
        (f, ctx) =>
        {
            var inputPath = f.String("input_path", "/dev/stdin", "Mecari LTSV corpus input path.");
            var trainOutputPath = f.String("train_output_path", "",
                "Mecari LTSV corpus training examples output path.");
            var testOutputPath = f.String("test_output_path", "", "Mecari LTSV corpus test examples output path.");
            var testRatio = f.Float("test_ratio", 0.1f, "The ratio of test examples / total examples.");
            var randomSeed = f.Int32("random_seed", 1337, "Random seed.");
            return _ =>
            {
                SplitLtsvCorpusTrainTestMain.Run(new SplitLtsvCorpusTrainTestMain.Options
                {
                    InputPath = inputPath,
                    TrainOutputPath = trainOutputPath,
                    TestOutputPath = testOutputPath,
                    TestRatio = testRatio,
                    RandomSeed = randomSeed,
                });
                return 0;
            };
        })
    {
        Usage = SplitLtsvCorpusTrainTestMain.Usage,
    };
}
