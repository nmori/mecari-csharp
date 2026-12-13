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

// C# port of the parts of google/protobuf/io/tokenizer.{h,cc} used by the
// protobuf text format parser (SH_COMMENT_STYLE, allow_f_after_float = true,
// require_space_after_number = false). Works on UTF-8 bytes; lines and
// columns are 0-based, columns count bytes and expand tabs to multiples of 8,
// exactly like the C++ tokenizer.

using System.Globalization;
using System.Text;

namespace Subako.Nlp.Textproto;

internal enum TokenType
{
    Start,
    End,
    Identifier,
    Integer,
    Float,
    String,
    Symbol,
}

internal struct Token
{
    public TokenType Type;
    public int Start;  // Byte offset into the input.
    public int Length;
    public int Line;
    public int Column;
    public int EndColumn;
}

internal sealed class TextFormatTokenizer
{
    private const int TabWidth = 8;

    private readonly byte[] _buffer;
    private readonly Action<int, int, string> _recordError;
    private int _pos;
    private int _line;
    private int _column;
    private byte _currentChar;
    private bool _atEnd;
    private Token _current;
    private Token _previous;
    private int _tokenStart;

    public TextFormatTokenizer(byte[] input, Action<int, int, string> recordError)
    {
        _buffer = input;
        _recordError = recordError;
        _pos = 0;
        _atEnd = input.Length == 0;
        _currentChar = _atEnd ? (byte)0 : input[0];
        _current = new Token { Type = TokenType.Start };
    }

    public bool AllowMultilineStrings { get; set; }

    public ref readonly Token Current => ref _current;

    public ref readonly Token Previous => ref _previous;

    public ReadOnlySpan<byte> CurrentBytes => _buffer.AsSpan(_current.Start, _current.Length);

    // The text of the current token (decoded as UTF-8 for messages and
    // comparisons; identifiers / numbers / symbols are ASCII).
    public string CurrentText => TokenText(_current);

    public string TokenText(in Token token) =>
        token.Length == 0 ? string.Empty : Encoding.UTF8.GetString(_buffer, token.Start, token.Length);

    public bool CurrentIs(string text)
    {
        ReadOnlySpan<byte> bytes = CurrentBytes;
        if (bytes.Length != text.Length)
        {
            return false;
        }
        for (int i = 0; i < bytes.Length; ++i)
        {
            if (bytes[i] != text[i])
            {
                return false;
            }
        }
        return true;
    }

    // ---------------------------------------------------------------------
    // Character classes.

    private static bool IsWhitespace(byte c) =>
        c == ' ' || c == '\n' || c == '\t' || c == '\r' || c == '\v' || c == '\f';

    private static bool IsUnprintable(byte c) => c < ' ' && c > 0;

    private static bool IsDigit(byte c) => c >= '0' && c <= '9';

    private static bool IsOctalDigit(byte c) => c >= '0' && c <= '7';

