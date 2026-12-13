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

// Not in C++: orders .NET strings like the C++ std::string (UTF-8 bytes)
// they come from, i.e. by code point (UTF-16 ordinal order differs for
// supplementary characters).

namespace Mecari.ForeignScript.ForeignToKana;

public sealed class Utf8StringComparer : IComparer<string>
{
    public static readonly Utf8StringComparer Instance = new();

    private Utf8StringComparer()
    {
    }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        int n = Math.Min(x.Length, y.Length);
        for (int i = 0; i < n; ++i)
        {
            char a = x[i];
            char b = y[i];
            if (a != b)
            {
                return Fixup(a).CompareTo(Fixup(b));
            }
        }
        return x.Length.CompareTo(y.Length);
    }

    // Maps UTF-16 code units so that their order is the code point order.
    private static int Fixup(char c) => c >= 0xD800 ? (c >= 0xE000 ? c - 0x800 : c + 0x2000) : c;
}
