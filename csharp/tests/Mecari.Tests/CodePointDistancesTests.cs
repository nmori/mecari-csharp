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


// C# port of mecari/code_point_distances_test.cc.

namespace Mecari.Tests;

public class CodePointDistancesTest
{
    [Fact]
    public void Basic()
    {
        Text text = Text.FromUTF8("=A-BC=");
        CodePointDistances distances = CodePointDistances.Find(text, i =>
            text.CodePoint(i) == 'A' || text.CodePoint(i) == 'B' || text.CodePoint(i) == 'C');
        Assert.Null(distances.PrecedingDistance(0));       // =
        Assert.Equal(0u, distances.PrecedingDistance(1));  // A
        Assert.Equal(1u, distances.PrecedingDistance(2));  // -
        Assert.Equal(0u, distances.PrecedingDistance(3));  // B
        Assert.Equal(0u, distances.PrecedingDistance(4));  // C
        Assert.Equal(1u, distances.PrecedingDistance(5));  // =
        Assert.Equal(2u, distances.PrecedingDistance(6));

        Assert.Equal(1u, distances.FollowingDistance(0));  // =
        Assert.Equal(0u, distances.FollowingDistance(1));  // A
        Assert.Equal(1u, distances.FollowingDistance(2));  // -
        Assert.Equal(0u, distances.FollowingDistance(3));  // B
        Assert.Equal(0u, distances.FollowingDistance(4));  // C
        Assert.Null(distances.FollowingDistance(5));       // =
        Assert.Null(distances.FollowingDistance(6));
    }

    [Fact]
    public void NoMatch()
    {
        Text text = Text.FromUTF8("A");
        CodePointDistances distances = CodePointDistances.Find(text, _ => false);
        Assert.Null(distances.PrecedingDistance(0));
        Assert.Null(distances.PrecedingDistance(1));
        Assert.Null(distances.FollowingDistance(0));
        Assert.Null(distances.FollowingDistance(1));
    }
}
