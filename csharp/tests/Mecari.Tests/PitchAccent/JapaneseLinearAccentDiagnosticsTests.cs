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


// C# port of mecari/pitch_accent/japanese_linear_accent_diagnostics_test.cc.

using Mecari.PitchAccent;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari.Tests.PitchAccent;

public class JapaneseLinearAccentDiagnosticsTest
{
    private static DebugFeature Df(string key, float value, uint index, float score, uint fingerprint) =>
        new()
        {
            Key = System.Text.Encoding.UTF8.GetBytes(key), Value = value, Index = index, Score = score,
            Fingerprint = fingerprint,
        };

    [Fact]
    public void AccentFeaturesAndScoresDiagnosticsFormatsAndSorts()
    {
        List<DebugFeature> dfvec =
        [
            Df("low_score", 1.0f, 10, 0.5f, 0),
            Df("invalid_feature", 1.0f, IndexedFloatFeature.InvalidIndex, 99.0f, 0),
            Df("high_score", 1.0f, 20, 3.2f, 0),
            Df("med_score", 1.0f, 30, 1.5f, 0),
        ];

        string formatted = JapaneseLinearAccentDiagnostics.AccentFeaturesAndScoresDiagnostics(dfvec);

        // Invalid feature must be filtered out.
        Assert.DoesNotContain("invalid_feature", formatted);

        // Must be sorted in descending order of score: 3.20 -> 1.50 -> 0.50.
        int highPos = formatted.IndexOf("high_score", StringComparison.Ordinal);
        int medPos = formatted.IndexOf("med_score", StringComparison.Ordinal);
        int lowPos = formatted.IndexOf("low_score", StringComparison.Ordinal);

        Assert.NotEqual(-1, highPos);
        Assert.NotEqual(-1, medPos);
        Assert.NotEqual(-1, lowPos);

        Assert.True(highPos < medPos);
        Assert.True(medPos < lowPos);

        Assert.Contains("3.20\thigh_score\t1\t20", formatted);
    }

    [Fact]
    public void AccentFeaturesAndScoresDiagnosticsHandlesEmpty()
    {
        Assert.Empty(JapaneseLinearAccentDiagnostics.AccentFeaturesAndScoresDiagnostics([]));

        List<DebugFeature> onlyInvalid =
        [
            Df("invalid", 1.0f, IndexedFloatFeature.InvalidIndex, 1.0f, 0),
        ];
        Assert.Empty(JapaneseLinearAccentDiagnostics.AccentFeaturesAndScoresDiagnostics(onlyInvalid));
    }
}
