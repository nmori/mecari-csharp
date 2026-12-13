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


// Not in C++: the suffix word verbalizer data embedded in the released models
// (model → lattice_populator → japanese_lattice_populator.fbs
// `suffix_word_verbalizer` → suffix_word_verbalizer.fbs).

using System.Text;
using Google.FlatBuffers;
using Mecari.CounterSuffix;
using Mecari.Deps.Testing;
using Mecari.Tests.Testing;
using Fb = global::mecari.counter_suffix;
using JapaneseAnalyzerBaseData = global::mecari.JapaneseAnalyzerBaseData;
using JapaneseLatticePopulatorData = global::mecari.JapaneseLatticePopulatorData;
using RulesProto = Mecari.CounterSuffix.Fbsproto;

namespace Mecari.Tests.CounterSuffix;

public class SuffixWordVerbalizerModelTest
{
    // Returns the suffix word verbalizer data of the given released model, or
    // skips the test.
    internal static Fb.SuffixWordVerbalizerData LoadModelData(string modelName)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] model = path.EndsWith(".xz", StringComparison.Ordinal)
            ? Xz.XzDecompress(File.ReadAllBytes(path))
            : File.ReadAllBytes(path);
        // All model root tables have the lattice populator data as their first field.
        JapaneseAnalyzerBaseData root = JapaneseAnalyzerBaseData.GetRootAsJapaneseAnalyzerBaseData(new ByteBuffer(model));
        ArraySegment<byte> populatorBytes = root.GetLatticePopulatorBytes()!.Value;
        JapaneseLatticePopulatorData populator = JapaneseLatticePopulatorData.GetRootAsJapaneseLatticePopulatorData(
            new ByteBuffer(populatorBytes.Array!, populatorBytes.Offset));
        Fb.SuffixWordVerbalizerData? data = populator.GetSuffixWordVerbalizerAsSuffixWordVerbalizerData();
        Assert.NotNull(data);
        return data.Value;
    }

    [Theory]
    [InlineData("mecari_prons.bin.xz", "ー")]
    [InlineData("mecari_readings.bin.xz", "う")]
    public void Verbalize(string modelName, string longVowel)
    {
        var verbalizer = new SuffixWordVerbalizer(LoadModelData(modelName));
        verbalizer.CheckStatus();

        Assert.True(verbalizer.IsCounterSuffix("本"u8, "ほん"u8));
        Assert.Equal((true, "はっ", "ぽん"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "8", "本", "はち", "ほん"));
        Assert.Equal((true, "いっ", "ぽん"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "1", "本", "いち", "ほん"));
        Assert.Equal((true, "さん", "ぼん"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "3", "本", "さん", "ほん"));
        Assert.Equal((false, "に", "ほん"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "2", "本", "に", "ほん"));
        Assert.Equal((true, "じゅっ", "ぷん"),
                     SuffixWordVerbalizerTest.Verbalize(verbalizer, "10", "分", "じゅ" + longVowel, "ふん"));
        Assert.Equal((true, "ろっ", "かい"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "6", "回", "ろく", "かい"));
        Assert.Equal((true, "よ", "えん"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "4", "円", "よん", "えん"));
        Assert.Equal((true, "ふつ", "か"), SuffixWordVerbalizerTest.Verbalize(verbalizer, "2", "日", "に", "にち"));

        var diagnostics = new StringBuilder();
        Assert.True(verbalizer.Verbalize("8"u8, "本"u8, "はち"u8, "ほん"u8, 0, ""u8, out _, out _, diagnostics));
        Assert.Contains("  counter: ほん -> ぽん", diagnostics.ToString());
    }

    // The rules embedded in the model equal the rules built from the
    // repository's textproto (compared through the object API, which
    // normalizes the buffer layout).
    [Theory]
    [InlineData("mecari_prons.bin.xz", PronType.Prons)]
    [InlineData("mecari_readings.bin.xz", PronType.Readings)]
    [InlineData("mecari_tenji.bin.xz", PronType.Tenji)]
    public void RulesMatchRepository(string modelName, PronType pronType)
    {
        Fb.SuffixWordVerbalizerData modelData = LoadModelData(modelName);

        var rules = Filesystem.GetTextProto<RulesProto.SuffixWordVerbalizerRules>(
            RepoPaths.Resolve("mecari/counter_suffix/suffix_word_verbalizer_rules.textproto"));
        var fbb = new FlatBufferBuilder(1024);
        fbb.Finish(SuffixWordVerbalizerRulesProtoToFb.ToFlatBuffer(fbb, rules, pronType).Value);
        var built = Fb.SuffixWordVerbalizerRules.GetRootAsSuffixWordVerbalizerRules(
            new ByteBuffer(fbb.SizedByteArray()));

        Assert.Equal(Repack(modelData.VerbalizerRules!.Value.UnPack()), Repack(built.UnPack()));
    }

    private static byte[] Repack(Fb.SuffixWordVerbalizerRulesT rules)
    {
        var fbb = new FlatBufferBuilder(1024);
        fbb.Finish(Fb.SuffixWordVerbalizerRules.Pack(fbb, rules).Value);
        return fbb.SizedByteArray();
    }
}
