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

// C# port of google::protobuf::TextFormat::Printer, FastFieldValuePrinter,
// MessagePrinter and BaseTextGenerator (text_format.cc) over Google.Protobuf
// reflection. The output is byte-identical to C++ TextFormat::Printer:
// fields in field-number order, 2-space indentation, "%.15g/%.17g" and
// "%.6g/%.9g" shortest round-trip floats (SimpleDtoa / SimpleFtoa), C-escaped
// strings (octal escapes; UTF-8 pass-through with UseUtf8StringEscaping), and
// single-line mode (with the trailing space C++ emits).

using System.Collections;
using System.Globalization;
using System.Text;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Subako.Nlp.Textproto;

/// <summary>Port of C++ <c>TextFormat::BaseTextGenerator</c>.</summary>
public abstract class BaseTextGenerator
{
    public virtual void Indent()
    {
    }

    public virtual void Outdent()
    {
    }

    // Returns the current indentation size in characters.
    public virtual int CurrentIndentationSize => 0;

    // Print text to the output stream.
    public abstract void Print(ReadOnlySpan<byte> text);

    public void PrintString(string str) => Print(Encoding.UTF8.GetBytes(str));

    public void PrintLiteral(string text) => PrintString(text);
}

/// <summary>
/// The text generator used by <see cref="TextFormatPrinter"/>: handles
/// indentation (2 spaces per level) at the beginning of lines.
/// </summary>
internal sealed class TextGenerator : BaseTextGenerator
{
    private readonly List<byte> _output;
    private int _indentLevel;
    private bool _atStartOfLine = true;

    public TextGenerator(List<byte> output, int initialIndentLevel)
    {
        _output = output;
        _indentLevel = initialIndentLevel;
    }

    // Indent text by two spaces. After calling Indent(), two spaces will be
    // inserted at the beginning of each line of text. Indent() may be called
    // multiple times to produce deeper indents.
    public override void Indent() => ++_indentLevel;

    // Reduces the current indent level by two spaces, or crashes if the indent
    // level is zero.
    public override void Outdent()
    {
        if (_indentLevel == 0)
        {
            throw new InvalidOperationException("Outdent() without matching Indent().");
        }
        --_indentLevel;
    }

    public override int CurrentIndentationSize => 2 * _indentLevel;

    // Print text to the output stream.
    public override void Print(ReadOnlySpan<byte> text)
    {
        if (_indentLevel > 0)
        {
            int pos = 0;  // The number of bytes we've written so far.
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    // Saw newline. If there is more text, we may need to insert
                    // an indent here. So, write what we have so far, including
                    // the '\n'.
                    Write(text[pos..(i + 1)]);
                    pos = i + 1;

                    // Setting this true will cause the next Write() to insert an
                    // indent first.
                    _atStartOfLine = true;
                }
            }

            // Write the rest.
            Write(text[pos..]);
        }
        else
        {
            Write(text);
            if (text.Length > 0 && text[^1] == '\n')
            {
                _atStartOfLine = true;
            }
        }
    }

    private void Write(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0)
        {
            return;
        }

        if (_atStartOfLine)
        {
            // Insert an indent.
            _atStartOfLine = false;
            for (int i = 0; i < 2 * _indentLevel; ++i)
            {
                _output.Add((byte)' ');
            }
        }

        _output.AddRange(data);
    }
}

/// <summary>
/// Port of C++ <c>TextFormat::FastFieldValuePrinter</c>: controls how field
/// values (and field names / message delimiters) are printed. Register
/// subclasses with <see cref="TextFormatPrinter.RegisterFieldValuePrinter"/>.
/// </summary>
public class FastFieldValuePrinter
{
    public virtual void PrintBool(bool val, BaseTextGenerator generator) =>
        generator.PrintLiteral(val ? "true" : "false");

    public virtual void PrintInt32(int val, BaseTextGenerator generator) =>
        generator.PrintString(val.ToString(CultureInfo.InvariantCulture));

    public virtual void PrintUInt32(uint val, BaseTextGenerator generator) =>
        generator.PrintString(val.ToString(CultureInfo.InvariantCulture));

    public virtual void PrintInt64(long val, BaseTextGenerator generator) =>
        generator.PrintString(val.ToString(CultureInfo.InvariantCulture));

    public virtual void PrintUInt64(ulong val, BaseTextGenerator generator) =>
        generator.PrintString(val.ToString(CultureInfo.InvariantCulture));

    public virtual void PrintFloat(float val, BaseTextGenerator generator) =>
        generator.PrintString(!float.IsNaN(val) ? TextFormatStrings.SimpleFtoa(val) : "nan");

