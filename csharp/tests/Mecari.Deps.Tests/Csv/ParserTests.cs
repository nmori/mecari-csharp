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

// C# port of gloop/util/csv/parser_test.cc (benchmarks are not ported; the
// FUZZ_TEST is ported as a deterministic randomized test plus its seeds).

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Csv;

namespace Mecari.Deps.Tests.Csv;

internal static class CsvTestData
{
    public const string kMultTable =
        "0,0,0,0,0,0,0,0,0,0,0\n" +
        "0,1,2,3,4,5,6,7,8,9,10\n" +
        "0,2,4,6,8,10,12,14,16,18,20\n" +
        "0,3,6,9,12,15,18,21,24,27,30\n" +
        "0,4,8,12,16,20,24,28,32,36,40\n" +
        "0,5,10,15,20,25,30,35,40,45,50\n" +
        "0,6,12,18,24,30,36,42,48,54,60\n" +
        "0,7,14,21,28,35,42,49,56,63,70\n" +
        "0,8,16,24,32,40,48,56,64,72,80\n" +
        "0,9,18,27,36,45,54,63,72,81,90\n" +
        "0,10,20,30,40,50,60,70,80,90,100\n";

    public const string kMultTableTabs =
        "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\n" +
        "0\t1\t2\t3\t4\t5\t6\t7\t8\t9\t10\n" +
        "0\t2\t4\t6\t8\t10\t12\t14\t16\t18\t20\n" +
        "0\t3\t6\t9\t12\t15\t18\t21\t24\t27\t30\n" +
        "0\t4\t8\t12\t16\t20\t24\t28\t32\t36\t40\n" +
        "0\t5\t10\t15\t20\t" +
        "25\t30\t35\t40\t45\t50\n" +
        "0\t6\t12\t18\t24\t30\t36\t42\t48\t54\t60\n" +
        "0\t7\t14\t21\t28\t35\t42\t49\t56\t63\t70\n" +
        "0\t8\t16\t24\t32\t40\t48\t56\t64\t72\t80\n" +
        "0\t9\t18\t27\t36\t45\t54\t63\t72\t81\t90\n" +
        "0\t10\t20\t30\t40\t50\t60\t70\t80\t90\t100\n";

    public const string kCsvEmptyLeadingLines =
        "\n\n" +
        "George W. Bush,\"January 20, 2001\",Republican\n" +
        "Barack Obama,\"January 20, 2009\",Democratic\n";

    public const string kQuoteInField =
        "Name,Color,Personality\n" +
        "Elmo,Red,Friendly\n" +
        "Oscar,Gre\"e\"n,Grouchy\n" +
        "Cookie Monster,Blue,\"Friendly, Hungry\"\n" +
        "Big Bird,\"Yel\"low,Large\n" +
        "Snuffy,\"Br\"\"own\",Melancholy\n";

    public const string kNewlineFileContent =
        "Google,Rocks\r" +
        "Google,Rocks\r\n" +
        "Google,Rocks\r" +
        "Google,Rocks\n";

    public const string kNewlineFileContent1 = "Google,Rocks\r";

    public const string kNewlineFileContent2 = "Google,Rocks\r\n";

    public const string kMissingNewlineContent =
        "Google,Rocks\n" +
        "Google,Rocks\n" +
        "Google,Rocks\n" +
        "Google,Rocks";

    public const string kQuotedNewlineContent =
        "There,is,a,newline,here\n" +
        "\"There,is\na\",newline,here\n" +
        "\"There,is\r\na\",newline,here\n" +
        "\"There,is\ra\",newline,here\n";

    public const string kVariableFields =
        "Dopey,Doc,Sneezy,Sleepy,Happy,Grumpy,Bashful\n" +
        "Larry,Curly,Moe\n";

    public const string kQuotedQuotes =
        "One,Two,Th\"\"\"\"ree\n" +
        "Four,Fi\"\",\"\"ve,Six\n" +
        "Seven,Ei\"\"gh\"\"t,Nine\n";

