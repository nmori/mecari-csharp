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

// C# port of mecari/testing/mock_japanese_transliterator.h.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript;

namespace Mecari.Tests.Testing;

public sealed class MockTransliterator : JapaneseTransliterator
{
    private readonly Dictionary<string, string[]> _results = new(StringComparer.Ordinal);

    public MockTransliterator(params (string Surface, string[] Prons)[] results)
    {
        foreach ((string surface, string[] prons) in results) _results[surface] = prons;
    }

    public override List<(byte[] Pron, byte Accent)> Transliterate(ReadOnlySpan<byte> surface,
                                                                   AnalyzerDiagnostics? diagnostics)
    {
        string key = Encoding.UTF8.GetString(surface);
        // C++ QCHECK: not a StatusException, so it is not swallowed.
        if (!_results.TryGetValue(key, out string[]? prons))
        {
            throw new InvalidOperationException(" for surface [" + key + "]");
        }
        var result = new List<(byte[] Pron, byte Accent)>();
        foreach (string pron in prons)
        {
            result.Add((Encoding.UTF8.GetBytes(pron), (byte)JapaneseUtil.DefaultForeignWordAccentType(pron)));
        }
        if (result.Count == 0)
        {
            // Error is expected.
            throw Status.Internal("Unsupported transliteration input");
        }
        return result;
    }
}
