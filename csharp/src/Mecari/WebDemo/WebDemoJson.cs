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

// C#-only (no C++ counterpart): serializes `MecariWebDemoEngine` results as
// the JSON lines emitted by `csharp/.oracle/oracle.js` (which drives the
// official WASM build of mecari/web_demo/mecari_wasm_wrapper.cc), so the
// port can be compared byte-for-byte with the reference:
//
//   {"input":..,"normalized":..,"tokens":[{"ws":..,"surface":..,"norm":..,
//     "semiotic":..,"prons":[{"pron":..,"hasAccent":..,"phraseStart":..,
//     "accentType":..,"foreign":..}]}]}            (+ "lattice", "accentLattice")
//   {"input":..,"error":..}                         (on failure)
//
// Strings are escaped exactly like JavaScript's `JSON.stringify`.

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.WebDemo;

public static class WebDemoJson
{
    /// <summary>
    /// Analyzes <paramref name="line"/> with <paramref name="modelId"/> and
    /// returns one oracle JSON line (without the trailing newline). Analysis
    /// errors (<see cref="StatusException"/>) produce <c>{"input","error"}</c>.
    /// </summary>
    public static string AnalyzeToOracleJson(MecariWebDemoEngine engine, string modelId, string line,
                                             bool includeLattice = false)
    {
        WebDemoAnalysisResult result;
        try
        {
            result = engine.Analyze(modelId, line);
        }
        catch (StatusException e)
        {
            return ErrorToOracleJson(line, e.Message);
        }
        return ToOracleJson(line, result, includeLattice);
    }

    /// <summary>Serializes a successful analysis (oracle.js <c>out</c> object).</summary>
    public static string ToOracleJson(string input, WebDemoAnalysisResult result, bool includeLattice = false)
    {
        var sb = new StringBuilder();
        sb.Append("{\"input\":");
        AppendString(sb, input);
        sb.Append(",\"normalized\":");
        AppendString(sb, result.NormalizedText);
        sb.Append(",\"tokens\":[");
        for (int i = 0; i < result.Tokens.Count; ++i)
        {
            if (i != 0) sb.Append(',');
            WebDemoToken t = result.Tokens[i];
            sb.Append("{\"ws\":");
            AppendString(sb, t.LeadingWhitespace);
            sb.Append(",\"surface\":");
            AppendString(sb, t.Surface);
            sb.Append(",\"norm\":");
            AppendString(sb, t.NormalizedSurface);
            sb.Append(",\"semiotic\":").Append(t.IsSemiotic ? "true" : "false");
            sb.Append(",\"prons\":[");
            for (int j = 0; j < t.PronParts.Count; ++j)
            {
                if (j != 0) sb.Append(',');
                WebDemoPronPart p = t.PronParts[j];
                sb.Append("{\"pron\":");
                AppendString(sb, p.Pronunciation);
                sb.Append(",\"hasAccent\":").Append(p.HasAccent ? "true" : "false");
                sb.Append(",\"phraseStart\":").Append(p.PhraseStart ? "true" : "false");
                sb.Append(",\"accentType\":").Append(p.AccentType);
                sb.Append(",\"foreign\":").Append(p.IsForeignScript ? "true" : "false");
                sb.Append('}');
            }
            sb.Append("]}");
        }
        sb.Append(']');
        if (includeLattice)
        {
            sb.Append(",\"lattice\":");
            AppendString(sb, result.LatticeJson);
            sb.Append(",\"accentLattice\":");
            AppendString(sb, result.AccentLatticeJson);
        }
        sb.Append('}');
        return sb.ToString();
    }

    /// <summary>Serializes a failed analysis (oracle.js error object).</summary>
    public static string ErrorToOracleJson(string input, string message)
    {
        var sb = new StringBuilder();
        sb.Append("{\"input\":");
        AppendString(sb, input);
        sb.Append(",\"error\":");
        AppendString(sb, message);
        sb.Append('}');
        return sb.ToString();
    }

    /// <summary>Appends <paramref name="s"/> as a JSON string literal, escaped like <c>JSON.stringify</c>.</summary>
    public static void AppendString(StringBuilder sb, string s)
    {
        sb.Append('"');
        for (int i = 0; i < s.Length; ++i)
        {
            char c = s[i];
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20)
                    {
                        AppendUnicodeEscape(sb, c);
                    }
                    else if (char.IsHighSurrogate(c))
                    {
                        if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                        {
                            sb.Append(c).Append(s[++i]);
                        }
                        else
                        {
                            AppendUnicodeEscape(sb, c);  // Lone surrogate (well-formed JSON.stringify).
                        }
                    }
                    else if (char.IsLowSurrogate(c))
                    {
                        AppendUnicodeEscape(sb, c);
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }
        sb.Append('"');
    }

    private static void AppendUnicodeEscape(StringBuilder sb, char c) =>
        sb.Append("\\u").Append(((int)c).ToString("x4"));
}
