# Mecari for C# (.NET 10)

A C# port of [Mecari](https://github.com/google/mecari), the Japanese
pronunciation and pitch-accent predictor. It runs on .NET 10 with no native code apart from the ICU
library that ships with the OS. It reads the released Mecari models as they
are, and the training and tooling pipeline is ported too.

## Layout

| Path | Contents |
|---|---|
| `src/Mecari` | The analyzers, lattice populator, feature extractors, trainer, importers and tools (`mecari/` in C++) |
| `src/Subako.Nlp` | Port of the Subako NLP library: lattice, structured perceptron, hamlex lexicon, text matchers |
| `src/Mecari.Deps` | Ports and wrappers of third-party C++ dependencies: farmhash, xxhash, Elias-Fano, marisa-trie, ICU, an RE2 facade, CSV, abseil status |
| `src/Mecari.Cli` | `mecari-cli`, one subcommand per C++ binary |
| `src/Mecari.MeCabCompat` | MeCab-compatible API (`MeCabTagger`, SWIG-style `Tagger`, `mecab_*` functions, namespace `MeCab`) for switching MeCab code to Mecari; see its README |
| `sample/Mecari.Sample.Wpf` | Sample Windows GUI (WPF) that shows readings and pitch accents as you type, like the official web demo (`dotnet run --project sample/Mecari.Sample.Wpf`) |
| `tests/*` | xUnit v3 tests: the ported C++ tests, plus model-backed and CLI tests |
| `schemas/` | Vendored Subako `.fbs` / `.proto` files used by the build |
| `tools/gen-flatbuffers.sh` | Regenerates the committed FlatBuffers C# code (flatc 25.2.10) |
| `PORTING.md` | The conventions the port follows |
| `PORTING-NOTES.md` | Per-area API notes and the known deviations from C++ |

## Build and test

You need the .NET 10 SDK (pinned in `global.json`). The build and the tests
read the upstream C++ sources (`.proto` files, data tables, test data) from the
`origin/` git submodule, so fetch it first:

```sh
git submodule update --init      # or clone with --recurse-submodules
```

`MECARI_REPO_ROOT` overrides the location of the upstream tree. Then run these
from `csharp/`:

```sh
dotnet build Mecari.slnx
dotnet test --project tests/Mecari.Tests      # also Mecari.Deps.Tests, Subako.Nlp.Tests, Mecari.Cli.Tests
```

Model-backed tests use the released models from `csharp/.models/`, or from
the directory in `MECARI_MODELS_DIR` if it is set. They skip when the model
files are missing. Download the files from the upstream
[Mecari Releases](https://github.com/google/mecari/releases) into
that directory, keeping their names:

- `mecari_readings.bin.xz`
- `mecari_readings_pitch.bin.xz`
- `mecari_prons.bin.xz`
- `mecari_prons_pitch.bin.xz`
- `mecari_tenji.bin.xz`
- `mecari_foreign_to_kana.bin`
- `mecari_pron_aligner.bin`

## Command line

```sh
echo 東京都に行きました。 | dotnet run --project src/Mecari.Cli -- mecari_analyze --model=.models/mecari_prons_pitch.bin.xz
# 東京(^とーきょ!ー)都(と)に(に)行き(^いき)まし(ま!し)た(た)。{sil-m}
```

Each subcommand takes the same absl-style flags as the C++ binary of the same
name: `--name=value`, `--name value`, `--bool` / `--nobool`, `--flagfile=f`
and `--help`. Run `mecari-cli --help` for the full list. The subcommands are:

- Analysis and training: `mecari_analyze`, `mecari_evaluate`,
  `mecari_train`, `japanese_build_base_model`.
- Model tools: `prune_model_weights`, `quantize_model`.
- Corpus tools: `find_annotation_inserted`, `fixup_corpus_prons`,
  `make_diff_corpus`, `split_ltsv_corpus_train_test`.
- Dictionary importers: `import_unidic`, `import_mozc_dic`,
  `convert_mozc_dic`, `make_mecab_unidic_model`,
  `make_mozc_compound_counterexamples`, `resegment_corpus`.
- Data builders: `build_suffix_word_verbalizer_data`,
  `build_japanese_monetary_data`, `build_time_zone_data`.
- Foreign-to-kana tools: `align_training_data`, `train_and_eval`,
  `analyze_features`, `debug_lattice`, `extract_invalid_pairs`,
  `build_short_string_prefix_map_data`.
- `oracle_json`: not in C++. It writes the web demo's JSON for each input
  line (see below).

## Library use

```csharp
using Mecari;

var mecari = MecariAnalyzer.LoadFromFile("mecari_prons_pitch.bin.xz");
AnnotatedSentence s = mecari.Analyze("東京都に行きました。");
foreach (Token t in s.Tokens)
    Console.WriteLine($"{t.Surface}\t{string.Join("|", t.PronParts.Select(p => p.Pron))}");
```

A loaded analyzer is thread-safe, so `Analyze` can be called from many threads
at once. For lower-level access, `JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer`
picks the analyzer type from the model's header. `Mecari.WebDemo` gives the
same token, pronunciation and accent view as the official web demo.

## Compatibility with C++

The goal is identical output to C++ on the released models:

- **Hashes and binary formats are bit-exact.** farmhash, xxhash, marisa-trie,
  Elias-Fano, hamlex and feature-key generation all match. Rebuilding the
  `mecari_readings` lexicon from the model gives byte-identical bytes.
- **Training is deterministic.** Training the same model twice gives
  byte-identical output.
- **Golden comparison test.** `tests/Mecari.Tests/WebDemo/OracleComparisonTests.cs`
  compares the C# output with the official web demo (C++ compiled to WASM) on
  `TestData/Oracle/sentences.txt`. Use `.oracle/oracle.js` to produce the
  golden `TestData/Oracle/<model>.jsonl` files; it needs the web demo build in
  `.oracle/web/`. The test skips until those files exist.

Known differences from C++ are listed in `PORTING-NOTES.md`. The main ones:

- C# uses the operating system's ICU; Windows ships ICU 72, while C++ uses
  ICU 78. This affects normalization and transliteration of rare characters.
- Regular expressions run on .NET Regex through an RE2-syntax facade.
- Where C++ iterates hash containers in unspecified order, C# uses insertion
  order.
- `Filesystem.Match` is a no-glob stub, as in C++.
