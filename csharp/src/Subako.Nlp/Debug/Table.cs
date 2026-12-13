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

// C# port of subako_nlp/debug/table.h/.cc.
//
// Cells are .NET strings (this is debug output); widths are computed per
// code point (Rune) with East Asian Width Fullwidth/Wide counting as 2.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;

namespace Subako.Nlp.Debugging;

/// <summary>Text tables for debug output (port of <c>table.h</c>).</summary>
public static class Table
{
    private enum TextAlign
    {
        Left,
        Right,
        Center,
    }

    private static int CodePointWidth(int codePoint)
    {
        var type = (UEastAsianWidth)UChar.GetIntPropertyValue(codePoint, UProperty.EastAsianWidth);
        if (type == UEastAsianWidth.Fullwidth || type == UEastAsianWidth.Wide)
        {
            return 2;
        }
        return 1;
    }

    private static int TextWidth(string text)
    {
        int width = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            width += CodePointWidth(r.Value);
        }
        return width;
    }

    private static int[] ColumnWidths(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<string> headers)
    {
        int rowLength = rows.Count == 0 ? headers.Count : rows[0].Count;
        var widths = new int[rowLength];

        foreach (IReadOnlyList<string> row in rows)
        {
            if (row.Count != rowLength)
            {
                throw Status.InvalidArgument("Row lengths must match. First row had length " + rowLength +
                                             " and at least one other row had length " + row.Count);
            }
            for (int i = 0; i < row.Count; i++)
            {
                widths[i] = Math.Max(widths[i], TextWidth(row[i]));
            }
        }

        if (headers.Count != 0 && headers.Count != rowLength)
        {
            throw Status.InvalidArgument("Row lengths must match. Rows had length " + rowLength +
                                         " but header row had " + headers.Count + " items");
        }

        for (int i = 0; i < headers.Count; i++)
        {
            int headerWidth = TextWidth(headers[i]);
            widths[i] = Math.Max(widths[i], headerWidth);
            if ((widths[i] - headerWidth) % 2 != 0)
            {
                // Increment width by 1 so the header can be centered evenly.
                widths[i]++;
            }
        }

        return widths;
    }

    private static string RowToString(IReadOnlyList<string> row, int[] widths, TextAlign align)
    {
        var renderedCells = new List<string>();
        for (int i = 0; i < row.Count; i++)
        {
            int columnWidth = widths[i];
            int contentWidth = TextWidth(row[i]);

            int spacesBefore = 0, spacesAfter = 0;
            switch (align)
            {
                case TextAlign.Left:
                    spacesAfter = columnWidth - contentWidth;
                    break;
                case TextAlign.Right:
                    spacesBefore = columnWidth - contentWidth;
                    break;
                case TextAlign.Center:
                    spacesBefore = (columnWidth - contentWidth) / 2;
                    spacesAfter = (columnWidth - contentWidth) / 2;
                    break;
            }

            renderedCells.Add(new string(' ', spacesBefore) + row[i] + new string(' ', spacesAfter));
        }
        return string.Join("  ", renderedCells);
    }

    /// <summary>
    /// Creates a text representation of the provided rows. Headers are
    /// optional (centered); cells are right-aligned. Throws StatusException
    /// (InvalidArgument) if row lengths don't match.
    /// </summary>
    public static string AsTable(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<string>? headers = null)
    {
        headers ??= [];
        int[] widths = ColumnWidths(rows, headers);

        var renderedItems = new List<string>(rows.Count + (headers.Count == 0 ? 0 : 1));
        if (headers.Count != 0)
        {
            renderedItems.Add(RowToString(headers, widths, TextAlign.Center));
        }
        foreach (IReadOnlyList<string> row in rows)
        {
            renderedItems.Add(RowToString(row, widths, TextAlign.Right));
        }
        return string.Join("\n", renderedItems);
    }
}

/// <summary>Dynamically builds a table from individual rows (port of <c>TableBuilder</c>).</summary>
public sealed class TableBuilder
{
    private readonly List<IReadOnlyList<string>> _rows = [];
    private List<string> _headers = [];

    /// <summary>Appends <paramref name="row"/> to the end of the table.</summary>
    public void AddRow(IReadOnlyList<string> row) => _rows.Add([.. row]);

    /// <summary>Resets the header row content.</summary>
    public void SetHeaders(IReadOnlyList<string> headers) => _headers = [.. headers];

    /// <summary>Generates a text representation of the current rows. See <see cref="Table.AsTable"/>.</summary>
    public string Build() => Table.AsTable(_rows, _headers);
}
