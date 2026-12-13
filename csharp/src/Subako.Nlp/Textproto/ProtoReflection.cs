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

// Reflection helpers over Google.Protobuf.Reflection that mirror the C++
// google::protobuf::Reflection semantics needed by the text format and the
// proto matchers (ListFields, HasField, enum closedness, ...).

using System.Collections;
using System.Reflection;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Subako.Nlp.Textproto;

public static class ProtoReflection
{
    // C++ Reflection::ListFields(): the fields that are present (singular
    // fields with presence that are set, implicit-presence fields with a
    // non-default value, non-empty repeated / map fields), ordered by field
    // number (or declaration order if `inIndexOrder`).
    public static List<FieldDescriptor> ListFields(IMessage message, bool inIndexOrder = false)
    {
        MessageDescriptor descriptor = message.Descriptor;
        IEnumerable<FieldDescriptor> fields = inIndexOrder
            ? descriptor.Fields.InDeclarationOrder()
            : descriptor.Fields.InFieldNumberOrder();
        var result = new List<FieldDescriptor>();
        foreach (FieldDescriptor field in fields)
        {
            if (field.IsRepeated || field.IsMap ? FieldSize(message, field) > 0 : HasField(message, field))
            {
                result.Add(field);
            }
        }
        return result;
    }

    // C++ Reflection::HasField() for singular fields.
    public static bool HasField(IMessage message, FieldDescriptor field)
    {
        if (field.IsRepeated || field.IsMap)
        {
            throw new ArgumentException($"HasField called on repeated field {field.FullName}");
        }
        if (field.HasPresence)
        {
            return field.Accessor.HasValue(message);
        }
        return !IsDefaultScalar(field, field.Accessor.GetValue(message));
    }

    // C++ Reflection::FieldSize() for repeated / map fields.
    public static int FieldSize(IMessage message, FieldDescriptor field)
    {
        object? value = field.Accessor.GetValue(message);
        return value switch
        {
            IDictionary dict => dict.Count,
            IList list => list.Count,
            _ => 0,
        };
    }

    // Whether the value equals the implicit-presence default (C++ semantics:
    // floating-point values are compared bitwise, so -0.0 is not default).
    public static bool IsDefaultScalar(FieldDescriptor field, object? value)
    {
        switch (field.FieldType)
        {
            case FieldType.Double:
                return BitConverter.DoubleToInt64Bits((double)value!) == 0;
            case FieldType.Float:
                return BitConverter.SingleToInt32Bits((float)value!) == 0;
            case FieldType.Int64:
            case FieldType.SInt64:
            case FieldType.SFixed64:
                return (long)value! == 0;
            case FieldType.UInt64:
            case FieldType.Fixed64:
                return (ulong)value! == 0;
            case FieldType.Int32:
            case FieldType.SInt32:
            case FieldType.SFixed32:
                return (int)value! == 0;
            case FieldType.UInt32:
            case FieldType.Fixed32:
                return (uint)value! == 0;
            case FieldType.Bool:
                return !(bool)value!;
            case FieldType.String:
                return ((string)value!).Length == 0;
            case FieldType.Bytes:
                return ((ByteString)value!).Length == 0;
            case FieldType.Enum:
                return EnumToInt(value!) == 0;
            default:
                return value is null;
        }
    }

