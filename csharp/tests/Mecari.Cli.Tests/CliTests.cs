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

using System.Text;
using System.Text.Json;
using Mecari.Deps.Testing;

namespace Mecari.Cli.Tests;

public class CliTests
{
    private const string Sentence = "東京都に行きました。";

    private static string PronsPitchModel => CliRunner.ReleasedModel("mecari_prons_pitch.bin.xz");

    [Fact]
    public void TopLevelHelpListsSubcommands()
    {
        CliRunner.Result r = CliRunner.Run("--help");
        Assert.Equal(0, r.ExitCode);
        foreach (string name in new[]
                 {
                     "mecari_analyze", "mecari_evaluate", "mecari_train", "japanese_build_base_model",
                     "prune_model_weights", "quantize_model", "find_annotation_inserted", "fixup_corpus_prons",
                     "make_diff_corpus", "split_ltsv_corpus_train_test", "convert_mozc_dic", "import_mozc_dic",
                     "import_unidic", "make_mecab_unidic_model", "make_mozc_compound_counterexamples",
                     "resegment_corpus", "build_suffix_word_verbalizer_data", "build_japanese_monetary_data",
                     "build_time_zone_data", "align_training_data", "analyze_features", "debug_lattice",
                     "extract_invalid_pairs", "train_and_eval", "oracle_json",
                 })
        {
            Assert.Contains("  " + name + " ", r.Stdout);
            Assert.NotNull(MecariCli.FindCommand(name));
        }
        Assert.NotNull(MecariCli.FindCommand("mecari_analyze_main"));
    }

    [Fact]
    public void NoArgumentsAndUnknownSubcommand()
    {
        Assert.Equal(1, CliRunner.Run().ExitCode);
        CliRunner.Result r = CliRunner.Run("no_such_tool");
        Assert.Equal(1, r.ExitCode);
        Assert.Contains("Unknown subcommand 'no_such_tool'", r.Stderr);
    }

    [Fact]
    public void EveryCommandHasHelp()
    {
        foreach (Command command in MecariCli.Commands)
        {
            CliRunner.Result r = CliRunner.Run(command.Name, "--help");
            Assert.Equal(1, r.ExitCode);  // absl usage flags exit with 1.
            Assert.NotEqual("", r.Stdout);
        }
        CliRunner.Result train = CliRunner.Run("mecari_train", "--help");
        Assert.Contains("Flags from mecari/mecari_train_main.cc:", train.Stdout);
        Assert.Contains("Flags from mecari/japanese_populator_resources_flags.cc:", train.Stdout);
        Assert.Contains("--ja_accent_optimizer_arow_fobos_r (Pitch accents: parameter R for FOBOS+AROW); default: 0.5;",
                        train.Stdout);
        Assert.Contains("--japanese_monetary_data_path", train.Stdout);
        Assert.DoesNotContain("--japanese_monetary_data_path", CliRunner.Run("mecari_analyze", "--help").Stdout);
    }

    [Fact]
    public void UnknownFlagExitsWithOne()
    {
        CliRunner.Result r = CliRunner.Run("mecari_analyze", "--modle=x");
        Assert.Equal(1, r.ExitCode);
        Assert.Equal("ERROR: Unknown command line flag 'modle'", r.Stderr.TrimEnd());
    }

    [Fact]
    public void LoggingFlagsAreAccepted()
    {
        CliRunner.Result r = CliRunner.Run("quantize_model", "--logtostderr", "--v=1");
        Assert.Equal(1, r.ExitCode);
        Assert.Equal("ERROR: INVALID_ARGUMENT: --model is required", r.Stderr.TrimEnd());
    }

    [Fact]
    public void StatusErrorExitsWithOne()
    {
        CliRunner.Result r = CliRunner.Run("mecari_analyze", "--model=" + Path.Combine(CliRunner.TempDir("x"), "none.bin"));
        Assert.Equal(1, r.ExitCode);
        Assert.StartsWith("ERROR: ", r.Stderr);
    }

    [Fact]
    public void MecariAnalyzeStdin()
    {
        Assert.SkipUnless(File.Exists(PronsPitchModel), "model not downloaded");
        CliRunner.Result r = CliRunner.RunWithStdin(Sentence + "\r\n\n", "mecari_analyze", "--model=" + PronsPitchModel);
        Assert.Equal(0, r.ExitCode);
        Assert.Equal("", r.Stderr);
        // Default output to /dev/stdout is mcorpus, one line per sentence.
        Assert.Equal("東京(^とーきょ!ー)都(と)に(に)行き(^いき)まし(ま!し)た(た)。{sil-m}\n", r.Stdout);
    }

