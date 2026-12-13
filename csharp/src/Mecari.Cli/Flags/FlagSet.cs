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


// A small absl-compatible command-line parser (absl::ParseCommandLine as
// called by InitGoogle):
//
//   --name=value  -name=value  --name value   (non-boolean flags)
//   --flag  --noflag  --flag=true|false|1|0|yes|no|t|f|y|n   (boolean flags)
//   --                    (ends flag parsing; the rest is positional)
//   --flagfile=f1[,f2]    (one flag per line; '#' comments; nested flagfiles)
//   --undefok=a,b         (unknown flags a, b are ignored)
//   --help --helpfull --helpshort --version
//
// Unknown flags and invalid values are reported as
// "ERROR: Unknown command line flag 'x'" /
// "ERROR: Illegal value 'v' specified for flag 'x'" and the program exits with
// status 1, like absl.

using System.Text;

namespace Mecari.Cli.Flags;

/// <summary>What a usage flag (<c>--help</c> etc.) asked for.</summary>
public enum HelpMode
{
    None,
    Short,
    Full,
    Version,
}

/// <summary>The result of <see cref="FlagSet.Parse"/>.</summary>
public sealed class ParseResult
{
    public List<string> Positional { get; } = [];

    public List<string> Errors { get; } = [];

    public HelpMode Help { get; set; }

    public bool Ok => Errors.Count == 0;
}

/// <summary>A set of flags (one subcommand). Flags are declared in groups (the declaring C++ file).</summary>
public sealed class FlagSet
{
    /// <summary>Group of the flags of absl/gloop's <c>InitGoogle</c> (logging), accepted and ignored.</summary>
    public const string LoggingGroup = "absl/log/flags.cc";

    private readonly Dictionary<string, Flag> _flags = new(StringComparer.Ordinal);
    private readonly List<Flag> _ordered = [];

    /// <summary>The group (C++ file) assigned to flags declared next.</summary>
    public string CurrentGroup { get; set; } = "";

    public IReadOnlyList<Flag> Flags => _ordered;

    public Flag? Find(string name) => _flags.GetValueOrDefault(name);

    private Flag<T> Add<T>(Flag<T> flag)
    {
        if (!_flags.TryAdd(flag.Name, flag))
        {
            throw new InvalidOperationException($"Flag '{flag.Name}' was defined more than once");
        }
        _ordered.Add(flag);
        return flag;
    }