    public const string kMisc =
        ",,,,,\n" +  // Empty fields
        "\n" +
        "\n" +
        "asdfsd\"asdfasdf";  // A quote in a field without a newline at the end

    public static byte[] B(string s) => Encoding.UTF8.GetBytes(s);

    public static IByteSource Source(string s) => new ArrayByteSource(B(s));

    public static string[] F(CsvRecord r) => r.FieldStrings();
}

// We can use this class instead of ArrayByteSource to simulate a ByteSource
// that contains multiple fragments. ArrayByteSource returns the entire array
// in one fragment.
internal sealed class MockChunkedByteSource(byte[] data, int blockSize) : IByteSource
{
    private ReadOnlyMemory<byte> _data = data;

    public long Available => _data.Length;

    public ReadOnlyMemory<byte> Peek() => _data[..Math.Min(blockSize, _data.Length)];

    public void Skip(long n) => _data = _data[(int)n..];
}

public class MultTableTest
{
    public static TheoryData<string> Cases() =>
        ["SimpleVecRangeBasedLoopFromRawPointer", "SimpleVecRangeBasedLoop", "ChunkedByteSource", "TabDelimiter"];

    private static CsvParser MakeParser(string name) => name switch
    {
        "SimpleVecRangeBasedLoopFromRawPointer" => new CsvParser(CsvTestData.Source(CsvTestData.kMultTable)),
        "SimpleVecRangeBasedLoop" => new CsvParser(CsvTestData.Source(CsvTestData.kMultTable)),
        "ChunkedByteSource" => new CsvParser(new MockChunkedByteSource(CsvTestData.B(CsvTestData.kMultTable), 5)),
        "TabDelimiter" => new CsvParser(CsvTestData.Source(CsvTestData.kMultTableTabs), (byte)'\t'),
        _ => throw new ArgumentException(name),
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ParsesMultiplicationTable(string name)
    {
        CsvParser parser = MakeParser(name);

        int row = 0;
        foreach (CsvRecord record in parser)
        {
            Assert.True(record.Ok);
            Assert.Equal(11, record.Fields.Count);
            Assert.Equal(row, record.Number);

            int col = 0;
            foreach (string field in record.FieldStrings())
            {
                Assert.True(int.TryParse(field, out int val));
                Assert.Equal(row * col, val);
                ++col;
            }
            ++row;
        }
        Assert.Equal(11, row);
    }
}

public class AssortedNewlinesTest
{
    public static TheoryData<string> Cases() =>
        [CsvTestData.kNewlineFileContent, CsvTestData.kNewlineFileContent1, CsvTestData.kNewlineFileContent2];

    [Theory]
    [MemberData(nameof(Cases))]
    public void ParsesAllRecords(string content)
    {
        // Test a few newline and EOF scenarios
        var parser = new CsvParser(CsvTestData.Source(content));

        foreach (CsvRecord record in parser)
        {
            Assert.True(record.Ok);
            Assert.Equal(["Google", "Rocks"], CsvTestData.F(record));
        }
    }
}

public class ParserTest
{
    [Fact]
    public void BreakFromLoop()
    {
        // Breaking out of the range-based for loop, we shouldn't leak any memory
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kMultTable));

