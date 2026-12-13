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

// C# replacement for the protobuf-matchers library
// (protobuf_matchers::EqualsProto, proto::Partially,
// proto::IgnoringRepeatedFieldOrdering, proto::IgnoringFields,
// proto::Approximately, proto::TreatingNaNsAsEqual), with the comparison
// semantics of google::protobuf::util::MessageDifferencer.
//
// Translation guide:
//   EXPECT_THAT(actual, EqualsProto(R"pb(a: 1)pb"))
//     -> ProtoAssert.EqualsProto("a: 1", actual);
//   EXPECT_THAT(actual, EqualsProto(expected_message))
//     -> ProtoAssert.EqualsProto(expected_message, actual);
//   EXPECT_THAT(actual, Partially(EqualsProto(...)))
//     -> ProtoAssert.EqualsProto(..., actual, ProtoComparison.Default.Partially());
//   EXPECT_THAT(actual, IgnoringFields({"pkg.Msg.field"}, EqualsProto(...)))
//     -> ProtoAssert.EqualsProto(..., actual, ProtoComparison.Default.IgnoringFields("pkg.Msg.field"));
//   IgnoringRepeatedFieldOrdering(...) -> .IgnoringRepeatedFieldOrdering()
//   Approximately(..., margin, fraction) -> .Approximately(margin, fraction)
//   Not(EqualsProto(...)) -> ProtoAssert.NotEqualsProto(...)
//   IsOkAndHolds(EqualsProto(...)) -> ProtoAssert.EqualsProto(..., F());

using System.Collections;
using System.Text;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Subako.Nlp.Textproto;

namespace Subako.Nlp.Testing;

/// <summary>Options of a protobuf comparison (protobuf-matchers modifiers).</summary>
public sealed record ProtoComparison
{
    public static ProtoComparison Default { get; } = new();

    // Only fields present in the expected message are compared (PARTIAL scope).
    public bool Partial { get; init; }

    // Repeated fields are compared as multisets (AS_SET).
    public bool IgnoreRepeatedFieldOrdering { get; init; }

    // Floating-point values are compared approximately.
    public bool Approximate { get; init; }

    // Custom absolute margin / relative fraction for Approximate (C++
    // SetDefaultFractionAndMargin); when both are null, MathUtil::AlmostEquals
    // (|a - b| < 32 * epsilon) is used.
    public double? Margin { get; init; }

    public double? Fraction { get; init; }

    public bool TreatNaNsAsEqual { get; init; }

    // Full names of fields to ignore, e.g. "mecari.Token.summary".
    public IReadOnlySet<string> IgnoredFields { get; init; } = new HashSet<string>();

    public ProtoComparison Partially() => this with { Partial = true };

    public ProtoComparison IgnoringRepeatedFieldOrdering() => this with { IgnoreRepeatedFieldOrdering = true };

    public ProtoComparison Approximately(double? margin = null, double? fraction = null) =>
        this with { Approximate = true, Margin = margin, Fraction = fraction };

    public ProtoComparison TreatingNaNsAsEqual() => this with { TreatNaNsAsEqual = true };

    public ProtoComparison IgnoringFields(params IEnumerable<string> fieldFullNames) =>
        this with { IgnoredFields = new HashSet<string>(IgnoredFields.Concat(fieldFullNames)) };

    internal string Describe()
    {
        var parts = new List<string>();
        if (Partial)
        {
            parts.Add("partially");
        }
        if (IgnoreRepeatedFieldOrdering)
        {
            parts.Add("ignoring repeated field ordering");
        }
        if (Approximate)
        {
            parts.Add("approximately");
        }
        if (TreatNaNsAsEqual)
        {
            parts.Add("treating NaNs as equal");
        }
        if (IgnoredFields.Count > 0)
        {
            parts.Add("ignoring fields " + string.Join(", ", IgnoredFields.Order(StringComparer.Ordinal)));
        }
        return parts.Count == 0 ? string.Empty : " (" + string.Join(", ", parts) + ")";
    }
}

