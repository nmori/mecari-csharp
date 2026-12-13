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


// C# port of mecari/testing/parse_text_proto.h.

using Google.Protobuf;
using Subako.Nlp.Textproto;

namespace Mecari.Tests.Testing;

public static class ParseTextProto
{
    /// <summary>
    /// Parses a text-format proto; throws (fails the test) on error. C++'s
    /// implicitly-typed <c>ParseTextProtoOrDie(str)</c> has no C# equivalent:
    /// pass the type explicitly.
    /// </summary>
    public static T ParseTextProtoOrDie<T>(string input) where T : IMessage, new() =>
        TextprotoParse.ParseProtoTextFormat<T>(input);
}
