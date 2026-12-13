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

// C# port of gloop/util/csv/parser.h/.cc (util::csv::Parser, Record,
// ParseLine). Works on bytes like the C++ code; fields are byte arrays
// (UTF-8 text stays UTF-8). The CSV writer (writer.h) is not used by Mecari
// and is not ported.
//
// This is a simple implementation of a CSV file parser, which attempts to
// comply with the quasi-spec given in RFC 4180.
//
// These classes parse a RFC 4180-compliant CSV file and return the results
// via an iterator-based interface. The Parser will only hold as much as one
// Record (line) of the CSV file in memory at a time, so it is efficient at
// parsing large files. CsvParser is thread-unsafe.
//
// The primary method of interacting with the parser is through the iterator
// interface (Begin()/End()) or foreach. (Note: You may obtain multiple
// iterators from the parser, but because the Parser iterator has input
// semantics, advancing one iterator also advances any outstanding iterators
// as well.)
//
// The parser expects input to be well-formed, as per RFC 4180. However,
// not all CSV producers create such input, so we allow a few exceptions:
//  - Separate records in the same input stream may have different numbers
//    of fields. How to handle this case is left to the caller.
//  - For the purposes of the format, we consider any of '\n', '\r', and '\r\n'
//    to be valid newline delimiters. They will be collapsed throughout the
//    file, even when quoted.
//  - The last record in a file may omit the trailing newline.
//  - Fields may be partially quoted. i.e., quotes do not have to appear at
//    the beginning of a field, but any quote within a field will be assumed
//    to start a quoted part of that field.
//  - There is an option to not treat quotes as special.
//  - There is an option to parse using MySQL-style escaping. This is similar to
//    RFC-4180 except that quotes are backslash escaped within a
//    quoted field.
//
// An attempt to parse the empty file, will result in Begin() == End(),
// returning no Records. Empty lines will return one Record with a single empty
// field.
//
// Errors are reported per-record through the Record.Status field. If the
// parser encounters an error when looking at a record, it will return that
// record with the appropriate error code, and continue parsing from the next
// line delimiter in the input file.

using System.Collections;
using System.Diagnostics;
using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari.Deps.Csv;

/// <summary>
/// A single line in the CSV file (util::csv::Record).
/// Note: Records may span text file lines if newline characters are
/// appropriately quoted.
/// </summary>
public sealed class CsvRecord
{
    internal readonly List<byte[]> FieldList = [];

    internal CsvRecord(long number)
    {
        Number = number;
    }

    /// <summary>Returns the fields in this record (raw bytes).</summary>
    public IReadOnlyList<byte[]> Fields => FieldList;

    /// <summary>Returns the fields decoded as UTF-8 strings.</summary>
    public string[] FieldStrings()
    {
        var res = new string[FieldList.Count];
        for (int i = 0; i < res.Length; i++) res[i] = Encoding.UTF8.GetString(FieldList[i]);
        return res;
    }

    /// <summary>
    /// Returns the number of this record, counted from 0 as the first record in
    /// the input.
    /// </summary>
    public long Number { get; }

    /// <summary>
    /// Returns the status of the record: null if OK. Parsing of a record will
    /// halt on the first error, which will be returned through this status
    /// object. The error code will be INTERNAL.
    /// </summary>
    public StatusException? Status { get; internal set; }

    /// <summary>True if <see cref="Status"/> is OK.</summary>
    public bool Ok => Status is null;
}

/// <summary>CSV parser (util::csv::Parser). See file-level comments.</summary>
public sealed class CsvParser : IEnumerable<CsvRecord>
{
    public enum Mode
    {
        // Normal mode per RFC4180.
        Rfc4180,
        // Treat quotes as literal quotes (i.e. not a special character).
        LiteralQuotes,
        // Allow MySQL-style escaping, which is similar to RFC-4180 except that
        // quotes are backslash-escaped within quoted fields.
        MysqlEscaping,
    }

    /// <summary>
    /// Input iterator. The referenced record is only valid until the iterator
    /// is next incremented (it is the parser's current record).
    /// </summary>
    public struct Iterator : IEquatable<Iterator>
    {
        private readonly CsvParser _parser;
        private bool _isEnd;

        internal Iterator(CsvParser parser, bool isEnd)
        {
            _parser = parser;
            _isEnd = isEnd;
        }

        /// <summary>C++ operator* / operator-&gt;.</summary>
        public readonly CsvRecord Current => _parser._record;

        /// <summary>C++ operator++ (prefix).</summary>
        public void Increment()
        {
            _parser.Advance();

            if (!_parser._hasMoreData) _isEnd = true;
        }

        public static Iterator operator ++(Iterator it)
        {
            it.Increment();
            return it;
        }

