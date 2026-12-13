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

// ICU enum UEastAsianWidth from ICU 78 unicode/uchar.h; numeric values are identical to ICU's.
// Member names are the ICU constant names without the "U_EA_" prefix, in PascalCase.

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UEastAsianWidth</c>.</summary>
public enum UEastAsianWidth : int
{
    /// <summary><c>U_EA_NEUTRAL</c></summary>
    Neutral = 0,
    /// <summary><c>U_EA_AMBIGUOUS</c></summary>
    Ambiguous = 1,
    /// <summary><c>U_EA_HALFWIDTH</c></summary>
    Halfwidth = 2,
    /// <summary><c>U_EA_FULLWIDTH</c></summary>
    Fullwidth = 3,
    /// <summary><c>U_EA_NARROW</c></summary>
    Narrow = 4,
    /// <summary><c>U_EA_WIDE</c></summary>
    Wide = 5,
    /// <summary><c>U_EA_COUNT</c></summary>
    Count = 6,
}
