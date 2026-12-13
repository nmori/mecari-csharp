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

// C# port of mecari/japanese_text_analysis.h/.cc.

using System.Text;
using Mecari.CharCategory;
using Mecari.Semiotic;

namespace Mecari;

// Analysis of Japanese text.
// Used for lattice population and feature extraction.
public sealed class JapaneseTextAnalysis
{
    // A URL type of each code point.
    // This list is empty when the input contains no URLs.
    public List<UrlSpan.Type> CodepointUrlType { get; } = [];

    public JapaneseCharacterCategories CharCategories { get; } = new();

    public void Clear()
    {
        CodepointUrlType.Clear();
        CharCategories.Clear();
    }

    // C++ `AnalyzeJapaneseText` (a free function).
    public static void AnalyzeJapaneseText(Text text, JapaneseTextAnalysis analysis,
                                           AnalyzerDiagnostics? diagnostics)
    {
        var diagnosticsSection = new AnalyzerDiagnostics.Section();
        analysis.CharCategories.Populate(new TextSlice(text));
        PopulateUrlSpans(text, analysis, diagnostics != null ? diagnosticsSection : null);
        if (diagnostics != null && diagnosticsSection.Messages.Count != 0)
        {
            diagnosticsSection.Title = "AnalyzeJapaneseText";
            diagnostics.Sections.Add(diagnosticsSection);
        }
    }

    private static void PopulateUrlSpans(Text text, JapaneseTextAnalysis analysis,
                                         AnalyzerDiagnostics.Section? diagnosticsSection)
    {
        List<UrlSpan> urlSpans = UrlMatcher.FindUrls(text);
        if (urlSpans.Count != 0)
        {
            List<UrlSpan.Type> codepointUrlType = analysis.CodepointUrlType;
            codepointUrlType.Clear();
            for (int i = 0; i < text.Size; ++i) codepointUrlType.Add(UrlSpan.Type.NONE);
            foreach (UrlSpan span in urlSpans)
            {
                for (int i = span.Begin; i < span.End; ++i) codepointUrlType[i] = span.SpanType;
            }
        }

        if (diagnosticsSection != null && urlSpans.Count != 0)
        {
            var message = new StringBuilder();
            message.Append("FindUrlSpans (").Append(urlSpans.Count).Append(" results):\n");
            for (int i = 0; i < urlSpans.Count; ++i)
            {
                if (i > 0) message.Append('\n');
                UrlSpan urlSpan = urlSpans[i];
                message.Append('[').Append(urlSpan.Begin).Append(", ").Append(urlSpan.End).Append(") ")
                       .Append(urlSpan.DebugString(text));
            }
            diagnosticsSection.AddMessage(message.ToString());
        }
    }
}
