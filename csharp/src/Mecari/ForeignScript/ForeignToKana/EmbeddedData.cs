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

// Not in C++: access to the source files that the C++ build embeds (through
// Bazel genrules + cc_embed_data). They are embedded as resources of the
// Mecari assembly (see Mecari.csproj, "foreign_script data").

namespace Mecari.ForeignScript.ForeignToKana;

internal static class EmbeddedData
{
    public const string HiraganaToRomajiTsvName = "mecari/foreign_script/foreign_to_kana/hiragana_to_romaji.tsv";

    private static readonly Lazy<byte[]> HiraganaToRomajiTsvLazy = new(() => Load(HiraganaToRomajiTsvName));

    // Contents of hiragana_to_romaji.tsv.
    public static byte[] HiraganaToRomajiTsv => HiraganaToRomajiTsvLazy.Value;

    private static byte[] Load(string name)
    {
        using Stream stream = typeof(EmbeddedData).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded resource {name}");
        var ms = new MemoryStream();
        stream.CopyTo(ms);
        return NormalizeLineEndings(ms.ToArray());
    }

    // The C++ build reads the files as checked out on Linux (LF line endings).
    // A Windows checkout with core.autocrlf may have CRLF: drop the CRs so the
    // built data is identical.
    public static byte[] NormalizeLineEndings(byte[] data)
    {
        if (Array.IndexOf(data, (byte)'\r') < 0) return data;
        var result = new List<byte>(data.Length);
        for (int i = 0; i < data.Length; ++i)
        {
            if (data[i] == '\r' && i + 1 < data.Length && data[i + 1] == '\n') continue;
            result.Add(data[i]);
        }
        return [.. result];
    }
}
