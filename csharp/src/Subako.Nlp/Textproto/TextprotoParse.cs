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

// C# port of subako_nlp/textproto/textproto_parse.h/.cc.

using System.Globalization;
using System.Text;
using Google.Protobuf;
using Mecari.Deps.Abseil;

namespace Subako.Nlp.Textproto;

public static class TextprotoParse
{
    private sealed class StringErrorCollector(StringBuilder errorText) : ITextFormatErrorCollector
    {
        public void RecordError(int line, int column, string message) =>
            errorText.Append(CultureInfo.InvariantCulture, $"{line}({column}): {message}\n");

        public void RecordWarning(int line, int column, string message) => RecordError(line, column, message);
    }

    // Parses the given input into the given message. If the parsing has
    // failed, throws an InvalidArgument StatusException whose message contains
    // detailed parse errors.
    public static void ParseProtoTextFormat(ReadOnlySpan<byte> input, IMessage message)
    {
        var errors = new StringBuilder();
        var parser = new TextFormatParser();
        parser.RecordErrorsTo(new StringErrorCollector(errors));

        if (!parser.Parse(input, message))
        {
            throw Status.InvalidArgument($"Error parsing {message.Descriptor.FullName}: {errors}");
        }
    }

    public static void ParseProtoTextFormat(string input, IMessage message) =>
        ParseProtoTextFormat(Encoding.UTF8.GetBytes(input), message);

    // Convenience: parses into a new message of type T.
    public static T ParseProtoTextFormat<T>(string input)
        where T : IMessage, new()
    {
        var message = new T();
        ParseProtoTextFormat(input, message);
        return message;
    }
}
