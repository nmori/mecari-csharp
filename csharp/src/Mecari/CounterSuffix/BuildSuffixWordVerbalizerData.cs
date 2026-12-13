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


// C# port of the logic of
// mecari/counter_suffix/build_suffix_word_verbalizer_data_main.cc
// (`Run()`), as a library. The command-line wrapper lives (when ported) in
// Mecari.Cli; its absl flags map 1:1 to the properties of
// `BuildSuffixWordVerbalizerDataOptions`.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.PronConverter;
using Fb = global::mecari.counter_suffix;
using RulesProto = Mecari.CounterSuffix.Fbsproto;

namespace Mecari.CounterSuffix;

/// <summary>The flags of build_suffix_word_verbalizer_data_main.cc.</summary>
public sealed class BuildSuffixWordVerbalizerDataOptions
{
    // --dictionary: Unidic dictionary *.lex file.
    public string Dictionary { get; init; } = "";

    // --pron_aligner_data_path: Path to pronunciation aligner data FlatBuffer file.
    public string PronAlignerDataPath { get; init; } = "";

    // --mozc_readings_dictionary_dir: mozc dictionary directory which contains
    // id.def and dictionary*.txt.
    public string MozcReadingsDictionaryDir { get; init; } = "";

    // --mozc_prons_dictionary_dir: mozc TTS dictionary directory which contains
    // id.def and dictionary*.txt.
    public string MozcPronsDictionaryDir { get; init; } = "";

    // --suffix_word_verbalizer_rules_path: Path to the rules for number and
    // counter suffix sandhi (SuffixWordVerbalizerRules textproto).
    public string SuffixWordVerbalizerRulesPath { get; init; } =
        "mecari/counter_suffix/suffix_word_verbalizer_rules.textproto";

    // --additional_counter_suffixes_path: Path to an LTSV with additional
    // counter suffixes.
    public string AdditionalCounterSuffixesPath { get; init; } = "mecari/counter_suffix/ja_counter_suffixes.ltsv";

    // --output: Output flatbuffer.
    public string Output { get; init; } = "/tmp/suffix_word_data.bin";

    // --output_map_text: Print the suffix map to this path (for debugging).
    public string OutputMapText { get; init; } = "";

    // --pron_type: Pronunciation type: prons, readings, or tenji.
    public PronType PronType { get; init; } = PronType.Prons;
}

public static class BuildSuffixWordVerbalizerData
{
    /// <summary>
    /// Builds the <c>SuffixWordVerbalizerData</c> flatbuffer from the inputs named
    /// by <paramref name="options"/> (<c>Output</c> and <c>OutputMapText</c> are
    /// ignored). Returns the finished buffer and the map builder (for
    /// <see cref="SuffixWordMapBuilder.Print"/>).
    /// </summary>
    public static byte[] Build(BuildSuffixWordVerbalizerDataOptions options, out SuffixWordMapBuilder mapBuilder)
    {
        RulesProto.SuffixWordVerbalizerRules rulesProto =
            Filesystem.GetTextProto<RulesProto.SuffixWordVerbalizerRules>(options.SuffixWordVerbalizerRulesPath);

        PronType pronType = options.PronType;
        OwnedPronAlignerData? pronAlignerData = null;
        if (options.Dictionary.Length != 0 && pronType != PronType.Readings)
        {
            string pronAlignerDataPath = options.PronAlignerDataPath;
            if (pronAlignerDataPath.Length == 0)
            {
                throw Status.InvalidArgument(
                    "--pron_aligner_data_path is required when --dictionary is set and --pron_type is not readings");
            }
            pronAlignerData = PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(pronAlignerDataPath);
        }
        var suffixWordMapBuilder = new SuffixWordMapBuilder(pronType, pronAlignerData?.Data);
        switch (pronType)
        {
            case PronType.Prons:
                if (options.MozcPronsDictionaryDir.Length != 0)
                {
                    suffixWordMapBuilder.LoadMozc(options.MozcPronsDictionaryDir);
                }
                break;
            case PronType.Readings:
                if (options.MozcReadingsDictionaryDir.Length != 0)
                {
                    suffixWordMapBuilder.LoadMozc(options.MozcReadingsDictionaryDir);
                }
                break;
            case PronType.Tenji:
                if (options.MozcReadingsDictionaryDir.Length != 0 && options.MozcPronsDictionaryDir.Length != 0)
                {
                    suffixWordMapBuilder.LoadMozcForTenji(options.MozcReadingsDictionaryDir,
                                                          options.MozcPronsDictionaryDir);
                }
                break;
        }
        if (options.Dictionary.Length != 0)
        {
            suffixWordMapBuilder.LoadUniDic(options.Dictionary);
        }
        if (options.AdditionalCounterSuffixesPath.Length != 0)
        {
            suffixWordMapBuilder.LoadManual(options.AdditionalCounterSuffixesPath);
        }

        var fbb = new FlatBufferBuilder(1024);
        Offset<Fb.SuffixWordMapData> fbMap = suffixWordMapBuilder.BuildFlatBuffer(fbb);
        Offset<Fb.SuffixWordVerbalizerRules> fbRules =
            SuffixWordVerbalizerRulesProtoToFb.ToFlatBuffer(fbb, rulesProto, pronType);
        fbb.Finish(Fb.SuffixWordVerbalizerData.CreateSuffixWordVerbalizerData(fbb, fbMap, fbRules).Value);
        mapBuilder = suffixWordMapBuilder;
        return fbb.SizedByteArray();
    }

    /// <summary>C++ <c>Run()</c>: builds the data and writes the output files.</summary>
    public static void Run(BuildSuffixWordVerbalizerDataOptions options)
    {
        byte[] data = Build(options, out SuffixWordMapBuilder suffixWordMapBuilder);

        // Write flatbuffer
        Filesystem.SetContents(options.Output, data);

        // Write the map as text (for debugging)
        string outputTextPath = options.OutputMapText;
        if (outputTextPath.Length != 0)
        {
            using WritableFile outFile = Filesystem.NewWritableFileAsStatusOr(outputTextPath, isBinary: true);
            suffixWordMapBuilder.Print(outFile);
        }
    }
}
