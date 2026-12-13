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


using System.Text;

namespace Mecari.Cli;

/// <summary>
/// The standard streams of a command run. <c>/dev/stdin</c>,
/// <c>/dev/stdout</c> and <c>/dev/stderr</c> paths given to the tools map to
/// <see cref="StdIn"/>/<see cref="StdOut"/>/<see cref="StdErr"/>; C++
/// <c>std::cout</c>/<c>std::cerr</c> output goes to <see cref="Out"/>/<see cref="Error"/>
/// (UTF-8 without BOM, whatever the console code page).
/// </summary>
public sealed class CliContext : IDisposable
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public CliContext(Stream stdIn, Stream stdOut, Stream stdErr)
    {
        StdIn = stdIn;
        StdOut = stdOut;
        StdErr = stdErr;
        Out = new StreamWriter(stdOut, Utf8NoBom, bufferSize: 1 << 12, leaveOpen: true) { AutoFlush = true };
        Error = new StreamWriter(stdErr, Utf8NoBom, bufferSize: 1 << 12, leaveOpen: true) { AutoFlush = true };
    }

    /// <summary>The process' console streams.</summary>
    public static CliContext CreateConsole() =>
        new(Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.OpenStandardError());

    public Stream StdIn { get; }

    public Stream StdOut { get; }

    public Stream StdErr { get; }

    public TextWriter Out { get; }

    public TextWriter Error { get; }

    public void Dispose()
    {
        Out.Dispose();
        Error.Dispose();
    }
}
