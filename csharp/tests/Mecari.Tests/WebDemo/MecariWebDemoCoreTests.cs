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

// C# port of mecari/web_demo/mecari_web_demo_core_test.cc.
//
// The three StreamingXzDecompressorTest cases are not ported:
// `StreamingXzDecompressor` is not ported (see MecariWebDemoCore.cs) and the
// tests need an XZ encoder.

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Mecari.Tests.PronConverter;
using Mecari.WebDemo;
using Subako.Nlp.Flatbuffers;
using Subako.Nlp.Unicode;
using Fbs = global::mecari;

namespace Mecari.Tests.WebDemo;

internal static class WebDemoTestUtil
{
    public static byte[] MakeTestPronAlignerFlatBufferBytes() =>
        PronAlignerTestData.MakeFlatBuffer(new (string, string)[]
        {
            ("晴", "は"), ("れ", "れ"), ("レ", "れ"), ("は", "わ"),
            ("ビ", "び"), ("ー", "ー"), ("ル", "る"), ("平", "へい"),
            ("成", "せい"), ("株", "かぶ"), ("式", "しき"), ("会", "がい"),
            ("社", "しゃ"), ("キ", "き"), ("ロ", "ろ"), ("ア", "あ"),
            ("イ", "い"), ("ウ", "う"), ("神", "かみ"), ("さ", "さ"),
            ("ま", "ま"), ("東", "とう"), ("京", "きょう"), ("有", "ゆう"),
            ("機", "き"), ("E", "いー"), ("L", "える"), ("G", "じー"),
            ("パ", "ぱ"), ("ン", "ん"), ("行", "い"), ("く", "く"),
            ("A", "えー"), ("案", "あん"),
        }.Select(p => (p.Item1, p.Item2, (ushort)0)));

    public static WebDemoPronCompareOptions Mode(WebDemoPronCompareMode mode) => new() { Mode = mode };

    public static string Normalize(string raw, IcuEdits edits) => InputNormalization.NormalizeAndRewrite(raw, edits);

    public static byte[] U8(string s) => Encoding.UTF8.GetBytes(s);
}

public class MecariWebDemoEngineTest
{
    private static MecariWebDemoEngine EngineWithAligner()
    {
        var engine = new MecariWebDemoEngine();
        engine.LoadPronAlignerBytes(WebDemoTestUtil.MakeTestPronAlignerFlatBufferBytes());
        return engine;
    }

    [Fact]
    public void LoadsPronAlignerAndAlignsKanjiAndOkurigana()
    {
        using var engine = new MecariWebDemoEngine();
        Assert.False(engine.HasPronAligner);
        var e = Assert.Throws<StatusException>(() => engine.AlignPronunciation("晴れ", "はれ", new()));
        Assert.Equal(StatusCode.FailedPrecondition, e.Code);

        engine.LoadPronAlignerBytes(WebDemoTestUtil.MakeTestPronAlignerFlatBufferBytes());
        Assert.True(engine.HasPronAligner);

        List<WebDemoAlignedSpan> spans =
            engine.AlignPronunciation("晴れ", "はれ", WebDemoTestUtil.Mode(WebDemoPronCompareMode.Strict));
        Assert.Equal(2, spans.Count);
        Assert.Equal("晴", spans[0].Text);
        Assert.Equal("は", spans[0].Pronunciation);
        Assert.False(spans[0].IsTrivial);
        Assert.Equal("れ", spans[1].Text);
        Assert.Equal("れ", spans[1].Pronunciation);
        Assert.True(spans[1].IsTrivial);
    }