/// <summary>Thrown when a protobuf assertion fails.</summary>
public sealed class ProtoAssertException(string message) : Exception(message);

/// <summary>Protobuf assertions for tests.</summary>
public static class ProtoAssert
{
    // Asserts that `actual` equals the message described by the text proto
    // (parsed as the type of `actual`).
    public static void EqualsProto(string expectedTextproto, IMessage actual, ProtoComparison? comparison = null) =>
        EqualsProto(ParseExpected(expectedTextproto, actual.Descriptor), actual, comparison);

    // Asserts that `actual` equals `expected`.
    public static void EqualsProto(IMessage expected, IMessage actual, ProtoComparison? comparison = null)
    {
        comparison ??= ProtoComparison.Default;
        if (!Matches(expected, actual, comparison, out string differences))
        {
            throw new ProtoAssertException(FailureMessage("is equal to", expected, actual, comparison, differences));
        }
    }

    // Asserts that `actual` does NOT equal the expected message.
    public static void NotEqualsProto(string expectedTextproto, IMessage actual, ProtoComparison? comparison = null) =>
        NotEqualsProto(ParseExpected(expectedTextproto, actual.Descriptor), actual, comparison);

    public static void NotEqualsProto(IMessage expected, IMessage actual, ProtoComparison? comparison = null)
    {
        comparison ??= ProtoComparison.Default;
        if (Matches(expected, actual, comparison, out _))
        {
            throw new ProtoAssertException(FailureMessage("is not equal to", expected, actual, comparison, string.Empty));
        }
    }

    // Shortcuts for the common modifiers.
    public static void Partially(string expectedTextproto, IMessage actual) =>
        EqualsProto(expectedTextproto, actual, ProtoComparison.Default.Partially());

    public static void Partially(IMessage expected, IMessage actual) =>
        EqualsProto(expected, actual, ProtoComparison.Default.Partially());

    public static void IgnoringRepeatedFieldOrdering(string expectedTextproto, IMessage actual) =>
        EqualsProto(expectedTextproto, actual, ProtoComparison.Default.IgnoringRepeatedFieldOrdering());

    public static void IgnoringRepeatedFieldOrdering(IMessage expected, IMessage actual) =>
        EqualsProto(expected, actual, ProtoComparison.Default.IgnoringRepeatedFieldOrdering());

    public static void Approximately(string expectedTextproto, IMessage actual, double? margin = null,
        double? fraction = null) =>
        EqualsProto(expectedTextproto, actual, ProtoComparison.Default.Approximately(margin, fraction));

    public static void Approximately(IMessage expected, IMessage actual, double? margin = null,
        double? fraction = null) =>
        EqualsProto(expected, actual, ProtoComparison.Default.Approximately(margin, fraction));

    public static void IgnoringFields(IEnumerable<string> fieldFullNames, string expectedTextproto,
        IMessage actual) =>
        EqualsProto(expectedTextproto, actual, ProtoComparison.Default.IgnoringFields(fieldFullNames));

    public static void IgnoringFields(IEnumerable<string> fieldFullNames, IMessage expected, IMessage actual) =>
        EqualsProto(expected, actual, ProtoComparison.Default.IgnoringFields(fieldFullNames));

    // Asserts that the sequences have the same length and pairwise-equal
    // messages (gMock ElementsAre(EqualsProto(...), ...)).
    public static void ElementsEqualProto(IEnumerable<string> expectedTextprotos, IEnumerable<IMessage> actual,
        ProtoComparison? comparison = null)
    {
        List<IMessage> actualList = actual.ToList();
        List<string> expectedList = expectedTextprotos.ToList();
        if (expectedList.Count != actualList.Count)
        {
            throw new ProtoAssertException(
                $"Expected {expectedList.Count} elements, actual has {actualList.Count} elements.");
        }
        for (int i = 0; i < expectedList.Count; ++i)
        {
            try
            {
                EqualsProto(expectedList[i], actualList[i], comparison);
            }
            catch (ProtoAssertException e)
            {
                throw new ProtoAssertException($"Element #{i} differs:\n{e.Message}");
            }
        }
    }

