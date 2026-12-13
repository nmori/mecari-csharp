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

// C# port of subako_nlp/unicode/grapheme_clusters_test.cc.

using Subako.Nlp.Unicode;
using static Subako.Nlp.Tests.Unicode.TestBytes;

namespace Subako.Nlp.Tests.Unicode;

internal static class GraphemeClustersTestUtil
{
    public static readonly bool[] kThaiBoundaries =
    [
        // เ
        true, false, false,
        // มื่
        true, false, false, false, false, false, false, false, false,
        // อ
        true, false, false,
        // แ
        true, false, false,
        // ร
        true, false, false,
        // ก
        true, false, false,
        // เ
        true, false, false,
        // ริ่
        true, false, false, false, false, false, false, false, false,
        // ม
        true, false, false,
        // <length>
        true,
    ];

    public static List<string> Strings(List<ReadOnlyMemory<byte>> slices) =>
        slices.Select(s => Str(s.Span)).ToList();
}

public class CountGraphemeClusters
{
    [Fact]
    public void Basic()
    {
        Assert.Equal(9, GraphemeClusters.CountGraphemeClusters(U8("เมื่อแรกเริ่ม")));
    }
}

public class GetGraphemeClusterBoundariesSet
{
    [Fact]
    public void Basic()
    {
        byte[] text = U8("เมื่อแรกเริ่ม");
        bool[] result = GraphemeClusters.GetGraphemeClusterBoundariesSet(text);
        Assert.Equal(GraphemeClustersTestUtil.kThaiBoundaries, result.AsSpan(0, text.Length + 1).ToArray());
    }
}

public class SplitGraphemeClusters
{
    [Fact]
    public void Basic()
    {
        Assert.Equal(["h", "e", "l", "l", "o"],
            GraphemeClustersTestUtil.Strings(GraphemeClusters.SplitGraphemeClusters(U8("hello"))));
    }

    [Fact]
    public void ThaiText()
    {
        Assert.Equal(["เ", "มื่", "อ", "แ", "ร", "ก", "เ", "ริ่", "ม"],
            GraphemeClustersTestUtil.Strings(GraphemeClusters.SplitGraphemeClusters(U8("เมื่อแรกเริ่ม"))));
    }

    [Fact]
    public void Empty()
    {
        Assert.Empty(GraphemeClusters.SplitGraphemeClusters(U8("")));
    }
}

public class GetGraphemeClusterBoundariesSetFromSpan
{
    [Fact]
    public void Basic()
    {
        byte[] text = U8("เมื่อแรกเริ่ม");
        List<ReadOnlyMemory<byte>> clusters =
        [
            U8("เ"), U8("มื่"), U8("อ"), U8("แ"), U8("ร"), U8("ก"), U8("เ"), U8("ริ่"), U8("ม"),
        ];
        bool[] result = GraphemeClusters.GetGraphemeClusterBoundariesSet(text, clusters);
        Assert.Equal(GraphemeClustersTestUtil.kThaiBoundaries, result.AsSpan(0, text.Length + 1).ToArray());
    }
}