    [Fact]
    public void CustomAndFuzzyPronComparisonModesWork()
    {
        using MecariWebDemoEngine engine = EngineWithAligner();

        List<WebDemoAlignedSpan> strictHa =
            engine.AlignPronunciation("は", "わ", WebDemoTestUtil.Mode(WebDemoPronCompareMode.Strict));
        Assert.Single(strictHa);
        Assert.False(strictHa[0].IsTrivial);

        List<WebDemoAlignedSpan> customHa = engine.AlignPronunciation(
            "は", "わ", new WebDemoPronCompareOptions { Mode = WebDemoPronCompareMode.Custom, HaEqWa = true });
        Assert.Single(customHa);
        Assert.True(customHa[0].IsTrivial);

        List<WebDemoAlignedSpan> fuzzySpans =
            engine.AlignPronunciation("ビール", "びーる", WebDemoTestUtil.Mode(WebDemoPronCompareMode.Fuzzy));
        Assert.NotEmpty(fuzzySpans);
        foreach (WebDemoAlignedSpan span in fuzzySpans)
        {
            Assert.True(span.IsTrivial);
        }
    }

    private static void AssertInvalidArgument(Action action)
    {
        var e = Assert.Throws<StatusException>(action);
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }

    [Fact]
    public void RejectsInvalidPronAlignerAndModelBuffers()
    {
        using var engine = new MecariWebDemoEngine();
        AssertInvalidArgument(() => engine.LoadPronAlignerBytes("short"u8));
        AssertInvalidArgument(() => engine.LoadPronAlignerBytes(Enumerable.Repeat((byte)0xFF, 64).ToArray()));
        AssertInvalidArgument(() => engine.LoadModelBytes("bad_model", "not_a_flatbuffer"u8));

        // Corrupted buffers carrying valid "MJLL" / "MJL0" identifiers at offset 4
        // with out-of-bounds root offsets must be rejected by the verifier.
        foreach (string id in new[] { "MJLL", "MJL0" })
        {
            byte[] corruptHeader = Enumerable.Repeat((byte)0xFF, 32).ToArray();
            Encoding.ASCII.GetBytes(id).CopyTo(corruptHeader, 4);
            AssertInvalidArgument(() => engine.LoadModelBytes("corrupt_header", corruptHeader));
        }

        // Valid outer FlatBuffers with missing required sub-tables or corrupted
        // nested FlatBuffers must also be rejected cleanly.
        {
            var fbb = new FlatBufferBuilder(64);
            Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData.StartJapaneseAnalyzerWithLinearNodeAndAccentScorerData(fbb);
            var emptyRoot = Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .EndJapaneseAnalyzerWithLinearNodeAndAccentScorerData(fbb);
            Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                .FinishJapaneseAnalyzerWithLinearNodeAndAccentScorerDataBuffer(fbb, emptyRoot);
            byte[] emptyBytes = fbb.SizedByteArray();
            AssertInvalidArgument(() => engine.LoadModelBytes("empty_mjll", emptyBytes));
        }
        {
            var fbb = new FlatBufferBuilder(64);
            byte[] badNested = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
            VectorOffset badVec = FlatbuffersBuild.CreateVector<byte>(fbb, badNested);
            var root = Fbs.JapaneseAnalyzerWithLinearNodeScorerData.CreateJapaneseAnalyzerWithLinearNodeScorerData(
                fbb, badVec, badVec);
            Fbs.JapaneseAnalyzerWithLinearNodeScorerData.FinishJapaneseAnalyzerWithLinearNodeScorerDataBuffer(fbb, root);
            byte[] badNestedBytes = fbb.SizedByteArray();
            AssertInvalidArgument(() => engine.LoadModelBytes("bad_nested_mjl0", badNestedBytes));
        }

        var notFound = Assert.Throws<StatusException>(() => engine.Analyze("missing_model", "テスト"));
        Assert.Equal(StatusCode.NotFound, notFound.Code);
    }

    [Fact]
    public void MoraAndSpecialPronHelpersMatchExpectedBehavior()
    {
        Assert.Equal(["きょ", "う", "と"], MecariWebDemoEngine.SplitIntoMorasForRuby("きょうと"));
        Assert.Equal(["グ", "ー", "グ", "ル"], MecariWebDemoEngine.SplitIntoMorasForRuby("グーグル"));
        Assert.Equal(["シェ", "イ", "ク"], MecariWebDemoEngine.SplitIntoMorasForRuby("シェイク"));
        Assert.Equal(3, MecariWebDemoEngine.CountMoras("きょうと"));
        Assert.Equal(3, MecariWebDemoEngine.CountMoras("びーる"));
        Assert.Equal(4, MecariWebDemoEngine.CountMoras("グーグル"));
        Assert.True(MecariWebDemoEngine.IsSpecialPronunciation("sil-s"));
        Assert.True(MecariWebDemoEngine.IsSpecialPronunciation("∅"));
        Assert.True(MecariWebDemoEngine.IsSpecialPronunciation("*"));
        Assert.False(MecariWebDemoEngine.IsSpecialPronunciation("にちようび"));
    }

