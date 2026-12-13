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

namespace Mecari.Deps.Testing;

/// <summary>
/// Resolves paths relative to the upstream Mecari source tree (the directory that
/// contains MODULE.bazel and mecari/; in this repository the <c>origin</c> git
/// submodule). Replaces Bazel runfiles lookups in tests and tools,
/// e.g. <c>RepoPaths.Resolve("mecari/lexicon/testdata/lexicon.tsv")</c>.
/// </summary>
public static class RepoPaths
{
    private static readonly Lazy<string> RootLazy = new(FindRoot);

    private static readonly Lazy<string> CSharpRootLazy = new(FindCSharpRoot);

    /// <summary>Absolute path of the upstream Mecari source tree (origin/).</summary>
    public static string Root => RootLazy.Value;

    /// <summary>Absolute path of the C# port directory (the one holding Mecari.slnx).</summary>
    public static string CSharpRoot => CSharpRootLazy.Value;

    /// <summary>Directory holding downloaded release models (csharp/.models).</summary>
    public static string ModelsDir =>
        Environment.GetEnvironmentVariable("MECARI_MODELS_DIR") is { Length: > 0 } dir
            ? dir
            : Path.Combine(CSharpRoot, ".models");

    /// <summary>Resolves a repository-relative path (forward slashes allowed).</summary>
    public static string Resolve(string repoRelativePath) =>
        Path.GetFullPath(Path.Combine(Root, repoRelativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static string FindRoot()
    {
        if (Environment.GetEnvironmentVariable("MECARI_REPO_ROOT") is { Length: > 0 } env)
        {
            return env;
        }
        foreach (var start in StartDirs())
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                foreach (var candidate in new[] { Path.Combine(dir.FullName, "origin"), dir.FullName })
                {
                    if (File.Exists(Path.Combine(candidate, "MODULE.bazel")) &&
                        Directory.Exists(Path.Combine(candidate, "mecari")))
                    {
                        return candidate;
                    }
                }
            }
        }
        throw new DirectoryNotFoundException(
            "Could not locate the upstream Mecari sources (origin/MODULE.bazel). " +
            "Run `git submodule update --init` or set MECARI_REPO_ROOT.");
    }

    private static string FindCSharpRoot()
    {
        foreach (var start in StartDirs())
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Mecari.slnx")))
                {
                    return dir.FullName;
                }
                var nested = Path.Combine(dir.FullName, "csharp");
                if (File.Exists(Path.Combine(nested, "Mecari.slnx")))
                {
                    return nested;
                }
            }
        }
        return Path.Combine(Root, "..", "csharp");
    }

    private static string[] StartDirs() => [AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
}
