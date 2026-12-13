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


// C# port of mecari/corpus/merge_consecutive_literal_tokens_test.cc.

using Mecari.Corpus;
using Subako.Nlp.Testing;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests.Corpus;

public class MergeConsecutiveLiteralTokensTest
{
    [Fact]
    public void Merges()
    {
        AnnotatedSentence sentence = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "1" token_type: LITERAL }
            tokens { surface: "2" token_type: LITERAL }
            tokens { surface: "a" }
            tokens { surface: "2" token_type: LITERAL }
            tokens { surface: "3" token_type: LITERAL has_preceding_space: true }
            tokens { surface: "b" }
            tokens { surface: "4" token_type: LITERAL }
            """);
        MergeConsecutiveLiteralTokensUtil.MergeConsecutiveLiteralTokens(sentence);
        ProtoAssert.EqualsProto("""
            tokens {
              surface: "12"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "a" }
            tokens {
              surface: "2 3"
              pron_parts { pron: "*" }
              token_type: LITERAL
            }
            tokens { surface: "b" }
            tokens { surface: "4" token_type: LITERAL }
            """, sentence);
    }
}