    [Fact]
    public void ForeignScriptAndKatakanaHelpersWork()
    {
        Assert.True(MecariWebDemoEngine.IsForeignScript("Google"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("Ｇｏｏｇｌｅ"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("Wi-Fi"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("L'Innocent"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("C++"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("Москва"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("α"));
        Assert.True(MecariWebDemoEngine.IsForeignScript("서울"));

        Assert.False(MecariWebDemoEngine.IsForeignScript(""));
        Assert.False(MecariWebDemoEngine.IsForeignScript("東京"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("は"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("ビール"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("ｱｲｳ"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("ビｰﾙ"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("ー"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("ｰ"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("Tシャツ"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("X線"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("123"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("Ⅲ"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("㎡"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("㎞"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("㍻"));
        Assert.False(MecariWebDemoEngine.IsForeignScript("㈱"));

        Assert.Equal("グーグル", MecariWebDemoEngine.ToKatakana("ぐーぐる"));
        Assert.Equal("シェイクスピア", MecariWebDemoEngine.ToKatakana("しぇいくすぴあ"));
        Assert.Equal("ティー", MecariWebDemoEngine.ToKatakana("てぃー"));
    }

    [Fact]
    public void DefaultExampleInputProducesNormalizationEdits()
    {
        const string DefaultInput = "３月１日は日曜日で祝日晴れの日でした";
        byte[] raw = WebDemoTestUtil.U8(DefaultInput);
        var edits = new IcuEdits();
        byte[] normalized = InputNormalization.NormalizeAndRewrite(raw, edits);
        Assert.Equal("3月1日は日曜日で祝日晴れの日でした", Encoding.UTF8.GetString(normalized));
        Assert.True(edits.HasChanges);

        IcuEdits.Iterator it = edits.GetFineChangesIterator();
        UErrorCode err = UErrorCode.ZeroError;
        Assert.True(it.Next(ref err));
        Assert.Equal(UErrorCode.ZeroError, err);
        Assert.Equal("３", Encoding.UTF8.GetString(raw, it.SourceIndex, it.OldLength));
        Assert.Equal("3", Encoding.UTF8.GetString(normalized, it.DestinationIndex, it.NewLength));
        Assert.True(it.Next(ref err));
        Assert.Equal(UErrorCode.ZeroError, err);
        Assert.Equal("１", Encoding.UTF8.GetString(raw, it.SourceIndex, it.OldLength));
        Assert.Equal("1", Encoding.UTF8.GetString(normalized, it.DestinationIndex, it.NewLength));
        Assert.False(it.Next(ref err));
    }

    [Fact]
    public void FineGrainedVsCoarseAndForeignScriptAlignment()
    {
        using MecariWebDemoEngine engine = EngineWithAligner();
        var fine = new WebDemoPronCompareOptions { Mode = WebDemoPronCompareMode.Strict, FineGrained = true };
        var coarse = new WebDemoPronCompareOptions { Mode = WebDemoPronCompareMode.Strict, FineGrained = false };

        // Fine-grained ON (default): splits multi-kanji words per kanji while
        // keeping jukujikun grouped and contiguous foreign-script letters merged.
        {
            List<WebDemoAlignedSpan> tokyoFine = engine.AlignPronunciation("東京", "とうきょう", fine);
            Assert.Equal(2, tokyoFine.Count);
            Assert.Equal("東", tokyoFine[0].Text);
            Assert.Equal("とう", tokyoFine[0].Pronunciation);
            Assert.False(tokyoFine[0].IsTrivial);
            Assert.False(tokyoFine[0].IsForeignScript);
            Assert.Equal("京", tokyoFine[1].Text);
            Assert.Equal("きょう", tokyoFine[1].Pronunciation);
            Assert.False(tokyoFine[1].IsTrivial);
            Assert.False(tokyoFine[1].IsForeignScript);

            List<WebDemoAlignedSpan> kyoJukujikun = engine.AlignPronunciation("今日", "きょう", fine);
            Assert.Single(kyoJukujikun);
            Assert.Equal("今日", kyoJukujikun[0].Text);
            Assert.Equal("きょう", kyoJukujikun[0].Pronunciation);
            Assert.False(kyoJukujikun[0].IsTrivial);
            Assert.False(kyoJukujikun[0].IsForeignScript);

            List<WebDemoAlignedSpan> oledFine = engine.AlignPronunciation("有機EL", "ゆうきいーえる", fine);
            Assert.Equal(3, oledFine.Count);
            Assert.Equal("有", oledFine[0].Text);
            Assert.Equal("ゆう", oledFine[0].Pronunciation);
            Assert.False(oledFine[0].IsForeignScript);
            Assert.Equal("機", oledFine[1].Text);
            Assert.Equal("き", oledFine[1].Pronunciation);
            Assert.False(oledFine[1].IsForeignScript);
            Assert.Equal("EL", oledFine[2].Text);
            Assert.Equal("いーえる", oledFine[2].Pronunciation);
            Assert.True(oledFine[2].IsForeignScript);
        }

        // Fine-grained OFF: merges contiguous non-trivial kanji spans while
        // keeping kanji vs foreign-script boundaries split.
        {
            List<WebDemoAlignedSpan> tokyoCoarse = engine.AlignPronunciation("東京", "とうきょう", coarse);
            Assert.Single(tokyoCoarse);
            Assert.Equal("東京", tokyoCoarse[0].Text);
            Assert.Equal("とうきょう", tokyoCoarse[0].Pronunciation);
            Assert.False(tokyoCoarse[0].IsForeignScript);

            List<WebDemoAlignedSpan> oledCoarse = engine.AlignPronunciation("有機EL", "ゆうきいーえる", coarse);
            Assert.Equal(2, oledCoarse.Count);
            Assert.Equal("有機", oledCoarse[0].Text);
            Assert.Equal("ゆうき", oledCoarse[0].Pronunciation);
            Assert.False(oledCoarse[0].IsForeignScript);
            Assert.Equal("EL", oledCoarse[1].Text);
            Assert.Equal("いーえる", oledCoarse[1].Pronunciation);
            Assert.True(oledCoarse[1].IsForeignScript);
        }

        // `MergeTrivialSpans = true` merges trivial kana runs while preserving
        // foreign-script separation.
        {
            List<WebDemoAlignedSpan> gpanAllFine = engine.AlignPronunciation(
                "Gパン", "じーぱん", fine with { MergeTrivialSpans = true });
            Assert.Equal(2, gpanAllFine.Count);
            Assert.Equal("G", gpanAllFine[0].Text);
            Assert.Equal("じー", gpanAllFine[0].Pronunciation);
            Assert.False(gpanAllFine[0].IsTrivial);
            Assert.True(gpanAllFine[0].IsForeignScript);
            Assert.Equal("パン", gpanAllFine[1].Text);
            Assert.Equal("ぱん", gpanAllFine[1].Pronunciation);
            Assert.True(gpanAllFine[1].IsTrivial);
            Assert.False(gpanAllFine[1].IsForeignScript);
        }

        // `IsForeignScript` is evaluated on normalized text before edits
        // projection ("Ⓐ案" -> "A案", where raw "Ⓐ" is USCRIPT_COMMON).
        {
            const string RawCircledA = "Ⓐ案";
            var edits = new IcuEdits();
            string normalized = WebDemoTestUtil.Normalize(RawCircledA, edits);
            Assert.Equal("A案", normalized);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawCircledA, edits, 0, WebDemoTestUtil.U8(RawCircledA).Length, normalized, 0, "えーあん", fine);
            Assert.Equal(2, spans.Count);
            Assert.Equal("Ⓐ", spans[0].Text);
            Assert.Equal("えー", spans[0].Pronunciation);
            Assert.True(spans[0].IsForeignScript);
            Assert.Equal("案", spans[1].Text);
            Assert.Equal("あん", spans[1].Pronunciation);
            Assert.False(spans[1].IsForeignScript);
        }
    }
}

public class MecariWebDemoOriginalTextMappingTest
{
    private static string ReconstructOriginalText(WebDemoExtractedTokens extracted)
    {
        var sb = new StringBuilder();
        foreach (WebDemoToken token in extracted.Tokens)
        {
            sb.Append(token.LeadingWhitespace).Append(token.Surface);
        }
        sb.Append(extracted.TrailingWhitespace);
        return sb.ToString();
    }

    private static JapaneseNodeMecari InsertNode(JapaneseLatticeMecari lattice, int begin, int end, string pron)
    {
        JapaneseNodeMecari node = lattice.Insert(begin, end);
        node.SubNodes.Add() = new JapaneseSubNodeWithAccentLabel(WebDemoTestUtil.U8(pron), [], subnodeAccentLabel: null);
        return node;
    }

    private static WebDemoExtractedTokens Extract(string raw, byte[] normalized, IcuEdits edits,
                                                  JapaneseLatticeMecari lattice, params JapaneseNodeMecari[] nodes) =>
        MecariWebDemoCore.ExtractTokensFromMecariLattice(WebDemoTestUtil.U8(raw), normalized, edits, lattice, nodes);

    [Fact]
    public void PreservesLeadingAndTrailingDeletedWhitespaceWithoutSwallowingIntoToken()
    {
        const string RawInput = " １ー２ ";
        var edits = new IcuEdits();
        byte[] normalized = InputNormalization.NormalizeAndRewrite(WebDemoTestUtil.U8(RawInput), edits);
        Assert.Equal("1-2", Encoding.UTF8.GetString(normalized));

        var lattice = new JapaneseLatticeMecari();
        lattice.SetText(Util.StripTrailingWhitespace(normalized).ToArray());
        JapaneseNodeMecari node = InsertNode(lattice, 0, 3, "いちたいに");

        WebDemoExtractedTokens extracted = Extract(RawInput, normalized, edits, lattice, node);
        Assert.Single(extracted.Tokens);
        Assert.Equal(" ", extracted.Tokens[0].LeadingWhitespace);
        Assert.Equal("１ー２", extracted.Tokens[0].Surface);
        Assert.Equal("1-2", extracted.Tokens[0].NormalizedSurface);
        Assert.Equal(" ", extracted.TrailingWhitespace);
        Assert.Equal(RawInput, ReconstructOriginalText(extracted));
    }

    [Fact]
    public void MergesConsecutiveNodesAndAlignedSpansInsideSingleMultiCharChangeEdit()
    {
        using var engine = new MecariWebDemoEngine();
        engine.LoadPronAlignerBytes(WebDemoTestUtil.MakeTestPronAlignerFlatBufferBytes());
        WebDemoPronCompareOptions strict = WebDemoTestUtil.Mode(WebDemoPronCompareMode.Strict);

        // Case A: "㍻" -> "平成" (1 lattice node, 2 aligned spans "平"+"成"
        // inside 1 indivisible edit).
        {
            const string RawHeisei = "㍻";
            var edits = new IcuEdits();
            byte[] normalized = InputNormalization.NormalizeAndRewrite(WebDemoTestUtil.U8(RawHeisei), edits);
            Assert.Equal("平成", Encoding.UTF8.GetString(normalized));

            var lattice = new JapaneseLatticeMecari();
            lattice.SetText(normalized);
            JapaneseNodeMecari node = InsertNode(lattice, 0, 2, "へいせい");

            WebDemoExtractedTokens extracted = Extract(RawHeisei, normalized, edits, lattice, node);
            Assert.Single(extracted.Tokens);
            Assert.Equal("㍻", extracted.Tokens[0].Surface);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawHeisei, edits, extracted.Tokens[0].OrigByteBegin, extracted.Tokens[0].OrigByteEnd,
                extracted.Tokens[0].NormalizedSurface, extracted.Tokens[0].NormByteBegin, "へいせい", strict);
            Assert.Single(spans);
            Assert.Equal("㍻", spans[0].Text);
            Assert.Equal("へいせい", spans[0].Pronunciation);
            Assert.False(spans[0].IsTrivial);
        }

        // Case B: "㍿" -> "株式会社" split across 2 consecutive lattice nodes,
        // plus "㈱" -> "(株)" split across 3 lattice nodes.
        {
            const string RawCorp = "㍿";
            var edits = new IcuEdits();
            byte[] normalized = InputNormalization.NormalizeAndRewrite(WebDemoTestUtil.U8(RawCorp), edits);
            Assert.Equal("株式会社", Encoding.UTF8.GetString(normalized));

            var lattice = new JapaneseLatticeMecari();
            lattice.SetText(normalized);
            JapaneseNodeMecari n0 = InsertNode(lattice, 0, 2, "かぶしき");
            JapaneseNodeMecari n1 = InsertNode(lattice, 2, 4, "がいしゃ");

            WebDemoExtractedTokens extracted = Extract(RawCorp, normalized, edits, lattice, n0, n1);
            Assert.Single(extracted.Tokens);
            Assert.Equal("㍿", extracted.Tokens[0].Surface);
            Assert.Equal("株式会社", extracted.Tokens[0].NormalizedSurface);
            Assert.Equal(2, extracted.Tokens[0].PronParts.Count);
            Assert.Equal("かぶしき", extracted.Tokens[0].PronParts[0].Pronunciation);
            Assert.Equal("がいしゃ", extracted.Tokens[0].PronParts[1].Pronunciation);
            Assert.Equal(RawCorp, ReconstructOriginalText(extracted));

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawCorp, edits, extracted.Tokens[0].OrigByteBegin, extracted.Tokens[0].OrigByteEnd,
                extracted.Tokens[0].NormalizedSurface, extracted.Tokens[0].NormByteBegin, "かぶしきがいしゃ", strict);
            Assert.Single(spans);
            Assert.Equal("㍿", spans[0].Text);
            Assert.Equal("かぶしきがいしゃ", spans[0].Pronunciation);
            Assert.False(spans[0].IsTrivial);
        }
        {
            const string RawParenKabu = "㈱";
            var edits = new IcuEdits();
            byte[] normalized = InputNormalization.NormalizeAndRewrite(WebDemoTestUtil.U8(RawParenKabu), edits);
            Assert.Equal("(株)", Encoding.UTF8.GetString(normalized));

            var lattice = new JapaneseLatticeMecari();
            lattice.SetText(normalized);
            JapaneseNodeMecari n0 = InsertNode(lattice, 0, 1, "かっこ");
            JapaneseNodeMecari n1 = InsertNode(lattice, 1, 2, "かぶ");
            JapaneseNodeMecari n2 = InsertNode(lattice, 2, 3, "とじ");

            WebDemoExtractedTokens extracted = Extract(RawParenKabu, normalized, edits, lattice, n0, n1, n2);
            Assert.Single(extracted.Tokens);
            Assert.Equal("㈱", extracted.Tokens[0].Surface);
            Assert.Equal("(株)", extracted.Tokens[0].NormalizedSurface);
            Assert.Equal(3, extracted.Tokens[0].PronParts.Count);
            Assert.Equal(RawParenKabu, ReconstructOriginalText(extracted));
        }
    }

    [Fact]
    public void DetectsTrivialSpansOnNormalizedSurfaceAndPreservesNonTrivialMixedEdits()
    {
        using var engine = new MecariWebDemoEngine();
        engine.LoadPronAlignerBytes(WebDemoTestUtil.MakeTestPronAlignerFlatBufferBytes());
        WebDemoPronCompareOptions strict = WebDemoTestUtil.Mode(WebDemoPronCompareMode.Strict);

        // "㌔" normalizes to "キロ": both aligned sub-spans are trivial on
        // normalized text and merge onto original "㌔" with IsTrivial = true.
        foreach (WebDemoPronCompareMode mode in new[]
                 {
                     WebDemoPronCompareMode.Strict, WebDemoPronCompareMode.Fuzzy, WebDemoPronCompareMode.Custom,
                 })
        {
            const string RawKiro = "㌔";
            var edits = new IcuEdits();
            string normalized = WebDemoTestUtil.Normalize(RawKiro, edits);
            Assert.Equal("キロ", normalized);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawKiro, edits, 0, WebDemoTestUtil.U8(RawKiro).Length, normalized, 0, "きろ",
                WebDemoTestUtil.Mode(mode));
            Assert.Single(spans);
            Assert.Equal("㌔", spans[0].Text);
            Assert.Equal("きろ", spans[0].Pronunciation);
            Assert.True(spans[0].IsTrivial);
        }

        // Halfwidth katakana "ｱｲｳ" normalizes 1-to-1 to "アイウ".
        foreach (WebDemoPronCompareMode mode in new[] { WebDemoPronCompareMode.Strict, WebDemoPronCompareMode.Fuzzy })
        {
            const string RawHalfwidth = "ｱｲｳ";
            var edits = new IcuEdits();
            string normalized = WebDemoTestUtil.Normalize(RawHalfwidth, edits);
            Assert.Equal("アイウ", normalized);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawHalfwidth, edits, 0, WebDemoTestUtil.U8(RawHalfwidth).Length, normalized, 0, "あいう",
                WebDemoTestUtil.Mode(mode));
            Assert.Equal(3, spans.Count);
            Assert.Equal("ｱ", spans[0].Text);
            Assert.Equal("あ", spans[0].Pronunciation);
            Assert.True(spans[0].IsTrivial);
            Assert.Equal("ｲ", spans[1].Text);
            Assert.Equal("い", spans[1].Pronunciation);
            Assert.True(spans[1].IsTrivial);
            Assert.Equal("ｳ", spans[2].Text);
            Assert.Equal("う", spans[2].Pronunciation);
            Assert.True(spans[2].IsTrivial);
        }

        // Okurigana & mixed-width mapping.
        {
            const string RawHareHalf = "晴ﾚ";
            var edits = new IcuEdits();
            string normalized = WebDemoTestUtil.Normalize(RawHareHalf, edits);
            Assert.Equal("晴レ", normalized);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawHareHalf, edits, 0, WebDemoTestUtil.U8(RawHareHalf).Length, normalized, 0, "はれ", strict);
            Assert.Equal(2, spans.Count);
            Assert.Equal("晴", spans[0].Text);
            Assert.Equal("は", spans[0].Pronunciation);
            Assert.False(spans[0].IsTrivial);
            Assert.Equal("ﾚ", spans[1].Text);
            Assert.Equal("れ", spans[1].Pronunciation);
            Assert.True(spans[1].IsTrivial);
        }
        {
            const string RawMixedBeer = "ビｰﾙ";
            var edits = new IcuEdits();
            string normalized = WebDemoTestUtil.Normalize(RawMixedBeer, edits);
            Assert.Equal("ビール", normalized);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawMixedBeer, edits, 0, WebDemoTestUtil.U8(RawMixedBeer).Length, normalized, 0, "びーる", strict);
            Assert.Equal(3, spans.Count);
            Assert.Equal("ビ", spans[0].Text);
            Assert.Equal("び", spans[0].Pronunciation);
            Assert.True(spans[0].IsTrivial);
            Assert.Equal("ｰ", spans[1].Text);
            Assert.Equal("ー", spans[1].Pronunciation);
            Assert.True(spans[1].IsTrivial);
            Assert.Equal("ﾙ", spans[2].Text);
            Assert.Equal("る", spans[2].Pronunciation);
            Assert.True(spans[2].IsTrivial);
        }
        {
            const string RawKamiSama = "\uFA19さま";  // Compatibility kanji U+FA19.
            var edits = new IcuEdits();
            string normalized = WebDemoTestUtil.Normalize(RawKamiSama, edits);
            Assert.Equal("神さま", normalized);

            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                RawKamiSama, edits, 0, WebDemoTestUtil.U8(RawKamiSama).Length, normalized, 0, "かみさま", strict);
            Assert.Equal(3, spans.Count);
            Assert.Equal("\uFA19", spans[0].Text);
            Assert.Equal("かみ", spans[0].Pronunciation);
            Assert.False(spans[0].IsTrivial);
            Assert.Equal("さ", spans[1].Text);
            Assert.Equal("さ", spans[1].Pronunciation);
            Assert.True(spans[1].IsTrivial);
            Assert.Equal("ま", spans[2].Text);
            Assert.Equal("ま", spans[2].Pronunciation);
            Assert.True(spans[2].IsTrivial);
        }

        // Mixed non-trivial + trivial sub-spans inside a single indivisible
        // replacement must merge with IsTrivial = false regardless of order.
        {
            const string RawSym = "㍿";
            var edits = new IcuEdits();
            edits.AddReplace(3, 6);  // 3-byte symbol -> 6-byte normalized string.

            List<WebDemoAlignedSpan> kanjiThenKana = engine.AlignTokenPronunciation(
                RawSym, edits, 0, WebDemoTestUtil.U8(RawSym).Length, "株さ", 0, "かぶさ", strict);
            Assert.Single(kanjiThenKana);
            Assert.Equal("㍿", kanjiThenKana[0].Text);
            Assert.Equal("かぶさ", kanjiThenKana[0].Pronunciation);
            Assert.False(kanjiThenKana[0].IsTrivial);

            List<WebDemoAlignedSpan> kanaThenKanji = engine.AlignTokenPronunciation(
                RawSym, edits, 0, WebDemoTestUtil.U8(RawSym).Length, "さ株", 0, "さかぶ", strict);
            Assert.Single(kanaThenKanji);
            Assert.Equal("㍿", kanaThenKanji[0].Text);
            Assert.Equal("さかぶ", kanaThenKanji[0].Pronunciation);
            Assert.False(kanaThenKanji[0].IsTrivial);
        }
    }
}

// Not in C++: `WebDemoJson` (oracle.js output shape).
public class WebDemoJsonTest
{
    [Fact]
    public void EscapesLikeJsonStringify()
    {
        var sb = new StringBuilder();
        WebDemoJson.AppendString(sb, "a\"b\\c\n\t\u0001\u007f東京😀\ud800");
        Assert.Equal("\"a\\\"b\\\\c\\n\\t\\u0001\u007f東京😀\\ud800\"", sb.ToString());
    }

    [Fact]
    public void SerializesResultAndError()
    {
        var result = new WebDemoAnalysisResult { NormalizedText = "東京" };
        var token = new WebDemoToken { Surface = "東京", NormalizedSurface = "東京" };
        token.PronParts.Add(new WebDemoPronPart
        {
            Pronunciation = "とーきょー", HasAccent = true, PhraseStart = true, AccentType = 3,
        });
        result.Tokens.Add(token);
        Assert.Equal(
            "{\"input\":\"東京\",\"normalized\":\"東京\",\"tokens\":[{\"ws\":\"\",\"surface\":\"東京\"," +
            "\"norm\":\"東京\",\"semiotic\":false,\"prons\":[{\"pron\":\"とーきょー\",\"hasAccent\":true," +
            "\"phraseStart\":true,\"accentType\":3,\"foreign\":false}]}]}",
            WebDemoJson.ToOracleJson("東京", result));
        Assert.EndsWith(",\"lattice\":\"\",\"accentLattice\":\"\"}",
                        WebDemoJson.ToOracleJson("東京", result, includeLattice: true));
        Assert.Equal("{\"input\":\"x\",\"error\":\"Model is not loaded: m\"}",
                     WebDemoJson.AnalyzeToOracleJson(new MecariWebDemoEngine(), "m", "x"));
    }
}
