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


// C# port of mecari/ltsv.h/.cc (C++ namespace `mecari::io`).

using System.Text;
using Mecari.Deps.Abseil;

namespace Mecari;

/// <summary>
/// LTSV: named TSV format, allows to encode key/value pairs without
/// any schema.
/// Example:  key1:value1&lt;tab&gt;key2:value2&lt;tab&gt;...
/// </summary>
public static class Ltsv
{
    /// <summary>
    /// Parses an LTSV line into <paramref name="ltsv"/> (cleared first). Keys and
    /// values are slices of <paramref name="line"/>. Throws InvalidArgument on
    /// malformed input.
    /// </summary>
    public static void FromLtsvLine(ReadOnlyMemory<byte> line,
                                    List<KeyValuePair<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>>> ltsv)
    {
        ltsv.Clear();
        ReadOnlySpan<byte> lineSpan = line.Span;
        int start = 0;
        while (true)
        {
            int tab = lineSpan[start..].IndexOf((byte)'\t');
            int end = tab < 0 ? lineSpan.Length : start + tab;
            ReadOnlyMemory<byte> token = line[start..end];
            if (token.IsEmpty)
            {
                throw Status.InvalidArgument($"LTSV field is empty: [{Encoding.UTF8.GetString(lineSpan)}]");
            }
            int pos = token.Span.IndexOf((byte)':');
            if (pos < 0)
            {
                throw Status.InvalidArgument(
                    $"LTSV field does not contain a ':': [{Encoding.UTF8.GetString(lineSpan)}]");
            }
            ReadOnlyMemory<byte> key = token[..pos];
            ReadOnlyMemory<byte> value = token[(pos + 1)..];
            foreach (var (k, _) in ltsv)
            {
                if (k.Span.SequenceEqual(key.Span))
                {
                    throw Status.InvalidArgument(
                        $"Duplicate LTSV field [{Encoding.UTF8.GetString(key.Span)}] in " +
                        $"[{Encoding.UTF8.GetString(lineSpan)}]");
                }
            }
            ltsv.Add(new(key, value));
            if (tab < 0) break;
            start = end + 1;
        }
    }

    /// <summary>Parses an LTSV line; see <see cref="FromLtsvLine(ReadOnlyMemory{byte}, List{KeyValuePair{ReadOnlyMemory{byte}, ReadOnlyMemory{byte}}})"/>.</summary>
    public static List<KeyValuePair<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>>> FromLtsvLine(ReadOnlyMemory<byte> line)
    {
        var ltsv = new List<KeyValuePair<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>>>();
        FromLtsvLine(line, ltsv);
        return ltsv;
    }

    /// <summary>String convenience overload: parses into (key, value) string pairs (cleared first).</summary>
    public static void FromLtsvLine(string line, List<KeyValuePair<string, string>> ltsv)
    {
        ltsv.Clear();
        var bytes = FromLtsvLine(Encoding.UTF8.GetBytes(line));
        foreach (var (k, v) in bytes)
        {
            ltsv.Add(new(Encoding.UTF8.GetString(k.Span), Encoding.UTF8.GetString(v.Span)));
        }
    }

    /// <summary>String convenience overload returning (key, value) string pairs.</summary>
    public static List<KeyValuePair<string, string>> FromLtsvLine(string line)
    {
        var ltsv = new List<KeyValuePair<string, string>>();
        FromLtsvLine(line, ltsv);
        return ltsv;
    }
}
