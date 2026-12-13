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


// A small absl-flags-compatible command-line flag (replaces `ABSL_FLAG`).

using System.Globalization;

namespace Mecari.Cli.Flags;

/// <summary>A command-line flag (C++ <c>ABSL_FLAG(type, name, default, help)</c>).</summary>
public abstract class Flag
{
    private protected Flag(string name, string help, string group)
    {
        Name = name;
        Help = help;
        Group = group;
    }

    /// <summary>The flag name (without dashes), e.g. <c>model</c>.</summary>
    public string Name { get; }

    /// <summary>The help text (C++ flag description).</summary>
    public string Help { get; }

    /// <summary>The C++ file that declares the flag (absl groups help output by file).</summary>
    public string Group { get; }

    /// <summary>Whether the flag was given on the command line.</summary>
    public bool IsSpecified { get; private protected set; }

    /// <summary>Whether this is a boolean flag (<c>--name</c>, <c>--noname</c>).</summary>
    public virtual bool IsBool => false;

    /// <summary>The default value as printed by absl's <c>--help</c>.</summary>
    public abstract string DefaultText { get; }

    /// <summary>The current value as printed by absl's <c>--help</c>.</summary>
    public abstract string CurrentText { get; }

    /// <summary>Parses and sets the value. Returns false and an error message on failure.</summary>
    public abstract bool TrySet(string text, out string? error);
}

/// <summary>A typed flag; <see cref="Value"/> holds the parsed (or default) value.</summary>
public sealed class Flag<T> : Flag
{
    /// <summary>Parses a flag value (absl <c>AbslParseFlag</c>).</summary>
    public delegate bool Parser(string text, out T value, out string? error);

    private readonly Parser _parser;
    private readonly Func<T, string> _unparse;
    private readonly bool _quoteValue;

    internal Flag(string name, T defaultValue, string help, string group, Parser parser, Func<T, string> unparse,
                  bool quoteValue = false)
        : base(name, help, group)
    {
        Default = defaultValue;
        Value = defaultValue;
        _parser = parser;
        _unparse = unparse;
        _quoteValue = quoteValue;
    }

    public T Default { get; }

    public T Value { get; private set; }

    public override bool IsBool => typeof(T) == typeof(bool);

    public override string DefaultText => Format(Default);

    public override string CurrentText => Format(Value);

    private string Format(T value) => _quoteValue ? "\"" + _unparse(value) + "\"" : _unparse(value);

    public override bool TrySet(string text, out string? error)
    {
        if (!_parser(text, out T value, out error)) return false;
        Value = value;
        IsSpecified = true;
        return true;
    }

    public static implicit operator T(Flag<T> flag) => flag.Value;
}

/// <summary>absl's <c>AbslParseFlag</c>/<c>AbslUnparseFlag</c> for the built-in flag types.</summary>
public static class FlagParsers
{
    private static string TrimAsciiWhitespace(string s) => s.Trim(' ', '\t', '\n', '\v', '\f', '\r');

    public static bool ParseString(string text, out string value, out string? error)
    {
        value = text;
        error = null;
        return true;
    }

    /// <summary>absl <c>AbslParseFlag(bool)</c>: true/t/yes/y/1, false/f/no/n/0 (case-insensitive).</summary>
    public static bool ParseBool(string text, out bool value, out string? error)
    {
        error = null;
        switch (TrimAsciiWhitespace(text).ToLowerInvariant())
        {
            case "true" or "t" or "yes" or "y" or "1":
                value = true;
                return true;
            case "false" or "f" or "no" or "n" or "0":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }

    // absl parses integers in base 10, or base 16 with a 0x prefix.
    private static bool TryParseInteger(string text, out System.Numerics.BigInteger value)
    {
        value = default;
        string s = TrimAsciiWhitespace(text);
        bool negative = false;
        if (s.StartsWith('-') || s.StartsWith('+'))
        {
            negative = s[0] == '-';
            s = s[1..];
        }
        bool ok;
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            string hex = s[2..];
            ok = hex.Length > 0 && hex.All(Uri.IsHexDigit) &&
                 System.Numerics.BigInteger.TryParse("0" + hex, NumberStyles.AllowHexSpecifier,
                                                     CultureInfo.InvariantCulture, out value);
        }
        else
        {
            ok = s.Length > 0 && s.All(char.IsAsciiDigit) &&
                 System.Numerics.BigInteger.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
        if (negative) value = -value;
        return ok;
    }

    public static bool ParseInt32(string text, out int value, out string? error)
    {
        error = null;
        value = 0;
        if (!TryParseInteger(text, out var v) || v < int.MinValue || v > int.MaxValue) return false;
        value = (int)v;
        return true;
    }

    public static bool ParseInt64(string text, out long value, out string? error)
    {
        error = null;
        value = 0;
        if (!TryParseInteger(text, out var v) || v < long.MinValue || v > long.MaxValue) return false;
        value = (long)v;
        return true;
    }

    /// <summary>
    /// C++ <c>std::size_t</c> flags. The C# options use <c>int</c>, so values
    /// above <see cref="int.MaxValue"/> are rejected.
    /// </summary>
    public static bool ParseSize(string text, out int value, out string? error)
    {
        error = null;
        value = 0;
        if (!TryParseInteger(text, out var v) || v < 0 || v > int.MaxValue) return false;
        value = (int)v;
        return true;
    }

    public static bool ParseDouble(string text, out double value, out string? error)
    {
        error = null;
        return double.TryParse(TrimAsciiWhitespace(text), NumberStyles.Float, CultureInfo.InvariantCulture,
                               out value) && TrimAsciiWhitespace(text).Length > 0;
    }

    public static bool ParseFloat(string text, out float value, out string? error)
    {
        error = null;
        return float.TryParse(TrimAsciiWhitespace(text), NumberStyles.Float, CultureInfo.InvariantCulture,
                              out value) && TrimAsciiWhitespace(text).Length > 0;
    }

    public static string UnparseBool(bool value) => value ? "true" : "false";

    public static string UnparseInt(long value) => value.ToString(CultureInfo.InvariantCulture);

    // absl prints floating-point defaults with the shortest round-trip form.
    public static string UnparseDouble(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static string UnparseFloat(float value) => value.ToString("R", CultureInfo.InvariantCulture);
}