    [Fact]
    public void MecariAnalyzeLtsvFilesManySentences()
    {
        Assert.SkipUnless(File.Exists(PronsPitchModel), "model not downloaded");
        string dir = CliRunner.TempDir("analyze");
        string input = Path.Combine(dir, "in.txt");
        string[] sentences = [.. Enumerable.Range(0, 20).Select(i => i % 2 == 0 ? Sentence : $"{i}個のりんご")];
        File.WriteAllText(input, string.Join("\n", sentences) + "\n");
        string output = Path.Combine(dir, "out.ltsv");
        CliRunner.Result r = CliRunner.Run("mecari_analyze", "--model", PronsPitchModel, "--input", input,
                                           "--output", output, "--nopredict_accents");
        Assert.Equal(0, r.ExitCode);
        string ltsv = File.ReadAllText(output);
        string[] blocks = ltsv.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(20, blocks.Length);
        // Output is in input order.
        for (int i = 0; i < 20; ++i)
        {
            Assert.StartsWith(i % 2 == 0 ? "surface:東京\tpron:とーきょー\n" : $"surface:{i}", blocks[i]);
        }
        Assert.DoesNotContain("^", ltsv);
    }

    [Fact]
    public void OracleJson()
    {
        Assert.SkipUnless(File.Exists(PronsPitchModel), "model not downloaded");
        CliRunner.Result r = CliRunner.RunWithStdin(Sentence + "\n\n" + Sentence + "\n", "oracle_json",
                                           "--model=" + PronsPitchModel);
        Assert.Equal(0, r.ExitCode);
        string[] lines = r.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        using JsonDocument doc = JsonDocument.Parse(lines[0]);
        JsonElement root = doc.RootElement;
        Assert.Equal(Sentence, root.GetProperty("input").GetString());
        Assert.True(root.TryGetProperty("normalized", out _));
        JsonElement tokens = root.GetProperty("tokens");
        Assert.Equal(JsonValueKind.Array, tokens.ValueKind);
        Assert.Equal("東京", tokens[0].GetProperty("surface").GetString());
        Assert.Contains("とーきょー", lines[0]);
        Assert.False(root.TryGetProperty("lattice", out _));
        Assert.Equal(lines[0], lines[1]);

        CliRunner.Result withLattice = CliRunner.RunWithStdin(Sentence + "\n", "oracle_json", "--model=" + PronsPitchModel,
                                                     "--model_id=mecari_prons_pitch", "--lattice");
        Assert.Equal(0, withLattice.ExitCode);
        Assert.True(JsonDocument.Parse(withLattice.Stdout.Trim()).RootElement.TryGetProperty("lattice", out _));
    }

    private static string Ltsv(params string[][] sentences) =>
        string.Concat(sentences.Select(s => string.Concat(s.Select(t => t + "\n")) + "\n"));