    // Returns true if the messages are equal under `comparison`; otherwise
    // `differences` describes the differences.
    public static bool Matches(IMessage expected, IMessage actual, ProtoComparison comparison, out string differences)
    {
        var diff = new ProtoDiffer(comparison);
        bool equal = diff.Compare(expected, actual);
        differences = diff.Report.ToString();
        return equal;
    }

    public static bool Matches(string expectedTextproto, IMessage actual, ProtoComparison? comparison = null) =>
        Matches(ParseExpected(expectedTextproto, actual.Descriptor), actual, comparison ?? ProtoComparison.Default,
            out _);

    // Parses a text proto as the given message type (failing the assertion on
    // parse errors).
    public static IMessage ParseExpected(string textproto, MessageDescriptor descriptor)
    {
        IMessage expected = ProtoReflection.NewMessage(descriptor);
        try
        {
            TextprotoParse.ParseProtoTextFormat(textproto, expected);
        }
        catch (Mecari.Deps.Abseil.StatusException e)
        {
            throw new ProtoAssertException("Failed to parse the expected text proto: " + e.Message);
        }
        return expected;
    }

    private static string FailureMessage(string relation, IMessage expected, IMessage actual,
        ProtoComparison comparison, string differences)
    {
        var sb = new StringBuilder();
        sb.Append("Expected: ").Append(relation).Append(comparison.Describe()).Append(":\n");
        sb.Append(TextprotoPrint.Utf8TextProto(expected));
        sb.Append("Actual:\n");
        sb.Append(TextprotoPrint.Utf8TextProto(actual));
        if (differences.Length > 0)
        {
            sb.Append("Differences:\n").Append(differences);
        }
        return sb.ToString();
    }

    // MessageDifferencer-like comparison.
    private sealed class ProtoDiffer(ProtoComparison options)
    {
        public StringBuilder Report { get; } = new();

        public bool Compare(IMessage message1, IMessage message2) => CompareMessages(message1, message2, string.Empty);

        private bool CompareMessages(IMessage message1, IMessage message2, string path)
        {
            if (message1.Descriptor.FullName != message2.Descriptor.FullName)
            {
                Report.Append(path).Append(": different message types ").Append(message1.Descriptor.FullName)
                    .Append(" vs ").Append(message2.Descriptor.FullName).Append('\n');
                return false;
            }

            var fields = new SortedSet<FieldDescriptor>(
                Comparer<FieldDescriptor>.Create((a, b) => a.FieldNumber.CompareTo(b.FieldNumber)));
            fields.UnionWith(ProtoReflection.ListFields(message1));
            if (!options.Partial)
            {
                fields.UnionWith(ProtoReflection.ListFields(message2));
            }

            bool equal = true;
            foreach (FieldDescriptor field in fields)
            {
                if (options.IgnoredFields.Contains(field.FullName))
                {
                    continue;
                }
                string fieldPath = path.Length == 0 ? field.Name : path + "." + field.Name;
                if (field.IsMap)
                {
                    equal &= CompareMaps(field, (IDictionary)field.Accessor.GetValue(message1),
                        (IDictionary)field.Accessor.GetValue(message2), fieldPath);
                }
                else if (field.IsRepeated)
                {
                    equal &= CompareRepeated(field, (IList)field.Accessor.GetValue(message1),
                        (IList)field.Accessor.GetValue(message2), fieldPath);
                }
                else
                {
                    bool has1 = ProtoReflection.HasField(message1, field);
                    bool has2 = ProtoReflection.HasField(message2, field);
                    if (has1 && has2)
                    {
                        equal &= CompareValues(field, field.Accessor.GetValue(message1),
                            field.Accessor.GetValue(message2), fieldPath, report: true);
                    }
                    else if (has1)
                    {
                        Report.Append("deleted: ").Append(fieldPath).Append(": ")
                            .Append(FormatValue(field, field.Accessor.GetValue(message1))).Append('\n');
                        equal = false;
                    }
                    else if (has2)
                    {
                        Report.Append("added: ").Append(fieldPath).Append(": ")
                            .Append(FormatValue(field, field.Accessor.GetValue(message2))).Append('\n');
                        equal = false;
                    }
                }
            }
            return equal;
        }

