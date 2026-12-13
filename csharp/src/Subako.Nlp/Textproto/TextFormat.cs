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

// C# port of the static google::protobuf::TextFormat helpers and of the
// Message::DebugString() family.

using Google.Protobuf;

namespace Subako.Nlp.Textproto;

/// <summary>Port of the static C++ <c>google::protobuf::TextFormat</c> API.</summary>
public static class TextFormat
{
    // Outputs a textual representation of the given message to the given
    // output stream.
    public static void Print(IMessage message, Stream output) => new TextFormatPrinter().Print(message, output);

    // Like Print(), but outputs directly to a string.
    public static string PrintToString(IMessage message) => new TextFormatPrinter().PrintToString(message);

    // Like PrintToString(), but with UTF-8 string escaping.
    public static string PrintToUtf8String(IMessage message) =>
        new TextFormatPrinter { UseUtf8StringEscaping = true }.PrintToString(message);

    // Parses a text-format protocol message from the given input into the
    // given message object. This function parses the human-readable
    // serialization format written by Print(). Returns true on success. The
    // message is cleared first, even if the function fails.
    public static bool ParseFromString(string input, IMessage output) => new TextFormatParser().Parse(input, output);

    public static bool ParseFromString(ReadOnlySpan<byte> input, IMessage output) =>
        new TextFormatParser().Parse(input, output);

    // Like ParseFromString(), but does not clear the message first.
    public static bool MergeFromString(string input, IMessage output) => new TextFormatParser().Merge(input, output);

    // C++ Message::DebugString() (multi-line, Any expanded, non-ASCII bytes
    // octal-escaped).
    public static string DebugString(IMessage message) =>
        new TextFormatPrinter { ExpandAny = true }.PrintToString(message);

    // C++ Message::ShortDebugString() (single line, no trailing space).
    public static string ShortDebugString(IMessage message)
    {
        string result = new TextFormatPrinter { ExpandAny = true, SingleLineMode = true }.PrintToString(message);
        return result.EndsWith(' ') ? result[..^1] : result;
    }

    // C++ Message::Utf8DebugString().
    public static string Utf8DebugString(IMessage message) =>
        new TextFormatPrinter { ExpandAny = true, UseUtf8StringEscaping = true }.PrintToString(message);
}