        foreach (CsvRecord record in parser)
        {
            Assert.True(record.Ok);
            Assert.Equal(11, record.Fields.Count);

            if (record.Number == 4)
            {
                // Early termination
                break;
            }
        }
    }

    [Fact]
    public void VectorIterator()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kMultTable));

        CsvParser.Iterator it = parser.Begin();

        // This should advance *all* begin iterators, so the loop will start at
        // row 1 of the actual content.
        Assert.Equal(11, it.Current.Fields.Count);
        it.Increment();

        int i = 1;
        for (CsvParser.Iterator it2 = parser.Begin(); it2 != parser.End(); it2.Increment())
        {
            CsvRecord record = it2.Current;
            Assert.True(record.Ok);

            Assert.Equal(11, record.Fields.Count);
            Assert.Equal(i, record.Number);

            int j = 0;
            foreach (string field in record.FieldStrings())
            {
                Assert.True(int.TryParse(field, out int val));
                Assert.Equal(record.Number * j, val);
                ++j;
            }
            ++i;
        }

        Assert.Equal(parser.End(), it);
    }

    [Fact]
    public void IteratorEquality()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kMultTable));

        CsvParser.Iterator it1 = parser.Begin();
        CsvParser.Iterator it2 = parser.Begin();
        CsvParser.Iterator itEnd = parser.End();

        Assert.Equal(11, it1.Current.Fields.Count);
        Assert.Equal("0", CsvTestData.F(it1.Current)[1]);
        Assert.True(it1 == it2);
        Assert.True(it1 != itEnd);
        Assert.True(it2 != itEnd);

        // Advance one iterator, it should advance the other, but not to the end.
        it1.Increment();
        Assert.Equal("1", CsvTestData.F(it1.Current)[1]);
        Assert.Equal("1", CsvTestData.F(it2.Current)[1]);
        Assert.True(it1 == it2);
        Assert.True(it1 != itEnd);
        Assert.True(it2 != itEnd);

        // Advance the other iterator, and advance them all.
        it2.Increment();
        Assert.Equal("2", CsvTestData.F(it1.Current)[1]);
        Assert.Equal("2", CsvTestData.F(it2.Current)[1]);
        Assert.True(it1 == it2);
        Assert.True(it1 != itEnd);
        Assert.True(it2 != itEnd);

        // Now advance one of them to the end
        while (it2 != itEnd) it2.Increment();

        // The iterators should equal each other, and they should equal the
        // end iterator
        Assert.True(it1 == it2);
        Assert.True(it1 == itEnd);
        Assert.True(it2 == itEnd);
    }

    [Fact]
    public void DifferentRecordLengths()
    {
        // Test input which has a couple of empty lines
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kCsvEmptyLeadingLines));

        CsvParser.Iterator it = parser.Begin();

        // A record with just a newline is technically a record with one field
        // which has length 0.
        Assert.True(it.Current.Ok);
        Assert.Equal([""], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal([""], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["George W. Bush", "January 20, 2001", "Republican"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Barack Obama", "January 20, 2009", "Democratic"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void QuoteInNonQuotedField()
    {
        // Test parsing input which has an illegal quote in a field
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kQuoteInField));

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["Name", "Color", "Personality"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Elmo", "Red", "Friendly"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Oscar", "Green", "Grouchy"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Cookie Monster", "Blue", "Friendly, Hungry"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Big Bird", "Yellow", "Large"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Snuffy", "Br\"own", "Melancholy"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void LiteralQuotes()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kQuoteInField), (byte)',',
            CsvParser.Mode.LiteralQuotes);

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["Name", "Color", "Personality"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Elmo", "Red", "Friendly"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Oscar", "Gre\"e\"n", "Grouchy"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Cookie Monster", "Blue", "\"Friendly", " Hungry\""], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Big Bird", "\"Yel\"low", "Large"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Snuffy", "\"Br\"\"own\"", "Melancholy"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void CompleteParsing()
    {
        // Test to see if our iterator implementation will allow us to parse
        // the entire file directly to a vector.
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kMultTable));
        List<CsvRecord> results = [.. parser];

        int row = 0;
        foreach (CsvRecord record in results)
        {
            Assert.True(record.Ok);
            Assert.Equal(11, record.Fields.Count);
            Assert.Equal(row, record.Number);

            int col = 0;
            foreach (string field in record.FieldStrings())
            {
                Assert.True(int.TryParse(field, out int val));
                Assert.Equal(row * col, val);
                ++col;
            }
            ++row;
        }
        Assert.Equal(11, row);
    }

    [Fact]
    public void NoTrailingNewline()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kMissingNewlineContent));
        List<CsvRecord> results = [.. parser];

        Assert.Equal(4, results.Count);

        foreach (CsvRecord record in results)
        {
            Assert.True(record.Ok);
            Assert.Equal(["Google", "Rocks"], CsvTestData.F(record));
        }
    }

    [Fact]
    public void QuotedNewlines()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kQuotedNewlineContent));

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["There", "is", "a", "newline", "here"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["There,is\na", "newline", "here"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["There,is\na", "newline", "here"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["There,is\na", "newline", "here"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void VariableFieldWidth()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kVariableFields));

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["Dopey", "Doc", "Sneezy", "Sleepy", "Happy", "Grumpy", "Bashful"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Larry", "Curly", "Moe"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void QuotedQuotes()
    {
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kQuotedQuotes));

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["One", "Two", "Th\"ree"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Four", "Fi", "ve", "Six"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Seven", "Eight", "Nine"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void SlashEscaped()
    {
        const string kSlashEscaped = "One,Two,Three\n" +
            "\"Four\",\"Fi\\ve\",\"Si\\\n" +
            "x\"\n" +
            "\"Sev\\\"en\",\"Ei\\\"\\\"ght\",\"Nine\"";

        var parser = new CsvParser(CsvTestData.Source(kSlashEscaped), (byte)',', CsvParser.Mode.MysqlEscaping);

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["One", "Two", "Three"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Four", "Five", "Si\nx"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["Sev\"en", "Ei\"\"ght", "Nine"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void SlashEscapedDoubleQuotes()
    {
        const string kSlashEscaped = "\"One\",\"Tw\"\"o\",\"Three\"";

        var parser = new CsvParser(CsvTestData.Source(kSlashEscaped), (byte)',', CsvParser.Mode.MysqlEscaping);

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["One", "Tw\"o,Three"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void Misc()
    {
        // Test a couple of scenarios which don't really apply elsewhere
        var parser = new CsvParser(CsvTestData.Source(CsvTestData.kMisc));

        CsvParser.Iterator it = parser.Begin();

        Assert.True(it.Current.Ok);
        Assert.Equal(["", "", "", "", "", ""], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal([""], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal([""], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it.Current.Ok);
        Assert.Equal(["asdfsdasdfasdf"], CsvTestData.F(it.Current));

        it.Increment();
        Assert.True(it == parser.End());
    }

    [Fact]
    public void EmptyFile()
    {
        var parser = new CsvParser(CsvTestData.Source(""));
        CsvParser.Iterator it = parser.Begin();

        // If the file is empty, the begin iterator should equal the end iterator
        Assert.True(it == parser.End());
    }

    [Fact]
    public void SingleLine()
    {
        CsvRecord rec = CsvParser.ParseLine("a,b,c,d,e");
        Assert.True(rec.Ok);
        Assert.Equal(["a", "b", "c", "d", "e"], CsvTestData.F(rec));

        rec = CsvParser.ParseLine("a\tb\tc\td\te\n", '\t');
        Assert.True(rec.Ok);
        Assert.Equal(["a", "b", "c", "d", "e"], CsvTestData.F(rec));

        rec = CsvParser.ParseLine(",");
        Assert.True(rec.Ok);
        Assert.Equal(["", ""], CsvTestData.F(rec));

        // A string with a single space
        rec = CsvParser.ParseLine(" ");
        Assert.True(rec.Ok);
        Assert.Equal([" "], CsvTestData.F(rec));

        // The empty string
        rec = CsvParser.ParseLine("");
        Assert.True(rec.Ok);
        Assert.Equal([""], CsvTestData.F(rec));

        // A string with a single newline; same behavior as the empty string
        rec = CsvParser.ParseLine("\n");
        Assert.True(rec.Ok);
        Assert.Equal([""], CsvTestData.F(rec));
    }

    [Fact]
    public void SingleLineDifferentModes()
    {
        CsvRecord rec = CsvParser.ParseLine("a,b,\"c,d,e\"", ',');
        Assert.True(rec.Ok);
        Assert.Equal(["a", "b", "c,d,e"], CsvTestData.F(rec));

        rec = CsvParser.ParseLine("a,b,\"c,d,e\"", ',', CsvParser.Mode.LiteralQuotes);
        Assert.True(rec.Ok);
        Assert.Equal(["a", "b", "\"c", "d", "e\""], CsvTestData.F(rec));

        rec = CsvParser.ParseLine("\"One\",\"Tw\"\"o\",\"Three\"", ',', CsvParser.Mode.MysqlEscaping);
        Assert.True(rec.Ok);
        Assert.Equal(["One", "Tw\"o,Three"], CsvTestData.F(rec));
    }

    [Fact]
    public void Extract()
    {
        CsvRecord rec = CsvParser.ParseLine("a,b,c");
        Assert.True(rec.Ok);
        Assert.Equal(["a", "b", "c"], CsvTestData.F(rec));
    }

    [Fact]
    public void TrailingEmptyFieldNoNewline()
    {
        CsvRecord rec = CsvParser.ParseLine(
            "owner,job_x,0,100.0000,0.0000,0.0000,1000," +
            "10,100,\"PENDING,RUN\",");
        Assert.True(rec.Ok);
        Assert.Equal(["owner", "job_x", "0", "100.0000", "0.0000", "0.0000",
            "1000", "10", "100", "PENDING,RUN", ""], CsvTestData.F(rec));
    }

    // Not in C++: fields are bytes; multi-byte UTF-8 is preserved and only the
    // ASCII delimiter splits.
    [Fact]
    public void Utf8Bytes()
    {
        CsvRecord rec = CsvParser.ParseLine(CsvTestData.B("日本,\"語,テキスト\",x"), (byte)',');
        Assert.Equal(["日本", "語,テキスト", "x"], CsvTestData.F(rec));
        Assert.Equal(CsvTestData.B("日本"), rec.Fields[0]);
    }
}

public class ParserFuzzer
{
    private static void FuzzParser(byte[] csvInput, byte delim, CsvParser.Mode mode)
    {
        var parser = new CsvParser(new ArrayByteSource(csvInput), delim, mode);
        long recordOrder = 0;
        bool lastWasError = false;
        foreach (CsvRecord rec in parser)
        {
            Assert.False(lastWasError);
            Assert.Equal(recordOrder, rec.Number);
            ++recordOrder;
            if (!rec.Ok)
            {
                Assert.Equal(StatusCode.Internal, rec.Status!.Code);
                lastWasError = true;
                continue;
            }
            Assert.NotNull(rec.Fields);
        }
    }

    [Fact]
    public void FuzzParserSeeds()
    {
        FuzzParser(CsvTestData.B(CsvTestData.kMultTable), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kMultTableTabs), (byte)'\t', CsvParser.Mode.MysqlEscaping);
        FuzzParser(CsvTestData.B(CsvTestData.kMultTableTabs), (byte)'\t', CsvParser.Mode.MysqlEscaping);
        FuzzParser(CsvTestData.B(CsvTestData.kCsvEmptyLeadingLines), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kQuoteInField), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kNewlineFileContent), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kNewlineFileContent1), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kNewlineFileContent2), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kMissingNewlineContent), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kQuotedNewlineContent), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kVariableFields), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kQuotedQuotes), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser(CsvTestData.B(CsvTestData.kMisc), (byte)',', CsvParser.Mode.Rfc4180);
        FuzzParser("a,\0;'"u8.ToArray(), 0, CsvParser.Mode.LiteralQuotes);
    }

    [Fact]
    public void FuzzParserRandom()
    {
        var rng = new Random(4180);
        byte[] alphabet = "ab,\t;\"\\\r\n\0 "u8.ToArray();
        for (int trial = 0; trial < 3000; ++trial)
        {
            var input = new byte[rng.Next(0, 64)];
            for (int i = 0; i < input.Length; ++i)
            {
                input[i] = rng.Next(4) == 0 ? (byte)rng.Next(256) : alphabet[rng.Next(alphabet.Length)];
            }
            byte delim = rng.Next(3) == 0 ? (byte)rng.Next(256) : alphabet[rng.Next(alphabet.Length)];
            FuzzParser(input, delim, (CsvParser.Mode)rng.Next(3));
        }
    }
}