    public Flag<string> String(string name, string defaultValue, string help) =>
        Add(new Flag<string>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseString, v => v,
                             quoteValue: true));

    public Flag<bool> Bool(string name, bool defaultValue, string help) =>
        Add(new Flag<bool>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseBool, FlagParsers.UnparseBool));

    public Flag<int> Int32(string name, int defaultValue, string help) =>
        Add(new Flag<int>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseInt32,
                          v => FlagParsers.UnparseInt(v)));

    public Flag<long> Int64(string name, long defaultValue, string help) =>
        Add(new Flag<long>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseInt64, FlagParsers.UnparseInt));

    /// <summary>A C++ <c>std::size_t</c> flag (non-negative; held as <c>int</c>).</summary>
    public Flag<int> Size(string name, int defaultValue, string help) =>
        Add(new Flag<int>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseSize,
                          v => FlagParsers.UnparseInt(v)));

    public Flag<double> Double(string name, double defaultValue, string help) =>
        Add(new Flag<double>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseDouble,
                             FlagParsers.UnparseDouble));

    public Flag<float> Float(string name, float defaultValue, string help) =>
        Add(new Flag<float>(name, defaultValue, help, CurrentGroup, FlagParsers.ParseFloat,
                            FlagParsers.UnparseFloat));

    /// <summary>A flag of a custom type (C++ <c>AbslParseFlag</c>/<c>AbslUnparseFlag</c> overloads).</summary>
    public Flag<T> Custom<T>(string name, T defaultValue, string help, Flag<T>.Parser parser,
                             Func<T, string> unparse) =>
        Add(new Flag<T>(name, defaultValue, help, CurrentGroup, parser, unparse));

    /// <summary>
    /// Declares the flags of gloop's <c>InitGoogle</c> (absl logging). They are
    /// accepted (e.g. <c>--logtostderr</c>, <c>--v=1</c>) and ignored.
    /// </summary>
    public void AddLoggingFlags()
    {
        string group = CurrentGroup;
        CurrentGroup = LoggingGroup;
        Bool("logtostderr", false, "Logs to stderr instead of logfiles (ignored: the C# port always logs to stderr)");
        Bool("alsologtostderr", false, "Logs to stderr in addition to logfiles (ignored)");
        Int32("stderrthreshold", 2, "Logs at or above this level are copied to stderr (ignored)");
        Int32("minloglevel", 0, "Messages logged at a lower level than this don't actually get logged (ignored)");
        Int32("v", 0, "Show all VLOG(m) messages for m <= this (ignored)");
        String("vmodule", "", "per-module verbose level (ignored)");
        String("log_dir", "", "Directory for log files (ignored)");
        CurrentGroup = group;
    }

    /// <summary>
    /// Parses <paramref name="args"/> (the arguments after the subcommand).
    /// Never throws for user errors: they are collected in
    /// <see cref="ParseResult.Errors"/>.
    /// </summary>
    public ParseResult Parse(IReadOnlyList<string> args)
    {
        var result = new ParseResult();
        var undefined = new List<string>();
        var undefok = new HashSet<string>(StringComparer.Ordinal);
        ParseArgs(args, result, undefined, undefok, fromFlagfile: false, depth: 0);
        foreach (string name in undefined)
        {
            if (undefok.Contains(name)) continue;
            result.Errors.Add($"Unknown command line flag '{name}'");
        }
        return result;
    }

    private void ParseArgs(IReadOnlyList<string> args, ParseResult result, List<string> undefined,
                           HashSet<string> undefok, bool fromFlagfile, int depth)
    {
        for (int i = 0; i < args.Count; ++i)
        {
            string arg = args[i];
            if (arg == "--")
            {
                if (fromFlagfile)
                {
                    result.Errors.Add("Flagfile can't contain position arguments or --");
                    return;
                }
                for (++i; i < args.Count; ++i) result.Positional.Add(args[i]);
                return;
            }
            if (arg.Length < 2 || arg[0] != '-')
            {
                if (fromFlagfile)
                {
                    result.Errors.Add("Flagfile can't contain position arguments or --");
                    continue;
                }
                result.Positional.Add(arg);
                continue;
            }

            string body = arg.StartsWith("--", StringComparison.Ordinal) ? arg[2..] : arg[1..];
            int eq = body.IndexOf('=');
            string name = eq < 0 ? body : body[..eq];
            string? value = eq < 0 ? null : body[(eq + 1)..];

            // Built-in absl flags.
            switch (name)
            {
                case "help" or "helpshort" or "?":
                    result.Help = HelpMode.Short;
                    continue;
                case "helpfull":
                    result.Help = HelpMode.Full;
                    continue;
                case "version":
                    result.Help = HelpMode.Version;
                    continue;
                case "flagfile":
                {
                    if (value is null)
                    {
                        if (i + 1 >= args.Count)
                        {
                            result.Errors.Add("Missing the value for the flag 'flagfile'");
                            continue;
                        }
                        value = args[++i];
                    }
                    if (depth > 32)
                    {
                        result.Errors.Add("Too many nested flagfiles");
                        continue;
                    }
                    foreach (string path in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        List<string>? lines = ReadFlagfile(path, result);
                        if (lines is not null) ParseArgs(lines, result, undefined, undefok, true, depth + 1);
                    }
                    continue;
                }
                case "undefok":
                {
                    if (value is null)
                    {
                        if (i + 1 >= args.Count)
                        {
                            result.Errors.Add("Missing the value for the flag 'undefok'");
                            continue;
                        }
                        value = args[++i];
                    }
                    foreach (string n in value.Split(',', StringSplitOptions.RemoveEmptyEntries)) undefok.Add(n);
                    continue;
                }
            }

            Flag? flag = Find(name);
            bool negative = false;
            if (flag is null && name.StartsWith("no", StringComparison.Ordinal) && Find(name[2..]) is { } positive)
            {
                if (!positive.IsBool)
                {
                    result.Errors.Add($"Negative form is not valid for the flag '{positive.Name}'");
                    continue;
                }
                flag = positive;
                negative = true;
            }
            if (flag is null)
            {
                undefined.Add(name);
                continue;
            }

            if (flag.IsBool)
            {
                if (negative)
                {
                    if (value is not null)
                    {
                        result.Errors.Add(
                            $"Negative form with assignment is not valid for the boolean flag '{flag.Name}'");
                        continue;
                    }
                    value = "false";
                }
                value ??= "true";
            }
            else if (value is null)
            {
                if (i + 1 >= args.Count)
                {
                    result.Errors.Add($"Missing the value for the flag '{flag.Name}'");
                    continue;
                }
                value = args[++i];
            }

            if (!flag.TrySet(value, out string? error))
            {
                result.Errors.Add($"Illegal value '{value}' specified for flag '{flag.Name}'" +
                                  (string.IsNullOrEmpty(error) ? "" : "; " + error));
            }
        }
    }

    // absl flagfile: one argument per line, leading/trailing whitespace
    // removed, empty lines and lines starting with '#' skipped.
    private static List<string>? ReadFlagfile(string path, ParseResult result)
    {
        string contents;
        try
        {
            contents = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or NotSupportedException)
        {
            result.Errors.Add($"Can't open flagfile {path}");
            return null;
        }
        var lines = new List<string>();
        foreach (string rawLine in contents.Split('\n'))
        {
            string line = rawLine.Trim(' ', '\t', '\r', '\v', '\f');
            if (line.Length == 0 || line[0] == '#') continue;
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>
    /// Writes absl-style help: the usage message, then the flags grouped by
    /// declaring file (sorted), each as
    /// <c>--name (help); default: value;</c>. Logging flags are listed only
    /// in <see cref="HelpMode.Full"/> mode.
    /// </summary>
    public void WriteHelp(TextWriter output, string usage, HelpMode mode)
    {
        output.WriteLine(usage.TrimEnd('\n'));
        output.WriteLine();
        foreach (IGrouping<string, Flag> group in _ordered
                     .Where(f => mode == HelpMode.Full || f.Group != LoggingGroup)
                     .GroupBy(f => f.Group)
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            output.WriteLine($"  Flags from {group.Key}:");
            foreach (Flag flag in group.OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                var line = new StringBuilder();
                line.Append("    --").Append(flag.Name).Append(" (").Append(flag.Help).Append("); default: ")
                    .Append(flag.DefaultText).Append(';');
                if (flag.IsSpecified && flag.CurrentText != flag.DefaultText)
                {
                    line.Append(" currently: ").Append(flag.CurrentText).Append(';');
                }
                output.WriteLine(Indent(line.ToString()));
            }
            output.WriteLine();
        }
        if (mode == HelpMode.Full)
        {
            output.WriteLine("  Flags from absl/flags/parse.cc:");
            output.WriteLine("    --flagfile (comma-separated list of files to load flags from); default: \"\";");
            output.WriteLine("    --undefok (comma-separated list of flag names that it is okay to specify on the " +
                             "command line even if the program does not define a flag with that name); default: \"\";");
            output.WriteLine();
            output.WriteLine("  Flags from absl/flags/internal/usage.cc:");
            output.WriteLine("    --help (show help on important flags for this binary); default: false;");
            output.WriteLine("    --helpfull (show help on all flags); default: false;");
            output.WriteLine("    --helpshort (show help on only the main module for this program); default: false;");
            output.WriteLine("    --version (show version and build info and exit); default: false;");
            output.WriteLine();
        }
    }

    // Multi-line help texts are indented like absl's.
    private static string Indent(string text) => text.Replace("\n", "\n      ", StringComparison.Ordinal);
}