    // Converts an enum field value (a boxed CLR enum or int) to its number.
    public static int EnumToInt(object value) => Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);

    // Converts an enum number to the boxed value expected by the accessors.
    public static object EnumFromInt(FieldDescriptor field, int value)
    {
        Type? clrType = field.EnumType.ClrType;
        return clrType is not null ? Enum.ToObject(clrType, value) : value;
    }

    // C++ EnumDescriptor::is_closed().
    public static bool IsClosedEnum(EnumDescriptor enumType)
    {
        switch (enumType.File.Syntax)
        {
            case Syntax.Proto2:
                return true;
            case Syntax.Proto3:
                return false;
        }
        // Editions: resolve the enum_type feature (default OPEN since 2023).
        FeatureSet.Types.EnumType? feature = FeatureOf(enumType.GetOptions()?.Features);
        for (MessageDescriptor? m = enumType.ContainingType; feature is null && m is not null; m = m.ContainingType)
        {
            feature = FeatureOf(m.GetOptions()?.Features);
        }
        feature ??= FeatureOf(enumType.File.GetOptions()?.Features);
        return feature == FeatureSet.Types.EnumType.Closed;
    }

    private static FeatureSet.Types.EnumType? FeatureOf(FeatureSet? features) =>
        features is not null && features.HasEnumType ? features.EnumType : null;

    // Whether the message is google.protobuf.Any (with the expected fields).
    public static bool GetAnyFieldDescriptors(MessageDescriptor descriptor, out FieldDescriptor typeUrlField,
        out FieldDescriptor valueField)
    {
        typeUrlField = null!;
        valueField = null!;
        if (descriptor.FullName != "google.protobuf.Any")
        {
            return false;
        }
        FieldDescriptor? typeUrl = descriptor.FindFieldByNumber(1);
        FieldDescriptor? value = descriptor.FindFieldByNumber(2);
        if (typeUrl is null || typeUrl.IsRepeated || typeUrl.FieldType != FieldType.String ||
            value is null || value.IsRepeated || value.FieldType != FieldType.Bytes)
        {
            return false;
        }
        typeUrlField = typeUrl;
        valueField = value;
        return true;
    }

    // Splits "prefix/full.type.Name" at the last '/'. Returns false if there is
    // no '/'.
    public static bool ParseAnyTypeUrl(string typeUrl, out string urlPrefix, out string fullTypeName)
    {
        int pos = typeUrl.LastIndexOf('/');
        if (pos < 0 || pos + 1 == typeUrl.Length)
        {
            urlPrefix = string.Empty;
            fullTypeName = string.Empty;
            return false;
        }
        urlPrefix = typeUrl[..(pos + 1)];
        fullTypeName = typeUrl[(pos + 1)..];
        return true;
    }

    // Creates a new empty message of the given type.
    public static IMessage NewMessage(MessageDescriptor descriptor)
    {
        if (descriptor.Parser is { } parser)
        {
            return parser.ParseFrom(ByteString.Empty);
        }
        if (descriptor.ClrType is { } clrType)
        {
            return (IMessage)Activator.CreateInstance(clrType)!;
        }
        throw new InvalidOperationException($"Cannot instantiate message type {descriptor.FullName}");
    }

    // C++ Message::FindInitializationErrors(): paths of missing required
    // fields.
    public static List<string> FindInitializationErrors(IMessage message)
    {
        var errors = new List<string>();
        FindInitializationErrors(message, string.Empty, errors);
        return errors;
    }

    private static void FindInitializationErrors(IMessage message, string prefix, List<string> errors)
    {
        foreach (FieldDescriptor field in message.Descriptor.Fields.InDeclarationOrder())
        {
            if (field.IsRequired && !field.Accessor.HasValue(message))
            {
                errors.Add(prefix + field.Name);
            }
        }
        foreach (FieldDescriptor field in ListFields(message))
        {
            if (field.FieldType is not (FieldType.Message or FieldType.Group) || field.IsMap)
            {
                continue;
            }
            object value = field.Accessor.GetValue(message);
            if (field.IsRepeated)
            {
                var list = (IList)value;
                for (int i = 0; i < list.Count; ++i)
                {
                    FindInitializationErrors((IMessage)list[i]!, $"{prefix}{field.Name}[{i}].", errors);
                }
            }
            else
            {
                FindInitializationErrors((IMessage)value, $"{prefix}{field.Name}.", errors);
            }
        }
    }

    // ------------------------------------------------------------------------
    // Type registry used to expand google.protobuf.Any when no explicit
    // registry is given: all generated message types of the loaded assemblies
    // (the C# equivalent of the C++ generated descriptor pool).

    private static readonly object RegistryLock = new();
    private static readonly HashSet<Assembly> ScannedAssemblies = [];
    private static readonly Dictionary<string, MessageDescriptor> GeneratedTypes = [];

    // Finds a generated message type by full name in the loaded assemblies.
    public static MessageDescriptor? FindGeneratedMessageType(string fullName)
    {
        lock (RegistryLock)
        {
            if (GeneratedTypes.TryGetValue(fullName, out MessageDescriptor? found))
            {
                return found;
            }
            bool scannedNew = false;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (ScannedAssemblies.Add(assembly))
                {
                    scannedNew = true;
                    ScanAssembly(assembly);
                }
            }
            return scannedNew && GeneratedTypes.TryGetValue(fullName, out found) ? found : null;
        }
    }

    private static void ScanAssembly(Assembly assembly)
    {
        if (assembly.IsDynamic)
        {
            return;
        }
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            types = e.Types.Where(t => t is not null).ToArray()!;
        }
        foreach (Type type in types)
        {
            if (!type.IsClass || type.IsGenericTypeDefinition || !typeof(IMessage).IsAssignableFrom(type))
            {
                continue;
            }
            PropertyInfo? property = type.GetProperty("Descriptor", BindingFlags.Public | BindingFlags.Static);
            if (property?.PropertyType != typeof(MessageDescriptor))
            {
                continue;
            }
            try
            {
                if (property.GetValue(null) is MessageDescriptor descriptor)
                {
                    GeneratedTypes.TryAdd(descriptor.FullName, descriptor);
                }
            }
            catch (TargetInvocationException)
            {
                // Ignore types whose descriptors cannot be initialized.
            }
        }
    }
}
