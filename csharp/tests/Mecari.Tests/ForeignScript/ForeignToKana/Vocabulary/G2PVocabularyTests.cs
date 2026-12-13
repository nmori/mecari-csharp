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

// C# port of mecari/foreign_script/foreign_to_kana/vocabulary/g2p_vocabulary_test.cc.

using Google.FlatBuffers;
using Mecari.ForeignScript.ForeignToKana.Tools;
using Mecari.ForeignScript.ForeignToKana.Vocabulary;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.Tests.ForeignScript.ForeignToKana.Vocabulary;

public sealed class G2PVocabularyTest
{
    [Fact]
    public void LoadTrainedModel()
    {
        var fbb = new FlatBufferBuilder(1024);
        var offset = G2PVocabularyBuilder.BuildG2PVocabularyFb(fbb, new Dictionary<string, HashSet<(string, float)>>
        {
            ["t"] = [("t", 1.0f), ("to", 0.5f)],
            ["e"] = [("e", 1.0f)],
            ["s"] = [("s", 1.0f), ("su", 0.25f)],
        });
        fbb.Finish(offset.Value);
        var vocabFb = Fbs.G2PVocabularyFb.GetRootAsG2PVocabularyFb(new ByteBuffer(fbb.SizedByteArray()));
        G2PVocabulary vocab = G2PVocabulary.From(vocabFb);

        static void AssertUnordered(IEnumerable<string> expected, G2PVocabulary.EntriesRange range)
        {
            var actual = range.ToList().ConvertAll(e => System.Text.Encoding.UTF8.GetString(e.Romaji.Span));
            Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
        }

        AssertUnordered(["t", "to"], vocab.Lookup("t"));
        AssertUnordered(["e"], vocab.Lookup("e"));
        AssertUnordered(["s", "su"], vocab.Lookup("s"));
        AssertUnordered([], vocab.Lookup("x"));
        Assert.Equal(new G2PVocabulary.Entry("to"), vocab.Lookup("t").ToList().Find(e => e.Romaji.Length == 2));
    }
}
