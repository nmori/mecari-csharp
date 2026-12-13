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

// C# port of google::protobuf::TextFormat::Parser (text_format.cc, ParserImpl)
// over Google.Protobuf reflection. Behavior and error messages follow the C++
// implementation: '#' comments, optional ':' before messages, '{}' or '<>'
// message delimiters, repeated fields as repeated entries or '[a, b]' lists,
// optional ',' / ';' separators, enums by name or number, C-style string
// escapes with adjacent string concatenation, hex / octal / negative
// integers, "inf" / "nan" / "1e5" / "1.5f" floats, google.protobuf.Any
// expanded syntax and reserved-field skipping.
//
// Error positions passed to the error collector are 0-based (line, column),
// as in C++.

using System.Collections;
using System.Globalization;
using System.Text;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Subako.Nlp.Textproto;

/// <summary>Receives parse errors and warnings (C++ io::ErrorCollector).</summary>
public interface ITextFormatErrorCollector
{
    // Line and column are 0-based.
    void RecordError(int line, int column, string message);

    void RecordWarning(int line, int column, string message);
}

/// <summary>C++ TextFormat::Parser::SingularOverwritePolicy.</summary>
public enum SingularOverwritePolicy
{
    // The last value is retained.
    AllowSingularOverwrites = 0,

    // An error is issued.
    ForbidSingularOverwrites = 1,
}

/// <summary>Port of C++ <c>google::protobuf::TextFormat::Parser</c>.</summary>
public sealed class TextFormatParser
{
    public ITextFormatErrorCollector? ErrorCollector { get; set; }

    // Allow fields that are not in the message (they are skipped).
    public bool AllowUnknownField { get; set; }

    // Allow unknown extensions ([...] names) (they are skipped).
    public bool AllowUnknownExtension { get; set; }

    // Allow unknown enum value names / numbers for closed enums (skipped).
    public bool AllowUnknownEnum { get; set; }

    // Allow field numbers instead of names.
    public bool AllowFieldNumber { get; set; }

    // Do not fail on missing required fields.
    public bool AllowPartialMessage { get; set; }

    public bool AllowMultilineStrings { get; set; }

    public SingularOverwritePolicy SingularOverwritePolicy { get; set; }

    public int RecursionLimit { get; set; } = int.MaxValue;

    // Registry used to resolve google.protobuf.Any types. When null, the
    // generated message types of all loaded assemblies are used.
    public TypeRegistry? TypeRegistry { get; set; }

    // C++ Parser::RecordErrorsTo().
    public void RecordErrorsTo(ITextFormatErrorCollector errorCollector) => ErrorCollector = errorCollector;

    // Like Merge(), but the message is cleared first.
    public bool Parse(ReadOnlySpan<byte> input, IMessage output)
    {
        ClearMessage(output);
        return Merge(input, output);
    }

    public bool Parse(string input, IMessage output) => Parse(Encoding.UTF8.GetBytes(input), output);

    // Merges the text-format input into the message.
    public bool Merge(ReadOnlySpan<byte> input, IMessage output)
    {
        var impl = new ParserImpl(this, output.Descriptor, input.ToArray());
        if (!impl.Parse(output))
        {
            return false;
        }
        if (!AllowPartialMessage && !output.IsInitialized())
        {
            List<string> missingFields = ProtoReflection.FindInitializationErrors(output);
            impl.ReportError(-1, 0, "Message missing required fields: " + string.Join(", ", missingFields));
            return false;
        }
        return true;
    }

    public bool Merge(string input, IMessage output) => Merge(Encoding.UTF8.GetBytes(input), output);

    // Parses a single field value (C++ ParseFieldValueFromString).
    public bool ParseFieldValueFromString(string input, FieldDescriptor field, IMessage output)
    {
        var impl = new ParserImpl(this, output.Descriptor, Encoding.UTF8.GetBytes(input));
        return impl.ParseField(field, output);
    }

    private static void ClearMessage(IMessage message)
    {
        foreach (FieldDescriptor field in message.Descriptor.Fields.InDeclarationOrder())
        {
            if (field.IsRepeated || field.IsMap)
            {
                object value = field.Accessor.GetValue(message);
                if (value is IDictionary dict)
                {
                    dict.Clear();
                }
                else
                {
                    ((IList)value).Clear();
                }
            }
            else
            {
                field.Accessor.Clear(message);
            }
        }
    }

    // ------------------------------------------------------------------------
    // Parse targets: a real message, or a map entry being built.

    private abstract class Target
    {
        public abstract MessageDescriptor Descriptor { get; }

        public abstract bool HasField(FieldDescriptor field);

        public abstract FieldDescriptor? GetOneofFieldDescriptor(OneofDescriptor oneof);

        // Sets (singular) or adds (repeated) a scalar value.
        public abstract void SetOrAddScalar(FieldDescriptor field, object value);

        // Returns the target for a sub-message (MutableMessage / AddMessage).
        public abstract Target GetSubMessage(FieldDescriptor field);

