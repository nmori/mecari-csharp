# Porting notes: ported libraries and how to use them

Companion to PORTING.md. Short pointers to the already-ported building blocks
and the non-obvious ways their C# APIs differ from C++. Read the source for
details; this file only lists what bites.

## Mecari.Deps

* **Farmhash** `FarmhashMk.Hash32`, `FarmhashNa.Hash64/HashLen16`;
  **XxHash** `XxHashUtil.Hash32` (XXH32 seed 0), `Hash3_64` (cast to uint for
  XXHASH3_32).
* **EliasFano** `Decoder.Make(ReadOnlyMemory<byte>)` (zero-copy, thread-safe),
  `ForwardDecoder`, `Encoder2` (byte-identical to C++).
* **Marisa** `Trie.Map(ReadOnlyMemory<byte>)` zero-copy; pass a reusable
  `Agent` per thread. `SetQuery(ReadOnlySpan<byte>)` copies;
  `SetQuery(ReadOnlyMemory<byte>)` does not. Builder output is byte-identical.
* **Icu** system ICU via P/Invoke (Windows `icu.dll` is ICU 72 / Unicode 15.1
  on the dev machine; C++ used ICU 78). `UChar`, `UScript`, `UCaseMap`,
  `Normalizer2.Nfc/Nfkc/...`, `UnicodeSet`, `Transliterator` (thread-safe
  pool), `CharacterBreakIterator`. Enum values equal ICU's.
* **Re2** `Re2Regex` (RE2 syntax parsed and translated to .NET; UTF-8 byte
  offsets). `FullMatch/PartialMatch/Consume/FindAndConsume/Replace/
  GlobalReplace/Extract` take `Re2Arg<T>` captures. `LongestMatch` and `\C`
  unsupported. Matching is backtracking (not linear time).
* **Csv** `CsvParser.ParseLine`, `CsvParser` over an `IByteSource`.

## Subako.Nlp

* **Unicode** `Utf8Decode`, `Utf8Encode`, `Utf8CodePointIterator`
  (ref struct), `IcuEdits` (exact icu::Edits port), `Utf8Normalize`,
  `Utf8CaseFolding`, `UnicodeString`/`UnicodeStringSlice` (code-point indexed
  view over UTF-8), `ProseWhitespace`, `Re2TrackedRewrite`.
* **Debugging** (C++ `subako_nlp/debug`) `Table`.
* **Textproto** `TextprotoParse.ParseProtoTextFormat<T>(text)`,
  `TextprotoPrint.Utf8TextProto(msg)` (byte-identical to C++ printer).
  **Testing.ProtoAssert** `EqualsProto(textproto, actual)`, `Partially`,
  `IgnoringRepeatedFieldOrdering`, `Approximately`, `ProtoComparison` chain.
