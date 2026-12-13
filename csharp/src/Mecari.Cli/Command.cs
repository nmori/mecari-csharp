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


using Mecari.Cli.Flags;

namespace Mecari.Cli;

/// <summary>
/// Declares a command's flags on a <see cref="FlagSet"/> and returns the
/// action run after parsing (it receives the positional arguments and returns
/// the exit code).
/// </summary>
public delegate Func<IReadOnlyList<string>, int> CommandDefinition(FlagSet flags, CliContext context);

/// <summary>A subcommand of <c>mecari-cli</c> (one C++ <c>*_main</c> binary).</summary>
/// <param name="Name">Subcommand name (the C++ binary name without <c>_main</c>).</param>
/// <param name="Source">The C++ file of the binary's <c>main</c> (absl help groups flags by file).</param>
/// <param name="Summary">One-line description for <c>mecari-cli --help</c>.</param>
/// <param name="Define">Declares the flags and returns the action.</param>
public sealed record Command(string Name, string Source, string Summary, CommandDefinition Define)
{
    /// <summary>The program usage message (C++ <c>InitGoogle(usage, ...)</c>), if any.</summary>
    public string? Usage { get; init; }

    /// <summary>
    /// When true, the command does not parse flags (C++ binaries that do not
    /// call <c>InitGoogle</c>): all arguments are positional.
    /// </summary>
    public bool RawArguments { get; init; }

    /// <summary>When false, the gloop <c>InitGoogle</c> logging flags are not accepted.</summary>
    public bool InitGoogle { get; init; } = true;
}