        // Called when the sub-message returned by GetSubMessage is complete.
        public virtual void Complete()
        {
        }
    }

    private sealed class MessageTarget(IMessage message) : Target
    {
        public IMessage Message { get; } = message;

        public override MessageDescriptor Descriptor => Message.Descriptor;

        public override bool HasField(FieldDescriptor field) => ProtoReflection.HasField(Message, field);

        public override FieldDescriptor? GetOneofFieldDescriptor(OneofDescriptor oneof)
        {
            foreach (FieldDescriptor f in oneof.Fields)
            {
                if (f.Accessor.HasValue(Message))
                {
                    return f;
                }
            }
            return null;
        }

        public override void SetOrAddScalar(FieldDescriptor field, object value)
        {
            if (field.IsRepeated)
            {
                ((IList)field.Accessor.GetValue(Message)).Add(value);
            }
            else
            {
                field.Accessor.SetValue(Message, value);
            }
        }

        public override Target GetSubMessage(FieldDescriptor field)
        {
            if (field.IsMap)
            {
                return new MapEntryTarget(field, (IDictionary)field.Accessor.GetValue(Message));
            }
            if (field.IsRepeated)
            {
                IMessage sub = ProtoReflection.NewMessage(field.MessageType);
                ((IList)field.Accessor.GetValue(Message)).Add(sub);
                return new MessageTarget(sub);
            }
            if (field.Accessor.GetValue(Message) is IMessage existing)
            {
                return new MessageTarget(existing);
            }
            IMessage created = ProtoReflection.NewMessage(field.MessageType);
            field.Accessor.SetValue(Message, created);
            return new MessageTarget(created);
        }
    }

    private sealed class MapEntryTarget(FieldDescriptor mapField, IDictionary map) : Target
    {
        private readonly FieldDescriptor _keyField = mapField.MessageType.FindFieldByNumber(1);
        private readonly FieldDescriptor _valueField = mapField.MessageType.FindFieldByNumber(2);
        private object? _key;
        private object? _value;

        public override MessageDescriptor Descriptor => mapField.MessageType;

        public override bool HasField(FieldDescriptor field) =>
            field.FieldNumber == 1 ? _key is not null : _value is not null;

        public override FieldDescriptor? GetOneofFieldDescriptor(OneofDescriptor oneof) => null;

        public override void SetOrAddScalar(FieldDescriptor field, object value)
        {
            if (field.FieldNumber == 1)
            {
                _key = value;
            }
            else
            {
                _value = value;
            }
        }

        public override Target GetSubMessage(FieldDescriptor field)
        {
            if (_value is not IMessage sub)
            {
                sub = ProtoReflection.NewMessage(field.MessageType);
                _value = sub;
            }
            return new MessageTarget(sub);
        }

        public override void Complete()
        {
            object key = _key ?? DefaultValue(_keyField);
            object value = _value ?? DefaultValue(_valueField);
            map[key] = value;
        }

        private static object DefaultValue(FieldDescriptor field) => field.FieldType switch
        {
            FieldType.Double => 0.0,
            FieldType.Float => 0.0f,
            FieldType.Int64 or FieldType.SInt64 or FieldType.SFixed64 => 0L,
            FieldType.UInt64 or FieldType.Fixed64 => 0UL,
            FieldType.Int32 or FieldType.SInt32 or FieldType.SFixed32 => 0,
            FieldType.UInt32 or FieldType.Fixed32 => 0U,
            FieldType.Bool => false,
            FieldType.String => string.Empty,
            FieldType.Bytes => ByteString.Empty,
            FieldType.Enum => ProtoReflection.EnumFromInt(field, 0),
            _ => ProtoReflection.NewMessage(field.MessageType),
        };
    }

    // ------------------------------------------------------------------------

    private sealed class ParserImpl
    {
        private const long Int32Max = int.MaxValue;
        private const ulong UInt32Max = uint.MaxValue;
        private const long Int64Max = long.MaxValue;
        private const ulong UInt64Max = ulong.MaxValue;

        private readonly TextFormatParser _options;
        private readonly MessageDescriptor _rootMessageType;
        private readonly TextFormatTokenizer _tokenizer;
        private int _recursionLimit;
        private bool _hadErrors;

        public ParserImpl(TextFormatParser options, MessageDescriptor rootMessageType, byte[] input)
        {
            _options = options;
            _rootMessageType = rootMessageType;
            _recursionLimit = options.RecursionLimit;
            _tokenizer = new TextFormatTokenizer(input, ReportError)
            {
                AllowMultilineStrings = options.AllowMultilineStrings,
            };
            // Consume the starting token.
            _tokenizer.Next();
        }

        // Parses the ASCII representation specified in input and saves the
        // information into the output pointer (a Message). Returns false if
        // an error occurs (an error will also be logged to the error
        // collector).
        public bool Parse(IMessage output)
        {
            var target = new MessageTarget(output);
            // Consume fields until we cannot do so anymore.
            while (true)
            {
                if (LookingAtType(TokenType.End))
                {
                    return !_hadErrors;
                }
                if (!ConsumeField(target))
                {
                    return false;
                }
            }
        }