    private static bool IsHexDigit(byte c) =>
        (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

    private static bool IsLetter(byte c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';

    private static bool IsAlphanumeric(byte c) => IsLetter(c) || IsDigit(c);

    private static bool IsEscape(byte c) =>
        c == 'a' || c == 'b' || c == 'f' || c == 'n' || c == 'r' || c == 't' || c == 'v' || c == '\\' ||
        c == '?' || c == '\'' || c == '"';

    // ---------------------------------------------------------------------

    private void NextChar()
    {
        // Update our line and column counters based on the character being
        // consumed.
        if (_currentChar == '\n')
        {
            ++_line;
            _column = 0;
        }
        else if (_currentChar == '\t')
        {
            _column += TabWidth - _column % TabWidth;
        }
        else
        {
            ++_column;
        }

        // Advance to the next character.
        ++_pos;
        if (_pos < _buffer.Length)
        {
            _currentChar = _buffer[_pos];
        }
        else
        {
            _pos = _buffer.Length;
            _atEnd = true;
            _currentChar = 0;
        }
    }

    private void AddError(string message) => _recordError(_line, _column, message);

    private bool TryConsume(char c)
    {
        if (!_atEnd && _currentChar == c)
        {
            NextChar();
            return true;
        }
        return false;
    }

    private bool TryConsumeOne(Func<byte, bool> charClass)
    {
        if (!_atEnd && charClass(_currentChar))
        {
            NextChar();
            return true;
        }
        return false;
    }

    private bool LookingAt(Func<byte, bool> charClass) => !_atEnd && charClass(_currentChar);

    private void ConsumeZeroOrMore(Func<byte, bool> charClass)
    {
        while (!_atEnd && charClass(_currentChar))
        {
            NextChar();
        }
    }

    private void ConsumeOneOrMore(Func<byte, bool> charClass, string error)
    {
        if (!LookingAt(charClass))
        {
            AddError(error);
        }
        else
        {
            do
            {
                NextChar();
            }
            while (LookingAt(charClass));
        }
    }

    private void StartToken()
    {
        _tokenStart = _pos;
        _current.Type = TokenType.Start;
        _current.Line = _line;
        _current.Column = _column;
    }

    private void EndToken()
    {
        _current.Start = _tokenStart;
        _current.Length = _pos - _tokenStart;
        _current.EndColumn = _column;
    }

    // Reads the next token. Returns false at the end of the input.
    public bool Next()
    {
        _previous = _current;

        while (!_atEnd)
        {
            StartToken();
            if (TryConsumeOne(IsWhitespace))
            {
                ConsumeZeroOrMore(IsWhitespace);
            }
            EndToken();

            // SH_COMMENT_STYLE
            if (TryConsume('#'))
            {
                ConsumeLineComment();
                continue;
            }

            if (_atEnd)
            {
                break;
            }

            if (IsUnprintable(_currentChar) || _currentChar == 0)
            {
                AddError("Invalid control characters encountered in text.");
                NextChar();
                // Skip more unprintable characters, too.
                while (TryConsumeOne(IsUnprintable) || (!_atEnd && TryConsume('\0')))
                {
                    // Ignore.
                }
            }
            else
            {
                // Reading some sort of token.
                StartToken();

                if (TryConsumeOne(IsLetter))
                {
                    ConsumeZeroOrMore(IsAlphanumeric);
                    _current.Type = TokenType.Identifier;
                }
                else if (TryConsume('0'))
                {
                    _current.Type = ConsumeNumber(true, false);
                }
                else if (TryConsume('.'))
                {
                    // This could be the beginning of a floating-point number, or
                    // it could just be a '.' symbol.
                    if (TryConsumeOne(IsDigit))
                    {
                        // It's a floating-point number.
                        if (_previous.Type == TokenType.Identifier && _current.Line == _previous.Line &&
                            _current.Column == _previous.EndColumn)
                        {
                            // We don't accept syntax like "blah.123".
                            _recordError(_line, _column - 2, "Need space between identifier and decimal point.");
                        }
                        _current.Type = ConsumeNumber(false, true);
                    }
                    else
                    {
                        _current.Type = TokenType.Symbol;
                    }
                }
                else if (TryConsumeOne(IsDigit))
                {
                    _current.Type = ConsumeNumber(false, false);
                }
                else if (TryConsume('"'))
                {
                    ConsumeString((byte)'"');
                    _current.Type = TokenType.String;
                }
                else if (TryConsume('\''))
                {
                    ConsumeString((byte)'\'');
                    _current.Type = TokenType.String;
                }
                else
                {
                    // Check if the high order bit is set.
                    if ((_currentChar & 0x80) != 0)
                    {
                        _recordError(_line, _column,
                            string.Create(CultureInfo.InvariantCulture, $"Interpreting non ascii codepoint {_currentChar}."));
                    }
                    NextChar();
                    _current.Type = TokenType.Symbol;
                }

                EndToken();
                return true;
            }
        }

        // EOF
        _current.Type = TokenType.End;
        _current.Start = _buffer.Length;
        _current.Length = 0;
        _current.Line = _line;
        _current.Column = _column;
        _current.EndColumn = _column;
        return false;
    }

    private void ConsumeLineComment()
    {
        while (!_atEnd && _currentChar != 0 && _currentChar != '\n')
        {
            NextChar();
        }
        TryConsume('\n');
    }

    private void ConsumeString(byte delimiter)
    {
        while (true)
        {
            if (_atEnd || _currentChar == 0)
            {
                AddError("Unexpected end of string.");
                return;
            }
            switch (_currentChar)
            {
                case (byte)'\n':
                    if (!AllowMultilineStrings)
                    {
                        AddError("Multiline strings are not allowed. Did you miss a \"?.");
                        return;
                    }
                    NextChar();
                    break;
                case (byte)'\\':
                    // An escape sequence.
                    NextChar();
                    if (TryConsumeOne(IsEscape))
                    {
                        // Valid escape sequence.
                    }
                    else if (TryConsumeOne(IsOctalDigit))
                    {
                        // Possibly followed by two more octal digits, but these will
                        // just be consumed by the main loop anyway so we don't need
                        // to do so explicitly here.
                    }
                    else if (TryConsume('x'))
                    {
                        if (!TryConsumeOne(IsHexDigit))
                        {
                            AddError("Expected hex digits for escape sequence.");
                        }
                        // Possibly followed by another hex digit, but again we don't care.
                    }
                    else if (TryConsume('u'))
                    {
                        if (!TryConsumeOne(IsHexDigit) || !TryConsumeOne(IsHexDigit) || !TryConsumeOne(IsHexDigit) ||
                            !TryConsumeOne(IsHexDigit))
                        {
                            AddError("Expected four hex digits for \\u escape sequence.");
                        }
                    }
                    else if (TryConsume('U'))
                    {
                        // We expect 8 hex digits; but only the range up to 0x10ffff is legal.
                        if (!TryConsume('0') || !TryConsume('0') || !(TryConsume('0') || TryConsume('1')) ||
                            !TryConsumeOne(IsHexDigit) || !TryConsumeOne(IsHexDigit) || !TryConsumeOne(IsHexDigit) ||
                            !TryConsumeOne(IsHexDigit) || !TryConsumeOne(IsHexDigit))
                        {
                            AddError("Expected eight hex digits up to 10ffff for \\U escape sequence");
                        }
                    }
                    else
                    {
                        AddError("Invalid escape sequence in string literal.");
                    }
                    break;
                default:
                    if (_currentChar == delimiter)
                    {
                        NextChar();
                        return;
                    }
                    NextChar();
                    break;
            }
        }
    }

    private TokenType ConsumeNumber(bool startedWithZero, bool startedWithDot)
    {
        bool isFloat = false;

        if (startedWithZero && (TryConsume('x') || TryConsume('X')))
        {
            // A hex number (started with "0x").
            ConsumeOneOrMore(IsHexDigit, "\"0x\" must be followed by hex digits.");
        }
        else if (startedWithZero && LookingAt(IsDigit))
        {
            // An octal number (had a leading zero).
            ConsumeZeroOrMore(IsOctalDigit);
            if (LookingAt(IsDigit))
            {
                AddError("Numbers starting with leading zero must be in octal.");
                ConsumeZeroOrMore(IsDigit);
            }
        }
        else
        {
            // A decimal number.
            if (startedWithDot)
            {
                isFloat = true;
                ConsumeZeroOrMore(IsDigit);
            }
            else
            {
                ConsumeZeroOrMore(IsDigit);

                if (TryConsume('.'))
                {
                    isFloat = true;
                    ConsumeZeroOrMore(IsDigit);
                }
            }

            if (TryConsume('e') || TryConsume('E'))
            {
                isFloat = true;
                if (!TryConsume('-'))
                {
                    TryConsume('+');
                }
                ConsumeOneOrMore(IsDigit, "\"e\" must be followed by exponent.");
            }

            // allow_f_after_float
            if (TryConsume('f') || TryConsume('F'))
            {
                isFloat = true;
            }
        }

        // require_space_after_number is false for text format.
        if (!_atEnd && _currentChar == '.')
        {
            if (isFloat)
            {
                AddError("Already saw decimal point or exponent; can't have another one.");
            }
            else
            {
                AddError("Hex and octal numbers must be integers.");
            }
        }

        return isFloat ? TokenType.Float : TokenType.Integer;
    }

    // ---------------------------------------------------------------------
    // Static helpers (Tokenizer::ParseInteger, ParseFloat, ParseStringAppend).

    private static int DigitValue(byte digit)
    {
        if (digit >= '0' && digit <= '9')
        {
            return digit - '0';
        }
        if (digit >= 'a' && digit <= 'z')
        {
            return digit - 'a' + 10;
        }
        if (digit >= 'A' && digit <= 'Z')
        {
            return digit - 'A' + 10;
        }
        return -1;
    }

    // Parses an integer token (decimal, 0x hex or 0 octal). Returns false if
    // the text is not a valid integer or the value exceeds `maxValue`.
    public static bool ParseInteger(ReadOnlySpan<byte> text, ulong maxValue, out ulong output)
    {
        output = 0;
        int p = 0;
        int numBase = 10;
        if (text.Length > 0 && text[0] == '0')
        {
            if (text.Length > 1 && (text[1] == 'x' || text[1] == 'X'))
            {
                // This is hex.
                numBase = 16;
                p += 2;
            }
            else
            {
                // This is octal.
                numBase = 8;
            }
        }

        ulong overflowIfMulBase = (ulong.MaxValue / (ulong)numBase) + 1;
        ulong result = 0;
        for (; p < text.Length; ++p)
        {
            int digit = DigitValue(text[p]);
            if (digit < 0 || digit >= numBase)
            {
                // The token provided by Tokenizer is invalid. i.e., 099 is an
                // invalid token, but Tokenizer still think it's integer.
                return false;
            }
            if (result >= overflowIfMulBase)
            {
                // We know the multiply we're about to do will overflow, so exit now.
                return false;
            }
            // We know that result * base won't overflow, but adding digit might...
            ulong next = unchecked(result * (ulong)numBase + (ulong)digit);
            if (next < result * (ulong)numBase)
            {
                // Overflow detected, exit now.
                return false;
            }
            result = next;
        }

        if (result > maxValue)
        {
            return false;
        }
        output = result;
        return true;
    }

    // Parses a float token (accepting the forms the tokenizer may produce,
    // including a trailing 'f' and an incomplete exponent like "1e").
    public static double ParseFloat(ReadOnlySpan<byte> text)
    {
        int end = text.Length;
        if (end > 0 && (text[end - 1] == 'f' || text[end - 1] == 'F'))
        {
            --end;
        }
        // "1e" / "1e+" are not valid floats, but the tokenizer may return them
        // (after reporting an error). strtod() stops before the exponent.
        if (end > 0 && (text[end - 1] == '+' || text[end - 1] == '-'))
        {
            --end;
        }
        if (end > 0 && (text[end - 1] == 'e' || text[end - 1] == 'E'))
        {
            --end;
        }
        string s = Encoding.ASCII.GetString(text[..end]);
        // .NET does not accept a decimal point without following digits.
        int dot = s.IndexOf('.');
        if (dot >= 0 && (dot + 1 == s.Length || !char.IsAsciiDigit(s[dot + 1])))
        {
            s = s.Insert(dot + 1, "0");
        }
        if (s.StartsWith('.'))
        {
            s = "0" + s;
        }
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) ? result : 0.0;
    }

    // Parses a string token (including its quotes) and appends the unescaped
    // bytes to `output`.
    public static void ParseStringAppend(ReadOnlySpan<byte> text, List<byte> output)
    {
        // Reminder: text[0] is always a quote character. (If text is empty,
        // it's invalid, so we'll just return).
        if (text.Length == 0)
        {
            return;
        }

        // Loop through the string copying characters to "output" and
        // interpreting escape sequences. Note that any invalid escape sequences
        // or other errors were already reported while tokenizing. In this case
        // we do not need to produce valid results.
        int n = text.Length;
        for (int ptr = 1; ptr < n && text[ptr] != 0; ptr++)
        {
            if (text[ptr] == '\\' && At(text, ptr + 1) != 0)
            {
                // An escape sequence.
                ++ptr;

                if (IsOctalDigit(text[ptr]))
                {
                    // An octal escape. May one, two, or three digits.
                    int code = DigitValue(text[ptr]);
                    if (IsOctalDigit(At(text, ptr + 1)))
                    {
                        ++ptr;
                        code = code * 8 + DigitValue(text[ptr]);
                    }
                    if (IsOctalDigit(At(text, ptr + 1)))
                    {
                        ++ptr;
                        code = code * 8 + DigitValue(text[ptr]);
                    }
                    output.Add(unchecked((byte)code));
                }
                else if (text[ptr] == 'x')
                {
                    // A hex escape. May zero, one, or two digits. (The zero case
                    // will have been caught as an error earlier.)
                    int code = 0;
                    if (IsHexDigit(At(text, ptr + 1)))
                    {
                        ++ptr;
                        code = DigitValue(text[ptr]);
                    }
                    if (IsHexDigit(At(text, ptr + 1)))
                    {
                        ++ptr;
                        code = code * 16 + DigitValue(text[ptr]);
                    }
                    output.Add(unchecked((byte)code));
                }
                else if (text[ptr] == 'u' || text[ptr] == 'U')
                {
                    int end = FetchUnicodePoint(text, ptr, out uint unicode);
                    if (end == ptr)
                    {
                        // Failure: Just dump out what we saw, don't try to parse it.
                        output.Add(text[ptr]);
                    }
                    else
                    {
                        AppendUtf8(unicode, output);
                        ptr = end - 1;  // Because we're about to ++ptr.
                    }
                }
                else
                {
                    // Some other escape code.
                    output.Add(TranslateEscape(text[ptr]));
                }
            }
            else if (text[ptr] == text[0] && ptr + 1 == n)
            {
                // Ignore final quote matching the starting quote.
            }
            else
            {
                output.Add(text[ptr]);
            }
        }
    }

    private static byte At(ReadOnlySpan<byte> text, int i) => i < text.Length ? text[i] : (byte)0;

    private static byte TranslateEscape(byte c) => c switch
    {
        (byte)'a' => 0x07,
        (byte)'b' => 0x08,
        (byte)'f' => 0x0c,
        (byte)'n' => (byte)'\n',
        (byte)'r' => (byte)'\r',
        (byte)'t' => (byte)'\t',
        (byte)'v' => 0x0b,
        (byte)'\\' => (byte)'\\',
        (byte)'?' => (byte)'?',
        (byte)'\'' => (byte)'\'',
        (byte)'"' => (byte)'"',
        // We expect escape sequences to have been validated separately.
        _ => (byte)'?',
    };

    private static bool ReadHexDigits(ReadOnlySpan<byte> text, int p, int len, out uint result)
    {
        result = 0;
        if (len == 0)
        {
            return false;
        }
        for (int end = p + len; p < end; ++p)
        {
            if (p >= text.Length || !IsHexDigit(text[p]))
            {
                return false;
            }
            result = (result << 4) + (uint)DigitValue(text[p]);
        }
        return true;
    }

    private const uint MinHeadSurrogate = 0xd800;
    private const uint MaxHeadSurrogate = 0xdc00;
    private const uint MinTrailSurrogate = 0xdc00;
    private const uint MaxTrailSurrogate = 0xe000;

    private static bool IsHeadSurrogate(uint codePoint) =>
        codePoint >= MinHeadSurrogate && codePoint < MaxHeadSurrogate;

    private static bool IsTrailSurrogate(uint codePoint) =>
        codePoint >= MinTrailSurrogate && codePoint < MaxTrailSurrogate;

    private static uint AssembleUtf16(uint headSurrogate, uint trailSurrogate) =>
        0x10000 + (((headSurrogate - MinHeadSurrogate) << 10) | (trailSurrogate - MinTrailSurrogate));

    // Interprets the \u or \U escape at text[ptr] ('u' or 'U'). Returns the
    // index after the escape, or `ptr` on failure.
    private static int FetchUnicodePoint(ReadOnlySpan<byte> text, int ptr, out uint codePoint)
    {
        int p = ptr;
        // Fetch the code point.
        int len = text[p++] == 'u' ? 4 : 8;
        if (!ReadHexDigits(text, p, len, out codePoint))
        {
            return ptr;
        }
        p += len;

        // Check if the code point we read is a "head surrogate." If so, then we
        // expect it to be immediately followed by another code point which is
        // a valid "trail surrogate," and together they form a UTF-16 pair which
        // decodes into a single Unicode point. Trail surrogates may only use
        // \u, not \U.
        if (IsHeadSurrogate(codePoint) && p + 1 < text.Length && text[p] == '\\' && text[p + 1] == 'u')
        {
            if (ReadHexDigits(text, p + 2, 4, out uint trailSurrogate) && IsTrailSurrogate(trailSurrogate))
            {
                codePoint = AssembleUtf16(codePoint, trailSurrogate);
                p += 6;
            }
            // If this failed, then we just emit the head surrogate as a code
            // point. It's bogus, but so is the string.
        }

        return p;
    }

    private static void AppendUtf8(uint codePoint, List<byte> output)
    {
        uint tmp;
        int len;
        if (codePoint <= 0x7f)
        {
            tmp = codePoint;
            len = 1;
        }
        else if (codePoint <= 0x07ff)
        {
            tmp = 0x0000c080 | ((codePoint & 0x07c0) << 2) | (codePoint & 0x003f);
            len = 2;
        }
        else if (codePoint <= 0xffff)
        {
            tmp = 0x00e08080 | ((codePoint & 0xf000) << 4) | ((codePoint & 0x0fc0) << 2) | (codePoint & 0x003f);
            len = 3;
        }
        else if (codePoint <= 0x10ffff)
        {
            tmp = 0xf0808080 | ((codePoint & 0x1c0000) << 6) | ((codePoint & 0x03f000) << 4) |
                  ((codePoint & 0x000fc0) << 2) | (codePoint & 0x003f);
            len = 4;
        }
        else
        {
            // Unicode code points end at 0x10FFFF, so this is out-of-range.
            // ConsumeString permits hex values up to 0x1FFFFF, and
            // FetchUnicodePoint doesn't perform a range check.
            output.AddRange(Encoding.ASCII.GetBytes(
                string.Create(CultureInfo.InvariantCulture, $"\\U{codePoint:x8}")));
            return;
        }
        for (int i = len - 1; i >= 0; --i)
        {
            output.Add((byte)(tmp >> (8 * i)));
        }
    }
}
