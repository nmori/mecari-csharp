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


// C# port of mecari/testing/parse_text_proto_test.cc.

using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Testing;

public class ParseTextProtoTest
{
    [Fact]
    public void ExplicitAndImplicitTypes()
    {
        var explicitTok = ParseTextProtoOrDie<Token>("""surface: "テスト" """);
        Assert.Equal("テスト", explicitTok.Surface);

        // C# has no implicit conversion operator template; the type is explicit here too.
        Token implicitTok = ParseTextProtoOrDie<Token>("""surface: "かな" """);
        Assert.Equal("かな", implicitTok.Surface);
    }
}