        public bool ParseField(FieldDescriptor field, IMessage output)
        {
            var target = new MessageTarget(output);
            bool suc;
            if (field.FieldType is FieldType.Message or FieldType.Group)
            {
                suc = ConsumeFieldMessage(target, field);
            }
            else
            {
                suc = ConsumeFieldValue(target, field);
            }
            return suc && LookingAtType(TokenType.End);
        }

        public void ReportError(int line, int col, string message)
        {
            _hadErrors = true;
            if (_options.ErrorCollector is null)
            {
                if (line >= 0)
                {
                    Console.Error.WriteLine(
                        $"Error parsing text-format {_rootMessageType.FullName}: {line + 1}:{col + 1}: {message}");
                }
                else
                {
                    Console.Error.WriteLine($"Error parsing text-format {_rootMessageType.FullName}: {message}");
                }
            }
            else
            {
                _options.ErrorCollector.RecordError(line, col, message);
            }
        }

        private void ReportWarning(int line, int col, string message)
        {
            if (_options.ErrorCollector is null)
            {
                if (line >= 0)
                {
                    Console.Error.WriteLine(
                        $"Warning parsing text-format {_rootMessageType.FullName}: {line + 1}:{col + 1}: {message}");
                }
                else
                {
                    Console.Error.WriteLine($"Warning parsing text-format {_rootMessageType.FullName}: {message}");
                }
            }
            else
            {
                _options.ErrorCollector.RecordWarning(line, col, message);
            }
        }

        // Reports an error with the given message with information indicating
        // the position (as derived from the current token).
        private void ReportError(string message) =>
            ReportError(_tokenizer.Current.Line, _tokenizer.Current.Column, message);

        private void ReportWarning(string message) =>
            ReportWarning(_tokenizer.Current.Line, _tokenizer.Current.Column, message);

        // Consumes the specified message with the given starting delimiter.
        // This method checks to see that the end delimiter at the conclusion of
        // the consumption matches the starting delimiter passed in here.
        private bool ConsumeMessage(Target target, string delimiter)
        {
            while (!LookingAt(">") && !LookingAt("}"))
            {
                if (!ConsumeField(target))
                {
                    return false;
                }
            }
            // Confirm that we have a valid ending delimiter.
            return Consume(delimiter);
        }

        // Consume either "<" or "{".
        private bool ConsumeMessageDelimiter(out string delimiter)
        {
            if (TryConsume("<"))
            {
                delimiter = ">";
            }
            else
            {
                delimiter = "}";
                if (!Consume("{"))
                {
                    return false;
                }
            }
            return true;
        }

