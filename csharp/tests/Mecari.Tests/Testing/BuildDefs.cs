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

// C# equivalent of mecari/testing/build_defs.bzl (`genrule_japanese_linear_model`,
// `genrule_japanese_populator_only_model`) and of the genrule-built test data
// they depend on (`test_suffix_word_verbalizer_data.bin`,
// `japanese_monetary_data.bin`, `time_zone_data_ja_jp.bin`).
//
// Models are built at most once per test run (per distinct arguments) into a
// per-process temporary directory and cached; concurrent callers wait for the
// same build. Text inputs are copied with LF line endings first (a Windows
// checkout may have CRLF; the Bazel genrule reads the LF git blobs).

using System.Collections.Concurrent;
using Mecari.CounterSuffix;
using Mecari.Deps.Testing;

namespace Mecari.Tests.Testing;

public static class BuildDefs
{
    /// <summary>The outputs of <see cref="GenruleJapaneseLinearModel"/> (C++ genrule <c>outs</c>).</summary>
    public sealed record LinearModelOutputs(string Prefix)
    {
        public string Model => Prefix + ".model";
        public string Metrics => Prefix + ".metrics";
        public string TestUnknownTokens => Prefix + "_test.unknown_tokens";
        public string TrainUnknownTokens => Prefix + "_train.unknown_tokens";
        public string TestDiff => Prefix + "_test.diff";
    }

