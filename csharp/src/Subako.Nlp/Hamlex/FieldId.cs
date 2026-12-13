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

// C# port of subako_nlp/hamlex/field_id.h.

namespace Subako.Nlp.Hamlex;

// Field IDs are `byte` values (C++ `FieldId = std::uint_least8_t`).
public static class FieldId
{
    public const byte Invalid = byte.MaxValue;  // kInvalidFieldId
    public const byte Max = 31;                 // kMaxFieldId
}
