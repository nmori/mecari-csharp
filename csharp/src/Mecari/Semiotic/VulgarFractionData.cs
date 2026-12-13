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

// C# port of mecari/semiotic/vulgar_fraction_data.h/.cc.

namespace Mecari.Semiotic;

public readonly record struct VulgarFractionValue(byte Numerator, byte Denominator)
{
    // Numerator range: [0, 9]
    // Denominator range: [1, 10]
}

public static class VulgarFractionData
{
    private static readonly VulgarFractionValue[] Latin1Supplement = [new(1, 4), new(1, 2), new(3, 4)];

    private static readonly VulgarFractionValue[] NumberForms =
    [
        new(1, 7), new(1, 9), new(1, 10), new(1, 3), new(2, 3), new(1, 5), new(2, 5), new(3, 5),
        new(4, 5), new(1, 6), new(5, 6), new(1, 8), new(3, 8), new(5, 8), new(7, 8),
    ];

    /// <summary>
    /// If the input is one of the Unicode vulgar fractions,
    /// returns the value of the fraction. Unicode vulgar fractions are:
    /// ½, ⅓, ⅔, ¼, ¾, ⅕, ⅖, ⅗, ⅘, ⅙, ⅚, ⅐, ⅛, ⅜, ⅝, ⅞, ⅑, ⅒.
    /// </summary>
    public static VulgarFractionValue? GetVulgarFractionValue(ReadOnlySpan<byte> input)
    {
        if (input.Length == 2 && input[0] == 0xC2)
        {
            byte codeUnit = input[1];
            const byte latin1SupplementStart = 0xBC;
            if (codeUnit >= latin1SupplementStart && codeUnit < latin1SupplementStart + Latin1Supplement.Length)
            {
                return Latin1Supplement[codeUnit - latin1SupplementStart];
            }
        }
        else if (input.Length == 3 && input[0] == 0xE2 && input[1] == 0x85)
        {
            byte codeUnit = input[2];
            const byte numberFormsStart = 0x90;
            if (codeUnit >= numberFormsStart && codeUnit < numberFormsStart + NumberForms.Length)
            {
                return NumberForms[codeUnit - numberFormsStart];
            }
        }
        return null;
    }
}