    private static readonly Lazy<string> OutputRoot = new(() =>
    {
        string dir = Path.Combine(Path.GetTempPath(), "mecari-test-models",
                                  $"{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    });

    private static readonly ConcurrentDictionary<string, Lazy<object>> Cache = new();

    private static T Cached<T>(string key, Func<T> build) where T : class =>
        (T)Cache.GetOrAdd(key, _ => new Lazy<object>(() => build(), LazyThreadSafetyMode.ExecutionAndPublication))
            .Value;

    /// <summary>A fresh directory under the per-run output root.</summary>
    public static string NewOutputDir(string name)
    {
        string dir = Path.Combine(OutputRoot.Value, name + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        return dir;
    }

    // Copies a repository text file with LF line endings.
    private static string NormalizedCopy(string repoRelativePath) => Cached("lf:" + repoRelativePath, () =>
    {
        string src = RepoPaths.Resolve(repoRelativePath);
        string dir = Path.Combine(OutputRoot.Value, "src", Path.GetDirectoryName(repoRelativePath)!);
        Directory.CreateDirectory(dir);
        string dst = Path.Combine(dir, Path.GetFileName(repoRelativePath));
        byte[] bytes = File.ReadAllBytes(src);
        var output = new List<byte>(bytes.Length);
        for (int i = 0; i < bytes.Length; ++i)
        {
            if (bytes[i] == '\r' && i + 1 < bytes.Length && bytes[i + 1] == '\n') continue;
            output.Add(bytes[i]);
        }
        File.WriteAllBytes(dst, [.. output]);
        return dst;
    });

    private static string WriteData(string fileName, Func<byte[]> build) => Cached("data:" + fileName, () =>
    {
        string path = Path.Combine(OutputRoot.Value, fileName);
        File.WriteAllBytes(path, build());
        return path;
    });

    /// <summary>//mecari/testing:test_suffix_word_verbalizer_data.bin</summary>
    public static string TestSuffixWordVerbalizerData => WriteData("test_suffix_word_verbalizer_data.bin", () =>
        BuildSuffixWordVerbalizerData.Build(new BuildSuffixWordVerbalizerDataOptions
        {
            Dictionary = "",
            MozcPronsDictionaryDir = "",
            MozcReadingsDictionaryDir = "",
            SuffixWordVerbalizerRulesPath =
                NormalizedCopy("mecari/counter_suffix/suffix_word_verbalizer_rules.textproto"),
            AdditionalCounterSuffixesPath = NormalizedCopy("mecari/testing/test_counter_suffixes.ltsv"),
        }, out _));

    /// <summary>//mecari/semiotic/japanese_monetary_data:japanese_monetary_data.bin</summary>
    public static string JapaneseMonetaryData =>
        WriteData("japanese_monetary_data.bin", global::Mecari.Semiotic.JapaneseMonetaryDataBuilder.BuildDefault);

    /// <summary>//mecari/semiotic/time_zone_data:time_zone_data_ja_jp.bin</summary>
    public static string TimeZoneDataJaJp =>
        WriteData("time_zone_data_ja_jp.bin", global::Mecari.Semiotic.TimeZoneDataBuilder.BuildJaJp);

    /// <summary>
    /// <c>genrule_japanese_populator_only_model</c>: builds a populator-only
    /// (MJ00) model from repository dictionaries. Returns the model path.
    /// </summary>
    public static string GenrulePopulatorOnlyModel(string name, IReadOnlyList<string> dictionaries) =>
        Cached("populator:" + name + ":" + string.Join(",", dictionaries), () =>
        {
            string output = Path.Combine(NewOutputDir(name), name + ".bin");
            JapaneseBuildBaseModel.Run(new JapaneseBuildBaseModelOptions
            {
                Dictionary = string.Join(",", dictionaries.Select(NormalizedCopy)),
                Output = output,
                JapaneseSuffixWordVerbalizerDataPath = TestSuffixWordVerbalizerData,
                JapaneseMonetaryDataPath = JapaneseMonetaryData,
                JapaneseTimeZoneDataPath = TimeZoneDataJaJp,
                ForeignToKanaModelPath = "",
            });
            return output;
        });

    /// <summary>
    /// <c>genrule_japanese_linear_model</c>: trains a linear path + accent
    /// mecari model (with <c>mecari_train_main</c>'s library entry point) and
    /// returns its outputs. Learns the segmentation, pronunciation, and pitch
    /// accents of the training data. Paths are repository-relative.
    ///
    /// In the full Mecari training pipeline, the corpora are re-segmented with
    /// a Mecab-type model before training. This does not happen here.
    /// </summary>
    /// <param name="name">The model name. The model will be written to <c>{name}.model</c>.</param>
    /// <param name="dictionaries">A list of LTSV dictionary paths.</param>
    /// <param name="trainingData">A list of training corpora.</param>
    /// <param name="testData">A list of test corpora (default: the training data).</param>
    /// <param name="jaAccentOptimizerArowFobosR">Pitch accents: parameter R for FOBOS+AROW.</param>
    /// <param name="jaAccentOptimizerArowFobosC">Pitch accents: parameter c for FOBOS+AROW.</param>
    /// <param name="jaAccentMarginBonus">Pitch accents: margin bonus for structured SVM.</param>
    /// <param name="trainAccent">If false, trains a pron-only linear model instead.</param>
    public static LinearModelOutputs GenruleJapaneseLinearModel(
        string name, IReadOnlyList<string> dictionaries, IReadOnlyList<string> trainingData,
        IReadOnlyList<string>? testData = null, string? jaAccentOptimizerArowFobosR = "1.0",
        string? jaAccentOptimizerArowFobosC = "0.01", string? jaAccentMarginBonus = "0.25",
        bool trainAccent = true)
    {
        testData ??= trainingData;
        string key = string.Join("|", "linear", name, string.Join(",", dictionaries), string.Join(",", trainingData),
                                 string.Join(",", testData), jaAccentOptimizerArowFobosR, jaAccentOptimizerArowFobosC,
                                 jaAccentMarginBonus, trainAccent);
        return Cached(key, () =>
        {
            var options = new MecariTrainOptions
            {
                JapaneseSuffixWordVerbalizerDataPath = TestSuffixWordVerbalizerData,
                JapaneseMonetaryDataPath = JapaneseMonetaryData,
                JapaneseTimeZoneDataPath = TimeZoneDataJaJp,
                ForeignToKanaModelPath = "",
                TrainingData = string.Join(",", trainingData.Select(NormalizedCopy)),
                TestData = string.Join(",", testData.Select(NormalizedCopy)),
                Dictionary = string.Join(",", dictionaries.Select(NormalizedCopy)),
                JaFeatureExtractorConfigPath = NormalizedCopy("mecari/japanese_feature_extractor_config.textproto"),
                ModelPrefix = Path.Combine(NewOutputDir(name), name),
            };
            if (!trainAccent)
            {
                options.JaTrainAccent = false;
            }
            else
            {
                if (!string.IsNullOrEmpty(jaAccentOptimizerArowFobosR))
                {
                    options.JaAccentOptimizerArowFobosR =
                        double.Parse(jaAccentOptimizerArowFobosR, System.Globalization.CultureInfo.InvariantCulture);
                }
                if (!string.IsNullOrEmpty(jaAccentOptimizerArowFobosC))
                {
                    options.JaAccentOptimizerArowFobosC =
                        double.Parse(jaAccentOptimizerArowFobosC, System.Globalization.CultureInfo.InvariantCulture);
                }
                if (!string.IsNullOrEmpty(jaAccentMarginBonus))
                {
                    options.JaAccentMarginBonus =
                        double.Parse(jaAccentMarginBonus, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            MecariTrain.Run(options);
            return new LinearModelOutputs(options.ModelPrefix);
        });
    }
}

/// <summary>The genrule-built test models of the C++ tree (<c>testdata/BUILD</c> files).</summary>
public static class TestModels
{
    /// <summary>//mecari/corpus/testdata:test.model</summary>
    public static string CorpusTestModel => Get("mecari/corpus/testdata");

    /// <summary>//mecari/importers/testdata:test.model</summary>
    public static string ImportersTestModel => Get("mecari/importers/testdata");

    /// <summary>
    /// Returns the path of the <c>test.model</c> built (once per test run) by
    /// the <c>genrule_japanese_linear_model(name = "test", ...)</c> rule of
    /// <paramref name="package"/>'s <c>BUILD</c> file, e.g.
    /// <c>TestModels.Get("mecari/importers/testdata")</c>. The rule inputs are
    /// mirrored here; an unknown package throws <see cref="ArgumentException"/>.
    /// </summary>
    public static string Get(string package) => GetOutputs(package).Model;

    /// <summary>All the outputs (model, metrics, diffs, unknown tokens) of <see cref="Get"/>.</summary>
    public static BuildDefs.LinearModelOutputs GetOutputs(string package)
    {
        package = package.Replace('\\', '/').TrimEnd('/');
        if (package.StartsWith("//", StringComparison.Ordinal)) package = package[2..];
        if (package.EndsWith(":test.model", StringComparison.Ordinal)) package = package[..^":test.model".Length];
        (string[] dictionaries, string[] trainingData) = package switch
        {
            "mecari/corpus/testdata" => (new[] { "dictionary.ltsv" }, new[] { "corpus.mcorpus" }),
            "mecari/importers/testdata" => (new[] { "test_model_dic.ltsv" }, new[] { "test_model_corpus.ltsv" }),
            _ => throw new ArgumentException($"No genrule_japanese_linear_model in {package}/BUILD", nameof(package)),
        };
        return BuildDefs.GenruleJapaneseLinearModel(
            "test", dictionaries: [.. dictionaries.Select(f => package + "/" + f)],
            trainingData: [.. trainingData.Select(f => package + "/" + f)]);
    }
}