        // Consumes the current field (as returned by the tokenizer) on the
        // passed in message.
        private bool ConsumeField(Target target)
        {
            MessageDescriptor descriptor = target.Descriptor;
            string fieldName;
            bool reservedField = false;
            FieldDescriptor? field = null;
            int startLine = _tokenizer.Current.Line;
            int startColumn = _tokenizer.Current.Column;

            if (target is MessageTarget messageTarget &&
                ProtoReflection.GetAnyFieldDescriptors(descriptor, out FieldDescriptor anyTypeUrlField,
                    out FieldDescriptor anyValueField) &&
                TryConsume("["))
            {
                if (!ConsumeAnyTypeUrl(out string fullTypeName, out string prefix))
                {
                    return false;
                }
                string prefixAndFullTypeName = prefix + fullTypeName;
                if (!Consume("]"))
                {
                    return false;
                }
                // ':' is optional between message labels and values.
                TryConsume(":");
                MessageDescriptor? valueDescriptor = FindAnyType(prefix, fullTypeName);
                if (valueDescriptor is null)
                {
                    ReportError("Could not find type \"" + prefixAndFullTypeName +
                                "\" stored in google.protobuf.Any.");
                    return false;
                }
                if (!ConsumeAnyValue(valueDescriptor, out ByteString serializedValue))
                {
                    return false;
                }
                if (_options.SingularOverwritePolicy == SingularOverwritePolicy.ForbidSingularOverwrites)
                {
                    // Fail if any_type_url_field has already been specified.
                    if (messageTarget.HasField(anyTypeUrlField) || messageTarget.HasField(anyValueField))
                    {
                        ReportError("Non-repeated Any specified multiple times.");
                        return false;
                    }
                }
                anyTypeUrlField.Accessor.SetValue(messageTarget.Message, prefixAndFullTypeName);
                anyValueField.Accessor.SetValue(messageTarget.Message, serializedValue);
                return true;
            }

            if (TryConsume("["))
            {
                // Extension.
                if (!ConsumeFullTypeName(out fieldName))
                {
                    return false;
                }
                if (!Consume("]"))
                {
                    return false;
                }
                // Extensions are not supported by this port (Mecari does not
                // use them): they are always unknown.
                if (!_options.AllowUnknownField && !_options.AllowUnknownExtension)
                {
                    ReportError(startLine, startColumn,
                        "Extension \"" + fieldName + "\" is not defined or is not an extension of \"" +
                        descriptor.FullName + "\".");
                    return false;
                }
                ReportWarning(startLine, startColumn,
                    "Ignoring extension \"" + fieldName + "\" which is not defined or is not an extension of \"" +
                    descriptor.FullName + "\".");
            }
            else
            {
                if (!ConsumeIdentifier(out fieldName))
                {
                    return false;
                }

                if (_options.AllowFieldNumber && int.TryParse(fieldName, NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out int fieldNumber))
                {
                    if (IsReservedNumber(descriptor, fieldNumber))
                    {
                        reservedField = true;
                    }
                    else
                    {
                        field = descriptor.FindFieldByNumber(fieldNumber);
                    }
                }
                else
                {
                    field = descriptor.FindFieldByName(fieldName);
                    // Group names are expected to be capitalized as they appear
                    // in the .proto file, which actually matches their type
                    // names, not their field names.
                    if (field is null)
                    {
                        string lowerFieldName = fieldName.ToLowerInvariant();
                        field = descriptor.FindFieldByName(lowerFieldName);
                        // If the case-insensitive match worked but the field is
                        // NOT a group,
                        if (field is not null && !IsGroupLike(field))
                        {
                            field = null;
                        }
                    }
                    // Again, special-case group names as described above.
                    if (field is not null && IsGroupLike(field) && field.MessageType.Name != fieldName &&
                        field.Name != fieldName)
                    {
                        field = null;
                    }

                    if (field is null && IsReservedName(descriptor, fieldName))
                    {
                        reservedField = true;
                    }
                }

                if (field is null && !reservedField)
                {
                    if (!_options.AllowUnknownField)
                    {
                        ReportError(startLine, startColumn,
                            "Message type \"" + descriptor.FullName + "\" has no field named \"" + fieldName +
                            "\".");
                        return false;
                    }
                    ReportWarning(startLine, startColumn,
                        "Message type \"" + descriptor.FullName + "\" has no field named \"" + fieldName + "\".");
                }
            }

            // Skips unknown or reserved fields.
            if (field is null)
            {
                // Try to guess the type of this field.
                // If this field is not a message, there should be a ":" between
                // the field name and the field value and also the field value
                // should not start with "{" or "<" which indicates the beginning
                // of a message body.
                // If there is no ":" or there is a "{" or "<" after ":", this
                // field has to be a message or the input is ill-formed.
                if (TryConsume(":"))
                {
                    if (!LookingAt("{") && !LookingAt("<"))
                    {
                        return SkipFieldValue();
                    }
                }
                return SkipFieldMessage();
            }

            if (_options.SingularOverwritePolicy == SingularOverwritePolicy.ForbidSingularOverwrites)
            {
                // Fail if the field is not repeated and it has already been
                // specified.
                if (!field.IsRepeated && !field.IsMap && target.HasField(field))
                {
                    ReportError("Non-repeated field \"" + fieldName + "\" is specified multiple times.");
                    return false;
                }
                // Fail if the field is a member of a oneof and another member
                // has already been specified.
                OneofDescriptor? oneof = field.RealContainingOneof;
                if (oneof is not null && target.GetOneofFieldDescriptor(oneof) is { } otherField)
                {
                    ReportError("Field \"" + fieldName + "\" is specified along with field \"" + otherField.Name +
                                "\", another member of oneof \"" + oneof.Name + "\".");
                    return false;
                }
            }

            // Perform special handling for embedded message types.
            bool isMessage = field.FieldType is FieldType.Message or FieldType.Group;
            if (isMessage)
            {
                // ':' is optional here.
                TryConsume(":");
            }
            else
            {
                // ':' is required here.
                if (!Consume(":"))
                {
                    return false;
                }
            }

            if ((field.IsRepeated || field.IsMap) && TryConsume("["))
            {
                // Short repeated format, e.g. "foo: [1, 2, 3]".
                if (!TryConsume("]"))
                {
                    // "foo: []" is treated as empty.
                    while (true)
                    {
                        if (isMessage)
                        {
                            // Perform special handling for embedded message types.
                            if (!ConsumeFieldMessage(target, field))
                            {
                                return false;
                            }
                        }
                        else
                        {
                            if (!ConsumeFieldValue(target, field))
                            {
                                return false;
                            }
                        }
                        if (TryConsume("]"))
                        {
                            break;
                        }
                        if (!Consume(","))
                        {
                            return false;
                        }
                    }
                }
            }
            else if (isMessage)
            {
                if (!ConsumeFieldMessage(target, field))
                {
                    return false;
                }
            }
            else
            {
                if (!ConsumeFieldValue(target, field))
                {
                    return false;
                }
            }

            // For historical reasons, fields may optionally be separated by
            // commas or semicolons.
            _ = TryConsume(";") || TryConsume(",");

            if (field.GetOptions()?.Deprecated == true)
            {
                ReportWarning("text format contains deprecated field \"" + fieldName + "\"");
            }

            return true;
        }

