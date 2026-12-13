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

// Test helpers shared by the C# ports of subako_nlp/unicode/*_test.cc.

using System.Text;

namespace Subako.Nlp.Tests.Unicode;

internal static class TestBytes
{
    /// <summary>
    /// Converts a C++-style byte string literal to bytes: every char of
    /// <paramref name="s"/> must be in U+0000..U+00FF and becomes one byte
    /// (so "Â\u0080" is the two bytes C2 80).
    /// </summary>
    public static byte[] Raw(string s)
    {
        var result = new byte[s.Length];
        for (int i = 0; i < s.Length; ++i)
        {
            if (s[i] > 0xFF) throw new ArgumentException("Raw() takes byte values only", nameof(s));
            result[i] = (byte)s[i];
        }
        return result;
    }

    /// <summary>UTF-8 encodes <paramref name="s"/>.</summary>
    public static byte[] U8(string s) => Encoding.UTF8.GetBytes(s);

    /// <summary>Decodes UTF-8 for readable assertion messages.</summary>
    public static string Str(ReadOnlySpan<byte> s) => Encoding.UTF8.GetString(s);
}
