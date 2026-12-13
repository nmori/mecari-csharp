using Mecari.Deps.Abseil;
using Mecari.WebDemo;

namespace Mecari.Sample.Wpf;

public sealed record LineResult(string Input, string Normalized, string? Error, List<TokenResult> Tokens,
                                string TrailingWhitespace);

/// <param name="Ruby">Furigana spans over the original surface (null without the pron aligner).</param>
public sealed record TokenResult(string Ws, string Surface, string Norm, bool Semiotic, List<PronResult> Prons,
                                 List<RubySpan>? Ruby);

public sealed record PronResult(string Pron, List<string> Moras, bool Special, bool HasAccent, bool PhraseStart,
                                int AccentType, bool Foreign);

public sealed record RubySpan(string Text, string Rt, bool Trivial);

/// <summary>Turns <see cref="MecariWebDemoEngine"/> results into the view model the window renders.</summary>
public static class AnalyzeService
{
    private static readonly WebDemoPronCompareOptions RubyOptions = new()
    {
        Mode = WebDemoPronCompareMode.Custom, // the flags below only apply in Custom mode
        VowelEqChoonpu = true,
        HaEqWa = true,
        HeEqE = true,
        WoEqO = true,
        FineGrained = true,
    };

    public static List<LineResult> Analyze(MecariWebDemoEngine engine, string modelId, string text)
    {
        var lines = new List<LineResult>();
        foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (rawLine.Trim().Length == 0)
            {
                lines.Add(new LineResult(rawLine, rawLine, null, [], ""));
                continue;
            }
            lines.Add(AnalyzeLine(engine, modelId, rawLine));
        }
        return lines;
    }

    private static LineResult AnalyzeLine(MecariWebDemoEngine engine, string modelId, string line)
    {
        WebDemoAnalysisResult result;
        try
        {
            result = engine.Analyze(modelId, line);
        }
        catch (StatusException e)
        {
            return new LineResult(line, line, e.Message, [], "");
        }

        var tokens = new List<TokenResult>(result.Tokens.Count);
        foreach (WebDemoToken token in result.Tokens)
        {
            var prons = token.PronParts.Select(p =>
            {
                bool special = MecariWebDemoEngine.IsSpecialPronunciation(p.Pronunciation);
                List<string> moras = special ? [] : MecariWebDemoEngine.SplitIntoMorasForRuby(p.Pronunciation);
                return new PronResult(p.Pronunciation, moras, special, p.HasAccent, p.PhraseStart, p.AccentType,
                                      p.IsForeignScript);
            }).ToList();
            tokens.Add(new TokenResult(token.LeadingWhitespace, token.Surface, token.NormalizedSurface,
                                       token.IsSemiotic, prons, Ruby(engine, line, result, token)));
        }
        return new LineResult(line, result.NormalizedText, null, tokens, result.TrailingWhitespace);
    }

    private static List<RubySpan>? Ruby(MecariWebDemoEngine engine, string line, WebDemoAnalysisResult result,
                                        WebDemoToken token)
    {
        if (!engine.HasPronAligner || token.PronParts.Count == 0 ||
            token.PronParts.Any(p => MecariWebDemoEngine.IsSpecialPronunciation(p.Pronunciation)))
        {
            return null;
        }
        string pron = string.Concat(token.PronParts.Select(p => p.Pronunciation));
        try
        {
            List<WebDemoAlignedSpan> spans = engine.AlignTokenPronunciation(
                line, result.NormalizationEdits, token.OrigByteBegin, token.OrigByteEnd, token.NormalizedSurface,
                token.NormByteBegin, pron, RubyOptions);
            return spans.Count == 0 ? null : spans.Select(s => new RubySpan(s.Text, s.Pronunciation, s.IsTrivial)).ToList();
        }
        catch (StatusException)
        {
            return null;
        }
    }
}