        private static bool IsGroupLike(FieldDescriptor field) =>
            field.FieldType == FieldType.Group &&
            field.Name == field.MessageType.Name.ToLowerInvariant() &&
            field.MessageType.File == field.File &&
            (field.IsExtension
                ? field.MessageType.ContainingType == field.ExtendeeType
                : field.MessageType.ContainingType == field.ContainingType);

        private static bool IsReservedName(MessageDescriptor descriptor, string name) =>
            descriptor.ToProto().ReservedName.Contains(name);

        private static bool IsReservedNumber(MessageDescriptor descriptor, int number)
        {
            foreach (var range in descriptor.ToProto().ReservedRange)
            {
                if (number >= range.Start && number < range.End)
                {
                    return true;
                }
            }
            return false;
        }

        // Skips the next field including the field's name and value.
        private bool SkipField()
        {
            if (TryConsume("["))
            {
                // Extension name or type URL.
                if (!ConsumeTypeUrlOrFullTypeName())
                {
                    return false;
                }
                if (!Consume("]"))
                {
                    return false;
                }
            }
            else
            {
                if (!ConsumeIdentifier(out _))
                {
                    return false;
                }
            }

            // Try to guess the type of this field.
            // If this field is not a message, there should be a ":" between the
            // field name and the field value and also the field value should not
            // start with "{" or "<" which indicates the beginning of a message
            // body. If there is no ":" or there is a "{" or "<" after ":", this
            // field has to be a message or the input is ill-formed.
            if (TryConsume(":"))
            {
                if (!LookingAt("{") && !LookingAt("<"))
                {
                    if (!SkipFieldValue())
                    {
                        return false;
                    }
                }
                else
                {
                    if (!SkipFieldMessage())
                    {
                        return false;
                    }
                }
            }
            else
            {
                if (!SkipFieldMessage())
                {
                    return false;
                }
            }
            // For historical reasons, fields may optionally be separated by
            // commas or semicolons.
            _ = TryConsume(";") || TryConsume(",");
            return true;
        }

        private bool ConsumeFieldMessage(Target target, FieldDescriptor field)
        {
            if (--_recursionLimit < 0)
            {
                ReportError("Message is too deep, the parser exceeded the configured recursion limit of " +
                            _options.RecursionLimit.ToString(CultureInfo.InvariantCulture) + ".");
                return false;
            }

            if (!ConsumeMessageDelimiter(out string delimiter))
            {
                return false;
            }
            Target sub = target.GetSubMessage(field);
            if (!ConsumeMessage(sub, delimiter))
            {
                return false;
            }
            sub.Complete();

            ++_recursionLimit;
            return true;
        }

        // Skips the whole body of a message including the beginning delimiter
        // and the ending delimiter.
        private bool SkipFieldMessage()
        {
            if (--_recursionLimit < 0)
            {
                ReportError("Message is too deep, the parser exceeded the configured recursion limit of " +
                            _options.RecursionLimit.ToString(CultureInfo.InvariantCulture) + ".");
                return false;
            }

            if (!ConsumeMessageDelimiter(out string delimiter))
            {
                return false;
            }
            while (!LookingAt(">") && !LookingAt("}"))
            {
                if (!SkipField())
                {
                    return false;
                }
            }
            if (!Consume(delimiter))
            {
                return false;
            }

            ++_recursionLimit;
            return true;
        }