    public virtual void PrintDouble(double val, BaseTextGenerator generator) =>
        generator.PrintString(!double.IsNaN(val) ? TextFormatStrings.SimpleDtoa(val) : "nan");

    // `val` is UTF-8.
    public virtual void PrintString(ReadOnlySpan<byte> val, BaseTextGenerator generator)
    {
        var escaped = new List<byte>(val.Length + 2) { (byte)'"' };
        TextFormatStrings.CEscapeAppend(val, escaped);
        escaped.Add((byte)'"');
        generator.Print(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(escaped));
    }

    public virtual void PrintBytes(ReadOnlySpan<byte> val, BaseTextGenerator generator) => PrintString(val, generator);

    public virtual void PrintEnum(int val, string name, BaseTextGenerator generator) => generator.PrintString(name);

    // `message` is the message containing the field (null for map entries).
    public virtual void PrintFieldName(IMessage? message, int fieldIndex, int fieldCount, FieldDescriptor field,
        BaseTextGenerator generator)
    {
        if (field.IsExtension)
        {
            generator.PrintLiteral("[");
            generator.PrintString(field.FullName);
            generator.PrintLiteral("]");
        }
        else if (field.FieldType == FieldType.Group && field.Name == field.MessageType.Name.ToLowerInvariant())
        {
            // Groups must be serialized with their original capitalization.
            generator.PrintString(field.MessageType.Name);
        }
        else
        {
            generator.PrintString(field.Name);
        }
    }

    public virtual void PrintMessageStart(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
        BaseTextGenerator generator)
    {
        if (singleLineMode)
        {
            generator.PrintLiteral(" { ");
        }
        else
        {
            generator.PrintLiteral(" {\n");
        }
    }

    // Allows to override the logic on how to print the content of a message.
    // Return false to use the default printing logic. Note that it is legal
    // for this function to print something and then return false to use the
    // default content printing (although at that point it would behave
    // similarly to PrintMessageStart).
    public virtual bool PrintMessageContent(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
        BaseTextGenerator generator) => false;

    public virtual void PrintMessageEnd(IMessage? message, int fieldIndex, int fieldCount, bool singleLineMode,
        BaseTextGenerator generator)
    {
        if (singleLineMode)
        {
            generator.PrintLiteral("} ");
        }
        else
        {
            generator.PrintLiteral("}\n");
        }
    }
}

/// <summary>Port of C++ <c>TextFormat::MessagePrinter</c>.</summary>
public abstract class MessagePrinter
{
    public abstract void Print(IMessage message, bool singleLineMode, BaseTextGenerator generator);
}

/// <summary>Port of C++ <c>google::protobuf::TextFormat::Printer</c>.</summary>
public sealed class TextFormatPrinter
{
    // C++ DebugStringFieldValuePrinter (the default).
    private sealed class DebugStringFieldValuePrinter : FastFieldValuePrinter;

    // C++ FastFieldValuePrinterUtf8Escaping.
    private sealed class FastFieldValuePrinterUtf8Escaping : FastFieldValuePrinter
    {
        public override void PrintString(ReadOnlySpan<byte> val, BaseTextGenerator generator)
        {
            var escaped = new List<byte>(val.Length + 2) { (byte)'"' };
            TextFormatStrings.Utf8SafeCEscapeAppend(val, escaped);
            escaped.Add((byte)'"');
            generator.Print(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(escaped));
        }

        public override void PrintBytes(ReadOnlySpan<byte> val, BaseTextGenerator generator) =>
            base.PrintString(val, generator);
    }

    private readonly Dictionary<FieldDescriptor, FastFieldValuePrinter> _customPrinters = [];
    private readonly Dictionary<MessageDescriptor, MessagePrinter> _customMessagePrinters = [];
    private FastFieldValuePrinter _defaultFieldValuePrinter = new DebugStringFieldValuePrinter();

    // Adjust the initial indent level of all output. Each indent level is
    // equal to two spaces.
    public int InitialIndentLevel { get; set; }

    // If printing in single line mode, then the entire message will be output
    // on a single line with no line breaks.
    public bool SingleLineMode { get; set; }

    // If true, print the field number instead of the field name.
    public bool UseFieldNumber { get; set; }

    // Set true to print repeated primitives in a format like:
    //   field_name: [1, 2, 3, 4]
    // instead of printing each value on its own line. Short format applies
    // only to primitive values -- i.e. everything except strings and
    // sub-messages/groups.
    public bool UseShortRepeatedPrimitives { get; set; }

