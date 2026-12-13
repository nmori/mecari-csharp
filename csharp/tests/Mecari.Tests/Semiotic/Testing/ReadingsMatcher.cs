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

// C# port of mecari/semiotic/testing/readings_matcher.h.
//
// C++ `ReadingsAre({...})` matchers become
// `Assert.Equal(new[] { ... }, Readings(actual))`.

using System.Text;

namespace Mecari.Tests.Semiotic.Testing;

public static class ReadingsMatcher
{
    /// <summary>The <c>pron</c> of each part of a verbalization.</summary>
    public static List<string> Readings(IEnumerable<PronAndLexAccent> verbalization)
    {
        var result = new List<string>();
        foreach (PronAndLexAccent part in verbalization) result.Add(Encoding.UTF8.GetString(part.Pron.Span));
        return result;
    }

    /// <summary>C++ <c>ReadingsToString</c>: <c>{"a", "b"}</c> (UTF-8-safe C hex escaped).</summary>
    public static string ReadingsToString(IEnumerable<string> readings) =>
        "{" + string.Join(", ", readings.Select(r => "\"" + Internal.AbslStrings.Utf8SafeCHexEscape(r) + "\"")) + "}";

    /// <summary>C++ <c>ReadingsEq</c>.</summary>
    public static bool ReadingsEq(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; ++i)
        {
            if (a[i] != b[i]) return false;
        }
        return true;
    }
}
