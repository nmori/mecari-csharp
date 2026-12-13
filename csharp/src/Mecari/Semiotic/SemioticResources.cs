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

// Access to the mecari/semiotic source data files embedded in the assembly
// (C++ builds them into binary data with Bazel genrules; see PORTING.md
// "Data files"). No C++ counterpart.

namespace Mecari.Semiotic;

internal static class SemioticResources
{
    /// <summary>
    /// Returns the bytes of an embedded data file. <paramref name="path"/> is the
    /// repository-relative path, e.g. <c>mecari/semiotic/data/confident_cc_tlds.txt</c>.
    /// </summary>
    public static byte[] Get(string path)
    {
        using Stream stream = typeof(SemioticResources).Assembly.GetManifestResourceStream(path)
            ?? throw new InvalidOperationException($"Embedded resource not found: {path}");
        var result = new byte[stream.Length];
        stream.ReadExactly(result);
        return result;
    }

    /// <summary>
    /// Splits file contents into lines like C++ <c>ReadableFile::ReadLine</c>
    /// (the line terminator is not included). A trailing CR is also removed so
    /// that files checked out with CRLF line endings (git autocrlf) give the
    /// same lines as the LF originals.
    /// </summary>
    public static IEnumerable<ReadOnlyMemory<byte>> ReadLines(ReadOnlyMemory<byte> contents)
    {
        int pos = 0;
        while (pos < contents.Length)
        {
            int nl = contents.Span[pos..].IndexOf((byte)'\n');
            int end = nl == -1 ? contents.Length : pos + nl;
            int lineEnd = end;
            if (lineEnd > pos && contents.Span[lineEnd - 1] == '\r') --lineEnd;
            yield return contents[pos..lineEnd];
            pos = nl == -1 ? contents.Length : end + 1;
        }
    }
}
