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

// C# port of subako_nlp/json/json_escape.h/.cc.

using System.Text;

namespace Subako.Nlp.Json;

public static class JsonEscaping
{
    // Escapes a UTF-8 string for inclusion inside a JSON string literal per
    // RFC 7159 section 7.
    public static byte[] JsonEscape(ReadOnlySpan<byte> s)
    {
        // Like `absl::Utf8SafeCHexEscape` but outputs valid JSON escapes per
        // RFC 7159 section 7 (no `\'`, and `\u00XX` instead of `\xXX`).
        const string kHexChars = "0123456789abcdef";
        var dest = new List<byte>(s.Length);
        foreach (byte c in s)
        {
            switch (c)
            {
                case (byte)'\n':
                    dest.AddRange("\\n"u8);
                    break;
                case (byte)'\r':
                    dest.AddRange("\\r"u8);
                    break;
                case (byte)'\t':
                    dest.AddRange("\\t"u8);
                    break;
                case (byte)'"':
                    dest.AddRange("\\\""u8);
                    break;
                case (byte)'\\':
                    dest.AddRange("\\\\"u8);
                    break;
                default:
                    if (c < 0x80 && !(c >= 0x20 && c < 0x7f))
                    {
                        dest.AddRange("\\u00"u8);
                        dest.Add((byte)kHexChars[c / 16]);
                        dest.Add((byte)kHexChars[c % 16]);
                    }
                    else
                    {
                        dest.Add(c);
                    }
                    break;
            }
        }
        return dest.ToArray();
    }

    // String convenience overload (the input is processed as UTF-8).
    public static string JsonEscape(string s) =>
        Encoding.UTF8.GetString(JsonEscape(Encoding.UTF8.GetBytes(s)));
}
