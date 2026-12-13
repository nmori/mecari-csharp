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


// C# port of mecari/testing/get_runfiles_dir.h/.cc (C++ namespace `mecari::testing`).

using Mecari.Deps.Testing;

namespace Mecari.Tests.Testing;

public static class RunfilesDir
{
    private const string RepositoryName = "mecari/";

    /// <summary>
    /// Returns the runtime path to a test data dependency given its
    /// runfiles-relative path (starting with the repository name, e.g.
    /// <c>mecari/mecari/testing/x.ltsv</c>). Resolved against the repository
    /// root via <see cref="RepoPaths"/>.
    /// </summary>
    public static string GetDataDependencyFilepath(string relativePath)
    {
        string path = relativePath.StartsWith(RepositoryName, StringComparison.Ordinal)
            ? relativePath[RepositoryName.Length..]
            : relativePath;
        string resolved = RepoPaths.Resolve(path);
        if (!File.Exists(resolved) && !Directory.Exists(resolved))
        {
            throw new FileNotFoundException($"Failed to resolve runfile: {relativePath}", resolved);
        }
        return resolved;
    }
}