    [Fact]
    public void SplitLtsvCorpusTrainTest()
    {
        string dir = CliRunner.TempDir("split");
        string input = Path.Combine(dir, "corpus.ltsv");
        File.WriteAllText(input, Ltsv([.. Enumerable.Range(0, 10).Select(i => new[] { $"surface:s{i}\tpron:えす" })]));
        string train = Path.Combine(dir, "train.ltsv");
        string test = Path.Combine(dir, "test.ltsv");
        CliRunner.Result r = CliRunner.Run("split_ltsv_corpus_train_test", "--input_path=" + input,
                                           "--train_output_path=" + train, "--test_output_path=" + test,
                                           "--test_ratio=0.3");
        Assert.Equal(0, r.ExitCode);
        TrainingCorpus trainCorpus = Io.LoadTrainingCorpusFromFile(train);
        TrainingCorpus testCorpus = Io.LoadTrainingCorpusFromFile(test);
        Assert.Equal(7, trainCorpus.Sentences.Count);
        Assert.Equal(3, testCorpus.Sentences.Count);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => "s" + i),
                     trainCorpus.Sentences.Concat(testCorpus.Sentences).Select(s => s.Tokens[0].Surface).Order());

        // Default input is stdin.
        string train2 = Path.Combine(dir, "train2.ltsv");
        string test2 = Path.Combine(dir, "test2.ltsv");
        r = CliRunner.RunWithStdin(File.ReadAllText(input), "split_ltsv_corpus_train_test", "--train_output_path", train2,
                          "--test_output_path", test2, "--test_ratio", "0.3");
        Assert.Equal(0, r.ExitCode);
        Assert.Equal(File.ReadAllText(train), File.ReadAllText(train2));
        Assert.Equal(File.ReadAllText(test), File.ReadAllText(test2));

        r = CliRunner.Run("split_ltsv_corpus_train_test", "--input_path=" + input);
        Assert.Equal(1, r.ExitCode);
        Assert.Contains("--train_output_path not specified", r.Stderr);
    }

    [Fact]
    public void MakeDiffCorpus()
    {
        string dir = CliRunner.TempDir("diff");
        string a = Path.Combine(dir, "a.ltsv");
        string b = Path.Combine(dir, "b.ltsv");
        File.WriteAllText(a, Ltsv(["surface:東京\tpron:とうきょう", "surface:に\tpron:に"], ["surface:同じ\tpron:おなじ"]));
        File.WriteAllText(b, Ltsv(["surface:東\tpron:ひがし", "surface:京\tpron:きょう", "surface:に\tpron:に"],
                                  ["surface:同\tpron:おな", "surface:じ\tpron:じ"]));
        // Default output: /dev/stdout.
        CliRunner.Result r = CliRunner.Run("make_diff_corpus", "--input_a=" + a, "--input_b=" + b, "--max_diffs=1");
        Assert.Equal(0, r.ExitCode);
        Assert.Equal("[東]{ひがし}[京]{きょう}に\n", r.Stdout);
    }

    [Fact]
    public void EndToEndBuildTrainAnalyze()
    {
        string dir = CliRunner.TempDir("e2e");
        string dictionary = CliRunner.LfCopy("mecari/corpus/testdata/dictionary.ltsv", dir);
        string corpus = CliRunner.LfCopy("mecari/corpus/testdata/corpus.mcorpus", dir);
        string featureConfig = CliRunner.LfCopy("mecari/japanese_feature_extractor_config.textproto", dir);
        string rules = CliRunner.LfCopy("mecari/counter_suffix/suffix_word_verbalizer_rules.textproto", dir);
        string counterSuffixes = CliRunner.LfCopy("mecari/testing/test_counter_suffixes.ltsv", dir);
        string timeZones = CliRunner.LfCopy("mecari/semiotic/time_zone_data/time_zones.txt", dir);
        string timeZoneProns = CliRunner.LfCopy("mecari/semiotic/time_zone_data/time_zone_prons_ja_jp.tsv", dir);

        static void Ok(CliRunner.Result r) => Assert.True(r.ExitCode == 0, r.Stderr);

        // Genrule data: test_suffix_word_verbalizer_data.bin, time_zone_data_ja_jp.bin, japanese_monetary_data.bin.
        string suffixData = Path.Combine(dir, "suffix.bin");
        Ok(CliRunner.Run("build_suffix_word_verbalizer_data", "--dictionary=", "--mozc_prons_dictionary_dir=",
                         "--mozc_readings_dictionary_dir=", "--suffix_word_verbalizer_rules_path=" + rules,
                         "--additional_counter_suffixes_path=" + counterSuffixes, "--output=" + suffixData));
        string timeZoneData = Path.Combine(dir, "tz.bin");
        Ok(CliRunner.Run("build_time_zone_data", "--time_zones=" + timeZones, "--time_zone_prons=" + timeZoneProns,
                         "--output=" + timeZoneData));
        Assert.Equal(Mecari.Semiotic.TimeZoneDataBuilder.BuildJaJp(), File.ReadAllBytes(timeZoneData));
        string monetaryData = BuildMonetaryData(dir);

        string[] resources =
        [
            "--japanese_suffix_word_verbalizer_data_path=" + suffixData,
            "--japanese_monetary_data_path=" + monetaryData,
            "--japanese_time_zone_data_path=" + timeZoneData,
            "--foreign_to_kana_model_path=",
        ];

        // Base (populator-only) model.
        string baseModel = Path.Combine(dir, "base.bin");
        Ok(CliRunner.Run(["japanese_build_base_model", "--dictionary=" + dictionary, "--output=" + baseModel,
                          .. resources]));
        CliRunner.Result baseAnalysis = CliRunner.RunWithStdin("Dr カー\n", "mecari_analyze", "--model=" + baseModel);
        Ok(baseAnalysis);
        Assert.Contains("どくたー", baseAnalysis.Stdout);

        // Linear model (genrule_japanese_linear_model flags).
        string prefix = Path.Combine(dir, "test");
        Ok(CliRunner.Run(["mecari_train", "--dictionary=" + dictionary, "--training_data=" + corpus,
                          "--test_data=" + corpus, "--ja_feature_extractor_config_path=" + featureConfig,
                          "--model_prefix=" + prefix, "--ja_accent_optimizer_arow_fobos_r=1.0",
                          "--ja_accent_optimizer_arow_fobos_c=0.01", "--ja_accent_margin_bonus=0.25", .. resources]));
        Assert.True(File.Exists(prefix + ".model"));

        string predicted = Path.Combine(dir, "predicted.mcorpus");
        Ok(CliRunner.Run("mecari_analyze", "--model=" + prefix + ".model", "--input=" + corpus,
                         "--output=" + predicted));
        string output = File.ReadAllText(predicted, Encoding.UTF8);
        Assert.Contains("トガテムル(^と!がてむる)", output);

        CliRunner.Result evaluation = CliRunner.Run("mecari_evaluate", "--oracle=" + corpus,
                                                    "--predicted=" + predicted);
        Ok(evaluation);
        Assert.NotEqual("", evaluation.Stdout);
    }

    // The C++ genrule `japanese_monetary_data_bin` (with `currencies_with_dollar_affix_tsv`).
    private static string BuildMonetaryData(string dir)
    {
        const string data = "mecari/semiotic/japanese_monetary_data/data/";
        string F(string name) => CliRunner.LfCopy(data + name, dir);
        string dollarAffix = Path.Combine(dir, "currencies_with_dollar_affix.tsv");
        File.WriteAllBytes(dollarAffix, Mecari.Semiotic.JapaneseMonetaryDataBuilder.CurrenciesWithDollarAffixTsv(
            File.ReadAllBytes(F("currencies_with_dollar_affix.txt"))));
        string output = Path.Combine(dir, "monetary.bin");
        CliRunner.Result r = CliRunner.Run(
            "build_japanese_monetary_data",
            "--iso4217_subunits_100=" + F("iso4217_currencies_100_subunits.txt"),
            "--iso4217_subunits_100_eurozone_legacy=" + F("iso4217_currencies_100_subunits_eurozone_legacy.txt"),
            "--iso4217_subunits_1000=" + F("iso4217_currencies_1000_subunits.txt"),
            "--iso4217_subunits_5=" + F("iso4217_currencies_5_subunits.txt"),
            "--iso4217_subunits_0=" + F("iso4217_currencies_0_subunits.txt"),
            "--symbols_to_iso4217=" + F("iso4217_code_mappings.tsv") + "," + F("symbol_to_iso4217.tsv"),
            "--symbols_to_iso4217_with_country=" + F("currency_symbols_with_abbreviated_country_to_iso.tsv") + "," +
            F("symbol_to_iso4217_with_country.tsv"),
            "--symbols_to_iso4217_without_country=" + F("currency_symbols_to_iso.tsv") + "," +
            F("symbol_to_iso4217_without_country.tsv"),
            "--symbols_to_symbols=" + dollarAffix,
            "--pron_subunit_with_country=" + F("pron_subunit_with_country.tsv"),
            "--pron_subunit_without_country=" + F("pron_subunit_without_country.tsv"),
            "--pron_unit_with_country=" + F("pron_unit_with_country.tsv"),
            "--pron_unit_without_country=" + F("pron_unit_without_country.tsv"),
            "--output=" + output);
        Assert.True(r.ExitCode == 0, r.Stderr);
        Assert.Equal(Mecari.Semiotic.JapaneseMonetaryDataBuilder.BuildDefault(), File.ReadAllBytes(output));
        return output;
    }

    [Fact]
    public void ExtractInvalidPairs()
    {
        CliRunner.Result r = CliRunner.Run("extract_invalid_pairs");
        Assert.Equal(1, r.ExitCode);
        Assert.Contains("Expected a single argument", r.Stderr);

        string tsv = CliRunner.LfCopy("mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.tsv",
                                      CliRunner.TempDir("pairs"));
        r = CliRunner.Run("extract_invalid_pairs", tsv);
        Assert.Equal(0, r.ExitCode);
        Assert.StartsWith("#ifndef MECARI_FOREIGN_SCRIPT_FOREIGN_TO_KANA_INVALID_ROMAJI_BIGRAMS_H_", r.Stdout);
    }
}
