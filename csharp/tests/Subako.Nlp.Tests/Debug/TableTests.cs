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

// C# port of subako_nlp/debug/table_test.cc.

using Mecari.Deps.Abseil;
using DebugTable = Subako.Nlp.Debugging.Table;
using DebugTableBuilder = Subako.Nlp.Debugging.TableBuilder;

namespace Subako.Nlp.Tests.Debugging;

public class Table
{
    [Fact]
    public void Empty1()
    {
        Assert.Empty(DebugTable.AsTable([]));
    }

    [Fact]
    public void Empty2()
    {
        Assert.Empty(DebugTable.AsTable([[]]));
    }

    [Fact]
    public void SingleCell()
    {
        Assert.Equal("Hello!", DebugTable.AsTable([["Hello!"]]));
    }

    [Fact]
    public void MismatchedRows()
    {
        Assert.Throws<StatusException>(() =>
        {
            DebugTable.AsTable([["First row"], ["Second row"], ["Third row", "Has an extra cell"]]);
        });
    }

    [Fact]
    public void TooManyHeaders()
    {
        Assert.Throws<StatusException>(() =>
        {
            DebugTable.AsTable([["First row"], ["Second row"], ["Third row"]], headers: ["One", "Two"]);
        });
    }

    [Fact]
    public void NotEnoughHeaders()
    {
        Assert.Throws<StatusException>(() =>
        {
            DebugTable.AsTable([["First", "row"], ["Second", "row"], ["Third", "row"]], headers: ["Header"]);
        });
    }

    [Fact]
    public void OnlyHeaders()
    {
        Assert.Equal("One  Two", DebugTable.AsTable([], ["One", "Two"]));
    }

    [Fact]
    public void Ascii()
    {
        Assert.Equal("Column 1  Column 2\n" +
                     "     1.5         2",
            DebugTable.AsTable([["Column 1", "Column 2"], ["1.5", "2"]]));
    }

    [Fact]
    public void OneBigCell()
    {
        Assert.Equal("A                                    B  C\n" +
                     "1                                    1  1\n" +
                     "2                                    2  2\n" +
                     "3                                    3  3\n" +
                     "4  Surprise crazy long content !!!!!!!  4\n" +
                     "5                                    5  5",
            DebugTable.AsTable([
                ["A", "B", "C"],
                ["1", "1", "1"],
                ["2", "2", "2"],
                ["3", "3", "3"],
                ["4", "Surprise crazy long content !!!!!!!", "4"],
                ["5", "5", "5"],
            ]));
    }

    // Verify that column width are computed by codepoint. A single multi-byte
    // character is treated as such.
    [Fact]
    public void MultiByte()
    {
        Assert.Equal("A  B  C\n" +
                     "ε  1  1\n" +
                     "2  2  2\n" +
                     "3  3  3\n" +
                     "4  4  4\n" +
                     "5  5  5",
            DebugTable.AsTable([
                ["A", "B", "C"],
                ["ε", "1", "1"],
                ["2", "2", "2"],
                ["3", "3", "3"],
                ["4", "4", "4"],
                ["5", "5", "5"],
            ]));
    }

    // Fullwidth characters get treated a 2 regular characters in order to line
    // everything up correctly.
    [Fact]
    public void Fullwidth()
    {
        Assert.Equal(" A  B  C\n" +
                     "🏺  1  1\n" +
                     " 2  2  2\n" +
                     " 3  3  3\n" +
                     " 4  4  4\n" +
                     " 5  5  5",
            DebugTable.AsTable([
                ["A", "B", "C"],
                ["🏺", "1", "1"],
                ["2", "2", "2"],
                ["3", "3", "3"],
                ["4", "4", "4"],
                ["5", "5", "5"],
            ]));
    }

    // We can't really get combining characters right because we don't know how they
    // will ultimately render, but here's an aspirational test.
    [Fact]
    public void DISABLED_CombiningCharacters()
    {
        Assert.Skip("Disabled in the C++ test");
        Assert.Equal(" A  B  C\n" +
                     "🤙🏾  1  1\n" +
                     " 2  2  2\n" +
                     " 3  3  3\n" +
                     " 4  4  4\n" +
                     " 5  5  5",
            DebugTable.AsTable([
                ["A", "B", "C"],
                ["🤙🏾", "1", "1"],
                ["2", "2", "2"],
                ["3", "3", "3"],
                ["4", "4", "4"],
                ["5", "5", "5"],
            ]));
    }

    [Fact]
    public void CenteredHeaders()
    {
        Assert.Equal("        A                B      \n" +
                     "Some nice content      Even more\n" +
                     "      Another row  Full of stuff",
            DebugTable.AsTable([["Some nice content", "Even more"], ["Another row", "Full of stuff"]],
                headers: ["A", "B"]));
    }

    // Check that if an extra space is needed to correctly center the headers,
    // it's correspondingly added to all rows.
    [Fact]
    public void AdjustedCenteredHeaders()
    {
        Assert.Equal("        A!                B!      \n" +
                     " Some nice content       Even more\n" +
                     "       Another row   Full of stuff",
            DebugTable.AsTable([["Some nice content", "Even more"], ["Another row", "Full of stuff"]],
                headers: ["A!", "B!"]));
    }
}

public class TableBuilder
{
    [Fact]
    public void EmptyBuilder()
    {
        Assert.Equal(DebugTable.AsTable([]), new DebugTableBuilder().Build());
    }

    [Fact]
    public void RowsOnly()
    {
        var builder = new DebugTableBuilder();
        builder.AddRow(["A", "B", "C"]);
        builder.AddRow(["1", "2", "3"]);

        Assert.Equal(DebugTable.AsTable([["A", "B", "C"], ["1", "2", "3"]]), builder.Build());
    }

    [Fact]
    public void HeadersOnly()
    {
        var builder = new DebugTableBuilder();
        builder.SetHeaders(["X", "Y", "Z"]);

        Assert.Equal(DebugTable.AsTable([], ["X", "Y", "Z"]), builder.Build());
    }

    [Fact]
    public void RowsAndHeaders()
    {
        var builder = new DebugTableBuilder();
        builder.SetHeaders(["X", "Y", "Z"]);
        builder.AddRow(["A", "B", "C"]);
        builder.AddRow(["1", "2", "3"]);

        Assert.Equal(DebugTable.AsTable([["A", "B", "C"], ["1", "2", "3"]], ["X", "Y", "Z"]), builder.Build());
    }
}
