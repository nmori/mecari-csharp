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

// C# port of mecari/pitch_accent/japanese_linear_accent_diagnostics.h/.cc.

using System.Globalization;
using System.Text;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari.PitchAccent;

public static class JapaneseLinearAccentDiagnostics
{
    public static string AccentFeaturesAndScoresDiagnostics(IReadOnlyList<DebugFeature> dfvec)
    {
        var result = new StringBuilder();
        if (dfvec.Count == 0) return "";

        // Sort by score and skip unindexed features.
        var order = new List<int>(dfvec.Count);
        for (int i = 0; i < dfvec.Count; ++i)
        {
            if (dfvec[i].Index != IndexedFloatFeature.InvalidIndex)
            {
                order.Add(i);
            }
        }
        if (order.Count == 0) return "";
        // Stable sort (C++ order on ties is unspecified).
        int[] sorted = [.. order.OrderByDescending(i => dfvec[i].Score)];

        void DebugFeatureString(in DebugFeature df)
        {
            result.Append(df.Score.ToString("F2", CultureInfo.InvariantCulture)).Append('\t')
                .Append(Encoding.UTF8.GetString(df.Key ?? [])).Append('\t')
                .Append(StrCatFloat(df.Value)).Append('\t')
                .Append(df.Index.ToString(CultureInfo.InvariantCulture));
        }
        for (int i = 0; i < sorted.Length - 1; ++i)
        {
            DebugFeatureString(dfvec[sorted[i]]);
            result.Append('\n');
        }
        DebugFeatureString(dfvec[sorted[^1]]);
        return result.ToString();
    }

    // absl::StrCat(float): "%.6g"-like formatting.
    private static string StrCatFloat(float f)
    {
        double d = f;
        if (double.IsNaN(d)) return "nan";
        if (double.IsPositiveInfinity(d)) return "inf";
        if (double.IsNegativeInfinity(d)) return "-inf";
        if (d == 0) return double.IsNegative(d) ? "-0" : "0";
        return d.ToString("G6", CultureInfo.InvariantCulture).Replace('E', 'e');
    }
}