        private bool ConsumeFieldValue(Target target, FieldDescriptor field)
        {
            switch (field.FieldType)
            {
                case FieldType.Int32:
                case FieldType.SInt32:
                case FieldType.SFixed32:
                {
                    if (!ConsumeSignedInteger(out long value, Int32Max))
                    {
                        return false;
                    }
                    target.SetOrAddScalar(field, (int)value);
                    break;
                }

                case FieldType.UInt32:
                case FieldType.Fixed32:
                {
                    if (!ConsumeUnsignedInteger(out ulong value, UInt32Max))
                    {
                        return false;
                    }
                    target.SetOrAddScalar(field, (uint)value);
                    break;
                }

                case FieldType.Int64:
                case FieldType.SInt64:
                case FieldType.SFixed64:
                {
                    if (!ConsumeSignedInteger(out long value, Int64Max))
                    {
                        return false;
                    }
                    target.SetOrAddScalar(field, value);
                    break;
                }

                case FieldType.UInt64:
                case FieldType.Fixed64:
                {
                    if (!ConsumeUnsignedInteger(out ulong value, UInt64Max))
                    {
                        return false;
                    }
                    target.SetOrAddScalar(field, value);
                    break;
                }

                case FieldType.Float:
                {
                    if (!ConsumeDouble(out double value))
                    {
                        return false;
                    }
                    target.SetOrAddScalar(field, SafeDoubleToFloat(value));
                    break;
                }

                case FieldType.Double:
                {
                    if (!ConsumeDouble(out double value))
                    {
                        return false;
                    }
                    target.SetOrAddScalar(field, value);
                    break;
                }

                case FieldType.String:
                case FieldType.Bytes:
                {
                    if (!ConsumeString(out byte[] value))
                    {
                        return false;
                    }
                    if (field.FieldType == FieldType.String)
                    {
                        target.SetOrAddScalar(field, Encoding.UTF8.GetString(value));
                    }
                    else
                    {
                        target.SetOrAddScalar(field, ByteString.CopyFrom(value));
                    }
                    break;
                }

                case FieldType.Bool:
                {
                    if (LookingAtType(TokenType.Integer))
                    {
                        if (!ConsumeUnsignedInteger(out ulong value, 1))
                        {
                            return false;
                        }
                        target.SetOrAddScalar(field, value != 0);
                    }
                    else
                    {
                        if (!ConsumeIdentifier(out string value))
                        {
                            return false;
                        }
                        if (value is "true" or "True" or "t")
                        {
                            target.SetOrAddScalar(field, true);
                        }
                        else if (value is "false" or "False" or "f")
                        {
                            target.SetOrAddScalar(field, false);
                        }
                        else
                        {
                            ReportError("Invalid value for boolean field \"" + field.Name + "\". Value: \"" +
                                        value + "\".");
                            return false;
                        }
                    }
                    break;
                }

                case FieldType.Enum:
                {
                    string value;
                    long intValue = long.MaxValue;
                    EnumDescriptor enumType = field.EnumType;
                    EnumValueDescriptor? enumValue;

                    if (LookingAtType(TokenType.Identifier))
                    {
                        if (!ConsumeIdentifier(out value))
                        {
                            return false;
                        }
                        // Find the enumeration value.
                        enumValue = enumType.FindValueByName(value);
                    }
                    else if (LookingAt("-") || LookingAtType(TokenType.Integer))
                    {
                        if (!ConsumeSignedInteger(out intValue, Int32Max))
                        {
                            return false;
                        }
                        value = intValue.ToString(CultureInfo.InvariantCulture);  // for error reporting
                        enumValue = enumType.FindValueByNumber((int)intValue);
                    }
                    else
                    {
                        ReportError("Expected integer or identifier, got: " + _tokenizer.CurrentText);
                        return false;
                    }

                    if (enumValue is null)
                    {
                        if (intValue != long.MaxValue && !ProtoReflection.IsClosedEnum(enumType))
                        {
                            target.SetOrAddScalar(field, ProtoReflection.EnumFromInt(field, (int)intValue));
                            return true;
                        }
                        if (!_options.AllowUnknownEnum)
                        {
                            ReportError("Unknown enumeration value of \"" + value + "\" for field \"" + field.Name +
                                        "\".");
                            return false;
                        }
                        ReportWarning("Unknown enumeration value of \"" + value + "\" for field \"" + field.Name +
                                      "\".");
                        return true;
                    }

                    target.SetOrAddScalar(field, ProtoReflection.EnumFromInt(field, enumValue.Number));
                    break;
                }

                default:
                    // We should never get here.
                    throw new InvalidOperationException("Reached an unintended state: CPPTYPE_MESSAGE");
            }
            return true;
        }

        private bool SkipFieldValue()
        {
            if (LookingAtType(TokenType.String))
            {
                while (LookingAtType(TokenType.String))
                {
                    _tokenizer.Next();
                }
                return true;
            }
            if (TryConsume("["))
            {
                while (true)
                {
                    if (!LookingAt("{") && !LookingAt("<"))
                    {
                        if (!SkipFieldValue())
                        {
                            return false;
                        }
                    }
                    else
                    {
                        if (!SkipFieldMessage())
                        {
                            return false;
                        }
                    }
                    if (TryConsume("]"))
                    {
                        break;
                    }
                    if (!Consume(","))
                    {
                        return false;
                    }
                }
                return true;
            }
            // Possible field values other than string:
            //   12345        => TYPE_INTEGER
            //   -12345       => TYPE_SYMBOL + TYPE_INTEGER
            //   1.2345       => TYPE_FLOAT
            //   -1.2345      => TYPE_SYMBOL + TYPE_FLOAT
            //   inf          => TYPE_IDENTIFIER
            //   -inf         => TYPE_SYMBOL + TYPE_IDENTIFIER
            //   TYPE_INTEGER => TYPE_IDENTIFIER
            // The field value consists of an optional '-' and one of
            // TYPE_INTEGER, TYPE_FLOAT and TYPE_IDENTIFIER.
            bool hasMinus = TryConsume("-");
            if (!LookingAtType(TokenType.Integer) && !LookingAtType(TokenType.Float) &&
                !LookingAtType(TokenType.Identifier))
            {
                ReportError("Cannot skip field value, unexpected token: " + _tokenizer.CurrentText);
                return false;
            }
            // Combination of '-' and TYPE_IDENTIFIER may result in an invalid
            // field value while other combinations all generate valid values.
            // TYPE_IDENTIFIER after a '-' should be one of the float values
            // listed below:
            //   inf, inff, infinity, nan
            if (hasMinus && LookingAtType(TokenType.Identifier))
            {
                string text = _tokenizer.CurrentText.ToLowerInvariant();
                if (text != "inf" && text != "infinity" && text != "nan")
                {
                    ReportError("Invalid float number: " + text);
                    return false;
                }
            }
            _tokenizer.Next();
            return true;
        }

