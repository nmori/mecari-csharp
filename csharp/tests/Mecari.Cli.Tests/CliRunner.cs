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
using Mecari.Deps.Testing;

namespace Mecari.Cli.Tests;

/// <summary>Runs <c>mecari-cli</c> in-process with in-memory standard streams.</summary>
public static class CliRunner
{
    public sealed record Result(int ExitCode, string Stdout, string Stderr);

    public static Result RunWithStdin(string stdin, params string[] args)
    {
        using var stdinStream = new MemoryStream(Encoding.UTF8.GetBytes(stdin));
        using var stdoutStream = new MemoryStream();
        using var stderrStream = new MemoryStream();
        int code;
        using (var context = new CliContext(stdinStream, stdoutStream, stderrStream))
        {
            code = MecariCli.Run(args, context);
        }
        return new Result(code, Encoding.UTF8.GetString(stdoutStream.ToArray()),
                          Encoding.UTF8.GetString(stderrStream.ToArray()));
    }

    public static Result Run(params string[] args) => RunWithStdin("", args);

    /// <summary>A fresh temporary directory.</summary>
    public static string TempDir(string name)
    {
        string dir = Path.Combine(Path.GetTempPath(), "mecari-cli-tests", name + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>Copies a repository file into <paramref name="dir"/> with LF line endings (the checkout may be CRLF).</summary>
    public static string LfCopy(string repoRelativePath, string dir)
    {
        byte[] bytes = File.ReadAllBytes(RepoPaths.Resolve(repoRelativePath));
        var output = new List<byte>(bytes.Length);
        for (int i = 0; i < bytes.Length; ++i)
        {
            if (bytes[i] == '\r' && i + 1 < bytes.Length && bytes[i + 1] == '\n') continue;
            output.Add(bytes[i]);
        }
        string dst = Path.Combine(dir, Path.GetFileName(repoRelativePath));
        File.WriteAllBytes(dst, [.. output]);
        return dst;
    }

    public static string ReleasedModel(string name) => Path.Combine(RepoPaths.ModelsDir, name);
}
