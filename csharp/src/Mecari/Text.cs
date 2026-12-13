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


// C# port of mecari/text.h.
//
// An alias for internal use within the Mecari codebase.
// Eventually, this will be renamed to `UnicodeString`.
// C# has no cross-assembly type aliases: these global usings make `Text` and
// `TextSlice` available in every file of the Mecari project (test projects
// declare the same aliases).

global using Text = Subako.Nlp.Unicode.UnicodeString;
global using TextSlice = Subako.Nlp.Unicode.UnicodeStringSlice;