    // Unknown fields are never printed by this port (Google.Protobuf does not
    // expose them through reflection); kept for API compatibility.
    public bool HideUnknownFields { get; set; }

    // If true, fields are printed in declaration order instead of field-number
    // order.
    public bool PrintMessageFieldsInIndexOrder { get; set; }

    // If true, expand google.protobuf.Any payloads in the output.
    public bool ExpandAny { get; set; }

    // If positive, string / bytes fields longer than this are truncated.
    public long TruncateStringFieldLongerThan { get; set; }

    // Registry used to resolve google.protobuf.Any types when ExpandAny is
    // set. When null, the generated message types of all loaded assemblies
    // are used.
    public TypeRegistry? TypeRegistry { get; set; }

    // Set true to output UTF-8 instead of ASCII. The only difference is that
    // bytes >= 0x80 in string fields will not be escaped, because they are
    // assumed to be part of UTF-8 multi-byte sequences. This will change the
    // default FastFieldValuePrinter.
    public bool UseUtf8StringEscaping
    {
        set => _defaultFieldValuePrinter =
            value ? new FastFieldValuePrinterUtf8Escaping() : new DebugStringFieldValuePrinter();
    }

    // Set the default FastFieldValuePrinter that is used for all fields that
    // don't have a field-specific printer registered.
    public void SetDefaultFieldValuePrinter(FastFieldValuePrinter printer) => _defaultFieldValuePrinter = printer;

    // Register a custom field-specific FastFieldValuePrinter for fields with a
    // particular FieldDescriptor. Returns "true" if the registration
    // succeeded, or "false", if there is already a printer for that
    // FieldDescriptor.
    public bool RegisterFieldValuePrinter(FieldDescriptor field, FastFieldValuePrinter printer) =>
        _customPrinters.TryAdd(field, printer);

    // Register a custom message-specific MessagePrinter for messages with a
    // particular Descriptor. Returns "true" if the registration succeeded, or
    // "false" if there is already a printer for that Descriptor.
    public bool RegisterMessagePrinter(MessageDescriptor descriptor, MessagePrinter printer) =>
        _customMessagePrinters.TryAdd(descriptor, printer);

    // Like TextFormat::Print.
    public void Print(IMessage message, Stream output)
    {
        byte[] bytes = PrintToBytes(message);
        output.Write(bytes, 0, bytes.Length);
    }

    public void Print(IMessage message, TextWriter output) => output.Write(PrintToString(message));

    // Like TextFormat::PrintToString (the output is UTF-8 text).
    public string PrintToString(IMessage message) => Encoding.UTF8.GetString(PrintToBytes(message));

    public byte[] PrintToBytes(IMessage message)
    {
        var output = new List<byte>();
        var generator = new TextGenerator(output, InitialIndentLevel);
        Print(message, generator);
        return output.ToArray();
    }