* **Flatbuffers** `FlatbuffersBuild.*`, `FbVector.AsSpan<T>(t.GetXBytes(),
  t.XLength)` — always use it for non-byte vectors (flatc C# bug).
* **Mallocator** `MAllocator`/`MAllocatorOf<T>`/`FreeList<T>` (pools; `ref T
  New()`); `char` allocators become `byte`.
* **IntEncoding** varints, uint32 arrays with sentinel bit,
  `VarintUint8Splitter`.
* **StructuredPerceptron** `FeatureIndexer.New(FeatureIndexerData)` (zero-alloc
  `Id`, `Dot`), `Fingerprint32Mixer` (mutable struct), feature vectors
  (`SparseIndexedFloatFeatureVector`, `DenseFloatFeatureVector`),
  `ConcurrentFeatureCollector`, `MutableFeatureIndexer`, `Trainer.OnlineTrainer`
  + `ArowFobosOptimizer`, `Quantization`, `PruneWeightsUtil`. Constructors
  store errors like C++ (`CheckStatus()`); `Make`/`New` factories throw.
  Proto `Metric` comparison operators are `MetricUtil.Less/Equal/...`.
* **Hamlex** `EntryListTrie<TFieldsDecoder, TValue>.From(fb, decoder)`;
  field IDs are constructor arguments (`new FieldsDecoder<D0,V0,D1,V1>(id0,
  d0, id1, d1)`); values are `FieldValue<...>` (`Is0/TryGet0/Get1`).
  `TryGetValue(key, out list, agent)`, `PrefixSearch(query, agent)`,
  `PredictiveSearch`. Decoders are structs over `ref ReadOnlyMemory<byte>`.
  Builders: `TrieBuilder.BuildWithSmallestsOptions`,
  `EntryListTrieBuilder.Create(...)`, `ShrunkArrayBuilder`. gloop ShrunkArray
  lives in `Hamlex/ShrunkArray.cs`.
* **TextMatchers** (`using static Subako.Nlp.TextMatchers.TextMatcher;`)
  struct combinators `Seq/AnyOf/AllOf/Opt/Star/Plus/Repeat/RepeatN/AtLeast/
  Not/Peek/Eq/CodePointIs/HasScript/IsInBlock/...`. **Positions are code-point
  indices over `UnicodeString(Slice)`**, as in C++. Store `static const auto`
  matchers either as `static readonly ITextMatcher` (one interface call) or via
  a file-level `using XMatcher = SeqT<...>;` alias for full inlining.
  Matchers are copied by value: stateful predicates (e.g. `CaptureCategory`)
  must keep their state in a reference type. `Not(m)` consumes;
  `Peek(Not(m))` does not. Keep `Eq(string)` matchers in static fields (they
  encode once). Write lambdas as `(int c) => ...` to avoid overload ambiguity.
* **TextLattice** (design comment at the top of
  `src/Subako.Nlp/TextLattice/TextLattice.cs`). **Positions are code-point
  indices** (as in C++); `node.Surface` is the UTF-8 slice,
  `node.SurfaceUtf8Offset` its byte offset, `lattice.Text` (`UnicodeString`)
  maps code points <-> bytes. Nodes: `TextLatticeNode` ->
  `TextLatticeViterbiDecoderNodeData` (`BacktraceScore`, `Prev`) -> your node
  (public parameterless ctor; override `Clear()` calling base). C++ CRTP hooks
  are virtuals (`Insert`, `CloneNode`, `SetText`, `ClearData`, `IsNodeAllowed`,
  ...). Lattices: `TextLattice<TNode>`, `TextLatticeWithPrevConstraints<TNode>`,
  abstract `TextLatticeWithCustomEdgeConstraint<TNode>` (`HasCustomEdge`).
  Nodes come from an `MAllocator` (Reuse mode recycles on `SetText`).
  Viterbi: `TextLatticeViterbiDecoder<TNode>` with a struct
  `ITextLatticeScorer<TNode>` for hot scorers (inlined), `NBest`,
  `DecodeWithPathConstraint`, `DecodeWithConstrainedSearch`. N-best tie order
  follows libc++ `priority_queue`. Paths: `TextLatticePathsRange<TNode>`.
  Viz: `LatticeViz.LatticeToVizJson(lattice, bestPath, options)`.

## Mecari (base utilities, already ported)

* Root helpers: `Util`, `Text`/`TextSlice` (**global using aliases** declared in
  `src/Mecari/Text.cs` and `tests/Mecari.Tests/GlobalUsings.cs`), `Span`
  (struct `BeginWs/Begin/End`), `EvaluationTimer` (C++ `Timer`), `Filesystem`
  (`NewReadableFile/NewWritableFile`, `GetContents/GetBinaryContents/
  SetContents`, `GetTextProto<T>`), `Ltsv`, `ProtoUtil`, `Xz`
  (`XzDecompress`, `OpenDecompressStream`), `CorpusFormatFlag`,
  `JapaneseMoras` (`MoraIterator` ref struct, `SplitIntoMoras`,
  `LengthInMora`), `JapaneseUtil` (`ToHiragana/ToKatakana`, `IsKana`,
  `IsKanji`, `ValidatePron`, ...), `InputNormalization`
  (`NormalizeText/ApplyRewrites/NormalizeAndRewrite` with `IcuEdits`),
  `CodePointDistances`, `SubstringDistances`, `SpecialProns`, `PronType`/
  `PronTypes`, `PronAndLexAccent(s)`, `AnalyzerDiagnostics`,
  `BaseAnalyzer<TLattice,TNode>` (+ provisional `IAnalyzerLattice`; the
  lattice porter may reshape it), `CorpusToLtsv`, `Detokenizer`,
  `JapanesePopulatorResourcesFlags` (static settable properties),
  `Internal.AbslStrings` (`StrReplaceAll` with absl semantics, `CHexEscape`).
* `CharCategory`: `CharCategories.GetCharacterCategoryAsChar(cp)` (BMP table
  built lazily at runtime from ICU), `JapaneseCharacterCategories`.
* `Mcorpus` (`CstParse`, `CstPrint`), `Corpus` (`ConcatenateCorporaUtil`,
  `MergeConsecutiveLiteralTokensUtil`, `SentenceHasAccentsUtil`).
* Errors: C++ `status()` accessors became `CheckStatus()`/`CheckOk()` + an
  `Error` property.
* Deferred from the base wave: `:io` (needs mcorpus format, pitch accent
  annotation parser, pron_converter). (`japanese_nodes_to_sentence` and
  `IsSilNode` are now ported, see the node/lattice section.)
* Test helpers (`tests/Mecari.Tests/Testing`, namespace
  `Mecari.Tests.Testing`): `ParseTextProto.ParseTextProtoOrDie<T>`,
  `RunfilesDir.GetDataDependencyFilepath`, `CorpusTesting`, `Tokens.ToToken`.

## Mecari pitch_accent basics (ported)

* `Mecari.PitchAccent`: `JapaneseAccentLabel` (2-byte record struct) +
  `JapaneseAccentLabels` encode/decode helpers; `JapaneseAccentState` (1-byte
  struct, `default` = Null, `Id` = C++ encoding); `AccentLabel` (class,
  `IClearable`, pooled with `MAllocatorOf<AccentLabel>`; feature vectors are
  `ArraySegment<IndexedFloatFeature>`, a default segment = C++ null span =
  disallowed); `JapaneseSubNodeAccentLabelData` (struct to embed in nodes);
  `JapaneseAllowedAccentLabels`; `JapanesePitchAccentAnnotationParser`;
  `JapaneseCorpusPitchAccent`; `JapaneseLinearAccentDiagnostics`;
  `JapaneseAccentFeatureExtractorDataManip`.
* `Mecari.JapaneseMcorpusFormat` (`ParseMcorpus`, `SerializeMcorpus[Line]`),
  `Mecari.Corpus.FixJaSentenceAccents`.
* Deferred: `japanese_analyzer_with_linear_accent_scorer` (the analyzer
  class; its trellis is ported, see below), `pitch_accent/train`.

## Mecari pron_converter / fuzzy_pron / output_annotation (ported)

* `Mecari.PronConverter`: `PronAlignerDataFileLoader.LoadPronAlignerDataFromFile`
  → `OwnedPronAlignerData` (`.Data` = `PronAlignerData`); `PronAligner`
  (+ static `GetPronAlignment`, `GetRobustPronAlignment`,
  `GetAlignmentCost`); `PronExceptions`; `JapanesePronConverter.ToPron(...)`
  with `ToPronConversionOptions { Mode = ForHyojungoTts | ForTenji }`;
  `ConvertToTenjiReadingUtil`. Text slices are `ArraySegment<byte>` (positions
  compared via `Offset` within the same array).
* `Mecari.FuzzyPron.JapaneseFuzzyPronMatch` (`FuzzyPronMatch`, `FuzzyPronEq`,
  `FuzzyPronStartsWith`, `IsFuzzyPronPrefix`).
* `Mecari.OutputAnnotation.NonTrivialSpans`
  (`AlignPronunciationAndDetectTrivialSpans`, configs) — for the web demo core.
* `Mecari.ForeignScript.RomajiToHiraganaPron.Convert`.
* `fuzzy_pron/fuzzy_token_to_node_aligner`: ported (see the populator section).
* Deferred: `pron_converter/mecari_pron_converter.h` (analyzer template).

## Mecari lexicon / mecab_mozc (ported)

* `Mecari.Lexicon.HamlexJapaneseLexicon.From(ArraySegment<byte>)` (populator's
  dictionary bytes, zero-copy). Hot path with one
  `HamlexJapaneseLexicon.Agent` per thread:
  `foreach (var m in lexicon.PrefixSearch(utf8, agent)) foreach (var e in
  m.Entries) foreach (var part in e.Pronunciation) ...` (`e.Tags`,
  `e.MecabContextInfo`, `part.CopyPronTo`, `part.GetAccent(i)`); exact match
  `lexicon.Lookup(utf8, agent)`. Agent results are views valid until the agent
  is reused. See `tests/Mecari.Tests/Lexicon/JapaneseLexiconModelTests.cs`
  `LoadModelLexicon` for the model → lattice_populator → dictionary chain.
* Builders: `JapaneseDictionaryBuilder.Build`, `JapaneseLexiconBuilder`,
  `JapaneseLexiconNormalizer`, `DictionaryPrune.RemoveUnnecessaryVocab`,
  `JapaneseDictionaryPrune.DictionaryPruneForTenji`.
* `Mecari.MecabMozc.TransitionMatrix` (`GetScore<TNode>` where
  `TNode : IMecabContextNode` — `JapaneseNodeMecab` must implement it),
  `TransitionMatrixBuildFromMecab`.
* `CaseFoldDictionary`, `japanese_dictionary_extract_lseq`,
  `JapaneseDictionaryPrune.DictionaryPrune` and `mozc_input_format` are now
  ported (see the populator section). Deferred: mecab analyzer.

## Mecari semiotic (ported, verbalization only)

* Namespace `Mecari.Semiotic`; UTF-8 `ReadOnlySpan<byte>` inputs, results
  `List<PronAndLexAccent>`, errors `StatusException`. Enum members keep C++
  ALL_CAPS names.
* `JapaneseNumberVerbalization` (cardinal/decimal parse+verbalize, digit
  helpers, pron constants), `JapaneseNumberFactorization`,
  `DigitsExtensions` (C++ `Digits` = `List<byte>`),
  `JapaneseDateVerbalization`, `JapaneseTimeVerbalization`,
  `JapaneseFractionVerbalization.VerbalizeFraction(FromDigits)`,
  `JapaneseRatioVerbalization.VerbalizeRatio(FromDigits)`,
  `VerbalizeBasePrefixed{Binary,Octal,Hexadecimal}Digits`,
  `JapaneseMonetaryVerbalization`, `JapaneseAsciiVerbalization`,
  `VulgarFractionData`, `JapaneseSemioticType` +
  `JapaneseSemioticTypes.{JapaneseSemioticTypeString,JapaneseTokenToNodeSemioticType}`.
* Data: `JapaneseMonetaryData.Default`, `TimeZoneData.DefaultJaJp` — built
  lazily at runtime from embedded sources (classes live directly in
  `Mecari.Semiotic`).
* `JapaneseNumericSpans.FindNumericSpans(...)` → `NumericSpan`;
  `UrlMatcher.FindUrls(Text)` → `UrlSpan`.
* Test helper `tests/Mecari.Tests/Semiotic/Testing/ReadingsMatcher.cs`.
* Deviations: CRLF stripped in resource reader; `AddSymbolCaseVariants`
  insertion order. (Builder `ValidatePron` now runs, via the pitch accent
  annotation parser.)
* Populators: see "Mecari semiotic populators" below.

## Mecari foreign_script (ported)

* `Mecari.ForeignScript.JapaneseTransliterator.Build(ForeignToKanaModelData)` /
  `.BuildWithoutData()` — `IDisposable` (owns ICU transliterators).
  `Transliterate(ReadOnlySpan<byte> surface, AnalyzerDiagnostics?)` →
  `List<(byte[] Pron, byte Accent)>`. Lattice-node overload:
  `Transliterate(lattice, node, diagnostics)` (throws) / `TryTransliterate`
  (returns false; C++ callers test `.ok()`).
* `ForeignToKanaConverter.Create(ReadOnlyMemory<byte> | ForeignToKanaModelData?)`,
  `.Convert(...)` → `List<WordResult>`; `IcuTransliteratorToLatin`,
  `RomajiToKana`, `HiraganaToRomaji`, `ShortStringPrefixMap`(+Builder),
  `G2PVocabulary`(+Builder), `G2PLattice`, `G2PFeatureExtractor`.
* Tools (library `Options` + `Run`, for future CLI) in
  `Mecari.ForeignScript.ForeignToKana.Tools`: `AlignTrainingData`,
  `TrainAndEvalTool`, `AnalyzeFeatures`, `DebugLattice`, `ExtractInvalidPairs`;
  `BuildShortStringPrefixMapData` in `...ForeignToKana`; `EMAligner`.
* `Mecari.Deps.Icu.Transliterator` is `IDisposable`; its finalizer is safe
  (pool is a locked `Stack`), but prefer disposing.
* Deviations: CR stripped from embedded data; `PruneWeights` arg evaluation
  left-to-right; benchmark not ported.
## Mecari counter_suffix (ported)

* Namespace `Mecari.CounterSuffix`; fbs types via
  `using Fb = global::mecari.counter_suffix;`, protos in
  `Mecari.CounterSuffix.Fbsproto` (alias it, e.g. `RulesProto`; the alias
  name `Pb` clashes with a global namespace).
* `SuffixWordVerbalizer(Fb.SuffixWordVerbalizerData?)` (+ `Error`,
  `CheckStatus()`); from a model: `populator.
  GetSuffixWordVerbalizerAsSuffixWordVerbalizerData()` (see
  `tests/Mecari.Tests/CounterSuffix/SuffixWordVerbalizerModelTests.cs`).
  `Verbalize(number, suffix, numberReadingLastWord, suffixReading,
  numDecimalFractionDigits, codePointBefore, out byte[] outNum, out byte[]
  outSuf, StringBuilder? diagnostics)` (all inputs `ReadOnlySpan<byte>`), an
  in-place `ref byte[]` overload, `IsCounterSuffix`,
  `TryGetCounterSuffixType(..., out ReadOnlySpan<byte> type)` (C++
  `GetCounterSuffixType`, `std::nullopt` → false),
  `SuffixWordVerbalizer.Internal.RewriteSuffixReading`.
* Flatbuffers key lookups are hand-written bytewise binary searches: the flatc
  C# `XByKey`/`CreateSortedVectorOf*` compare with culture-sensitive
  `string.CompareTo` — never use them.
* `SuffixWordVerbalizerRulesUtil` (`GetGeneralCounterCategory`, `ApplyRule`,
  `ApplyExceptionRule`); `NumberSuffixEuphony` / `CounterSuffixChange` are
  `ref struct`s (views). `GetGeneralCounterCategory` uses unsigned code units
  (the C++ tests require `-funsigned-char` semantics).
* Builders: `SuffixWordVerbalizerRulesProtoToFb.ToFlatBuffer`,
  `SuffixWordMapBuilder` (strings; `LoadManual` strips CR),
  `BuildSuffixWordVerbalizerData.Build/Run` (library form of the `_main`;
  CLI: `mecari-cli build_suffix_word_verbalizer_data`). `Mecari.Importers.Import` is now complete (see the
  importers section).
* `JapaneseApplyNumberSuffix.ApplyNumberSuffix(verbalizer, pronType, lattice,
  List<string>? diagnostics)` (throws `StatusException`); helpers in
  `JapaneseApplyNumberSuffix.Internal`. C++ `StringAllocator` allocates from
  `lattice.MutableAllocator()` (deduplicated by content).
## Mecari nodes and lattices (ported)

Design comments at the top of `src/Mecari/BaseJapaneseNode.cs` and
`src/Mecari/BaseJapaneseLattice.cs`. Summary:

* **Sub-nodes** are structs: `IJapaneseSubNode` (`Pron`, `Spelling`:
  `ReadOnlyMemory<byte>` UTF-8 views; `LexAccentType`: `LexicalAccentTypes`
  bit mask, enumerates `byte`s) and `IJapaneseSubNodeWithAccent`
  (`OracleAccent`/`PredictedAccent`/`Accent`: `JapaneseAccentLabel?`,
  `SetOracleAccent`). `BaseJapaneseSubNode` (no accents),
  `JapaneseSubNodeWithAccentLabel` (`AccentLabel` ref, `AllocateAccentLabel`),
  `JapaneseSubNodeMecariPronOnly` / `JapaneseSubNodePopulatorOnly` /
  `MecabMozc.JapaneseSubNodeMecab` (inline oracle accent,
  `EncodedOracleAccent`). Generic code: `where TSubNode : struct,
  IJapaneseSubNode[WithAccent]` (JIT-specialized, no boxing).
* **Nodes** are pooled classes: `BaseJapaneseNode<TSubNode>` :
  `TextLatticeViterbiDecoderNodeData` (C++ `Base` param fixed). Fields
  `SubNodes` (`SubNodeList<TSubNode>`: `ref` indexer, `ref var s = ref
  list.Add()`, `foreach (ref var s in node.SubNodes)`), `Attribute`
  (`[Flags] JapaneseNodeAttribute`: C++ `Node::UNK_NODE` →
  `JapaneseNodeAttribute.UnkNode`), `TagsMask` (byte), `SemioticType`.
  `SetPron/SetProns/AddPron` (byte or `string` overloads, lex accents as
  `params ReadOnlySpan<byte>`), `PronsSize`, `PronsEq`, `ConcatPron`,
  `Has/Add/RemoveAttribute`, `HasTag`, `DebugString`. Concrete (sealed):
  `JapaneseNodeMecari` (+`Score` float, `FeatureVector`
  `ArraySegment<IndexedFloatFeature>`), `JapaneseNodeMecariPronOnly` (same),
  `JapaneseNodePopulatorOnly`, `MecabMozc.JapaneseNodeMecab` (`Score` short,
  `Lid`, `Rid`; implements `IMecabContextNode`). Interfaces for code that
  cannot name `TSubNode`: `IJapaneseNode`, `IJapaneseNodeLinearScore`.
  Free functions: `BaseJapaneseNodes.FindProns/PrintPron/
  GetJapaneseSubNodeSpellingOrPron`, `SpecialProns.IsSilNode`,
  `JapaneseNodeDebug`.
* **Lattices**: `BaseJapaneseLattice<TNode, TSubNode>` :
  `TextLatticeWithPrevConstraints<TNode>`, `IAnalyzerLattice`;
  `BaseJapaneseLatticeMecari<TNode, TSubNode>` (debug feature vectors
  `List<DebugFeature>`); concrete sealed `JapaneseLatticeMecari`,
  `JapaneseLatticeMecariPronOnly`, `JapaneseLatticePopulatorOnly`,
  `MecabMozc.JapaneseLatticeMecab` (each has `static CreateAllocator()` =
  C++ `...Allocator`; `BaseJapaneseLatticeAllocator.Create<TNode>(extra)`).
  Generic methods taking `BaseJapaneseLattice<TNode, TSubNode>` infer both
  type arguments from a concrete lattice. `SetText(bytes|string[, copyText,
  diagnostics])` also runs `JapaneseTextAnalysis.AnalyzeJapaneseText`
  (`lattice.TextAnalysis`). C++ `annotation_mismatch_allowed()` etc. are
  properties; `BoundaryConstraintType.BoundarySplit/...` is a top-level enum.
* `SubNodesIterators.MakeSubNodesRange/MakeReverseSubNodesRange/NextSubNode/
  PrevSubNode/MakeSpan` over `IReadOnlyList<BaseJapaneseNode<TSubNode>>` (a
  `List<JapaneseNodeMecari>` converts covariantly) or `ReadOnlyListSlice<>`;
  iterators are structs (`Increment/Decrement/Current` by ref, `==`).
* `PathConstraint` (static: `TokenHasConstraint`, `DecodeWithPathConstraintSearch`,
  `MatchPathConstraint`, ...), `SentencePathConstraint` (pron parts pre-encoded
  in `TokenInfo.PronParts`), `PathConstraintSearchState` (non-generic),
  `PathConstraintTransition<TNode, TSubNode>.Transition`.
* `JapaneseLatticeViz` (C++ `mecari::LatticeToVizJson`, defaults, tooltips,
  `IsNodeDisplayedAsAllowedForAlignmentFailure`); does not mutate the passed
  options. `JapaneseNodesToSentence.PopulateAnalyzerResult`.
* Subako change: `TextLatticeNode`/`TextLatticeViterbiDecoderNodeData` gained
  a test-only `(surface, surfaceUtf8Offset, begin, end)` constructor (C++
  derives the offset from the surface pointer).
* Test helpers: `Testing/Lattice.cs` (`LatticeTesting.GetNodes`),
  `Testing/PathConstraintTesting.cs` (`MatchesPathConstraint<TNode, TSubNode>`).
## Mecari pitch_accent feature extractor, trellis, trellis viz (ported)

* `Mecari.PitchAccent.JapaneseAccentFeatureExtractor` (not sealed; C++
  virtuals stay virtual): ctors `(Fbs.JapaneseAccentFeatureExtractorData data,
  SuffixWordVerbalizer?)` (owns a `FeatureIndexer`, builds the edge weight
  cache when `Config.Version >= LatestVersion` (2)) and `(BaseFeatureIndexer?,
  Fbs.JapaneseAccentFeatureExtractorConfig?, SuffixWordVerbalizer?)` (no
  cache). `PopulateAccentLabelFeatures(JapaneseLatticeMecari,
  IReadOnlyList<JapaneseNodeMecari>)` throws `StatusException`;
  `Indexer`, `Config` (nullable fb struct), `StatusError`/`CheckStatus()`
  (C++ `status()`), `SetFeatureIndexer`, `CollectOnly`, static
  `InitFeatureVectors(moras, beginRule, lattice, ref subnode)` (for the train
  analyzer), static generic `ExtractEdgeFeatures(in from, fromState, in to,
  toState, List<byte[]>)` (+ `SubNodesIterator` overload; C++ `EdgeFeatures`
  = `List<byte[]>`), `ScoreEdge(in from, fromMoras, fromState, in to,
  toMoras, toState)`. Context helpers `GetLeft/RightSurfaces`,
  `GetLeft/RightProns`, `GetLeft/RightSubnodeSpellings` take `N` as an
  argument and return `ReadOnlyMemory<byte>[]`.
* Feature keys are built as UTF-8 bytes exactly like C++ `absl::StrCat`
  (integers in decimal, `PL1:<byte length>` for the NM features, reverse
  iterator `Node` = base iterator's node for left spellings, the C++
  `size_t >= int` comparison in the question features is reproduced: a
  negative threshold never matches). The model test
  (`tests/.../PitchAccent/JapaneseAccentFeatureExtractorModelTests.cs`) loads
  `mecari_{readings,prons}_pitch.bin.xz` (MJLL `accent_scorer` nested
  flatbuffer + populator `suffix_word_verbalizer`) and finds composite keys
  (e.g. `AL:^0:SL2:sil_PL2:sil_SL1:sil_PL1:sil_S:東京_P:とうきょう_SR1:に_PR1:に`,
  `AL:^0:Q(か)-6_W:に_P:に`, edge `1:0`, `2/1:1/1`) in the model, and Viterbi
  decoding predicts 東京 ^0, に 0, 雨 ^1, が after.
* `AccentViterbiTrellisBuilder` (trellis part of
  japanese_analyzer_with_linear_accent_scorer.h):
  `BuildAccentViterbiTrellis(nodes, extractor, forViz = false,
  useOracleConstraints = true, applyMarginBonus = false, marginBonus = 0)` →
  `AccentViterbiTrellis` (`ColumnsSize`, `Columns`, `States`,
  `BestFinalStateIndex`); `AdvanceToNextLabeledSubnode`,
  `SkipSubnodesWithoutAccentLabel` (forward and reverse iterators). C++
  `template <bool kForViz>` is the `forViz` argument; the C++ viz/non-viz
  state and column types are merged (`AccentViterbiState`,
  `AccentTrellisColumn`; viz-only fields default, `IsAllowedFlag` is true in
  non-viz mode). Sub-node pointers are (node, sub-node index) pairs
  (`col.SubNode`, `FirstNull`, `LastNull` ref accessors). Nodes are
  `IReadOnlyList<BaseJapaneseNode<JapaneseSubNodeWithAccentLabel>>`.
* `AccentTrellisViz.AccentTrellisToVizJson(nodes, extractor)` returns the
  JSON string (`""` when there are no labeled sub-nodes); `%.2f` is
  `((double)f).ToString("F2", Invariant)`.
* For the analyzer porter: `PredictEachAccentWithMarkov` = build the trellis
  with `forViz: false`, walk `BestFinalStateIndex` / `BestPrevStateIndex`
  back over `MakeReverseSubNodesRange(nodes)` with
  `SkipSubnodesWithoutAccentLabel(ref reverseIt, reverseEnd)`, calling
  `AccentLabel.SetPredictedAccent(state.PhraseStart, state.Type)`,
  `Score = state.Score` and, in debug lattices,
  `PopulateDebugFeatureScores(extractor.Indexer!)`.
* Deviation: absl `StatusBuilder <<` annotation of `InitFeatureVectors`
  errors is rendered as `"<message>; \nin [<node>] (subnode <i>)"`.

## Mecari semiotic populators (ported)

* `Mecari.Semiotic.SemioticPopulator` (abstract: `AddOrUpdate(type, span,
  ReadOnlySpan<PronAndLexAccent>|List<...>)`, `Text`, `TextAnalysis`,
  `PronType`) and `SemioticLatticePopulator<TNode, TSubNode>` (`new(lattice,
  pronType)` or `SemioticLatticePopulator.Create(lattice, pronType)` to infer
  the node types; `MarkForDeletion`, `Finish`, `MutableLattice`).
  `BasePopulator` / `BaseLatticePopulator<TNode, TSubNode>` are the abstract
  bases (matchers, char categories, `AddOrUpdate` with a verbalization
  callback that rethrows with C++'s " in span ... (called from file:line)").
* Entry points (C++ free functions; `numericSpans` is
  `JapaneseNumericSpans.FindNumericSpans(...)`):
  `JapanesePopulateNumbers.PopulateNumbers(spans, SemioticLatticePopulator<,>)`,
  `JapanesePopulateFractions.PopulateFractions`, `JapanesePopulateRatios.
  PopulateRatios`, `JapanesePopulateBasePrefixedDigits.PopulateBasePrefixedDigits`,
  `JapanesePopulateDates.PopulateDates(spans, SemioticPopulator)`,
  `JapanesePopulateTimes.PopulateTimes(TimeZoneData?, spans, populator)`,
  `JapanesePopulateMoney.PopulateMoney(JapaneseMonetaryData, spans, populator)`.
  Same order/conditions as `JapaneseLatticePopulator::PopulateAfterDictionary`;
  then `populator.Finish()` and `ApplyNumberSuffix` in `PopulateFinal`.
* C++ `LOG(WARNING/ERROR)` on verbalization failures → `Console.Error`
  ("WARNING: ..."/"ERROR: ...").
* Deviations: `semiotic_spans_` (C++ `flat_hash_set`, unspecified order) is a
  `HashSet` enumerated in insertion order; `PronsEqIgnoreSegmentation`
  returns false where C++ would index an empty sub-node/part list (UB).
* Tests use `TimeZoneData.DefaultJaJp` / `JapaneseMonetaryData.Default` instead
  of the C++ genrule `.bin` outputs.

## Mecari feature extractor (ported)

* `Mecari.FeatureAdder` (readonly struct) + `FeatureKeyBuffer` (reusable UTF-8
  key builder: `Append(span)`, `AppendChar(byte)`, `AppendDecimal(long)`).
  Variadic C++ `Add(w, name, args...)` → fixed-arity span overloads (up to 4
  args, or one decimal `long`) producing `name:a0/a1/...`; `AddRaw(w, ...)`
  concatenates; mixed/long keys: `fa.StartKey().Append(...)...; fa.AddKey(w)`.
* `JapaneseFeatureExtractor(Fbs.JapaneseFeatureExtractorData)` (owns a
  `FeatureIndexer`) or `(BaseFeatureIndexer, Fbs.JapaneseFeatureExtractorConfig)`.
  C++ `status()` → `Error`/`CheckStatus()`; `Version`, `Indexer`,
  `CollectOnly` (property), `SetFeatureIndexer`. Per sentence:
  `var a = fe.AnalyzeLattice(lattice)`; per node:
  `fe.PopulateFeatureVector(a, lattice, node)` (generic over
  `BaseJapaneseLatticeMecari<TNode, TSubNode>` with
  `TNode : BaseJapaneseNode<TSubNode>, IJapaneseNodeLinearScore`; works for
  `JapaneseLatticeMecari` and `JapaneseLatticeMecariPronOnly`). It sets
  `node.FeatureVector` from `lattice.MutableAllocator().New<IndexedFloatFeature>(n)`
  (default segment when no feature) and, if `lattice.IsDebug`, fills
  `lattice.MutableDebugFeatureVector(node)`. Thread-safe; zero managed
  allocations per node (a `[ThreadStatic]` `TransientBuffer` holds the
  scratch buffers). `IJapaneseNodeLinearScore.Score`/`FeatureVector` now have
  setters. Test-visible: `PopulateDashFeatures`,
  `PopulateContextLetterFeatures` with a public `TransientBuffer` (`Dfvec`).
* **Bit-compat pitfall**: C++ `node->begin()/end()` are `uint32_t`, so the
  character n-gram loops compare unsigned — no BSS/BCS features for nodes
  with `begin < left_context_width`, no ESS/ECS for nodes ending at 1. The
  port reproduces it with explicit `uint` comparisons; watch for the same
  int/uint mixing elsewhere.
* `JapaneseFeatureExtractorDataManip.FromProto/Copy` (`Copy` of an absent
  trie writes an empty vector; C++ would dereference null).
* Model chain: MJL0/MJLL root → `JapaneseAnalyzerWithLinearNodeScorerData.
  GetNodeScorerBytes()` → `JapaneseFeatureExtractorData.GetRootAs...(new
  ByteBuffer(seg.Array, seg.Offset))` (see
  `tests/Mecari.Tests/JapaneseFeatureExtractorModelTests.cs`). All released
  models are version 3; ~28–35% of the keys extracted on a lexicon-populated
  test sentence exist in the models (random keys: ~0.1%). Many common
  features (e.g. `LRL`, 3-code-point `BSS`/`ESS`, `W:に`) are absent from the
  models (presumably zero weights pruned at training), so a miss alone is not
  evidence of a port bug.

## Mecari lattice populator + resources (ported)

* `JapaneseLatticePopulator<TNode, TSubNode>` (C++ template on `LatticeT`;
  works for `JapaneseLatticeMecari`, `...PronOnly`, `JapaneseLatticePopulatorOnly`,
  `MecabMozc.JapaneseLatticeMecab`, or any `BaseJapaneseLattice<,>`); create
  with `JapaneseLatticePopulator.Create(resources, lattice, diagnostics?)`
  (infers the type arguments). Per-analysis object (thread-compatible, owns a
  `HamlexJapaneseLexicon.Agent`). Methods throw `StatusException`:
  `PopulateNodes()` (valid boundaries, dictionary prefix matches, semiotics,
  OOV/unknown, fallback, final = semiotic `Finish` + `ApplyNumberSuffix`),
  `PostProcess()` (geminate edges), `MakeTraversable()` (call last),
  `PopulateOovPron(node)`, `IsValidNode(span)`, `PopulateValidBoundaries()`,
  `PopulateFallback()`, static `FindUnknownNode(lattice, begin)`. Mecab nodes
  get `Score = -cost`, `Lid`, `Rid` from the lexicon.
* Free functions are statics of the non-generic `JapaneseLatticePopulator`:
  `IsJapaneseLseqCandidate`, `IsJapaneseKanaBoundaryAllowed`,
  `IsJapaneseLatticeBoundaryAllowed`, `ShouldAttemptTransliteration`,
  `FindOovSpan(Text, from)` (UTF-8 slice), `Internal.MatchUnknown/
  IsLatticeBoundaryAllowed`.
* `JapaneseLatticePopulatorResources` is a `readonly record struct`
  (`Dictionary`, `SuffixWordVerbalizer`, `MonetaryData`, `TimeZoneData`,
  `JapaneseTransliterator`, `PronType`; all optional, positional ctor in C++
  order). `OwnedJapaneseLatticePopulatorResources` (`IDisposable`: owns the
  ICU transliterator) — `Build(Fbs.JapaneseLatticePopulatorData, byte[]?
  buffer)`, `AsResources()`, `SetDictionary`, typed getters, `Buffer`.
* Loading from a model: `JapaneseLatticePopulatorResourcesFileLoader.
  LoadJapaneseLatticePopulatorResourcesFromModelFile(path)` (`.xz` aware) or
  `JapaneseLatticePopulatorResourcesLoader.LoadJapaneseLatticePopulatorResourcesFromModelData(
  byte[] | ArraySegment<byte>)` (dispatches on MJC0/MJLL/MJL0/MJ00; the
  `byte[]` overload keeps the buffer). Errors: "Data buffer too small",
  "Unknown model identifier: <CHexEscape>".
  Recipe: `using var owned = ...FromModelFile(path); var populator =
  JapaneseLatticePopulator.Create(owned.AsResources(), lattice, diag);
  lattice.SetText(text); populator.PopulateNodes(); populator.PostProcess();`
  (`MakeTraversable()` if needed). The released `mecari_tenji` model has no
  foreign_to_kana data (romaji-only transliteration: "Google" becomes `*`).
* `JapaneseLatticePopulatorDataBuilder.BuildNestedJapaneseLatticePopulatorDataFromFiles`.
* `Lexicon.DictionaryPrune.CaseFoldDictionary`,
  `Lexicon.Builder.JapaneseDictionaryExtractLseq.DictionaryExtractLseq`
  (returns the LSEQ dictionary), `JapaneseDictionaryPrune.DictionaryPrune(dict,
  corpus)` (returns C++'s `lseq_dictionary` out-param).
* `MecabMozc.MozcInputFormat.ParseMozcInputFormat(string[, AnnotatedSentence])`.
* `FuzzyPron.FuzzyTokenToNodeAligner(MAllocatorOf<AccentLabel>? | MAllocator,
  Token)`: `CanPopulateMatchedAccent` / `PopulateMatchedAccent(partIndex,
  pronBegin, IReadOnlyList<(int, int)> alignments, node)`; internals in
  `FuzzyTokenToNodeAlignerInternal` (`MoraAlignment` = `List<(List<string>,
  List<string>)>`).
* Test helper `tests/Mecari.Tests/Testing/MockJapaneseTransliterator.cs`
  (`MockTransliterator(params (string, string[])[])`).
* Deviations: C++ `flat_hash_map` iteration in `CaseFoldDictionary`
  (multi-`keep` merge) and `DictionaryExtractLseq` is insertion order; LSEQ
  indices sorted stably; `subnodes.front()` on an empty sub-node list (UB in
  C++) is treated as an empty pron in `RemoveInvalidGeminateEdgesAt`;
  `LOG(INFO)` → `Console.Error`.

## Mecari annotation populator, io, evaluator, resegment, trainer support (ported)

* `JapaneseAnnotationPopulator<TNode, TSubNode>` (`TSubNode :
  IJapaneseSubNodeWithAccent`; Mecari, MecariPronOnly, PopulatorOnly, Mecab
  lattices); `JapaneseAnnotationPopulator.Create(latticePopulator, annotation,
  lattice, unknownTokens?, diagnostics?)` infers the types. `Populate(copyText
  = false)` (SetText from the surface / `Detokenize`, spans, boundary
  constraints, `PopulateNodes`, match-or-insert, `SentencePathConstraint`,
  `PostProcess`, `MakeTraversable`); test-visible `MaybeInsertConstraintNode`,
  `MaybeInsertCompoundNode`, `MatchCompoundPreferTags`, `MaybeInsertLiteralNode`,
  `InsertPasshtroughNode` (sic), `AddSemioticConstraint`, `CalculateTokenSpans`,
  `TokenSpans`. C++ flat_hash_set/map → insertion-ordered `HashSet`/`Dictionary`
  (only affects ties C++ leaves unspecified, e.g. the pron begin picked from
  several prev nodes in backtracking).
* `Io` (C++ `mecari::io`): `ReadTextOrXzFileLines(path, Action<string>)`,
  `ParseTokenFromLtsv(line[, token])`, `GetFilenames` (`Filesystem.Match` is
  still the C++ no-glob stub), `LoadTrainingCorpusFromFile(filename[, corpus])`
  (comma-separated, `.mcorpus` or LTSV[.xz], multiple files in parallel),
  `LoadTrainingCorpusFromContents`, `LoadTrainingCorpusFromLtsv[String]`,
  `LoadMcorpus`/`SaveMcorpus`, `SaveTrainingCorpusAsLtsv`,
  `SaveOrDeleteIfEmptyTrainingCorpusAsLtsv`, `LoadTextDictionaryFromFile(filename,
  pronType[, dict], PronAlignerData?)` (Readings: reading→pron; Tenji:
  `ConvertToTenjiReading` + archaic wi/we), `SaveTextDictionaryAsLtsv`,
  `ConcatenateTextDictionaries((value, error)[])`, `GetBuildInfo() == ""`.
  `StatusBuilder <<` annotations are `"<msg>; <annotation>"`.
* `Evaluator` (C++ `mecari::evaluation`): `Evaluate(oracle, predicted,
  EvaluationType)` → `ConfusionMatrix`; `Evaluate(TrainingCorpus, TrainingCorpus,
  ignoreAccents, prefix)` → `Metrics`; `Diff(sentence|corpus, ..., ignoreAccents[,
  shuffleDiffs])` (shuffle = mt19937_64 + absl uniform_int, bit-exact via
  `StdRandom`); `MispredictedOracleSentences`. `EvaluationType` (PascalCase:
  `Segmentation`, `SegmentationPron`, `SegmentationPronAccent`, `Pron1Gram`..
  `Pron4Gram`) and `AllMetricAggregator(ignoreAccents)` (`Add`, `Merge`,
  `Save(prefix)`) are top-level in `Mecari`.
* `Corpus.ResegmentSentenceUtil.ResegmentSentence<TLattice, TNode, TSubNode>(
  BaseAnalyzer<TLattice, TNode>, ...)` (both C++ overloads; `TSubNode` must be
  given explicitly; the 6-argument overload needs `TLattice : new()`),
  `PopulateSentenceForResegmentation`, `ResegmentSentenceInternal.{ClearAccents,
  SentenceForSummary, MakeSummary}`. The C++ tests need
  `JapaneseAnalyzerLinear` + `mecari/corpus/testdata/test.model`: deferred to
  the analyzer port (C#-only helper tests added).
* `TrainerCommon.TrainerHashFunction` (FARMHASH32),
  `TrainerSharedTransientBuffer.NodesetBuffer()` ([ThreadStatic], reference
  equality). `BaseTrainerLatticeBuilder<TAnalyzer, TLattice, TNode>(analyzer,
  createAllocator)` (`createAllocator(MAllocatorMode.NeverDelete)`, e.g.
  `JapaneseLatticeMecari.CreateAllocator`; override `Build` and call
  `base.Build` first; `Analyzer`, `Allocator`), `ITrainerLatticeBuilder<TLattice>`,
  `BaseParallelTrainerLatticeBuilder<TBuilder, TLattice>(numThreads,
  () => new TBuilder(...))` with `Build(corpus, unknownTokens, (i, lattice,
  shardId) => ...)` (one long-running task per worker, sentences handed out in
  index order, unknown tokens appended in sentence order, first worker
  exception rethrown), `Builders`, `Allocators`.
* Lattice changes: the four concrete lattices have a parameterless constructor
  (C++ default construction, for `new()` constraints) and
  `CreateAllocator(MAllocatorMode mode = Reuse)`;
  `BaseJapaneseLatticeAllocator.Create<TNode>(mode, extra)`.

## Inference analyzers, file loader, web demo core (port/analyzers)

* Analyzer hierarchy (C++ virtual-diamond mixins → C# classes/components):
  `BaseJapaneseAnalyzer<TLattice,TNode,TSubNode> : BaseAnalyzer<TLattice,TNode>,
  IDisposable` (`BaseAnalyzer` unchanged). Node scorer is a subclass
  (`JapaneseAnalyzerWithLinearNodeScorer<...>`, feature extractor behind
  `IJapaneseNodeFeatureExtractor`); the accent scorer is a component
  (`PitchAccent.LinearAccentScorer`) used by `JapaneseAnalyzerWithLinearAccentScorer`
  and `JapaneseAnalyzerLinear`. Concrete analyzers are non-generic with fixed
  lattices: `JapaneseAnalyzerLinear` (MJLL, `JapaneseLatticeMecari`),
  `JapaneseAnalyzerLinearPronOnly` (MJL0), `JapaneseAnalyzerPopulatorOnly`
  (MJ00), `MecabMozc.JapaneseAnalyzerMecab` (MJC0). All are thread-safe for
  concurrent `Analyze` (one lattice per call; `analyzer.NewLattice(debug)`).
* Loading: `JapaneseAnalyzerFileLoader.LoadJapaneseAnalyzer(path | byte[])` →
  `AnyJapaneseAnalyzer` (C++ `std::variant`; `Visit(IJapaneseAnalyzerVisitor<T>)`,
  `Match(...)`, `PronType`; `.xz` aware); `JapaneseAnalyzerLinearFileLoader.
  LoadJapaneseAnalyzerLinear(path)` (uncompressed). Resources:
  `OwnedJapaneseAnalyzerLinearResources` / `...LinearPronOnlyResources` /
  `MecabMozc.OwnedJapaneseAnalyzerMecabResources` (`BuildFromRoot(byte[] |
  ArraySegment<byte>)`). Missing nested buffers (null deref in C++) throw
  InvalidArgument.
* Convenience (C#-only): `Mecari.MecariAnalyzer.LoadFromFile(path)` /
  `LoadFromBytes(bytes)` + `Analyze(string | byte[], MecariAnalyzeOptions?)` →
  `AnnotatedSentence` (same steps as `mecari_analyze_main` `ProcessLine`).
* Annotation seam: `JapaneseAnnotationPopulator` is not on this branch.
  `BaseJapaneseAnalyzer.PopulateNodesWithAnnotation` (and the `_for_train`
  override) throw `Unimplemented`; after merging, call
  `JapaneseAnnotationPopulator.Create(latticePopulator, annotation, lattice,
  unknownTokens, diagnostics).Populate()` (for_train: `Populate(copyText:
  true)` then `MarkPartialNodes`). Annotation-based tests skip until then;
  `PronConverter.MecariPronConverter` also needs it.
* `_for_train`: `JapaneseAnalyzerWithLinearNodeScorerForTrain`,
  `PitchAccent.Train.LinearAccentScorerForTrain` /
  `JapaneseAnalyzerWithLinearAccentScorerForTrain`, `JapaneseAnalyzerLinearForTrain`.
  Feature-vector sorts are stable.
* Web demo (`Mecari.WebDemo`): `MecariWebDemoEngine` (`LoadModelBytes`/
  `LoadModelFile`, `LoadPronAlignerBytes`, `Analyze`, `AlignPronunciation`,
  `AlignTokenPronunciation`, static helpers), `MecariWebDemoCore.
  ExtractTokensFromMecariLattice`, and C#-only `WebDemoJson` producing the
  `csharp/.oracle/oracle.js` JSON lines (`AnalyzeToOracleJson(engine, id, line,
  includeLattice)`; `JSON.stringify` escaping). `StreamingXzDecompressor` is not
  ported (whole-buffer `Xz.XzDecompress`) and its 3 tests are skipped.
  Google.FlatBuffers 25.2.10's C# `Verifier.VerifyNestedBuffer` fails/throws on
  valid nested buffers, so model verification covers the outer table and each
  nested root table only; deeper corruption is mapped to the same
  InvalidArgument during resource construction.

## Importers and corpus tools (port/importers)

* `Mecari.Importers.Import` (complete): `InitializeToken`, `NormalizeToken`,
  `ConcatProns`, `GetTokenKey`, `RemoveAccentAnnotation`,
  `RemoveMozcAccentAnnotation(ref)`, `LoadRawCorpus`, `LoadUnidicDictionary`,
  `LoadBccwjCorpus` (C++ `LoadBCCWJCorpus`), `LoadNeologdDictionary`,
  `ReplaceSayIuWithYuu`, `GetDigitSpelling`. `BootstrapTrainingData` (all fixes +
  `ApplyBootstrapDataFixes`, `RemoveTokensWithEmptySurface`, also the file-local
  `FixFloorKaiSandhi`). `ResegmentCorpusUtil.ResegmentCorpus(BaseJapaneseAnalyzer
  | AnyJapaneseAnalyzer | byte[] modelData, ...)`, `NormalizeCorpus`.
  `MakeMecabUnidicModelUtil.MakeMecabUnidicModel` → `MakeMecabUnidicModelResult`
  (two finished `FlatBufferBuilder`s). `Internal.AbslStrings.SimpleAtoi` added.
* `*_main.cc` library logic: static classes `<Name>Main` with a nested
  `sealed record Options` (one init property per absl flag, C++ defaults) and
  `Run(Options)` (throws `StatusException`; QCHECKs on flags → InvalidArgument
  with the C++ message). Importers (`Mecari.Importers`): `ImportUnidicMain`,
  `ImportMozcDicMain` (+ `ImportMozcDictionary(options)` returning the
  dictionary/corpus), `ConvertMozcDicMain` (+ `Convert`, `Usage`),
  `MakeMecabUnidicModelMain` (+ `Build` → model bytes),
  `MakeMozcCompoundCounterexamplesMain`, `ResegmentCorpusMain` (+ generic
  `Process(analyzer, options)`). Tools (`Mecari.Tools`): `FindAnnotationInsertedMain`,
  `FixupCorpusPronsMain`, `MakeDiffCorpusMain` (+ `MakeDiffCorpus`),
  `SplitLtsvCorpusTrainTestMain` (+ `Split`, `Usage`). Tools that link
  japanese_populator_resources_flags carry those four paths as options
  (defaulting to `JapanesePopulatorResourcesFlags`). Model-loading tools visit
  any analyzer type (`IJapaneseAnalyzerVisitor`); generic overloads take a
  `BaseJapaneseAnalyzer<,,>`.
* `ResegmentSentenceUtil.ResegmentSentence` gained an overload for
  `BaseJapaneseAnalyzer<TLattice,TNode,TSubNode>` without `new()` (lattice from
  `NewLattice()`), used from visitors.
* import_mozc_dic's `JapaneseAnalyzerPopulatorOnly<JapaneseLatticeMecab>` is a
  private `BaseJapaneseAnalyzer<JapaneseLatticeMecab, ...>` subclass with the
  -1 scorer; the transition matrix is read after `Finish` (C++
  `GetTemporaryPointer`).
* Deviations: fiber bundles → `Parallel.For` with per-index results;
  `LoadBccwjCorpus` singleton noun tie-break on equal cost uses the entry
  index (C++ compares `const Token*` addresses); `find_annotation_inserted`
  output follows first occurrence (C++ iterates a flat_hash_map; its sort is a
  no-op); `StatusBuilder <<` annotations rendered `"<msg>; <annotation>"`;
  `convert_mozc_dic` uses `Filesystem.Match` (no-glob stub, as in C++);
  `LOG` → `Console.Error`; the unused `MaybeAssignLexAccentFromMozc` is not
  ported.
* Tests: `bootstrap_training_data_test` fully ported. `resegment_corpus_test`
  (6 tests) is ported but skipped until `mecari/importers/testdata/test.model`
  (genrule_japanese_linear_model) exists — it loads that path when present.
  C#-only tests: `ImportTest`, `ResegmentCorpusModelTest`, `ToolsTest` (released
  model tests skip when absent).

## Trainer, model tools, genrule test models (port/trainer)

* `Mecari.Trainer` (trainer.h): `TrainerLatticeBuilder` (+ `.Parallel(n,
  analyzer)`), `StructuredLearningInstance`, `Trainer` (`Train`,
  `BuildModelData`, `RunTrainPipeline(TrainerSpec, threads = 8)`).
  `AnalyzerT` is fixed to `JapaneseAnalyzerLinearForTrain` (its node feature
  extractor is the `IJapaneseNodeFeatureExtractor` interface, so tests mock it).
  `PitchAccent.Train.PitchAccentTrainer` / `AccentStructuredLearningInstance` /
  `PitchAccentExamples` (japanese_pitch_accent_trainer.h) take the new
  `IJapaneseAnalyzerWithLinearAccentScorerForTrain` (implemented by both
  `JapaneseAnalyzerWithLinearAccentScorerForTrain` and
  `JapaneseAnalyzerLinearForTrain`, whose accent scorer is a component).
* Mains as libraries (one option property per absl flag, same defaults):
  `MecariTrain.Run(MecariTrainOptions)` / `BuildTrainerSpec`,
  `JapaneseBuildBaseModel.Build|Run(JapaneseBuildBaseModelOptions)`,
  `Tools.PruneModelWeights.Prune|Run`, `Tools.QuantizeModel.Quantize|Run`.
  `JapaneseLinearModelManip.LoadMecariModelData` /
  `CreateAndFinishMecariModelData`. Flag-level `QCHECK`s throw `StatusException`.
* Determinism: training is deterministic as in C++ (sorted-fingerprint feature
  ids, single-threaded warm-up, stable feature-vector sorts, sequential online
  trainer with mt19937_64 + absl uniform_int shuffle, same-generator diff
  shuffle); `TrainPipelineTest.TrainingIsDeterministic` checks byte-identical
  models across runs. Not deterministic (in C++ either): which shard/worker
  builds a lattice; it only selects the processing task. Allocators are per
  shard and not thread-safe, so allocating phases (oracle repopulation, accent
  `ThreadSafeInit`) run one task per shard; collect-only node `ThreadSafeInit`
  runs per instance.
* Minor deviations: ties in `PrintMostFrequentUnknownTokens` keep first-seen
  order (C++ hash-map order is unspecified); C++ argument evaluation order is
  taken as left-to-right; the metadata textproto prints `Any` fields as
  `type_url`/`value` bytes.
* Quantizing a tiny model yields a codebook smaller than 2^8/2^16, which the
  FeatureIndexer loader rejects (`RET_CHECK_EQ(codebook size, 1 << 8)`) exactly
  as in C++; the pipeline test therefore checks only the quantized structure.
* Tests: `Testing.BuildDefs.GenruleJapaneseLinearModel` /
  `GenrulePopulatorOnlyModel` (C++ build_defs.bzl genrules), cached per test
  process under `%TEMP%/mecari-test-models/<pid>-<guid>/`, trained from
  LF-normalized copies of the repo inputs (the checkout is CRLF).
  `TestModels.Get("mecari/corpus/testdata" | "mecari/importers/testdata")`
  returns the path of that package's `test.model` (also `CorpusTestModel`,
  `ImportersTestModel`). Ported: trainer_test, japanese_pitch_accent_trainer_test,
  resegment_sentence_test `Basic`/`Basic2`; C#-only `TrainPipelineTest`.

## CLI (port/cli)

* `mecari-cli <subcommand> [flags]` (`src/Mecari.Cli`): one subcommand per
  C++ binary, named like the binary without `_main` (the `_main` name is also
  accepted): `mecari_analyze`, `mecari_evaluate`, `mecari_train`,
  `japanese_build_base_model`, `prune_model_weights`, `quantize_model`,
  `find_annotation_inserted`, `fixup_corpus_prons`, `make_diff_corpus`,
  `split_ltsv_corpus_train_test`, `convert_mozc_dic`, `import_mozc_dic`,
  `import_unidic`, `make_mecab_unidic_model`,
  `make_mozc_compound_counterexamples`, `resegment_corpus`,
  `build_suffix_word_verbalizer_data`, `build_japanese_monetary_data`,
  `build_time_zone_data`, `build_short_string_prefix_map_data`,
  foreign_to_kana `align_training_data`, `analyze_features`, `debug_lattice`,
  `extract_invalid_pairs` (positional argument, no flags, as in C++),
  `train_and_eval`; plus C#-only `oracle_json --model=<path> [--model_id=<id>]
  [--input=file] [--output=file] [--lattice]` (oracle.js JSON lines via
  `WebDemoJson.AnalyzeToOracleJson`; model id defaults to the file name
  without `.bin(.xz)`). `mecari-cli --help` lists them; not ported:
  `mecari/bazel/*`, `testing/mecari_test_main`.
* Flags (`Flags/FlagSet.cs`, absl semantics): same names, types, defaults and
  help as the C++ `ABSL_FLAG`s; `--name=value`, `-name=value`,
  `--name value`, `--bool`, `--nobool`, `--bool=true|false|1|0|yes|no|t|f|y|n`,
  `--` ends flags, `--flagfile=f1,f2` (one flag per line, `#` comments),
  `--undefok=a,b`, `--help`/`--helpshort`/`--helpfull` (absl format, exit 1),
  `--version`. Errors (`Unknown command line flag 'x'`, `Illegal value 'v'
  specified for flag 'x'`, `Missing the value for the flag 'x'`, negative
  forms) are printed as `ERROR: ...`, exit 1. Enum flags use the C++
  `AbslParseFlag` spellings (`pron_type`: prons/readings/tenji;
  `type`/`quantize`: fixed8/fixed16). `size_t` flags are non-negative ints.
  gloop `InitGoogle` logging flags (`--logtostderr`, `--v`, `--vmodule`, ...)
  are accepted and ignored. The binaries linking
  `japanese_populator_resources_flags` (mecari_train,
  japanese_build_base_model, import_mozc_dic, make_mecab_unidic_model) accept
  its four `--japanese_*_path`/`--foreign_to_kana_model_path` flags (passed
  through the Options; the static `JapanesePopulatorResourcesFlags` is not
  modified).
* Commands are thin (`Commands/<Name>Command.cs`: flags → library Options →
  `Run`). New library entry points: `MecariAnalyzeMain` (plain/corpus input,
  markup constraints, ordered parallel analysis via internal
  `OrderedParallel`), `MecariEvaluateMain` (`Run(options, stdout, stderr)`),
  `Semiotic.BuildJapaneseMonetaryDataMain`, `Semiotic.BuildTimeZoneDataMain`
  (comma-separated file lists, as `io::GetFilenames`).
* `/dev/stdin`, `/dev/stdout`, `/dev/stderr` are recognized by name by
  `Filesystem` (stdin is buffered); `Filesystem.RedirectStandardStreams(in,
  out, err)` (AsyncLocal scope) redirects them, used by
  `MecariCli.Run(args, CliContext)` for in-process runs (tests:
  `tests/Mecari.Cli.Tests`, `CliRunner`). `std::cout` output goes to
  `CliContext.Out` (UTF-8, no BOM, regardless of the console code page).
* Exit codes: `StatusException` (CHECK_OK/QCHECK_OK) and `Status.Check`
  failures print `ERROR: <CODE>: <message>` and exit 1 (C++ CHECK aborts with
  SIGABRT); other exceptions propagate.
* Deviations: mecari_analyze plain input strips a trailing CR per line
  (Windows input); semiotic data builders' TSV errors lack the file path in
  the message; `--fromenv`/`--tryfromenv` are not supported; help text is not
  wrapped at 80 columns.
