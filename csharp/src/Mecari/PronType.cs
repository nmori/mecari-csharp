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


// C# port of mecari/pron_type.h.

using Fbs = global::mecari;

namespace Mecari;

/// <summary>
/// Defines the type of pronunciations used for Mecari nodes.
///
/// Overview with examples:
///
/// Text              | <c>Readings</c> | <c>Prons</c> | <c>Tenji</c>
/// ------------------|-----------------|--------------|-------------
/// 東京              | とうきょう      | とーきょー   | とーきょー
/// 平成              | へいせい        | へーせー     | へいせい
/// は（ｐａｒｔｉｃｌｅ）| は          | わ           | わ
/// へ（ｐａｒｔｉｃｌｅ）| へ          | え           | え
/// を（ｐａｒｔｉｃｌｅ）| を          | お           | を
/// </summary>
public enum PronType
{
    /// <summary>
    /// Pronunciations as used in text-to-speech:
    /// 1. Full vowel elongation (東京 = とーきょー, 平成 = へーせー)
    /// 2. Particles are as-pronounced: は → わ、へ → え, を → お.
    /// </summary>
    Prons,

    /// <summary>
    /// Readings as used in ruby annotations:
    /// 1. No vowel elongation (東京 = とうきょう, 平成 = へいせい)
    /// 2. Particles are as-written: は → は、へ → ヘ, を → を.
    /// </summary>
    Readings,

    /// <summary>
    /// Pronunciations corresponding to Tenji (Japanese Braille)
    /// 1. Partial vowel elongation (東京 = とーきょー, 平成 = へいせい)
    /// 2. Particle are as-pronounced except for を: は → わ、へ → え, を → を.
    /// </summary>
    Tenji,
}

public static class PronTypes
{
    /// <summary>C++ <c>AbslParseFlag</c>: "prons", "readings" or "tenji".</summary>
    public static bool TryParseFlag(string str, out PronType output, out string error)
    {
        error = "";
        switch (str)
        {
            case "prons":
                output = PronType.Prons;
                return true;
            case "readings":
                output = PronType.Readings;
                return true;
            case "tenji":
                output = PronType.Tenji;
                return true;
            default:
                output = default;
                error = "Invalid boundary type";
                return false;
        }
    }

    /// <summary>C++ <c>AbslUnparseFlag</c>.</summary>
    public static string UnparseFlag(PronType pronType) => pronType switch
    {
        PronType.Prons => "prons",
        PronType.Readings => "readings",
        PronType.Tenji => "tenji",
        _ => throw new ArgumentOutOfRangeException(nameof(pronType)),
    };

    public static Fbs.JapaneseOutputType PronTypeToJapaneseOutputType(PronType pronType) => pronType switch
    {
        PronType.Prons => Fbs.JapaneseOutputType.HIRAGANA_PRONUNCIATION,
        PronType.Readings => Fbs.JapaneseOutputType.HIRAGANA_READING,
        PronType.Tenji => Fbs.JapaneseOutputType.HIRAGANA_FOR_TENJI,
        _ => throw new ArgumentOutOfRangeException(nameof(pronType)),
    };
}