        public readonly bool Equals(Iterator that)
        {
            // The parser may have been advanced by some other iterator, so we
            // need to possibly update our is_end_ state.
            bool atEnd = _isEnd || !_parser._hasMoreData;
            bool thatAtEnd = that._isEnd || !that._parser._hasMoreData;

            // Iterators are equal they belong to the same parser, and are
            // either both at the end, or not both at the end.
            return ReferenceEquals(_parser, that._parser) && atEnd == thatAtEnd;
        }

        public override readonly bool Equals(object? obj) => obj is Iterator other && Equals(other);

        public override readonly int GetHashCode() => _parser?.GetHashCode() ?? 0;

        public static bool operator ==(Iterator a, Iterator b) => a.Equals(b);

        public static bool operator !=(Iterator a, Iterator b) => !a.Equals(b);
    }

    private enum ParseState
    {
        FieldStart,
        InField,
        InQuotedField,
        QuotedQuote,
        QuotedBackslashEscape,
        Error,
        EndOfRecord,
    }

    // These are all initialized by the constructors.
    private readonly IByteSource _source;
    private long _origStrSize;
    private ReadOnlyMemory<byte> _currentStr;
    private CsvRecord _record;
    private bool _hasMoreData;
    private readonly byte _delim;
    private readonly Mode _mode;
    private long _recordCount;
    private readonly Iterator _beginIter;
    private readonly Iterator _endIter;

    /// <summary>Initializes the parser with the given field delimiter and parse mode.</summary>
    public CsvParser(IByteSource source, byte delim = (byte)',', Mode mode = Mode.Rfc4180)
    {
        _source = source;
        _origStrSize = 0;
        _record = new CsvRecord(0);
        _hasMoreData = true;
        _delim = delim;
        _mode = mode;
        _recordCount = 0;
        _beginIter = new Iterator(this, _source.Available == 0);
        _endIter = new Iterator(this, true);
        Advance();
    }

    /// <summary>Parses a buffer (C++ <c>Parser(new ArrayByteSource(data))</c>).</summary>
    public CsvParser(ReadOnlyMemory<byte> data, byte delim = (byte)',', Mode mode = Mode.Rfc4180)
        : this(new ArrayByteSource(data), delim, mode)
    {
    }

    /// <summary>
    /// Begin() will always return an iterator to the current position in the
    /// parser, regardless of whether data has already been consumed or not.
    /// Advancing one iterator will advance all outstanding iterators.
    /// </summary>
    public Iterator Begin() => _beginIter;

    public Iterator End() => _endIter;

