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

// C# port of mecari/foreign_script/foreign_to_kana/tools/train_and_eval_test.cc.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript.ForeignToKana;
using Mecari.ForeignScript.ForeignToKana.Tools;
using Subako.Nlp.StructuredPerceptron.Trainer;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.Tests.ForeignScript.ForeignToKana.Tools;

public sealed class TrainAndEvalTest
{
    private const string InactiveAlignment = "i|i|1.0 n|n.|1.0 a|a|1.0 c|ku|1.0 t|th|1.0 i|i|1.0 ve|bu|1.0";

    [Fact]
    public void BuildVocabulary()
    {
        AlignmentWithEmissions alignment = TrainAndEval.ParseAlignmentWithProbabilities(InactiveAlignment);
        var vocab = TrainAndEval.BuildVocabulary([alignment], 0.0f);
        Assert.Equal(6, vocab.Count);
        Assert.Equal([("i", 1.0f)], vocab["i"]);
        Assert.Equal([("n.", 1.0f)], vocab["n"]);
        Assert.Equal([("a", 1.0f)], vocab["a"]);
        Assert.Equal([("ku", 1.0f)], vocab["c"]);
        Assert.Equal([("th", 1.0f)], vocab["t"]);
        Assert.Equal([("bu", 1.0f)], vocab["ve"]);
    }

    [Fact]
    public void RunTrainingAndEval()
    {
        var fbb = new FlatBufferBuilder(1024);

        AlignmentWithEmissions alignment = TrainAndEval.ParseAlignmentWithProbabilities(InactiveAlignment);
        var vocab = TrainAndEval.BuildVocabulary([alignment], 0.0f);

        Example[] trainPairs = [new("inactive", "in.akuthibu")];
        Example[] testPairs = [new("active", "akuthibu")];

        TrainingResult result = TrainAndEval.RunTrainingAndEval(
            fbb, vocab, trainPairs, testPairs, new TrainingOptions { Arow = 3.6f, Fobos = 0.04f });
        Assert.NotEmpty(result.Metrics);
        Assert.True(result.Model.Value > 0);
    }

    // Not in C++: a model trained without pruning/quantization loads and converts
    // the training word. (With FIXED8 and no non-zero weights, the quantizer
    // writes an empty codebook that FeatureIndexer rejects, as in C++.)
    [Fact]
    public void TrainedModelConverts()
    {
        var fbb = new FlatBufferBuilder(1024);
        AlignmentWithEmissions alignment = TrainAndEval.ParseAlignmentWithProbabilities(InactiveAlignment);
        var vocab = TrainAndEval.BuildVocabulary([alignment], 0.0f);
        TrainingResult result = TrainAndEval.RunTrainingAndEval(
            fbb, vocab, [new Example("inactive", "in.akuthibu")], [new Example("active", "akuthibu")],
            new TrainingOptions { PruneKeepRatio = 1.0f, Quantization = QuantizationType.NONE });
        Assert.Contains("train_size\t1\n", result.Metrics);
        Assert.Contains("test_size\t1\n", result.Metrics);
        Assert.Empty(result.TrainErrors);

        Fbs.ForeignToKanaModelData.FinishForeignToKanaModelDataBuffer(fbb, result.Model);
        var converter = ForeignToKanaConverter.Create(fbb.SizedByteArray());
        List<WordResult> words = converter.Convert("inactive");
        Assert.Single(words);
        Assert.True(words[0].Ok, words[0].Error?.ToString());
        Assert.Equal("いんあくてぃぶ", words[0].HiraganaString);
    }

    // Not in C++: parse errors.
    [Theory]
    [InlineData("|a|1.0")]
    [InlineData("a")]
    [InlineData("a||1.0")]
    [InlineData("a|a")]
    [InlineData("a|a|x")]
    [InlineData("a|a|1.0|2")]
    public void ParseAlignmentWithProbabilitiesErrors(string alignment)
    {
        var e = Assert.Throws<StatusException>(void () => TrainAndEval.ParseAlignmentWithProbabilities(alignment));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }
}
