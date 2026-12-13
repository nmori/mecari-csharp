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

// C# port of mecari/foreign_script/foreign_to_kana/foreign_to_kana_viz_test.cc.

using Mecari.ForeignScript.ForeignToKana;

namespace Mecari.Tests.ForeignScript.ForeignToKana;

public sealed class ForeignToKanaVizTest
{
    private readonly ForeignToKanaConverter _converter =
        ForeignToKanaConverter.Create(ForeignToKanaTestModels.BuildTestModelBuffer());

    [Fact]
    public void EmptyInputReturnsEmpty()
    {
        Assert.Equal("", ForeignToKanaViz.GetLatticeJson(_converter, ""));
    }

    [Fact]
    public void ValidInputProducesJson()
    {
        string json = ForeignToKanaViz.GetLatticeJson(_converter, "world");

        Assert.Contains("\"text\":\"world\"", json);
        Assert.Contains("\"nodes\":[", json);
        Assert.Contains("\"edges\":[", json);
        Assert.Contains("\"label\":\"wa\\n0.00\"", json);
        Assert.Contains("\"showEdgeLabels\":\"hover\"", json);
        Assert.Contains("\"selected\"", json);

        // Check that BOS and EOS are not included in nodes.
        Assert.DoesNotContain("\"label\":\"BOS\"", json);
        Assert.DoesNotContain("\"label\":\"EOS\"", json);
    }
}
