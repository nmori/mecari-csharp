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

// C# port of mecari/foreign_script/foreign_to_kana/tools/align_training_data_test.cc.

using System.Text;
using Mecari.ForeignScript.ForeignToKana.Tools;

namespace Mecari.Tests.ForeignScript.ForeignToKana.Tools;

public sealed class AlignTest
{
    [Fact]
    public void RunTests()
    {
        string contents = Encoding.UTF8.GetString(ForeignToKanaTestData.ReadLf(
            "mecari/foreign_script/foreign_to_kana/tools/testdata/align_training_data.test"));
        string[] sections = contents.Split("\n--\n");
        Assert.Equal(2, sections.Length);

        var pairs = new List<TrainingPair>();
        foreach (string line in sections[0].Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith('#')) continue;
            string[] parts = line.Split('\t');
            if (parts.Length == 2)
            {
                pairs.Add(new TrainingPair(parts[0], parts[1]));
            }
        }

        var aligner = new EMAligner(maxGraphemeSpan: 4, maxRomajiSpan: 4, iterations: 10);
        aligner.Train(pairs);

        var output = new StringBuilder();
        foreach (TrainingPair pair in pairs)
        {
            EMAligner.Alignment alignment = aligner.Align(pair.Surface, pair.Hiragana);
            var alignedStr = new StringBuilder();
            foreach ((string g, string r) in alignment)
            {
                alignedStr.Append('[').Append(g).Append('|').Append(r).Append(']');
            }
            output.Append(pair.Surface).Append('\t').Append(pair.Hiragana).Append('\t').Append(alignedStr).Append('\n');
        }

        Assert.Equal(sections[1], output.ToString());
    }
}
