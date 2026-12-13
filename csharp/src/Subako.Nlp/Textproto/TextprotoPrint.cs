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

// C# port of subako_nlp/textproto/textproto_print.h/.cc.

using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Subako.Nlp.Textproto;

public static class TextprotoPrint
{
    private sealed class SingleLineFieldValuePrinter(TextFormatPrinter printer) : FastFieldValuePrinter
    {
        private bool _originalPrinterSingleLineMode;

        public override void PrintMessageStart(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
            BaseTextGenerator generator)
        {
            _originalPrinterSingleLineMode = singleLineMode;
            printer.SingleLineMode = true;
            if (message is not null && ProtoReflection.ListFields(message).Count == 0)
            {
                generator.PrintLiteral(" {");
            }
            else
            {
                generator.PrintLiteral(" { ");
            }
        }

        public override void PrintMessageEnd(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
            BaseTextGenerator generator)
        {
            // Print the correct terminator depending on the original single-line
            // mode. This will print "} " if the printer was in single-line mode,
            // or "}\n" otherwise.
            printer.SingleLineMode = _originalPrinterSingleLineMode;
            base.PrintMessageEnd(message, fieldIndex, fieldCount, _originalPrinterSingleLineMode, generator);
        }
    }

    private sealed class CompactRepeatedFieldValuePrinter(TextFormatPrinter printer) : FastFieldValuePrinter
    {
        private bool _originalPrinterSingleLineMode;

        public override void PrintMessageStart(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
            BaseTextGenerator generator)
        {
            _originalPrinterSingleLineMode = singleLineMode;
            printer.SingleLineMode = true;
            if (fieldIndex == 0)
            {
                generator.PrintLiteral(" [{ ");
            }
            else
            {
                generator.PrintLiteral("{ ");
            }
        }

        public override void PrintFieldName(IMessage? message, int fieldIndex, int fieldCount, FieldDescriptor field,
            BaseTextGenerator generator)
        {
            if (fieldIndex != 0)
            {
                return;
            }
            base.PrintFieldName(message, fieldIndex, fieldCount, field, generator);
            generator.PrintLiteral(":");
        }

        public override void PrintMessageEnd(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
            BaseTextGenerator generator)
        {
            if (fieldIndex == fieldCount - 1)
            {
                generator.PrintLiteral("}]\n");
            }
            else
            {
                generator.PrintLiteral("}, ");
            }
            printer.SingleLineMode = _originalPrinterSingleLineMode;
        }
    }

    private sealed class ConstMessagePrinter(string str) : MessagePrinter
    {
        public override void Print(IMessage message, bool singleLineMode, BaseTextGenerator generator)
        {
            generator.PrintString(str);
            generator.PrintLiteral(singleLineMode ? " " : "\n");
        }
    }

    private static readonly TextFormatPrinter SingleLineUtf8Printer = new()
    {
        UseUtf8StringEscaping = true,
        SingleLineMode = true,
    };

    private static readonly TextFormatPrinter Utf8Printer = new() { UseUtf8StringEscaping = true };

    // Registers a field value printer that prints that field's value(s) in
    // single-line mode for the given field descriptor on the given printer.
    //
    // That field will be printed in single-line mode even if the printer is
    // in multi-line mode.
    //
    // Returns true if the registration succeeded, or false, if there is
    // already a printer for that FieldDescriptor.
    //
    // NOTE: Sharing the Printer instance between multiple threads is no
    // longer safe after this method has been called.
    public static bool RegisterSingleLineFieldValuePrinter(FieldDescriptor field, TextFormatPrinter printer) =>
        printer.RegisterFieldValuePrinter(field, new SingleLineFieldValuePrinter(printer));

    // Registers a printer to print the repeated field value in a compact
    // format, such as:
    //
    //   [{ a: 1, b: 1 }, { a: 2, b: 2 }]
    //
    // Returns true if the registration succeeded, or false, if there is
    // already a printer for that FieldDescriptor.
    //
    // Only repeated fields of messages are supported.
    // Repeated fields of primitives (strings, numbers, etc) are NOT supported.
    //
    // NOTE: Sharing the Printer instance between multiple threads is no
    // longer safe after this method has been called.
    public static bool RegisterCompactRepeatedFieldValuePrinter(FieldDescriptor field, TextFormatPrinter printer) =>
        printer.RegisterFieldValuePrinter(field, new CompactRepeatedFieldValuePrinter(printer));

    // Register a message printer that always prints the given string instead
    // of printing the message.
    //
    // Returns true if the registration succeeded, or false, if there is
    // already a printer for that FieldDescriptor.
    public static bool RegisterConstMessagePrinter(MessageDescriptor descriptor, TextFormatPrinter printer,
        string str = "(skipped)") =>
        printer.RegisterMessagePrinter(descriptor, new ConstMessagePrinter(str));

    // Returns the given proto as a text proto printed on a single line,
    // without trailing newline / whitespace.
    public static string SingleLineUtf8TextProto(IMessage message)
    {
        string textproto = SingleLineUtf8Printer.PrintToString(message);
        // TextFormat::Printer in single-line mode outputs a trailing space.
        if (textproto.Length > 0 && textproto[^1] == ' ')
        {
            textproto = textproto[..^1];
        }
        return textproto;
    }

    // Returns the given proto as a text proto in UTF-8.
    // Has a trailing newline.
    public static string Utf8TextProto(IMessage message) => Utf8Printer.PrintToString(message);

    // Same as os << message.Utf8DebugString() but more efficient.
    public static void WriteToOutputStreamUtf8(IMessage message, Stream os) =>
        WriteToOutputStreamUtf8DynamicMessage(message, os);

    public static void WriteToOutputStreamUtf8DynamicMessage(IMessage message, Stream os) =>
        new TextFormatPrinter { UseUtf8StringEscaping = true }.Print(message, os);

    public static void WriteToOutputStreamUtf8(IMessage message, TextWriter os) =>
        new TextFormatPrinter { UseUtf8StringEscaping = true }.Print(message, os);
}
