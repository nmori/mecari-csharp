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


// `mecari-cli <subcommand> [flags...]`: one subcommand per C++ `*_main`
// binary (see Commands/), with absl-compatible flags (see Flags/FlagSet.cs).

using Mecari.Cli.Commands;
using Mecari.Cli.Flags;
using Mecari.Deps.Abseil;

namespace Mecari.Cli;

public static class MecariCli
{
    public const string ProgramName = "mecari-cli";

    /// <summary>All subcommands, in the order listed by <c>mecari-cli --help</c>.</summary>
    public static IReadOnlyList<Command> Commands { get; } =
    [
        MecariAnalyzeCommand.Create(),
        MecariEvaluateCommand.Create(),
        MecariTrainCommand.Create(),
        JapaneseBuildBaseModelCommand.Create(),
        PruneModelWeightsCommand.Create(),
        QuantizeModelCommand.Create(),
        FindAnnotationInsertedCommand.Create(),
        FixupCorpusPronsCommand.Create(),
        MakeDiffCorpusCommand.Create(),
        SplitLtsvCorpusTrainTestCommand.Create(),
        ConvertMozcDicCommand.Create(),
        ImportMozcDicCommand.Create(),
        ImportUnidicCommand.Create(),
        MakeMecabUnidicModelCommand.Create(),
        MakeMozcCompoundCounterexamplesCommand.Create(),
        ResegmentCorpusCommand.Create(),
        BuildSuffixWordVerbalizerDataCommand.Create(),
        BuildJapaneseMonetaryDataCommand.Create(),
        BuildTimeZoneDataCommand.Create(),
        BuildShortStringPrefixMapDataCommand.Create(),
        AlignTrainingDataCommand.Create(),
        AnalyzeFeaturesCommand.Create(),
        DebugLatticeCommand.Create(),
        ExtractInvalidPairsCommand.Create(),
        TrainAndEvalCommand.Create(),
        OracleJsonCommand.Create(),
    ];

    public static Command? FindCommand(string name)
    {
        foreach (Command command in Commands)
        {
            // Also accept the C++ binary name (`mecari_analyze_main`).
            if (command.Name == name || command.Name + "_main" == name) return command;
        }
        return null;
    }

    /// <summary>Runs <c>mecari-cli</c> with the process console streams.</summary>
    public static int RunConsole(string[] args)
    {
        using CliContext context = CliContext.CreateConsole();
        return Run(args, context);
    }

    /// <summary>
    /// Runs <c>mecari-cli</c> in-process: <paramref name="args"/> is
    /// <c>[subcommand, flags...]</c>. Returns the exit code.
    /// </summary>
    public static int Run(IReadOnlyList<string> args, CliContext context)
    {
        if (args.Count == 0)
        {
            WriteUsage(context.Error);
            return 1;
        }
        string first = args[0];
        if (first is "--help" or "-help" or "-h" or "--helpfull" or "help" && args.Count == 1)
        {
            WriteUsage(context.Out);
            return 0;
        }
        if (first == "help")
        {
            // `mecari-cli help <subcommand>` = `mecari-cli <subcommand> --help`.
            return Run([args[1], "--help"], context);
        }
        Command? command = FindCommand(first);
        if (command is null)
        {
            context.Error.WriteLine($"ERROR: Unknown subcommand '{first}'. Run '{ProgramName} --help' for the list.");
            return 1;
        }
        return RunCommand(command, [.. args.Skip(1)], context);
    }

    public static void WriteUsage(TextWriter output)
    {
        output.WriteLine($"Usage: {ProgramName} <subcommand> [--flag=value ...]");
        output.WriteLine();
        output.WriteLine("C# port of the Mecari command-line tools. Each subcommand is the C++ binary of");
        output.WriteLine("the same name (without _main) and accepts the same absl flags:");
        output.WriteLine("--name=value, --name value, --bool, --nobool, --bool=true|false, --flagfile=f.");
        output.WriteLine($"Run '{ProgramName} <subcommand> --help' for the flags of a subcommand.");
        output.WriteLine();
        output.WriteLine("Subcommands:");
        int width = Commands.Max(c => c.Name.Length);
        foreach (Command command in Commands)
        {
            output.WriteLine($"  {command.Name.PadRight(width)}  {command.Summary}");
        }
    }

    private static int RunCommand(Command command, IReadOnlyList<string> args, CliContext context)
    {
        var flags = new FlagSet { CurrentGroup = command.Source };
        Func<IReadOnlyList<string>, int> action = command.Define(flags, context);
        if (command.InitGoogle && !command.RawArguments) flags.AddLoggingFlags();

        IReadOnlyList<string> positional;
        if (command.RawArguments)
        {
            if (args.Count == 1 && args[0] is "--help" or "-help" or "--helpfull")
            {
                context.Out.WriteLine(UsageMessage(command));
                return 1;
            }
            positional = args;
        }
        else
        {
            ParseResult parsed = flags.Parse(args);
            if (!parsed.Ok)
            {
                foreach (string error in parsed.Errors) context.Error.WriteLine("ERROR: " + error);
                return 1;
            }
            switch (parsed.Help)
            {
                case HelpMode.Short or HelpMode.Full:
                    // absl's usage flags exit with status 1.
                    flags.WriteHelp(context.Out, UsageMessage(command), parsed.Help);
                    return 1;
                case HelpMode.Version:
                    context.Out.WriteLine($"{ProgramName} {command.Name}");
                    return 0;
            }
            positional = parsed.Positional;
        }

        using (Filesystem.RedirectStandardStreams(context.StdIn, context.StdOut, context.StdErr))
        {
            try
            {
                return action(positional);
            }
            catch (StatusException e)
            {
                // C++ CHECK_OK/QCHECK_OK failures and `LOG(ERROR) << status; return 1`.
                context.Error.WriteLine("ERROR: " + e);
                return 1;
            }
            catch (CliUsageException e)
            {
                context.Error.WriteLine("ERROR: " + e.Message);
                return 1;
            }
            catch (InvalidOperationException e) when (e.Message.StartsWith("Check failed", StringComparison.Ordinal))
            {
                // C++ CHECK/QCHECK failures (`Status.Check`).
                context.Error.WriteLine("ERROR: " + e.Message);
                return 1;
            }
        }
    }

    private static string UsageMessage(Command command) =>
        command.Usage ?? $"{ProgramName} {command.Name}: {command.Summary} (C++ {command.Source})";
}

/// <summary>A command-line usage error detected by a command (exit status 1).</summary>
public sealed class CliUsageException(string message) : Exception(message);