        // Returns true if the current token's text is equal to that specified.
        private bool LookingAt(string text) => _tokenizer.CurrentIs(text);

        // Returns true if the current token's type is equal to that specified.
        private bool LookingAtType(TokenType tokenType) => _tokenizer.Current.Type == tokenType;

        // Consumes an identifier and saves its value in the identifier
        // parameter. Returns false if the token is not of type IDENTIFIER.
        private bool ConsumeIdentifier(out string identifier)
        {
            if (LookingAtType(TokenType.Identifier))
            {
                identifier = _tokenizer.CurrentText;
                _tokenizer.Next();
                return true;
            }

            // If allow_field_numbers_ or allow_unknown_field_ is true, we should
            // be able to parse integer identifiers.
            if ((_options.AllowFieldNumber || _options.AllowUnknownField || _options.AllowUnknownExtension) &&
                LookingAtType(TokenType.Integer))
            {
                identifier = _tokenizer.CurrentText;
                _tokenizer.Next();
                return true;
            }

            ReportError("Expected identifier, got: " + _tokenizer.CurrentText);
            identifier = string.Empty;
            return false;
        }

        // Consume a string of form "<id1>.<id2>....<idN>".
        private bool ConsumeFullTypeName(out string name)
        {
            if (!ConsumeIdentifier(out name))
            {
                return false;
            }
            while (TryConsume("."))
            {
                if (!ConsumeIdentifier(out string part))
                {
                    return false;
                }
                name = name + "." + part;
            }
            return true;
        }

        private bool ConsumeTypeUrlOrFullTypeName()
        {
            if (!ConsumeIdentifier(out _))
            {
                return false;
            }
            while (TryConsume(".") || TryConsume("/"))
            {
                if (!ConsumeIdentifier(out _))
                {
                    return false;
                }
            }
            return true;
        }

        // Consumes a string and saves its value in the text parameter.
        // Returns false if the token is not of type STRING.
        private bool ConsumeString(out byte[] text)
        {
            if (!LookingAtType(TokenType.String))
            {
                ReportError("Expected string, got: " + _tokenizer.CurrentText);
                text = [];
                return false;
            }

            var result = new List<byte>();
            while (LookingAtType(TokenType.String))
            {
                TextFormatTokenizer.ParseStringAppend(_tokenizer.CurrentBytes, result);
                _tokenizer.Next();
            }
            text = result.ToArray();
            return true;
        }

        // Consumes a uint64 and saves its value in the value parameter.
        // Returns false if the token is not of type INTEGER.
        private bool ConsumeUnsignedInteger(out ulong value, ulong maxValue)
        {
            value = 0;
            if (!LookingAtType(TokenType.Integer))
            {
                ReportError("Expected integer, got: " + _tokenizer.CurrentText);
                return false;
            }

            if (!TextFormatTokenizer.ParseInteger(_tokenizer.CurrentBytes, maxValue, out value))
            {
                ReportError("Integer out of range (" + _tokenizer.CurrentText + ")");
                return false;
            }

            _tokenizer.Next();
            return true;
        }

        // Consumes an int64 and saves its value in the value parameter.
        // Note that since the tokenizer does not support negative numbers, we
        // actually may consume an additional token (for the minus sign) in
        // this method. Returns false if the token is not an integer (signed or
        // otherwise).
        private bool ConsumeSignedInteger(out long value, long maxValue)
        {
            value = 0;
            bool negative = false;
            ulong max = (ulong)maxValue;

            if (TryConsume("-"))
            {
                negative = true;
                // Two's complement always allows one more negative integer than
                // positive.
                ++max;
            }

            if (!ConsumeUnsignedInteger(out ulong unsignedValue, max))
            {
                return false;
            }

            if (negative)
            {
                if ((ulong)long.MaxValue + 1 == unsignedValue)
                {
                    value = long.MinValue;
                }
                else
                {
                    value = -(long)unsignedValue;
                }
            }
            else
            {
                value = (long)unsignedValue;
            }

            return true;
        }

        // Consumes a double and saves its value in the value parameter.
        // Accepts decimal numbers only, rejects hex or oct numbers.
        private bool ConsumeUnsignedDecimalAsDouble(out double value, ulong maxValue)
        {
            value = 0;
            if (!LookingAtType(TokenType.Integer))
            {
                ReportError("Expected integer, got: " + _tokenizer.CurrentText);
                return false;
            }

            ReadOnlySpan<byte> text = _tokenizer.CurrentBytes;
            if (IsHexNumber(text) || IsOctNumber(text))
            {
                ReportError("Expect a decimal number, got: " + _tokenizer.CurrentText);
                return false;
            }

            if (TextFormatTokenizer.ParseInteger(text, maxValue, out ulong uint64Value))
            {
                value = uint64Value;
            }
            else
            {
                // Uint64 overflow, attempt to parse as a double instead.
                value = TextFormatTokenizer.ParseFloat(text);
            }

            _tokenizer.Next();
            return true;
        }