    public IEnumerator<CsvRecord> GetEnumerator()
    {
        for (Iterator it = Begin(), end = End(); it != end; it.Increment())
        {
            yield return it.Current;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private void Advance()
    {
        ParseState state = ParseState.FieldStart;
        var currentField = new List<byte>();

        _record = new CsvRecord(_recordCount++);

        while (state != ParseState.Error && state != ParseState.EndOfRecord)
        {
            // If the following conditional is met, that indicates an EOF
            // condition.
            if (_currentStr.IsEmpty && !PopulateCurrentString())
            {
                // We add the last remaining field if it is non-empty, or we
                // already have existing fields in the Record. This avoids the
                // problem where a line ends on an empty field.
                if (currentField.Count != 0 || _record.FieldList.Count != 0)
                    _record.FieldList.Add([.. currentField]);
                if (_record.FieldList.Count != 0) return;

                _hasMoreData = false;
                return;
            }

            // At this point, we know that current_str_ has data.
            byte nextChar = _currentStr.Span[0];
            _currentStr = _currentStr[1..];

            // Look for a possible '\r\n' which we treat as a '\n'.
            if (nextChar == '\r')
            {
                if (_currentStr.IsEmpty && !PopulateCurrentString())
                {
                    // We've reached EOF, but don't need to discover that yet, so
                    // do nothing
                }
                else if (_currentStr.Span[0] == '\n')
                {
                    // We found the newline character, so we just consume it.
                    _currentStr = _currentStr[1..];
                }
                // Otherwise, we found some other character and just ignore it.

                nextChar = (byte)'\n';
            }

            // This implements a state machine. It looks a bit gnarly, but is
            // pretty fast.
            switch (state)
            {
                case ParseState.FieldStart:
                    Debug.Assert(currentField.Count == 0);
                    if (_mode != Mode.LiteralQuotes && nextChar == '"')
                    {
                        state = ParseState.InQuotedField;
                    }
                    else if (nextChar == _delim)
                    {
                        _record.FieldList.Add([.. currentField]);
                        currentField.Clear();
                        state = ParseState.FieldStart;
                    }
                    else if (nextChar == '\n')
                    {
                        _record.FieldList.Add([.. currentField]);
                        state = ParseState.EndOfRecord;
                    }
                    else
                    {
                        currentField.Add(nextChar);
                        state = ParseState.InField;
                    }
                    break;

                case ParseState.InField:
                    if (_mode != Mode.LiteralQuotes && nextChar == '"')
                    {
                        state = ParseState.InQuotedField;
                    }
                    else if (nextChar == _delim)
                    {
                        _record.FieldList.Add([.. currentField]);
                        currentField.Clear();
                        state = ParseState.FieldStart;
                    }
                    else if (nextChar == '\n')
                    {
                        _record.FieldList.Add([.. currentField]);
                        state = ParseState.EndOfRecord;
                    }
                    else
                    {
                        currentField.Add(nextChar);
                    }
                    break;

                case ParseState.InQuotedField:
                    Debug.Assert(_mode != Mode.LiteralQuotes, "Got into a quotes state while ignoring quotes.");
                    if (nextChar == '"')
                    {
                        state = ParseState.QuotedQuote;
                    }
                    else if (nextChar == '\\' && _mode == Mode.MysqlEscaping)
                    {
                        state = ParseState.QuotedBackslashEscape;
                    }
                    else
                    {
                        currentField.Add(nextChar);
                    }
                    break;

                case ParseState.QuotedBackslashEscape:
                    Debug.Assert(_mode == Mode.MysqlEscaping);
                    currentField.Add(nextChar);
                    state = ParseState.InQuotedField;
                    break;

                case ParseState.QuotedQuote:
                    Debug.Assert(_mode != Mode.LiteralQuotes, "Got into a quotes state while ignoring quotes.");
                    if (nextChar == '"' && _mode != Mode.MysqlEscaping)
                    {
                        currentField.Add((byte)'"');
                        state = ParseState.InQuotedField;
                    }
                    else if (nextChar == _delim)
                    {
                        _record.FieldList.Add([.. currentField]);
                        currentField.Clear();
                        state = ParseState.FieldStart;
                    }
                    else if (nextChar == '\n')
                    {
                        _record.FieldList.Add([.. currentField]);
                        state = ParseState.EndOfRecord;
                    }
                    else
                    {
                        currentField.Add(nextChar);
                        state = ParseState.InField;
                    }
                    break;

                case ParseState.Error:
                case ParseState.EndOfRecord:
                    break;  // We won't ever hit this, but it is here for completeness.
            }

            if (state == ParseState.Error)
            {
                // In the event of an error, we read to the end of the line (or
                // EOF).
                while (!(nextChar == '\n' || nextChar == '\r'))
                {
                    if (_currentStr.IsEmpty && !PopulateCurrentString()) break;

                    nextChar = _currentStr.Span[0];
                    _currentStr = _currentStr[1..];
                }
            }
        }
    }

    // Get the next fragment from the source, and put it in current_str_.
    // Returns false on EOF, true otherwise.
    private bool PopulateCurrentString()
    {
        // Fetch the next fragment from the Source.
        _source.Skip(_origStrSize);
        long avail = _source.Available;
        if (avail == 0)
        {
            // Nothing is available, so we return EOF.
            _origStrSize = 0;
            return false;
        }

        // The byte source may give us a fragment that is longer than it is
        // valid, so we trim off the excess.
        _currentStr = _source.Peek();
        if (avail < _currentStr.Length)
            _currentStr = _currentStr[..(int)avail];
        _origStrSize = _currentStr.Length;

        return true;
    }

    /// <summary>
    /// Parses a single CSV-encoded line with the same behavior as the Parser.
    /// Returns the resulting record. The trailing newline delimiter is allowed,
    /// but not required. If multiple records are present, only the first one is
    /// returned.
    ///
    /// By convention, an attempt to parse the empty line will result in a
    /// Record which contains one empty field.
    /// </summary>
    public static CsvRecord ParseLine(ReadOnlyMemory<byte> line, byte delim = (byte)',', Mode mode = Mode.Rfc4180)
    {
        // In the special case that the given line is empty, this is equivalent
        // to the string "\n"
        if (line.IsEmpty) line = "\n"u8.ToArray();

        var parser = new CsvParser(new ArrayByteSource(line), delim, mode);
        return parser.Begin().Current;
    }

    /// <summary>ParseLine over the UTF-8 encoding of <paramref name="line"/>.</summary>
    public static CsvRecord ParseLine(string line, char delim = ',', Mode mode = Mode.Rfc4180)
    {
        if (delim > 0x7f) throw new ArgumentException("delimiter must be an ASCII character", nameof(delim));
        return ParseLine(Encoding.UTF8.GetBytes(line), (byte)delim, mode);
    }
}