        private bool CompareRepeated(FieldDescriptor field, IList list1, IList list2, string path)
        {
            if (options.IgnoreRepeatedFieldOrdering)
            {
                var matched2 = new bool[list2.Count];
                bool equal = true;
                for (int i = 0; i < list1.Count; ++i)
                {
                    bool found = false;
                    for (int j = 0; j < list2.Count; ++j)
                    {
                        if (!matched2[j] && CompareValues(field, list1[i], list2[j], path, report: false))
                        {
                            matched2[j] = true;
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        Report.Append("deleted: ").Append(path).Append('[').Append(i).Append("]: ")
                            .Append(FormatValue(field, list1[i])).Append('\n');
                        equal = false;
                    }
                }
                if (!options.Partial)
                {
                    for (int j = 0; j < list2.Count; ++j)
                    {
                        if (!matched2[j])
                        {
                            Report.Append("added: ").Append(path).Append('[').Append(j).Append("]: ")
                                .Append(FormatValue(field, list2[j])).Append('\n');
                            equal = false;
                        }
                    }
                }
                return equal;
            }

            bool result = true;
            int common = Math.Min(list1.Count, list2.Count);
            for (int i = 0; i < common; ++i)
            {
                result &= CompareValues(field, list1[i], list2[i], $"{path}[{i}]", report: true);
            }
            for (int i = common; i < list2.Count; ++i)
            {
                Report.Append("added: ").Append(path).Append('[').Append(i).Append("]: ")
                    .Append(FormatValue(field, list2[i])).Append('\n');
                result = false;
            }
            for (int i = common; i < list1.Count; ++i)
            {
                Report.Append("deleted: ").Append(path).Append('[').Append(i).Append("]: ")
                    .Append(FormatValue(field, list1[i])).Append('\n');
                result = false;
            }
            return result;
        }

        private bool CompareMaps(FieldDescriptor field, IDictionary map1, IDictionary map2, string path)
        {
            FieldDescriptor valueField = field.MessageType.FindFieldByNumber(2);
            bool equal = true;
            foreach (DictionaryEntry entry in map1)
            {
                string entryPath = $"{path}[{entry.Key}]";
                if (!map2.Contains(entry.Key))
                {
                    Report.Append("deleted: ").Append(entryPath).Append(": ")
                        .Append(FormatValue(valueField, entry.Value)).Append('\n');
                    equal = false;
                    continue;
                }
                equal &= CompareValues(valueField, entry.Value, map2[entry.Key], entryPath, report: true);
            }
            if (!options.Partial)
            {
                foreach (DictionaryEntry entry in map2)
                {
                    if (!map1.Contains(entry.Key))
                    {
                        Report.Append("added: ").Append(path).Append('[').Append(entry.Key).Append("]: ")
                            .Append(FormatValue(valueField, entry.Value)).Append('\n');
                        equal = false;
                    }
                }
            }
            return equal;
        }

        private bool CompareValues(FieldDescriptor field, object? value1, object? value2, string path, bool report)
        {
            bool equal;
            switch (field.FieldType)
            {
                case FieldType.Message:
                case FieldType.Group:
                {
                    if (report)
                    {
                        return CompareMessages((IMessage)value1!, (IMessage)value2!, path);
                    }
                    var quiet = new ProtoDiffer(options);
                    return quiet.Compare((IMessage)value1!, (IMessage)value2!);
                }
                case FieldType.Double:
                    equal = CompareDouble((double)value1!, (double)value2!);
                    break;
                case FieldType.Float:
                    equal = CompareFloat((float)value1!, (float)value2!);
                    break;
                case FieldType.Enum:
                    equal = ProtoReflection.EnumToInt(value1!) == ProtoReflection.EnumToInt(value2!);
                    break;
                default:
                    equal = Equals(value1, value2);
                    break;
            }
            if (!equal && report)
            {
                Report.Append("modified: ").Append(path).Append(": ").Append(FormatValue(field, value1))
                    .Append(" -> ").Append(FormatValue(field, value2)).Append('\n');
            }
            return equal;
        }

        private bool CompareDouble(double value1, double value2)
        {
            if (value1 == value2)
            {
                // Covers +inf and -inf (which are not within margin or fraction
                // of themselves), and is a shortcut for finite values.
                return true;
            }
            if (options.TreatNaNsAsEqual && double.IsNaN(value1) && double.IsNaN(value2))
            {
                return true;
            }
            if (!options.Approximate)
            {
                return false;
            }
            if (options.Margin is null && options.Fraction is null)
            {
                // MathUtil::AlmostEquals
                return Math.Abs(value1 - value2) < 32 * DoubleEpsilon;
            }
            return WithinFractionOrMargin(value1, value2, options.Fraction ?? 0.0, options.Margin ?? 0.0);
        }

        private bool CompareFloat(float value1, float value2)
        {
            if (value1 == value2)
            {
                return true;
            }
            if (options.TreatNaNsAsEqual && float.IsNaN(value1) && float.IsNaN(value2))
            {
                return true;
            }
            if (!options.Approximate)
            {
                return false;
            }
            if (options.Margin is null && options.Fraction is null)
            {
                // MathUtil::AlmostEquals
                return MathF.Abs(value1 - value2) < 32 * FloatEpsilon;
            }
            float fraction = (float)(options.Fraction ?? 0.0);
            float margin = (float)(options.Margin ?? 0.0);
            if (!float.IsFinite(value1) || !float.IsFinite(value2))
            {
                return false;
            }
            float relativeMargin = fraction * Math.Max(MathF.Abs(value1), MathF.Abs(value2));
            return MathF.Abs(value1 - value2) <= Math.Max(margin, relativeMargin);
        }

        private static bool WithinFractionOrMargin(double x, double y, double fraction, double margin)
        {
            if (!double.IsFinite(x) || !double.IsFinite(y))
            {
                return false;
            }
            double relativeMargin = fraction * Math.Max(Math.Abs(x), Math.Abs(y));
            return Math.Abs(x - y) <= Math.Max(margin, relativeMargin);
        }

        // FLT_EPSILON / DBL_EPSILON (machine epsilon, not .NET's Epsilon).
        private const float FloatEpsilon = 1.1920929e-07f;
        private const double DoubleEpsilon = 2.220446049250313e-16;

        private static string FormatValue(FieldDescriptor field, object? value) => value switch
        {
            null => "null",
            IMessage m => "{ " + TextprotoPrint.SingleLineUtf8TextProto(m) + " }",
            string s => "\"" + s + "\"",
            ByteString b => "\"" + TextFormatStrings.CEscape(b.Span) + "\"",
            _ when field.FieldType == FieldType.Enum =>
                field.EnumType.FindValueByNumber(ProtoReflection.EnumToInt(value))?.Name ??
                ProtoReflection.EnumToInt(value).ToString(System.Globalization.CultureInfo.InvariantCulture),
            float f => TextFormatStrings.SimpleFtoa(f),
            double d => TextFormatStrings.SimpleDtoa(d),
            bool b => b ? "true" : "false",
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
        };
    }
}
