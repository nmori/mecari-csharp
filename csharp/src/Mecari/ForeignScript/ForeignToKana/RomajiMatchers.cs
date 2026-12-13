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

// C# port of mecari/foreign_script/foreign_to_kana/romaji_matchers.h.

using System.Runtime.CompilerServices;

namespace Mecari.ForeignScript.ForeignToKana;

public static class RomajiMatchers
{
    private static readonly uint VowelMask = MakeMask("aiueo");

    // Valid geminatable consonants.
    private static readonly uint GeminatableMask = MakeMask("bcdfghjkmprstvwz");

    private static uint MakeMask(string chars)
    {
        uint mask = 0;
        foreach (char c in chars)
        {
            mask |= 1U << (c - 'a');
        }
        return mask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsRomajiVowel(byte c)
    {
        uint val = unchecked((uint)(c - (byte)'a'));
        return val <= 25 && ((VowelMask >> (int)val) & 1) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsGeminatable(byte c)
    {
        uint val = unchecked((uint)(c - (byte)'a'));
        return val <= 25 && ((GeminatableMask >> (int)val) & 1) != 0;
    }
}
