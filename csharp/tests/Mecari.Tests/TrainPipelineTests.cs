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

// Not in C++: end-to-end checks of the training pipeline
// (mecari_train_main, japanese_build_base_model_main, the prune / quantize
// tools and japanese_linear_model_manip) on the tiny
// mecari/corpus/testdata model.

using Mecari.Deps.Abseil;
using Mecari.Tests.Testing;
using Mecari.Tools;
using Subako.Nlp.StructuredPerceptron;
using Subako.Nlp.StructuredPerceptron.Trainer;
using FeatureWeightsData = global::subako_nlp.FeatureWeightsData;

namespace Mecari.Tests;

public class TrainPipelineTest
{
    // "surface/pron+pron ..." (accents are not checked: the training corpus
    // sentence has no accent annotations).
    private static string FormatProns(AnnotatedSentence sentence) =>
        string.Join(" ", sentence.Tokens.Select(t => t.Surface + "/" + string.Join("+", t.PronParts.Select(p => p.Pron))));

    private static string Analyze(byte[] model, string text)
    {
        using MecariAnalyzer mecari = MecariAnalyzer.LoadFromBytes(model);
        return FormatProns(mecari.Analyze(text));
    }

    private static byte[] CorpusTestModelBytes() => File.ReadAllBytes(TestModels.CorpusTestModel);

    [Fact]
    public void TrainedModelReproducesTrainingSentence()
    {
        // Same as the training data `Dr{どくたー} カー{かー}`.
        Assert.Equal("Dr/どくたー カー/かー", Analyze(CorpusTestModelBytes(), "Drカー"));

        using MecariAnalyzer mecari = MecariAnalyzer.LoadFromFile(TestModels.CorpusTestModel);
        Assert.True(mecari.HasPitchAccent);
    }

    [Fact]
    public void TrainingIsDeterministic()
    {
        BuildDefs.LinearModelOutputs again = BuildDefs.GenruleJapaneseLinearModel(
            "determinism", dictionaries: ["mecari/corpus/testdata/dictionary.ltsv"],
            trainingData: ["mecari/corpus/testdata/corpus.mcorpus"]);
        Assert.Equal(CorpusTestModelBytes(), File.ReadAllBytes(again.Model));
    }

    [Fact]
    public void LoadMecariModelDataTest()
    {
        MecariModelData data = JapaneseLinearModelManip.LoadMecariModelData(CorpusTestModelBytes());
        Assert.NotNull(data.LatticePopulator);
        Assert.NotNull(data.NodeScorer);
        Assert.NotNull(data.NodeScorerRoot);
        Assert.NotNull(data.AccentScorer);
        Assert.NotNull(data.AccentScorerRoot);

        Assert.Throws<StatusException>(void () => JapaneseLinearModelManip.LoadMecariModelData([1, 2]));
        Assert.Throws<StatusException>(void () =>
            JapaneseLinearModelManip.LoadMecariModelData("XXXXYYYYZZZZ"u8.ToArray()));
    }

    [Fact]
    public void PruneAndQuantizeKeepModelUsable()
    {
        byte[] model = CorpusTestModelBytes();

        byte[] pruned = PruneModelWeights.Prune(model, keepRatio: 1.0f, jaPitchAccentsKeepRatio: 1.0f);
        Assert.Equal("Dr/どくたー カー/かー", Analyze(pruned, "Drカー"));
        byte[] halved = PruneModelWeights.Prune(model, keepRatio: 0.5f, jaPitchAccentsKeepRatio: 0.5f);
        Assert.NotEmpty(Analyze(halved, "Drカー"));

        foreach (QuantizationType type in new[] { QuantizationType.FIXED8, QuantizationType.FIXED16 })
        {
            byte[] quantized = QuantizeModel.Quantize(model, type);
            // As in C++, the quantized tiny model is not loadable (the
            // FeatureIndexer requires a full 2^8 / 2^16 codebook, but the model
            // has fewer distinct weights), so only its structure is checked.
            MecariModelData data = JapaneseLinearModelManip.LoadMecariModelData(quantized);
            FeatureWeightsData expected = type == QuantizationType.FIXED8
                ? FeatureWeightsData.FeatureWeightsQuantizedFixed8
                : FeatureWeightsData.FeatureWeightsQuantizedFixed16;
            Assert.Equal(expected, data.NodeScorerRoot!.Value.Indexer!.Value.WeightsType);
            Assert.Equal(expected, data.AccentScorerRoot!.Value.Indexer!.Value.WeightsType);
            Assert.Equal(
                FeatureIndexer.GetNumWeights(
                    JapaneseLinearModelManip.LoadMecariModelData(model).AccentScorerRoot!.Value.Indexer!.Value),
                FeatureIndexer.GetNumWeights(data.AccentScorerRoot!.Value.Indexer!.Value));
            // A quantized model cannot be pruned.
            Assert.Throws<StatusException>(void () => PruneModelWeights.Prune(quantized, 0.5f, 0.5f));
        }
    }

    [Fact]
    public void ImportersTestModelTrains()
    {
        string path = TestModels.Get("mecari/importers/testdata");
        Assert.Equal(path, TestModels.Get("//mecari/importers/testdata:test.model"));
        Assert.NotEqual(path, TestModels.CorpusTestModel);
        using MecariAnalyzer mecari = MecariAnalyzer.LoadFromFile(path);
        Assert.True(mecari.HasPitchAccent);
        Assert.Throws<ArgumentException>(void () => TestModels.Get("mecari/unknown"));
    }

    [Fact]
    public void BuildBaseModelTest()
    {
        string path = BuildDefs.GenrulePopulatorOnlyModel(
            "corpus_base", dictionaries: ["mecari/corpus/testdata/dictionary.ltsv"]);
        byte[] model = File.ReadAllBytes(path);
        Assert.Equal("MJ00"u8.ToArray(), model[4..8]);  // FlatBuffers file identifier.
        using MecariAnalyzer mecari = MecariAnalyzer.LoadFromBytes(model);
        Assert.False(mecari.HasPitchAccent);
        Assert.Contains("カー/かー", FormatProns(mecari.Analyze("Drカー")));

        Assert.Throws<StatusException>(void () => JapaneseBuildBaseModel.Run(new JapaneseBuildBaseModelOptions()));
    }
}