    // Like TextFormat::PrintFieldValueToString. If field is repeated, `index`
    // is used, otherwise `index` must be -1.
    public string PrintFieldValueToString(IMessage message, FieldDescriptor field, int index)
    {
        var output = new List<byte>();
        var generator = new TextGenerator(output, InitialIndentLevel);
        object value = field.Accessor.GetValue(message);
        if (field.IsRepeated)
        {
            value = ((IList)value)[index]!;
        }
        PrintFieldValue(field, value, generator);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    // Prints the message to the generator.
    public void Print(IMessage message, BaseTextGenerator generator)
    {
        MessageDescriptor descriptor = message.Descriptor;
        if (_customMessagePrinters.TryGetValue(descriptor, out MessagePrinter? messagePrinter))
        {
            messagePrinter.Print(message, SingleLineMode, generator);
            return;
        }
        if (descriptor.FullName == "google.protobuf.Any" && ExpandAny && PrintAny(message, generator))
        {
            return;
        }
        List<FieldDescriptor> fields = ProtoReflection.ListFields(message, PrintMessageFieldsInIndexOrder);
        foreach (FieldDescriptor field in fields)
        {
            PrintField(message, field, generator);
        }
    }

    private FastFieldValuePrinter GetFieldPrinter(FieldDescriptor field) =>
        _customPrinters.TryGetValue(field, out FastFieldValuePrinter? printer) ? printer : _defaultFieldValuePrinter;

    private bool PrintAny(IMessage message, BaseTextGenerator generator)
    {
        if (!ProtoReflection.GetAnyFieldDescriptors(message.Descriptor, out FieldDescriptor typeUrlField,
                out FieldDescriptor valueField))
        {
            return false;
        }
        string typeUrl = (string)typeUrlField.Accessor.GetValue(message);
        if (!ProtoReflection.ParseAnyTypeUrl(typeUrl, out _, out string fullTypeName))
        {
            return false;
        }

        // Print the "value" in text.
        MessageDescriptor? valueDescriptor = TypeRegistry is { } registry
            ? registry.Find(fullTypeName)
            : ProtoReflection.FindGeneratedMessageType(fullTypeName);
        if (valueDescriptor is null)
        {
            Console.Error.WriteLine($"Can't print proto content: proto type {typeUrl} not found");
            return false;
        }
        IMessage valueMessage;
        try
        {
            valueMessage = ProtoReflection.NewMessage(valueDescriptor);
            valueMessage.MergeFrom((ByteString)valueField.Accessor.GetValue(message));
        }
        catch (InvalidProtocolBufferException)
        {
            Console.Error.WriteLine($"{typeUrl}: failed to parse contents");
            return false;
        }
        generator.PrintLiteral("[");
        generator.PrintString(typeUrl);
        generator.PrintLiteral("]");
        FastFieldValuePrinter printer = GetFieldPrinter(valueField);
        printer.PrintMessageStart(message, -1, 0, SingleLineMode, generator);
        generator.Indent();
        Print(valueMessage, generator);
        generator.Outdent();
        printer.PrintMessageEnd(message, -1, 0, SingleLineMode, generator);
        return true;
    }

    private void PrintField(IMessage message, FieldDescriptor field, BaseTextGenerator generator)
    {
        bool isMessage = field.FieldType is FieldType.Message or FieldType.Group;
        if (UseShortRepeatedPrimitives && field.IsRepeated && !field.IsMap && !isMessage &&
            field.FieldType is not (FieldType.String or FieldType.Bytes))
        {
            PrintShortRepeatedField(message, field, generator);
            return;
        }

        if (field.IsMap)
        {
            PrintMapField(message, field, generator);
            return;
        }

        object value = field.Accessor.GetValue(message);
        IList values = field.IsRepeated ? (IList)value : new[] { value };
        int count = values.Count;
        for (int j = 0; j < count; ++j)
        {
            int fieldIndex = field.IsRepeated ? j : -1;
            PrintFieldName(message, fieldIndex, count, field, generator);
            if (isMessage)
            {
                PrintSubMessage((IMessage)values[j]!, field, fieldIndex, count, generator);
            }
            else
            {
                generator.PrintLiteral(": ");
                // Write the field value.
                PrintFieldValue(field, values[j]!, generator);
                generator.PrintLiteral(SingleLineMode ? " " : "\n");
            }
        }
    }

    private void PrintSubMessage(IMessage? subMessage, FieldDescriptor field, int fieldIndex, int count,
        BaseTextGenerator generator, Action? printContent = null)
    {
        FastFieldValuePrinter printer = GetFieldPrinter(field);
        printer.PrintMessageStart(subMessage, fieldIndex, count, SingleLineMode, generator);
        generator.Indent();
        if (!printer.PrintMessageContent(subMessage, fieldIndex, count, SingleLineMode, generator))
        {
            if (printContent is not null)
            {
                printContent();
            }
            else
            {
                Print(subMessage!, generator);
            }
        }
        generator.Outdent();
        printer.PrintMessageEnd(subMessage, fieldIndex, count, SingleLineMode, generator);
    }

    // Map fields are printed as repeated entries sorted by key (C++
    // DynamicMapSorter), each with both "key" and "value" always present.
    private void PrintMapField(IMessage message, FieldDescriptor field, BaseTextGenerator generator)
    {
        var map = (IDictionary)field.Accessor.GetValue(message);
        FieldDescriptor keyField = field.MessageType.FindFieldByNumber(1);
        FieldDescriptor valueField = field.MessageType.FindFieldByNumber(2);
        var entries = new List<DictionaryEntry>(map.Count);
        foreach (DictionaryEntry entry in map)
        {
            entries.Add(entry);
        }
        entries.Sort((a, b) => CompareMapKeys(a.Key, b.Key));

        int count = entries.Count;
        for (int j = 0; j < count; ++j)
        {
            DictionaryEntry entry = entries[j];
            PrintFieldName(message, j, count, field, generator);
            PrintSubMessage(null, field, j, count, generator, () =>
            {
                PrintMapEntryField(keyField, entry.Key, generator);
                PrintMapEntryField(valueField, entry.Value!, generator);
            });
        }
    }

    private void PrintMapEntryField(FieldDescriptor field, object value, BaseTextGenerator generator)
    {
        PrintFieldName(null, -1, 1, field, generator);
        if (field.FieldType is FieldType.Message or FieldType.Group)
        {
            PrintSubMessage((IMessage)value, field, -1, 1, generator);
        }
        else
        {
            generator.PrintLiteral(": ");
            PrintFieldValue(field, value, generator);
            generator.PrintLiteral(SingleLineMode ? " " : "\n");
        }
    }

    private static int CompareMapKeys(object a, object b) => (a, b) switch
    {
        (string sa, string sb) => Encoding.UTF8.GetBytes(sa).AsSpan().SequenceCompareTo(Encoding.UTF8.GetBytes(sb)),
        (IComparable ca, _) => ca.CompareTo(b),
        _ => 0,
    };

    private void PrintShortRepeatedField(IMessage message, FieldDescriptor field, BaseTextGenerator generator)
    {
        // Print primitive repeated field in short form.
        var values = (IList)field.Accessor.GetValue(message);
        int size = values.Count;
        PrintFieldName(message, -1, size, field, generator);
        generator.PrintLiteral(": [");
        for (int i = 0; i < size; i++)
        {
            if (i > 0)
            {
                generator.PrintLiteral(", ");
            }
            PrintFieldValue(field, values[i]!, generator);
        }
        generator.PrintLiteral(SingleLineMode ? "] " : "]\n");
    }

    private void PrintFieldName(IMessage? message, int fieldIndex, int fieldCount, FieldDescriptor field,
        BaseTextGenerator generator)
    {
        // if use_field_number_ is true, prints field number instead of field
        // name.
        if (UseFieldNumber)
        {
            generator.PrintString(field.FieldNumber.ToString(CultureInfo.InvariantCulture));
            return;
        }

        FastFieldValuePrinter printer = GetFieldPrinter(field);
        printer.PrintFieldName(message, fieldIndex, fieldCount, field, generator);
    }

    private void PrintFieldValue(FieldDescriptor field, object value, BaseTextGenerator generator)
    {
        FastFieldValuePrinter printer = GetFieldPrinter(field);
        switch (field.FieldType)
        {
            case FieldType.Int32:
            case FieldType.SInt32:
            case FieldType.SFixed32:
                printer.PrintInt32((int)value, generator);
                break;
            case FieldType.UInt32:
            case FieldType.Fixed32:
                printer.PrintUInt32((uint)value, generator);
                break;
            case FieldType.Int64:
            case FieldType.SInt64:
            case FieldType.SFixed64:
                printer.PrintInt64((long)value, generator);
                break;
            case FieldType.UInt64:
            case FieldType.Fixed64:
                printer.PrintUInt64((ulong)value, generator);
                break;
            case FieldType.Float:
                printer.PrintFloat((float)value, generator);
                break;
            case FieldType.Double:
                printer.PrintDouble((double)value, generator);
                break;
            case FieldType.Bool:
                printer.PrintBool((bool)value, generator);
                break;
            case FieldType.String:
            case FieldType.Bytes:
            {
                byte[] bytes = field.FieldType == FieldType.String
                    ? Encoding.UTF8.GetBytes((string)value)
                    : ((ByteString)value).ToByteArray();
                if (TruncateStringFieldLongerThan > 0 && TruncateStringFieldLongerThan < bytes.Length)
                {
                    bytes = [.. bytes.AsSpan(0, (int)TruncateStringFieldLongerThan), .. "...<truncated>..."u8];
                }
                if (field.FieldType == FieldType.String)
                {
                    printer.PrintString(bytes, generator);
                }
                else
                {
                    printer.PrintBytes(bytes, generator);
                }
                break;
            }
            case FieldType.Enum:
            {
                int enumValue = ProtoReflection.EnumToInt(value);
                EnumValueDescriptor? enumDesc = field.EnumType.FindValueByNumber(enumValue);
                if (enumDesc is not null)
                {
                    printer.PrintEnum(enumValue, enumDesc.Name, generator);
                }
                else
                {
                    // Ordinarily, enum_desc should not be null, because proto2
                    // has the invariant that set enum field values must be
                    // in-range, but with the new integer-based API for enums
                    // (or the RepeatedField<int> loophole), it is possible for
                    // the user to force an unknown integer value. So we simply
                    // use the integer value itself as the enum value name in
                    // this case.
                    printer.PrintInt32(enumValue, generator);
                }
                break;
            }
            default:
                Print((IMessage)value, generator);
                break;
        }
    }
}