        private static bool IsHexNumber(ReadOnlySpan<byte> str) =>
            str.Length > 1 && str[0] == '0' && (str[1] == 'x' || str[1] == 'X');

        private static bool IsOctNumber(ReadOnlySpan<byte> str) =>
            str.Length > 1 && str[0] == '0' && str[1] >= '0' && str[1] < '8';

        // Consumes a double and saves its value in the value parameter.
        // Note that since the tokenizer does not support negative numbers, we
        // actually may consume an additional token (for the minus sign) in
        // this method. Returns false if the token is not a double (signed or
        // otherwise).
        private bool ConsumeDouble(out double value)
        {
            value = 0;
            bool negative = false;

            if (TryConsume("-"))
            {
                negative = true;
            }

            // A double can actually be an integer, according to the tokenizer.
            // Therefore, we must check both cases here.
            if (LookingAtType(TokenType.Integer))
            {
                // We have found an integer value for the double.
                if (!ConsumeUnsignedDecimalAsDouble(out value, UInt64Max))
                {
                    return false;
                }
            }
            else if (LookingAtType(TokenType.Float))
            {
                // We have found a float value for the double.
                value = TextFormatTokenizer.ParseFloat(_tokenizer.CurrentBytes);

                // Mark the current token as consumed.
                _tokenizer.Next();
            }
            else if (LookingAtType(TokenType.Identifier))
            {
                string text = _tokenizer.CurrentText.ToLowerInvariant();
                if (text is "inf" or "infinity")
                {
                    value = double.PositiveInfinity;
                    _tokenizer.Next();
                }
                else if (text == "nan")
                {
                    value = double.NaN;
                    _tokenizer.Next();
                }
                else
                {
                    ReportError("Expected double, got: " + text);
                    return false;
                }
            }
            else
            {
                ReportError("Expected double, got: " + _tokenizer.CurrentText);
                return false;
            }

            if (negative)
            {
                value = -value;
            }

            return true;
        }

        // Consumes Any::type_url value, of form "type.googleapis.com/full.type.Name"
        // or "type.googleprod.com/full.type.Name"
        private bool ConsumeAnyTypeUrl(out string fullTypeName, out string prefix)
        {
            fullTypeName = string.Empty;
            if (!ConsumeIdentifier(out prefix))
            {
                return false;
            }
            while (TryConsume("."))
            {
                if (!ConsumeIdentifier(out string url))
                {
                    return false;
                }
                prefix = prefix + "." + url;
            }
            if (!Consume("/"))
            {
                return false;
            }
            prefix += "/";
            return ConsumeFullTypeName(out fullTypeName);
        }

        // A helper for parsing Any values: parses the value message and
        // serializes it.
        private bool ConsumeAnyValue(MessageDescriptor valueDescriptor, out ByteString serializedValue)
        {
            serializedValue = ByteString.Empty;
            IMessage value = ProtoReflection.NewMessage(valueDescriptor);
            if (!ConsumeMessageDelimiter(out string subDelimiter))
            {
                return false;
            }
            if (!ConsumeMessage(new MessageTarget(value), subDelimiter))
            {
                return false;
            }

            if (!_options.AllowPartialMessage && !value.IsInitialized())
            {
                ReportError("Value of type \"" + valueDescriptor.FullName +
                            "\" stored in google.protobuf.Any has missing required fields");
                return false;
            }
            serializedValue = value.ToByteString();
            return true;
        }

        private MessageDescriptor? FindAnyType(string prefix, string fullTypeName)
        {
            if (prefix != "type.googleapis.com/" && prefix != "type.googleprod.com/")
            {
                return null;
            }
            return _options.TypeRegistry is { } registry
                ? registry.Find(fullTypeName)
                : ProtoReflection.FindGeneratedMessageType(fullTypeName);
        }

        // Consumes a token with text equal to that specified. If the token is
        // not equal, an error is reported and false is returned.
        private bool Consume(string value)
        {
            if (!_tokenizer.CurrentIs(value))
            {
                ReportError("Expected \"" + value + "\", found \"" + _tokenizer.CurrentText + "\".");
                return false;
            }

            _tokenizer.Next();
            return true;
        }

        // Attempts to consume the supplied value. Returns false if a token
        // with the given text is not present.
        private bool TryConsume(string value)
        {
            if (_tokenizer.CurrentIs(value))
            {
                _tokenizer.Next();
                return true;
            }
            return false;
        }

        // io::SafeDoubleToFloat.
        private static float SafeDoubleToFloat(double value)
        {
            // static_cast<float> on a number larger than float can result in UB.
            if (value > float.MaxValue)
            {
                return float.PositiveInfinity;
            }
            if (value < -float.MaxValue)
            {
                return float.NegativeInfinity;
            }
            return (float)value;
        }
    }
}
